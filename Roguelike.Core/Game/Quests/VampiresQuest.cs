using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>
/// 1. Find the prisoner of the vampires: free her (the quest ends and she becomes a healer) or keep her captive.
/// 2. Go back to the vampire hunter. 3. Bring her to the bait spot. 4. Wait for the night and defeat the vampire lord.
/// </summary>
public class VampiresQuest : Quest
{
    private const int PrisonGuards = 3;
    private bool _prisonerMet = false;
    private bool _bossCalled = false;

    public VampiresQuest() : base(EnemyType.Vampire, NpcId.Halvar) { }

    public override string OfferSpeaker => Messages.Get("VampireLord");

    protected override string DescribeStage(LevelManager level) => Stage switch
    {
        1 => Messages.Format("QuestVampireFindPrisoner", level.Quests.DirectionToNearestPoint(this)),
        2 => Messages.Format("QuestVampireReturn", level.Quests.DirectionToNpc(GiverId)),
        3 => Messages.Format("QuestVampireBait", level.Quests.DirectionToNearestPoint(this)),
        _ => Messages.Get("QuestVampireWaitForNight")
    };

    protected override void OnTurn(LevelManager level)
    {
        bool hasPoint = level.QuestPoints.Any(p => p.Quest == this);

        if (Stage == 1 && !hasPoint)
        {
            var prisoner = level.PlaceQuestPoint(this, QuestPointKind.Prisoner);
            if (prisoner == null) return;
            for (int i = 0; i < PrisonGuards; i++)
                level.SpawnEnemyNear(EnemyId.Vampire, prisoner.X, prisoner.Y, this);
        }
        else if (Stage == 3 && !hasPoint)
        {
            level.PlaceQuestPoint(this, QuestPointKind.Bait);
        }
        else if (Stage == 4 && !_bossCalled && level.DayCycle == DayCycle.Night)
        {
            _bossCalled = true;
            SpawnBoss(EnemyId.VampireLord, level);
        }
    }

    public override void OnPlayerOnPoint(QuestPoint point, LevelManager level)
    {
        if (point.Kind == QuestPointKind.Prisoner && !_prisonerMet)
        {
            _prisonerMet = true;
            level.Quests.QueueDialogue(this, NpcFactory.GetName(NpcId.Elena), BuildPrisonerDialogue(level));
        }
        else if (point.Kind == QuestPointKind.Bait)
        {
            level.QuestPoints.Remove(point);
            GoToStage(4, level);
            level.Quests.Notify(Messages.Get("QuestVampireBaitPlaced"));
        }
    }

    public override DialogueNode BuildActiveDialogue(LevelManager level)
    {
        if (Stage != 2) return base.BuildActiveDialogue(level);

        GoToStage(3, level);
        return QuestDialogues.Say(() => Messages.Get("HalvarBaitPlan"));
    }

    public override void OnRefused(LevelManager level) => level.Player.IsVampireSlayer = true;

    public string FreePrisoner(LevelManager level)
    {
        level.Quests.Fail(this, null);
        level.PlaceNpc(NpcId.Elena);
        if (level.Npcs.All(n => n.Id != NpcId.Elena)) level.PlaceNpcOutside(NpcId.Elena); // no camp anymore
        return Messages.Get("ElenaFreed");
    }

    public string KeepPrisoner(LevelManager level)
    {
        level.QuestPoints.RemoveAll(p => p.Quest == this);
        GoToStage(2, level);
        return Messages.Get("ElenaKept");
    }

    private DialogueNode BuildPrisonerDialogue(LevelManager level)
    {
        var node = new DialogueNode { Text = () => Messages.Get("ElenaPrisoner") };
        node.Options.Add(new DialogueOption { Label = Messages.Get("FreeElena"), Action = () => FreePrisoner(level) });
        node.Options.Add(new DialogueOption { Label = Messages.Get("KeepElena"), Action = () => KeepPrisoner(level) });
        return node;
    }
}
