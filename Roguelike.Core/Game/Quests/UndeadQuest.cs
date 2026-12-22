using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>1. Kill the guards sent after you, 2-3 at a time. 2. Defeat the Lich.</summary>
public class UndeadQuest : Quest
{
    public const int GuardsToKill = 10;
    private readonly Random _random = new();

    public UndeadQuest() : base(EnemyType.Undead, NpcId.Morvane) { }

    protected override string DescribeStage(LevelManager level) => Stage == 1
        ? Messages.Format("QuestUndeadGuards", Progress, GuardsToKill)
        : Messages.Get("QuestBossComing");

    protected override void OnStageStarted(LevelManager level)
    {
        if (Stage == 2) SpawnBoss(EnemyId.Lich, level);
    }

    protected override void OnTurn(LevelManager level)
    {
        if (Stage != 1 || level.Enemies.Any(e => e.Quest == this)) return;

        int count = Math.Min(_random.Next(2, 4), GuardsToKill - Progress);
        for (int i = 0; i < count; i++)
            level.SpawnEnemy(EnemyId.CampGuard, this);
        level.Quests.Notify(Messages.Get("QuestUndeadGuardsArrive"));
    }

    protected override void OnEnemyKilled(Enemy enemy, bool byPlayer, LevelManager level)
    {
        if (Stage != 1 || enemy.Quest != this) return;
        if (++Progress >= GuardsToKill) GoToStage(2, level);
    }
}
