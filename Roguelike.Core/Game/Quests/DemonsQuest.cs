using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>1. Harvest one soul per enemy killed. 2. Defeat Azrakel.</summary>
public class DemonsQuest : Quest
{
    public const int SoulsToHarvest = 66;

    public DemonsQuest() : base(EnemyType.Demon, NpcId.Vezrith) { }

    protected override string DescribeStage(LevelManager level) => Stage == 1
        ? Messages.Format("QuestDemonSouls", Progress, SoulsToHarvest)
        : Messages.Get("QuestBossComing");

    protected override void OnStageStarted(LevelManager level)
    {
        if (Stage == 2) SpawnBoss(EnemyId.AzrakelTheForsaken, level);
    }

    protected override void OnEnemyKilled(Enemy enemy, bool byPlayer, LevelManager level)
    {
        if (Stage != 1 || !byPlayer) return;
        if (++Progress >= SoulsToHarvest) GoToStage(2, level);
    }
}
