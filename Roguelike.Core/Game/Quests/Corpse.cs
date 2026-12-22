namespace Roguelike.Core.Game.Quests;

/// <summary>
/// Body left by a human or a wild beast. It is fresh for a while, then it rots.
/// </summary>
public class Corpse
{
    public const int StepsBeforeRotting = 30;

    public int X { get; init; }
    public int Y { get; init; }
    public int DroppedAtStep { get; init; }

    public bool IsRotten(int steps) => steps - DroppedAtStep >= StepsBeforeRotting;
}
