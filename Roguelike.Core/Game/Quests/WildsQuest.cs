using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>1. Destroy the wolf traps. 2. Kill the hunters. 3. Defeat the master hunter, who tracks you by day.</summary>
public class WildsQuest : Quest
{
    public const int TrapsToDestroy = 10;
    public const int HuntersToKill = 5;
    private bool _bossCalled = false;

    public WildsQuest() : base(EnemyType.Wild, NpcId.Siv) { }

    protected override string DescribeStage(LevelManager level) => Stage switch
    {
        1 => Messages.Format("QuestWildTraps", Progress, TrapsToDestroy, level.Quests.DirectionToNearestPoint(this)),
        2 => Messages.Format("QuestWildHunters", Progress, HuntersToKill, level.Quests.DirectionToNearestEnemy(this)),
        _ => Messages.Get("QuestWildWaitForDay")
    };

    protected override void OnTurn(LevelManager level)
    {
        // Place what is still missing (a free tile may not have been found on a previous turn)
        if (Stage == 1)
        {
            int missing = TrapsToDestroy - Progress - level.QuestPoints.Count(p => p.Quest == this);
            for (int i = 0; i < missing; i++) level.PlaceQuestPoint(this, QuestPointKind.WolfTrap);
        }
        else if (Stage == 2)
        {
            int missing = HuntersToKill - Progress - level.Enemies.Count(e => e.Quest == this);
            for (int i = 0; i < missing; i++) level.SpawnEnemy(EnemyId.Hunter, this);
        }
        else if (!_bossCalled && level.DayCycle == DayCycle.Day)
        {
            _bossCalled = true;
            SpawnBoss(EnemyId.MasterHunter, level);
        }
    }

    public override void OnPlayerOnPoint(QuestPoint point, LevelManager level)
    {
        level.QuestPoints.Remove(point);
        Progress++;
        level.Quests.Notify(Messages.Format("QuestWildTrapDestroyed", Progress, TrapsToDestroy));
        if (Progress >= TrapsToDestroy) GoToStage(2, level);
    }

    protected override void OnEnemyKilled(Enemy enemy, bool byPlayer, LevelManager level)
    {
        if (Stage != 2 || enemy.Quest != this) return;
        if (++Progress >= HuntersToKill) GoToStage(3, level);
    }
}
