namespace Roguelike.Core.Game.Quests;

public enum QuestPointKind
{
    WolfTrap,
    Altar,
    Prisoner,
    Bait
}

/// <summary>
/// A map tile that a quest reacts to when the player walks on it.
/// </summary>
public class QuestPoint
{
    public required Quest Quest { get; init; }
    public required QuestPointKind Kind { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
}
