using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>1. Pay the entrance fee. 2. Defeat the chief.</summary>
public class OutlawsQuest : Quest
{
    public const int EntranceFee = 2000;

    public OutlawsQuest() : base(EnemyType.Outlaws, NpcId.Corvin) { }

    protected override string DescribeStage(LevelManager level) => Stage == 1
        ? Messages.Format("QuestOutlawsPay", EntranceFee, level.Quests.DirectionToNpc(GiverId))
        : Messages.Get("QuestBossComing");

    protected override void OnStageStarted(LevelManager level)
    {
        if (Stage == 2) SpawnBoss(EnemyId.ChiefBrigand, level);
    }

    public override DialogueNode BuildActiveDialogue(LevelManager level)
    {
        if (Stage != 1) return base.BuildActiveDialogue(level);

        var node = new DialogueNode { Text = () => Messages.Format("CorvinAsksForGold", EntranceFee) };
        node.Options.Add(new DialogueOption
        {
            Label = Messages.Format("PayGold", EntranceFee),
            Action = () => Pay(level)
        });
        node.Options.Add(new DialogueOption { Label = Messages.MaybeLater });
        return node;
    }

    public string Pay(LevelManager level)
    {
        if (Status != QuestStatus.Active || Stage != 1) return GetObjective(level);
        if (level.Player.Gold < EntranceFee) return Messages.YouDoNotHaveEnoughGold;

        level.Player.Gold -= EntranceFee;
        GoToStage(2, level);
        return Messages.Get("CorvinPaid");
    }
}
