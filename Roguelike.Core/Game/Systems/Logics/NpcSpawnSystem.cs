using Roguelike.Core.Game.Characters.Enemies.Bosses;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Systems.Logics;

public sealed class NpcSpawnSystem : ITurnSystem
{
    public TurnPhase Phase => TurnPhase.AfterEnemiesMove;
    public string? LastMessage { get; private set; }

    private readonly HashSet<NpcId> _arrived = new(); // an NPC only comes once, even if it dies

    public void Update(TurnContext ctx)
    {
        LastMessage = null;
        var level = ctx.Level;
        var steps = level.Player.Steps;

        if (!level.Structures.Any(s => s.Name == Messages.BaseCamp))
            return;

        if (steps >= 66) PlaceNpc(NpcId.Ichem, level);
        if (steps >= 166) PlaceNpc(NpcId.Eber, level);
        if (steps >= 350) PlaceNpc(NpcId.Omana, level);
        if (steps >= 450) PlaceNpc(NpcId.Urd, level);
        if (steps >= 550 && !level.Enemies.Any(e => e is Boss)) PlaceNpc(NpcId.Ylva, level);
    }

    private void PlaceNpc(NpcId npcId, LevelManager level)
    {
        if (_arrived.Contains(npcId)) return;

        level.PlaceNpc(npcId);
        if (!level.Npcs.Any(n => n.Id == npcId)) return; // the camp is full: try again next turn

        _arrived.Add(npcId);
        LastMessage = Messages.ANewTravelerComesToTheBaseCamp;
    }
}
