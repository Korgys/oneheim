using Roguelike.Core.Configuration;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Enemies.Bosses;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Quests;
using Roguelike.Core.Game.Systems;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Tests.Fakes;

namespace Roguelike.Core.Tests.Game.Quests;

[TestClass]
public class QuestTests
{
    private const int Join = 0;
    private const int Refuse = 1;

    private readonly GameSettings _settings = new();
    private readonly ChoosingDialogueRenderer _dialogues = new(Join);
    private LevelManager _level = null!;
    private QuestSystem _quests = null!;
    private FactionSystem _factions = null!;

    [TestInitialize]
    public void Setup()
    {
        _level = new LevelManager(_settings);
        _level.Enemies.Clear();
        _level.Treasures.Clear();
        _level.Player.Steps = 100;
        _level.PlaceNpc(NpcId.Ichem);
        _quests = new QuestSystem(_dialogues);
        _factions = new FactionSystem();
    }

    private T StartQuest<T>(params Quest[] others) where T : Quest, new()
    {
        var quest = new T();
        _level.Quests = new QuestManager(_level, others.Prepend(quest));
        Turn(); // the quest giver arrives
        Assert.IsTrue(_level.Npcs.Any(n => n.Id == quest.GiverId));
        quest.Start(_level);
        Turn();
        return quest;
    }

    private void Turn()
    {
        var ctx = new TurnContext(_level, _settings, new DifficultyManager(Difficulty.Normal));
        _factions.Update(ctx);
        _quests.Update(ctx);
    }

    private void Kill(Enemy enemy)
    {
        _level.Enemies.Remove(enemy);
        _level.Quests.OnEnemyKilled(enemy, byPlayer: true);
        Turn();
    }

    private void WalkOn(QuestPoint point)
    {
        (_level.Player.X, _level.Player.Y) = (point.X, point.Y);
        Turn();
    }

    private void KillBoss<T>() where T : Boss => Kill(_level.Enemies.OfType<T>().Single());

    [TestMethod]
    public void DrawQuests_ReturnsTwoDistinctQuests_FromTheFamiliesOrVampires()
    {
        EnemyType[] families = [EnemyType.Undead, EnemyType.Wild, EnemyType.Demon];
        var random = new Random(1);

        for (int i = 0; i < 50; i++)
        {
            var factions = QuestManager.DrawQuests(families, random).Select(q => q.Faction).ToList();
            Assert.AreEqual(2, factions.Distinct().Count());
            Assert.IsTrue(factions.All(f => f == EnemyType.Vampire || families.Contains(f)));
        }
    }

    [TestMethod]
    public void UndeadQuest_GuardsComeInSmallGroups_ThenLich_ThenJoin()
    {
        var quest = StartQuest<UndeadQuest>();
        _level.Player.Speed = 11;

        for (int i = 0; i < UndeadQuest.GuardsToKill; i++)
        {
            int guards = _level.Enemies.Count(e => e.Quest == quest);
            Assert.IsTrue(guards is >= 1 and <= 3, $"{guards} guards");
            Kill(_level.Enemies.First(e => e.Quest == quest));
        }
        KillBoss<Lich>();

        Assert.AreEqual(QuestStatus.Joined, quest.Status);
        Assert.AreEqual(EnemyType.Undead, _level.Player.Faction);
        Assert.AreEqual(5, _level.Player.Speed);
        Assert.IsFalse(_level.Npcs.Any(n => n.Id == quest.GiverId));
    }

    [TestMethod]
    public void WildsQuest_TrapsThenHunters_ThenBossOnlyAtDay()
    {
        var quest = StartQuest<WildsQuest>();
        Assert.AreEqual(WildsQuest.TrapsToDestroy, _level.QuestPoints.Count);

        while (quest.Stage == 1) WalkOn(_level.QuestPoints.First());
        Turn();
        Assert.AreEqual(WildsQuest.HuntersToKill, _level.Enemies.Count);
        while (quest.Stage == 2) Kill(_level.Enemies.First());

        _level.DayCycle = DayCycle.Night;
        Turn();
        Assert.IsFalse(_level.Enemies.Any(e => e is Boss));

        _level.DayCycle = DayCycle.Day;
        Turn();
        KillBoss<MasterHunter>();
        Assert.AreEqual(EnemyType.Wild, _level.Player.Faction);
    }

    [TestMethod]
    public void OutlawsQuest_NeedsTheGold_ThenJoinGivesThreeGuards()
    {
        var quest = StartQuest<OutlawsQuest>();
        _level.Player.Gold = OutlawsQuest.EntranceFee - 1;
        quest.Pay(_level);
        Assert.AreEqual(1, quest.Stage);

        _level.Player.Gold = OutlawsQuest.EntranceFee + 5;
        quest.Pay(_level);
        Assert.AreEqual(5, _level.Player.Gold);

        KillBoss<ChiefBrigand>();
        Assert.AreEqual(EnemyType.Outlaws, _level.Player.Faction);
        Assert.AreEqual(3, _level.Mercenaries.Count(m => m.IsCompanion));

        // The fallen guards are replaced at dawn
        _level.Mercenaries.Clear();
        _level.DayCycle = DayCycle.Night;
        Turn();
        Assert.AreEqual(0, _level.Mercenaries.Count);
        _level.DayCycle = DayCycle.Sunrise;
        Turn();
        Assert.AreEqual(3, _level.Mercenaries.Count);
    }

    private CultistsQuest EatAndReachAltar()
    {
        var quest = StartQuest<CultistsQuest>();
        for (int i = 0; i < CultistsQuest.CorpsesToEat; i++)
        {
            var player = _level.Player;
            _level.Quests.OnEnemyKilled(EnemyFactory.Create(EnemyId.Wolf, player.X, player.Y, 1), byPlayer: true);
            Turn();
        }
        Turn();
        Assert.AreEqual(2, quest.Stage);
        Assert.AreEqual(0, _level.Corpses.Count);

        var altar = _level.QuestPoints.Single();
        WalkOn(altar);
        Assert.AreEqual(QuestStatus.Active, quest.Status, "Nothing happens without the merchant.");

        var ichem = _level.Npcs.Single(n => n.Id == NpcId.Ichem);
        Assert.IsTrue(quest.CanEscort(ichem));
        ichem.IsFollowingPlayer = true;
        WalkOn(altar);
        return quest;
    }

    [TestMethod]
    public void CultistsQuest_Sacrifice_RemovesTheMerchant()
    {
        EatAndReachAltar();

        Assert.AreEqual(EnemyType.Cultist, _level.Player.Faction);
        Assert.IsFalse(_level.Npcs.Any(n => n.Id == NpcId.Ichem));
    }

    [TestMethod]
    public void CultistsQuest_Refuse_GivesFidelityCardGoldAndXp()
    {
        _dialogues.Choice = Refuse;
        EatAndReachAltar();

        Assert.AreEqual(EnemyType.Unknown, _level.Player.Faction);
        Assert.AreEqual(30, _level.Player.Inventory.Single(i => i.Id == ItemId.FidelityCard).Value);
        Assert.IsTrue(_level.Player.Gold > 0);
        Assert.IsTrue(_level.Player.XP > 0);
        Assert.IsFalse(_level.Npcs.Single(n => n.Id == NpcId.Ichem).IsFollowingPlayer);
    }

    [TestMethod]
    public void CultistsQuest_FailsWhenTheMerchantDies()
    {
        var quest = StartQuest<CultistsQuest>();
        _level.Npcs.RemoveAll(n => n.Id == NpcId.Ichem);
        Turn();
        Assert.AreEqual(QuestStatus.Failed, quest.Status);
    }

    [TestMethod]
    public void DemonsQuest_OneSoulPerKill_WhateverTheFamily()
    {
        var quest = StartQuest<DemonsQuest>();
        _level.Player.MaxLifePoint = _level.Player.LifePoint = 40;

        for (int i = 0; i < DemonsQuest.SoulsToHarvest; i++)
            Kill(EnemyFactory.Create(EnemyId.Zombie, 5, 5, 1));
        Assert.AreEqual(2, quest.Stage);

        KillBoss<AzrakelTheForsaken>();
        Assert.AreEqual(EnemyType.Demon, _level.Player.Faction);
        Assert.AreEqual(20, _level.Player.MaxLifePoint);
    }

    [TestMethod]
    public void VampiresQuest_FreeingElena_EndsTheQuestAndGivesAHealer()
    {
        var quest = StartQuest<VampiresQuest>();
        Assert.AreEqual(3, _level.Enemies.Count(e => e.Category == EnemyType.Vampire));

        WalkOn(_level.QuestPoints.Single());

        Assert.AreEqual(QuestStatus.Failed, quest.Status);
        Assert.IsTrue(_level.Npcs.Any(n => n.Id == NpcId.Elena));
        Assert.AreEqual(0, _level.Enemies.Count);
        Assert.AreEqual(0, _level.QuestPoints.Count);
    }

    [TestMethod]
    [DataRow(Join)]
    [DataRow(Refuse)]
    public void VampiresQuest_KeepingElena_LuresTheLordAtNight(int finalChoice)
    {
        _dialogues.Choice = 1; // keep her captive
        var quest = StartQuest<VampiresQuest>();
        WalkOn(_level.QuestPoints.Single());
        Assert.AreEqual(2, quest.Stage);

        quest.BuildActiveDialogue(_level); // talk to Halvar
        Turn();
        WalkOn(_level.QuestPoints.Single());
        Assert.AreEqual(4, quest.Stage);
        Assert.IsFalse(_level.Enemies.Any(e => e is Boss));

        _level.DayCycle = DayCycle.Night;
        Turn();
        _dialogues.Choice = finalChoice;
        KillBoss<VampireLord>();

        Assert.AreEqual(finalChoice == Join ? EnemyType.Vampire : EnemyType.Unknown, _level.Player.Faction);
        Assert.AreEqual(finalChoice == Refuse, _level.Player.IsVampireSlayer);
        Assert.IsFalse(_level.Npcs.Any(n => n.Id == NpcId.Elena));
    }

    [TestMethod]
    public void Join_FailsTheOtherQuest_OnlyIfItWasStarted()
    {
        var started = new WildsQuest();
        var quest = StartQuest<OutlawsQuest>(started);
        started.Start(_level);
        Turn();
        _level.Quests.Join(quest);
        Assert.AreEqual(QuestStatus.Failed, started.Status);
        Assert.AreEqual(0, _level.QuestPoints.Count);

        var waiting = new UndeadQuest();
        quest = StartQuest<OutlawsQuest>(waiting);
        _level.Quests.Join(quest);
        Assert.AreEqual(QuestStatus.Available, waiting.Status);

        // Changing sides: the previous faction is lost
        waiting.Start(_level);
        _level.Quests.Join(waiting);
        Assert.AreEqual(EnemyType.Undead, _level.Player.Faction);
        Assert.AreEqual(0, _level.Mercenaries.Count(m => m.IsCompanion));
    }

    [TestMethod]
    public void Wave_DoesNotRemoveQuestEnemies()
    {
        var quest = StartQuest<UndeadQuest>();
        int guards = _level.Enemies.Count(e => e.Quest == quest);
        _level.Player.Steps = 500;
        var controller = new Core.Game.Characters.Players.PlayerController(_level, _settings, new FakeCombatRenderer(),
            _dialogues, new FakeTreasurePicker(0), new FakeInventoryUI(0));

        new WaveAndFogSystem(controller).Update(new TurnContext(_level, _settings, new DifficultyManager(Difficulty.Normal)));

        Assert.AreEqual(guards, _level.Enemies.Count(e => e.Quest == quest));
    }
}
