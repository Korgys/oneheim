using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>
/// Dialogues shared by all the quests. Texts are found by convention from the faction name.
/// </summary>
public static class QuestDialogues
{
    public static DialogueNode Say(Func<string> text)
    {
        var node = new DialogueNode { Text = text };
        node.Options.Add(new DialogueOption { Label = Messages.Goodbye });
        return node;
    }

    public static DialogueNode BuildForGiver(Quest quest, LevelManager level)
    {
        if (quest.Status != QuestStatus.Available) return quest.BuildActiveDialogue(level);

        var node = new DialogueNode { Text = () => Messages.Get($"{quest.Faction}QuestPitch") };
        node.Options.Add(new DialogueOption
        {
            Label = Messages.Get("AcceptQuest"),
            Action = () =>
            {
                quest.Start(level);
                return Messages.Get("QuestAccepted");
            }
        });
        node.Options.Add(new DialogueOption { Label = Messages.MaybeLater });
        return node;
    }

    public static DialogueNode BuildOffer(Quest quest, LevelManager level)
    {
        var node = new DialogueNode
        {
            Text = () => $"{Messages.Get($"{quest.Faction}Offer")}\n\n{Messages.Get($"{quest.Faction}Effects")}"
        };
        node.Options.Add(new DialogueOption
        {
            Label = Messages.Get($"{quest.Faction}Join"),
            Action = () => level.Quests.Join(quest)
        });
        node.Options.Add(new DialogueOption
        {
            Label = Messages.Get($"{quest.Faction}Refuse"),
            Action = () => level.Quests.Refuse(quest)
        });
        return node;
    }
}
