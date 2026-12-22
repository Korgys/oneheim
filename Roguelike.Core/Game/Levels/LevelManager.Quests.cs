using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Enemies.Bosses;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Allies;
using Roguelike.Core.Game.Quests;
using Roguelike.Core.Game.Structures;

namespace Roguelike.Core.Game.Levels;

/// <summary>
/// Everything the quests and the factions need on the map.
/// </summary>
public partial class LevelManager
{
    public const int CompanionsCount = 3;

    public QuestManager Quests { get; set; }
    public List<QuestPoint> QuestPoints { get; } = new();
    public List<Corpse> Corpses { get; } = new();

    // ---------- Faction rules ----------

    /// <summary>Monsters of the player's faction are friendly, except the bosses.</summary>
    public bool IsFriendly(Enemy enemy) =>
        Player.Faction != EnemyType.Unknown && enemy.Category == Player.Faction && enemy is not Boss;

    /// <summary>The camp is not attacked by the player's friends nor by other humans.</summary>
    public bool IsThreatForCamp(Enemy enemy) => !IsFriendly(enemy) && enemy.Category != EnemyType.Human;

    /// <summary>True when the tile belongs to the camp and the player, standing outside, may not enter now.</summary>
    public bool IsCampClosedToPlayerAt(int x, int y) =>
        !Player.CanEnterBaseCamp
        && BaseCamp is { } camp
        && camp.IsInterior(x, y)
        && !camp.IsInterior(Player.X, Player.Y);

    /// <summary>Put the player at the door if they joined, inside the camp, a faction that is not welcome.</summary>
    public bool ExpelBannedPlayerFromCamp()
    {
        if (Player.CanEnterBaseCamp || BaseCamp is not { } camp || !camp.IsInterior(Player.X, Player.Y)) return false;

        return TryTeleportPlayerNear(camp.X + camp.Width / 2, camp.Y + camp.Height);
    }

    /// <summary>Move the player to a random tile, away from the enemies.</summary>
    public void TeleportPlayerOutside()
    {
        if (TryFindEnemySpawnTile(out int x, out int y, false))
            (Player.X, Player.Y) = (x, y);
    }

    private bool TryTeleportPlayerNear(int x, int y)
    {
        if (!TryFindFreeTileNear(x, y, out int freeX, out int freeY)) return false;
        (Player.X, Player.Y) = (freeX, freeY);
        return true;
    }

    /// <summary>Outlaws are escorted by a full group of guards; the other factions have none.</summary>
    public void RefreshCompanions()
    {
        if (Player.Faction != EnemyType.Outlaws)
        {
            Mercenaries.RemoveAll(m => m.IsCompanion);
            return;
        }

        for (int i = Mercenaries.Count(m => m.IsCompanion); i < CompanionsCount; i++)
        {
            if (!TryFindFreeTileNear(Player.X, Player.Y, out int x, out int y)) return;

            var companion = Mercenary.Create(x, y, Player.Level);
            companion.IsCompanion = true;
            companion.Name = Properties.i18n.Messages.Get("OutlawCompanion");
            Mercenaries.Add(companion);
        }
    }

    // ---------- Quest entities ----------

    public Enemy? SpawnEnemy(EnemyId id, Quest? quest = null, int? level = null, bool isBoss = false)
    {
        if (!TryFindEnemySpawnTile(out int x, out int y, isBoss)) return null;
        return AddEnemy(id, x, y, quest, level);
    }

    public Enemy? SpawnEnemyNear(EnemyId id, int x, int y, Quest? quest = null)
    {
        if (!TryFindFreeTileNear(x, y, out int freeX, out int freeY)) return null;
        return AddEnemy(id, freeX, freeY, quest, null);
    }

    private Enemy AddEnemy(EnemyId id, int x, int y, Quest? quest, int? level)
    {
        var enemy = EnemyFactory.Create(id, x, y, level ?? Math.Max(1, Player.Steps / 100));
        enemy.Quest = quest;
        Enemies.Add(enemy);
        return enemy;
    }

    public QuestPoint? PlaceQuestPoint(Quest quest, QuestPointKind kind)
    {
        if (!TryFindEnemySpawnTile(out int x, out int y, false)) return null;

        var point = new QuestPoint { Quest = quest, Kind = kind, X = x, Y = y };
        QuestPoints.Add(point);
        return point;
    }

    public void PlaceNpcOutside(NpcId id)
    {
        if (TryFindEnemySpawnTile(out int x, out int y, false)) PlaceNpc(id, x, y);
    }

    public void SendNpcToBaseCamp(Npc npc)
    {
        npc.IsFollowingPlayer = false;
        if (TryFindFreeBaseCampInterior(out int x, out int y, forNpc: true)) (npc.X, npc.Y) = (x, y);
    }

    /// <summary>With an NPC on this tile, can every other free tile of the camp still reach a door?</summary>
    private bool KeepsCampWalkable(Structure camp, (int x, int y) npcTile)
    {
        var toReach = GetInteriorTiles(camp)
            .Where(t => t != npcTile && !Npcs.Any(n => !n.IsFollowingPlayer && n.X == t.x && n.Y == t.y))
            .ToHashSet();

        var toVisit = new Queue<(int x, int y)>(camp.EntranceTiles.Where(toReach.Remove));
        while (toVisit.TryDequeue(out var tile))
        {
            (int x, int y)[] neighbors = [(tile.x + 1, tile.y), (tile.x - 1, tile.y), (tile.x, tile.y + 1), (tile.x, tile.y - 1)];
            foreach (var neighbor in neighbors.Where(toReach.Remove))
                toVisit.Enqueue(neighbor);
        }

        return toReach.Count == 0;
    }

    /// <summary>The follower walks in the player's footsteps.</summary>
    public void MoveFollowersTo(int x, int y)
    {
        foreach (var npc in Npcs.Where(n => n.IsFollowingPlayer))
            (npc.X, npc.Y) = (x, y);
    }

    private bool IsReservedByQuest(int x, int y) =>
        Npcs.Any(n => n.X == x && n.Y == y) || QuestPoints.Any(p => p.X == x && p.Y == y);

    /// <summary>Closest free tile outside the structures, within a few tiles.</summary>
    public bool TryFindFreeTileNear(int x, int y, out int freeX, out int freeY)
    {
        const int radius = 4;
        var tiles = from ty in Enumerable.Range(y - radius, 2 * radius + 1)
                    from tx in Enumerable.Range(x - radius, 2 * radius + 1)
                    where tx > 0 && tx < GridWidth - 1 && ty > 0 && ty < GridHeight - 1
                    where !Structures.Any(s => s.Contains(tx, ty))
                    where !IsOccupiedByCharacterOrTreasure(tx, ty) && !IsReservedByQuest(tx, ty)
                    orderby Math.Abs(tx - x) + Math.Abs(ty - y)
                    select (tx, ty);

        foreach (var (tx, ty) in tiles)
        {
            (freeX, freeY) = (tx, ty);
            return true;
        }

        freeX = freeY = -1;
        return false;
    }
}
