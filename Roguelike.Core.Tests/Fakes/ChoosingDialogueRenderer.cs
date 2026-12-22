using Roguelike.Core.Game.Abstractions;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Characters.Players;

namespace Roguelike.Core.Tests.Fakes;

/// <summary>Picks one option of the first dialogue node, then leaves.</summary>
public sealed class ChoosingDialogueRenderer(int choice) : IDialogueRenderer
{
    public int Choice { get; set; } = choice;
    public List<string> Texts { get; } = new();
    public List<string> Feedbacks { get; } = new();

    public void ShowDialogue(Npc npc, Player player, DialogueNode root)
    {
        Texts.Add($"{npc.Name}: {root.Text?.Invoke()}");
        var option = root.Options[Math.Min(Choice, root.Options.Count - 1)];
        var feedback = option.Action?.Invoke();
        if (feedback != null) Feedbacks.Add(feedback);
    }
}
