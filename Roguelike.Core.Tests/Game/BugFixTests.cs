using Roguelike.Core.Configuration;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Allies;
using Roguelike.Core.Game.Characters.NPCs.Dialogues.Texts;
using Roguelike.Core.Game.Characters.NPCs.Services;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Collectables;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Combat;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Structures;
using Roguelike.Core.Game.Systems;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Properties.i18n;
using Roguelike.Core.Tests.Fakes;

namespace Roguelike.Core.Tests.Game;

[TestClass]
[DoNotParallelize]
public class BugFixTests
{
    private GameSettings _settings = null!;
    private LevelManager _level = null!;
    private Player Player => _level.Player;
    private Structure Camp => _level.Structures.First(s => s.Name == Messages.BaseCamp);

    [TestInitialize]
    public void Setup()
    {
        _settings = new GameSettings();
        _level = new LevelManager(_settings);
        _level.Enemies.Clear();
        _level.Treasures.Clear();
        Player.LifePoint = Player.MaxLifePoint = 10_000;
        Player.Strength = 10_000;
        Player.Speed = 1_000;
    }

    private CombatReport Fight(Enemy enemy)
    {
        _level.Enemies.Add(enemy);
        var combat = new CombatManager(_level, new FakeCombatRenderer());
        TestHelper.SetPrivateField(combat, "_initialWaitTimeInTurn", 0f);
        return combat.StartCombat(enemy);
    }

    private PlayerController NewController(GameSettings settings) =>
        new(_level, settings, new FakeCombatRenderer(), new FakeDialogueRenderer(), new FakeTreasurePicker(0), new FakeInventoryUI(0));

    private TurnContext NewContext() => new(_level, _settings, new DifficultyManager(_settings.Difficulty));

    private void Own(ItemId id) => Player.Inventory.Add(ItemFactory.CreateItem(id));

    [TestMethod]
    public void BossItems_OnlyApplyDuringTheBossFight()
    {
        Own(ItemId.BladeOfHeroes);
        Own(ItemId.ShieldOfChampion);
        Player.Armor = 100;

        Player.IsFightingBoss = true;
        Assert.AreEqual(12_000, Player.EffectiveStrength);
        Assert.AreEqual(120, Player.EffectiveArmor);
        Player.IsFightingBoss = false;

        Player.Level = 1_000; // no level up
        Fight(EnemyFactory.Create(EnemyId.Wyvern, 1, 1, 5));

        Assert.AreEqual(10_000, Player.Strength);
        Assert.AreEqual(100, Player.Armor);
        Assert.AreEqual(10_000, Player.EffectiveStrength);
    }

    [TestMethod]
    public void PouchAndSeal_BonusesAreReallyCredited()
    {
        Own(ItemId.EnchantedPouch);
        Own(ItemId.SealOfWisdom);
        Player.Level = 1_000;

        var report = Fight(EnemyFactory.Create(EnemyId.Zombie, 1, 1, 10));

        Assert.IsTrue(report.ItemGold > 0 && report.ItemXp > 0);
        Assert.AreEqual(report.Gold + report.ItemGold, Player.Gold);
        Assert.AreEqual(report.Xp + report.ItemXp, Player.XP);
    }

    [TestMethod]
    [DataRow(ItemId.LightningAmulet, 80, 100)]
    [DataRow(ItemId.HolyWater, 100, 80)]
    public void DemonItems_WeakenDemons(ItemId item, int strength, int armor)
    {
        Own(item);
        var demon = EnemyFactory.Create(EnemyId.Imp, 1, 1, 1);
        demon.Strength = demon.Armor = 100;

        // Undo the armor lost on a critical hit: only the item matters here
        Player.Strength = 100;
        demon.LifePoint = 1;
        Fight(demon);

        Assert.AreEqual(strength, demon.Strength);
        Assert.IsTrue(demon.Armor <= armor && demon.Armor >= armor * 0.95 - 1);
    }

    [TestMethod]
    [DataRow(ItemId.ButchersThornChaplet, 80, 100)]
    [DataRow(ItemId.SauerkrautEffigy, 100, 80)]
    public void CultistItems_DoWhatTheyDescribe(ItemId item, int strength, int armor)
    {
        Own(item);
        var cultist = EnemyFactory.Create(EnemyId.Novice, 1, 1, 1);
        cultist.Strength = cultist.Armor = 100;
        Player.Strength = 100;
        cultist.LifePoint = 1;
        Fight(cultist);

        Assert.AreEqual(strength, cultist.Strength);
        Assert.IsTrue(cultist.Armor <= armor && cultist.Armor >= armor * 0.95 - 1);
    }

    [TestMethod]
    public void TalismanAndThornsAtTheSameTime_TheEnemyIsRemoved()
    {
        Own(ItemId.TalismanOfTheLastBreath);
        Own(ItemId.ThornBreastplate);
        Player.LifePoint = 1;
        Player.Speed = 1;
        var enemy = EnemyFactory.Create(EnemyId.Zombie, 1, 1, 1);
        enemy.LifePoint = 1;
        enemy.Speed = 1_000;
        enemy.Strength = 100_000;

        var report = Fight(enemy);

        Assert.IsTrue(report.EnemyDied);
        Assert.IsFalse(report.PlayerDied || report.PlayerTeleportedToCamp);
        Assert.IsFalse(_level.Enemies.Contains(enemy));
    }

    [TestMethod]
    public void TreasureChoices_NeverOfferAMissingItem()
    {
        var pool = typeof(TreasureSelector).GetField("_selectedItemPool", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var original = pool.GetValue(null);
        try
        {
            pool.SetValue(null, new List<ItemId> { ItemId.TalismanOfTheLastBreath });
            Own(ItemId.TalismanOfTheLastBreath); // owned and not upgradable: nothing left to offer

            for (int i = 0; i < 200; i++)
            {
                var choices = TreasureSelector.GenerateBonusChoices(Player, _settings);
                Assert.IsTrue(choices.Count > 0);
                Assert.IsFalse(choices.Any(c => c.Type == BonusType.Item));
            }
        }
        finally
        {
            pool.SetValue(null, original);
        }
    }

    [TestMethod]
    public void FirstWave_ComesOnlyOnce()
    {
        var system = new WaveAndFogSystem(NewController(_settings));
        Player.Steps = 8;

        system.Update(NewContext());
        int enemies = _level.Enemies.Count;
        system.Update(NewContext()); // the player bumped into a wall: still on step 8

        Assert.IsTrue(enemies > 0);
        Assert.AreEqual(enemies, _level.Enemies.Count);
    }

    [TestMethod]
    public void DeadNpc_DoesNotComeBack()
    {
        var system = new NpcSpawnSystem();
        Player.Steps = 350;
        system.Update(NewContext());
        Assert.AreEqual(1, _level.Npcs.RemoveAll(n => n.Id == NpcId.Omana));

        system.Update(NewContext());

        Assert.IsFalse(_level.Npcs.Any(n => n.Id == NpcId.Omana));
        Assert.IsNull(system.LastMessage);
    }

    [TestMethod]
    public void ArminHealing_NeverCostsMoreThanThePlayerOwns()
    {
        Player.LifePoint = 1;
        Player.Gold = 100;
        Player.Steps = 1_000; // 3 gold per HP

        new ArminService(_level).HealAction();

        Assert.AreEqual(34, Player.LifePoint);
        Assert.AreEqual(1, Player.Gold);
    }

    [TestMethod]
    public void HiringGuards_RespectsTheLimit_AndOnlyChargesTheOnesHired()
    {
        _level.TryHireMercenaries(11, out int hired, out _);
        Assert.AreEqual(11, hired);
        Player.Gold = 10_000;
        var eber = NpcFactory.CreateNpc(NpcId.Eber, 1, 1);
        NpcDialogues.BuildForEber(eber, _level, _settings);

        int squadPrice = (int)MathF.Round(220 * 3 * 0.9f);
        eber.Root!.Options[1].Action!();

        Assert.AreEqual(12, _level.Mercenaries.Count);
        Assert.AreEqual(10_000 - squadPrice / 3, Player.Gold);
    }

    [TestMethod]
    public void Guards_PatrolAroundTheCamp()
    {
        Player.X = Player.Y = 1;
        _level.TryHireMercenaries(1, out _, out _);
        var guard = _level.Mercenaries.Single();
        var system = new MercenaryPatrolSystem();
        var visited = new HashSet<(int, int)>();

        for (int i = 0; i < 60; i++)
        {
            system.Update(NewContext());
            visited.Add((guard.X, guard.Y));
            Assert.IsTrue(guard.X >= Camp.X - 1 && guard.X <= Camp.X + Camp.Width
                && guard.Y >= Camp.Y - 1 && guard.Y <= Camp.Y + Camp.Height && !Camp.Contains(guard.X, guard.Y));
        }

        Assert.AreEqual(2 * (Camp.Width + Camp.Height) + 4, visited.Count, "The guard should walk around the whole camp.");
    }

    [TestMethod]
    public void Urd_NeverGivesAnItemTwice()
    {
        Player.Gold = 100_000;
        var urd = NpcFactory.CreateNpc(NpcId.Urd, 1, 1);
        NpcDialogues.BuildForUrd(urd, _level, _settings, new FakeInventoryUI(0));

        for (int i = 0; i < 300; i++) urd.Root!.Options[0].Action!();

        Assert.IsTrue(Player.Inventory.Count <= Player.MaxInventorySize);
        Assert.AreEqual(Player.Inventory.Count, Player.Inventory.Select(i => i.Id).Distinct().Count());
    }

    [TestMethod]
    public void ExitKey_WorksWhateverItsCaseInTheSettings()
    {
        _settings.Controls.Exit = "Escape"; // as written in gameSettings.json
        var controller = NewController(_settings);

        Assert.IsTrue(controller.ProcessKey("ESCAPE"));
        Assert.IsTrue(controller.IsGameEnded);
    }
}
