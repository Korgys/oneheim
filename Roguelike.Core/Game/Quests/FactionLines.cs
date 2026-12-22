using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>
/// What the monsters say to a member of their faction.
/// </summary>
public static class FactionLines
{
    public const int LinesPerFaction = 3;
    private static readonly Random _random = new();

    public static string PickFriendLine(EnemyType faction) =>
        Messages.Get($"{faction}FriendLine{_random.Next(1, LinesPerFaction + 1)}");
}
