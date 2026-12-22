namespace Roguelike.Core.Game.Quests;

public enum QuestStatus
{
    Available,      // the quest giver is waiting on the map
    Active,         // objectives in progress
    AwaitingChoice, // objectives done, the player must join or refuse the faction
    Joined,
    Refused,
    Failed
}
