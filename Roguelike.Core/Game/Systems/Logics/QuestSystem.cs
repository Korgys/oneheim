using Roguelike.Core.Game.Abstractions;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Quests;

namespace Roguelike.Core.Game.Systems.Logics;

/// <summary>
/// Makes the quests progress every turn: quest givers, tiles under the player, dialogues to show.
/// </summary>
public sealed class QuestSystem : ITurnSystem
{
    public const int GiversArrivalStep = 20;
    private const int VampiresPerNight = 2;

    private readonly IDialogueRenderer _dialogueUi;
    private DayCycle _lastDayCycle = DayCycle.Sunset;

    public QuestSystem(IDialogueRenderer dialogueUi) => _dialogueUi = dialogueUi;

    public TurnPhase Phase => TurnPhase.AfterEnemiesMove;
    public string? LastMessage { get; private set; }

    public void Update(TurnContext ctx)
    {
        LastMessage = null;
        var level = ctx.Level;
        if (level.Player.LifePoint <= 0) return;

        PlaceMissingGivers(level);
        SpawnNightVampires(level);

        foreach (var quest in level.Quests.Quests) quest.Update(level);

        var point = level.QuestPoints.FirstOrDefault(p => p.X == level.Player.X && p.Y == level.Player.Y);
        if (point is { Quest.Status: QuestStatus.Active })
            point.Quest.OnPlayerOnPoint(point, level);

        while (level.Quests.TryTakeDialogue(out var dialogue))
            _dialogueUi.ShowDialogue(new Npc { Name = dialogue.Speaker }, level.Player, dialogue.Node);

        LastMessage = level.Quests.TakeMessages();
    }

    private static void PlaceMissingGivers(LevelManager level)
    {
        if (level.Player.Steps < GiversArrivalStep) return;

        foreach (var quest in level.Quests.Quests.Where(q => q.Status == QuestStatus.Available))
        {
            if (level.Npcs.All(n => n.Id != quest.GiverId))
                level.PlaceNpcOutside(quest.GiverId);
        }
    }

    /// <summary>Vampires roam at night as soon as their quest has been accepted.</summary>
    private void SpawnNightVampires(LevelManager level)
    {
        bool nightFalls = level.DayCycle == DayCycle.Night && _lastDayCycle != DayCycle.Night;
        _lastDayCycle = level.DayCycle;

        if (!nightFalls || level.Quests.Find<VampiresQuest>() is not { Status: not QuestStatus.Available }) return;

        for (int i = 0; i < VampiresPerNight; i++)
            level.SpawnEnemy(EnemyId.Vampire);
    }
}
