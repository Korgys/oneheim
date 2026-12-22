using Roguelike.Core.Configuration;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Services;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Combat;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Quests;
using Roguelike.Core.Game.Structures;
using Roguelike.Core.Game.Systems;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Properties.i18n;
using Roguelike.Core.Tests.Fakes;

namespace Roguelike.Core.Tests.Game.Quests;

[TestClass]
public class FactionTests
{
    private readonly GameSettings _settings = new();
    private LevelManager _level = null!;

    [TestInitialize]
    public void Setup()
    {
        _level = new LevelManager(_settings);
        _level.Enemies.Clear();
        _level.Treasures.Clear();
        _level.Npcs.Clear();
    }

    private Player Player => _level.Player;
    private Structure Camp => _level.Structures.First(s => s.Name == Messages.BaseCamp);

    private PlayerController CreateController() => new(_level, _settings, new FakeCombatRenderer(),
        new FakeDialogueRenderer(), new FakeTreasurePicker(0), new FakeInventoryUI(0));

    private void RunFactionSystem(FactionSystem system) =>
        system.Update(new TurnContext(_level, _settings, new DifficultyManager(Difficulty.Normal)));

    [TestMethod]
    [DataRow(EnemyType.Demon, DayCycle.Sunset, false)]
    [DataRow(EnemyType.Outlaws, DayCycle.Day, false)]
    [DataRow(EnemyType.Outlaws, DayCycle.Night, true)]
    [DataRow(EnemyType.Wild, DayCycle.Night, false)]
    [DataRow(EnemyType.Wild, DayCycle.Day, true)]
    [DataRow(EnemyType.Vampire, DayCycle.Night, false)]
    [DataRow(EnemyType.Undead, DayCycle.Night, true)]
    [DataRow(EnemyType.Cultist, DayCycle.Day, true)]
    public void CampAccess_DependsOnFactionAndTime(EnemyType faction, DayCycle cycle, bool allowed)
    {
        Player.JoinFaction(faction);
        _level.DayCycle = cycle;
        // Just below the bottom entrance
        Player.X = Camp.X + Camp.Width / 2;
        Player.Y = Camp.Y + Camp.Height;

        CreateController().ProcessKey(_settings.Controls.MoveUp);

        Assert.AreEqual(allowed, Camp.IsInterior(Player.X, Player.Y));
        Assert.AreEqual(allowed, _level.TeleportPlayerToBaseCamp());
    }

    [TestMethod]
    public void BannedPlayerInsideTheCamp_IsExpelled()
    {
        Assert.IsTrue(Camp.IsInterior(Player.X, Player.Y));
        Player.JoinFaction(EnemyType.Demon);
        RunFactionSystem(new FactionSystem());
        Assert.IsFalse(Camp.Contains(Player.X, Player.Y));
    }

    [TestMethod]
    public void NpcsInTheCamp_NeverWallThePlayerIn()
    {
        for (int run = 0; run < 100; run++)
        {
            Setup();
            NpcId[] ids = [NpcId.Armin, NpcId.Ichem, NpcId.Eber, NpcId.Omana, NpcId.Urd, NpcId.Ylva, NpcId.Elena];
            foreach (var id in ids) _level.PlaceNpc(id);
            Assert.AreEqual(ids.Length, _level.Npcs.Count);

            // Flood the camp from the outside
            var reached = new HashSet<(int, int)>();
            var toVisit = new Stack<(int X, int Y)>([(Camp.X + Camp.Width / 2, Camp.Y - 1)]);
            while (toVisit.TryPop(out var t))
            {
                if (t.X < 20 || t.X > 40 || t.Y < 3 || t.Y > 18 || Camp.IsWall(t.X, t.Y)
                    || _level.Npcs.Any(n => (n.X, n.Y) == t) || !reached.Add(t)) continue;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) toVisit.Push((t.X + dx, t.Y + dy));
            }

            Assert.IsTrue(_level.TeleportPlayerToBaseCamp());
            Assert.IsTrue(reached.Contains((Player.X, Player.Y)));
        }
    }

    [TestMethod]
    public void Talisman_StopsTheCombat_EvenWhenTheCampIsClosed()
    {
        Player.JoinFaction(EnemyType.Demon);
        (Player.X, Player.Y, Player.LifePoint) = (50, 18, 1);
        Player.Inventory.Add(ItemFactory.CreateItem(ItemId.TalismanOfTheLastBreath));
        var enemy = EnemyFactory.Create(EnemyId.Drunkard, 50, 18, 1);
        enemy.Strength = enemy.Speed = 100;
        _level.Enemies.Add(enemy);

        var report = new CombatManager(_level, new FakeCombatRenderer()).StartCombat(enemy);

        Assert.IsFalse(report.PlayerDied);
        Assert.AreEqual(0, report.Gold);
        Assert.AreNotEqual((50, 18), (Player.X, Player.Y));
        Assert.IsFalse(Camp.Contains(Player.X, Player.Y));
    }

    [TestMethod]
    public void Friends_SwapPlacesAndNeverFight()
    {
        Player.JoinFaction(EnemyType.Wild);
        (Player.X, Player.Y) = (10, 15);
        var wolf = EnemyFactory.Create(EnemyId.Wolf, 11, 15, 1);
        _level.Enemies.Add(wolf);

        var controller = CreateController();
        controller.ProcessKey(_settings.Controls.MoveRight);

        Assert.AreEqual((11, 15), (Player.X, Player.Y));
        Assert.AreEqual((10, 15), (wolf.X, wolf.Y));
        StringAssert.StartsWith(controller.GameMessage, wolf.Name);

        var manager = new EnemyManager(_level, new StructureSiegeSystem(), new FakeCombatRenderer());
        int life = Player.LifePoint;
        for (int i = 0; i < 50; i++) manager.MoveEnemies();
        Assert.AreEqual(life, Player.LifePoint);
        CollectionAssert.Contains(_level.Enemies, wolf);
    }

    [TestMethod]
    public void Bosses_StayHostile()
    {
        Player.JoinFaction(EnemyType.Wild);
        Assert.IsFalse(_level.IsFriendly(EnemyFactory.Create(EnemyId.Troll, 1, 1, 5)));
        Assert.IsTrue(_level.IsFriendly(EnemyFactory.Create(EnemyId.Wolf, 1, 1, 5)));
        Assert.IsFalse(_level.IsFriendly(EnemyFactory.Create(EnemyId.Imp, 1, 1, 5)));
    }

    [TestMethod]
    public void Wild_IsStrongerAtNightAndWeakerAtDay()
    {
        Player.JoinFaction(EnemyType.Wild);
        (Player.Strength, Player.Speed, Player.Vision) = (50, 20, 3);

        _level.DayCycle = DayCycle.Night;
        Assert.AreEqual((60, 24, 4), (Player.EffectiveStrength, Player.EffectiveSpeed, Player.EffectiveVision));
        _level.DayCycle = DayCycle.Day;
        Assert.AreEqual((40, 16, 3), (Player.EffectiveStrength, Player.EffectiveSpeed, Player.EffectiveVision));
        _level.DayCycle = DayCycle.Sunset;
        Assert.AreEqual((50, 20, 3), (Player.EffectiveStrength, Player.EffectiveSpeed, Player.EffectiveVision));
    }

    [TestMethod]
    public void Undead_Effects()
    {
        (Player.Strength, Player.Speed, Player.Vision) = (10, 31, 5);
        Player.MaxLifePoint = Player.LifePoint = 100;
        Player.JoinFaction(EnemyType.Undead);

        Assert.AreEqual(15, Player.Speed);
        Assert.AreEqual(1, Player.EffectiveVision);
        Assert.AreEqual(8, Player.ReduceDamageTaken(10));
        Assert.AreEqual(10, Player.EffectiveStrength);

        Player.LevelUp();
        Assert.AreEqual(15, Player.Speed);
        Assert.AreEqual(11, Player.Strength);

        Player.Strength = 10;
        Player.LifePoint = 40;
        Player.Gold = 500;
        Assert.AreEqual(12, Player.EffectiveStrength);
        Assert.IsFalse(new ArminService(_level).CanHealNow);
        new ArminService(_level).HealAction();
        Assert.AreEqual(40, Player.LifePoint);
        Assert.AreEqual(500, Player.Gold);
    }

    [TestMethod]
    public void Demon_DoublesXpAndStats_ButNotLife()
    {
        (Player.Strength, Player.MaxLifePoint, Player.LifePoint) = (10, 40, 40);
        Player.JoinFaction(EnemyType.Demon);

        Assert.AreEqual(20, Player.GainXP(10)); // reaches level 2
        Assert.AreEqual(2, Player.Level);
        Assert.AreEqual(12, Player.Strength);
        Assert.AreEqual((20, 20), (Player.MaxLifePoint, Player.LifePoint));
    }

    [TestMethod]
    public void Vampire_IsStrongerWithHighLife_AndBurnsOnlyAtDay()
    {
        Player.JoinFaction(EnemyType.Vampire);
        (Player.Strength, Player.MaxLifePoint, Player.LifePoint) = (100, 100, 100);
        Assert.AreEqual(125, Player.EffectiveStrength);
        Player.LifePoint = 75;
        Assert.AreEqual(100, Player.EffectiveStrength);

        (Player.X, Player.Y) = (10, 15);
        var system = new FactionSystem();
        _level.DayCycle = DayCycle.Sunrise;
        Player.Steps++;
        RunFactionSystem(system);
        Assert.AreEqual(75, Player.LifePoint);

        _level.DayCycle = DayCycle.Day;
        Player.Steps++;
        RunFactionSystem(system);
        RunFactionSystem(system); // no step, no burn
        Assert.AreEqual(73, Player.LifePoint);

        Player.LifePoint = 1;
        Player.Steps++;
        RunFactionSystem(system);
        Assert.AreEqual(1, Player.LifePoint);
    }

    [TestMethod]
    [DataRow(0, 55)]
    [DataRow(Corpse.StepsBeforeRotting, 50)]
    public void Vampire_IsHealedByFreshCorpsesOnly(int age, int expectedLife)
    {
        Player.JoinFaction(EnemyType.Vampire);
        (Player.MaxLifePoint, Player.LifePoint, Player.Steps) = (100, 50, 200);
        (Player.X, Player.Y) = (10, 15);
        _level.Corpses.Add(new Corpse { X = 10, Y = 15, DroppedAtStep = 200 - age });

        RunFactionSystem(new FactionSystem());

        Assert.AreEqual(expectedLife, Player.LifePoint);
    }

    [TestMethod]
    public void Cultist_RottenMeatPoisons_WithoutKilling()
    {
        Player.JoinFaction(EnemyType.Cultist);
        (Player.X, Player.Y, Player.Steps) = (10, 15, 100);
        _level.Corpses.Add(new Corpse { X = 10, Y = 15, DroppedAtStep = 0 });
        var system = new FactionSystem(new AlwaysZero());

        RunFactionSystem(system);
        Assert.IsTrue(Player.PoisonedSteps > 0);

        Player.LifePoint = 3;
        for (int i = 0; i < 10; i++)
        {
            Player.Steps++;
            RunFactionSystem(system);
        }
        Assert.AreEqual((1, 0), (Player.LifePoint, Player.PoisonedSteps));
    }

    [TestMethod]
    public void Outlaw_FindsMoreGold()
    {
        Player.JoinFaction(EnemyType.Outlaws);
        Assert.AreEqual(120, Player.GainGold(100));
        Assert.AreEqual(120, Player.Gold);
    }

    [TestMethod]
    public void EveryFactionText_IsTranslated()
    {
        EnemyType[] factions = [EnemyType.Undead, EnemyType.Wild, EnemyType.Outlaws, EnemyType.Cultist, EnemyType.Demon, EnemyType.Vampire];
        string[] suffixes = ["QuestPitch", "Offer", "Effects", "Join", "Refuse", "Joined", "Refused",
            "FriendLine1", "FriendLine2", "FriendLine3", "BossBetrayal"];

        foreach (var key in factions.SelectMany(f => suffixes.Select(s => $"{f}{s}")))
            Assert.AreNotEqual(key, Messages.Get(key));
    }

    private sealed class AlwaysZero : Random
    {
        public override double NextDouble() => 0;
        public override int Next(int maxValue) => 0;
    }
}
