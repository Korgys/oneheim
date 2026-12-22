namespace Roguelike.Core.Game.Levels;

using Roguelike.Core.Configuration;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Enemies.Bosses;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Allies;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Collectables;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Quests;
using Roguelike.Core.Game.Structures;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Properties.i18n;
using System;

public partial class LevelManager
{
    public const int GridWidth = 60;
    public const int GridHeight = 22;

    private static List<EnemyType> _enemyTypes = new();
    public static List<EnemyType> EnemyTypes
    {
        get
        {
            if (_enemyTypes.Count == 0) _enemyTypes = EnemyTypeHelper.GetRandomEnemyTypesBag(3);
            return _enemyTypes;
        }
    }

    public char[,] Grid { get; } = new char[GridHeight, GridWidth];

    public Player Player { get; set; }
    public List<Treasure> Treasures { get; } = new();
    public List<Enemy> Enemies { get; } = new();
    public List<Npc> Npcs { get; } = new();
    public List<Structure> Structures { get; } = new();
    public List<Mercenary> Mercenaries { get; } = new();
    public bool PlayerInCombat { get; set; } = false;
    public int ChestPrice { get; set; } = 50;

    private DayCycle _dayCycle = DayCycle.Sunset;
    public DayCycle DayCycle
    {
        get => _dayCycle;
        set
        {
            _dayCycle = value;
            Player.DayCycle = value; // some factions depend on it
        }
    }

    /// <summary>Number of player steps for a complete cycle (Sunset -> Night -> Sunrise -> Day -> next Sunset).</summary>
    public int StepsForFullCycle { get; set; } = 100;

    private readonly DifficultyManager _difficultyManager;
    private readonly Random _random = new();
    private readonly Queue<EnemyId> _bossQueue = new();

    public LevelManager(GameSettings settings)
    {
        _difficultyManager = new DifficultyManager(settings.Difficulty);
        InitializeLevel();
        Quests = new QuestManager(this, QuestManager.DrawQuests(EnemyTypes, _random));
    }

    public bool IsBaseCampUnderAttack()
    {
        var baseCamp = Structures.FirstOrDefault(s => s.Name == Messages.BaseCamp);
        if (baseCamp == null) return false;

        // Same rules as the siege system, which damages the camp
        if (Player.Steps <= StructureSiegeSystem.MinStepsForSiege) return false;

        // Collect walls once
        var walls = baseCamp.WallTiles().ToArray();
        if (walls.Length == 0) return false;

        int attackers = 0;
        bool bossAdjacent = false;

        foreach (var e in Enemies)
        {
            // Ignore enemies that are inside the structure
            if (baseCamp.IsInterior(e.X, e.Y) || !IsThreatForCamp(e)) continue;

            // Adjacent to any wall tile? (4-neighborhood)
            for (int i = 0; i < walls.Length; i++)
            {
                var w = walls[i];
                if (Math.Abs(e.X - w.x) + Math.Abs(e.Y - w.y) == 1)
                {
                    attackers++;
                    if (e is Boss) bossAdjacent = true;
                    break;
                }
            }
        }

        return attackers >= StructureSiegeSystem.MinAttackersForSiege || bossAdjacent;
    }

    public void PlaceNpc(NpcId npcId, int x, int y)
    {
        Npcs.Add(NpcFactory.CreateNpc(npcId, x, y));
    }

    public void PlaceNpc(NpcId id)
    {
        if (TryFindFreeBaseCampInterior(out var x, out var y, forNpc: true))
            Npcs.Add(NpcFactory.CreateNpc(id, x, y));
    }

    public bool TeleportPlayerToBaseCamp()
    {
        if (!Player.CanEnterBaseCamp || !TryFindFreeBaseCampInterior(out var x, out var y))
            return false;

        Player.X = x;
        Player.Y = y;
        return true;
    }

    public bool IsPlayerFarFromBaseCamp(int minDistance = 12)
    {
        if (BaseCamp is not { } baseCamp) return false;

        int centerX = baseCamp.X + baseCamp.Width / 2;
        int centerY = baseCamp.Y + baseCamp.Height / 2;
        return Math.Abs(Player.X - centerX) + Math.Abs(Player.Y - centerY) >= minDistance;
    }

    public bool ShouldOfferCampTeleportTreasure()
    {
        if (!Player.CanEnterBaseCamp || BaseCamp is not { } baseCamp || baseCamp.IsInterior(Player.X, Player.Y)) return false;

        bool playerLowLife = Player.MaxLifePoint > 0 && Player.LifePoint * 100 <= Player.MaxLifePoint * 25;
        bool npcUnderAttack = Npcs.Any(n => n.LifePoint < n.MaxLifePoint);
        bool bossAlive = Enemies.Any(e => e is Boss);

        return playerLowLife || IsBaseCampUnderAttack() || npcUnderAttack || bossAlive;
    }

    private Structure? BaseCamp => Structures.FirstOrDefault(s => s.Name == Messages.BaseCamp);

    private bool TryFindFreeBaseCampInterior(out int x, out int y, bool forNpc = false)
    {
        if (BaseCamp is not { } baseCamp)
        {
            x = y = -1;
            return false;
        }

        var tiles = GetInteriorTiles(baseCamp)
            .Where(t => !baseCamp.EntranceTiles.Any(e => e.x == t.x && e.y == t.y) && !IsOccupiedByCharacterOrTreasure(t.x, t.y))
            .OrderBy(_ => _random.Next())
            .ToList();

        // A new NPC must not wall the player in
        if (forNpc) tiles = tiles.Where(t => KeepsCampWalkable(baseCamp, t)).ToList();

        if (tiles.Count > 0)
        {
            (x, y) = tiles[0];
            return true;
        }

        x = y = -1;
        return false;
    }

    public void PlaceTreasures(int count)
    {
        // ProspectorKey item logic
        var prospectorKey = Player.Inventory.FirstOrDefault(i => i.Id == ItemId.ProspectorKey);
        if (prospectorKey != null) count += prospectorKey.Value;

        for (int i = 0; i < count; i++)
        {
            int attempts = 0;
            bool placed = false;

            while (!placed && attempts < 100)
            {
                int x = _random.Next(1, GridWidth - 1);
                int y = _random.Next(1, GridHeight - 1);

                int px = GridWidth / 2;
                int py = GridHeight / 2;

                // Avoid center spawn zone
                if (Math.Abs(x - px) <= 3 && Math.Abs(y - py) <= 3)
                {
                    attempts++;
                    continue;
                }

                // Avoid spawning inside any structure
                if (Structures.Any(s => s.Contains(x, y)))
                {
                    attempts++;
                    continue;
                }

                // Avoid hiding a character or a quest tile
                if (IsReservedByQuest(x, y) || IsOccupiedByCharacterOrTreasure(x, y))
                {
                    attempts++;
                    continue;
                }

                // Avoid treasures too close to each other
                bool tooClose = Treasures.Any(t => Math.Abs(t.X - x) <= 3 && Math.Abs(t.Y - y) <= 3);
                if (tooClose)
                {
                    attempts++;
                    continue;
                }

                Treasures.Add(new Treasure { X = x, Y = y });
                placed = true;
            }
        }
    }

    public void PlaceEnemies(int count)
    {
        int level = Math.Max(1, Player.Steps / 100); // Level scaling
        var enemyBagProbability = EnemyBags.GetByLevelAndType(level, EnemyTypes); // Weighted bag

        // GrolMokbarRing and TalismanOfPeace items logic
        int variance = 0;
        var grolMokbarRing = Player.Inventory.FirstOrDefault(i => i.Id == ItemId.GrolMokbarRing);
        var talismanOfPeace = Player.Inventory.FirstOrDefault(i => i.Id == ItemId.TalismanOfPeace);
        if (grolMokbarRing != null) variance += grolMokbarRing.Value;
        if (talismanOfPeace != null) variance -= talismanOfPeace.Value;

        int enemiesToPlace = Math.Max(0, count + variance);
        for (int i = 0; i < enemiesToPlace; i++)
        {
            if (!TryFindEnemySpawnTile(out int x, out int y, false))
                break;

            var enemy = EnemyFactory.CreateFromBag(enemyBagProbability, x, y, level);
            Enemies.Add(enemy);
        }
    }

    public void PlaceBoss()
    {
        int level = Math.Max(1, Player.Steps / 100); // Level scaling

        if (!TryFindEnemySpawnTile(out int x, out int y, true))
            return;

        var boss = EnemyFactory.Create(GetNextBossId(level), x, y, level);
        Enemies.Add(boss);
    }

    public EnemyId PeekNextBossId()
    {
        int level = GetUpcomingBossLevel();
        EnsureBossQueue(level);
        return _bossQueue.Peek();
    }

    public Enemy PeekNextBoss()
    {
        int level = GetUpcomingBossLevel();
        return EnemyFactory.Create(PeekNextBossId(), 0, 0, level);
    }

    private int GetUpcomingBossLevel() => Player.Steps switch
    {
        < 515 => 5,
        < 1015 => 10,
        _ => 15
    };

    private EnemyId GetNextBossId(int level)
    {
        EnsureBossQueue(level);
        return _bossQueue.Dequeue();
    }

    private void EnsureBossQueue(int level)
    {
        if (_bossQueue.Count > 0) return;

        foreach (var bossId in BossBags.GetByLevel(level).Keys.OrderBy(_ => _random.Next()))
            _bossQueue.Enqueue(bossId);
    }

    public bool TryHireMercenaries(int count, out int hired, out string reason)
    {
        hired = 0;
        reason = string.Empty;

        // Find the base camp
        var baseCamp = Structures.FirstOrDefault(s => s.Name == Messages.BaseCamp);
        if (baseCamp == null)
        {
            reason = Messages.Get("NoBaseCampToDefend");
            return false;
        }

        // Find exterior tiles adjacent to the camp walls for spawn
        var spawnTiles = GetExteriorPerimeterSpots(baseCamp).ToList();
        if (spawnTiles.Count == 0)
        {
            reason = Messages.Get("NoAvailablePerimeterSpots");
            return false;
        }

        // Limit total mercenaries (optional safety)
        int maxMercs = 12;
        int freePlaces = maxMercs - Mercenaries.Count(m => !m.IsCompanion);
        if (freePlaces <= 0)
        {
            reason = Messages.Get("TooManyMercenariesAlreadyRecruited");
            return false;
        }

        // Try to place up to 'count' mercs
        foreach (var tile in spawnTiles)
        {
            if (hired >= Math.Min(count, freePlaces)) break;
            if (IsOccupiedByCharacterOrTreasure(tile.x, tile.y)) continue;

            var m = Mercenary.Create(tile.x, tile.y, Player.Level);
            Mercenaries.Add(m);
            hired++;
        }

        if (hired == 0)
            reason = Messages.Get("CouldNotPlaceAnyMercenaryAtThePerimeter");

        return true;
    }

    /// <summary>
    /// Return free tiles that are outside the structure but adjacent to its walls
    /// </summary>
    /// <param name="s"></param>
    /// <returns></returns>
    private IEnumerable<(int x, int y)> GetExteriorPerimeterSpots(Structure s)
    {
        foreach (var w in s.WallTiles())
        {
            var nbs = new (int x, int y)[] { (w.x + 1, w.y), (w.x - 1, w.y), (w.x, w.y + 1), (w.x, w.y - 1) };
            foreach (var n in nbs)
            {
                // outside
                if (s.IsInterior(n.x, n.y)) continue;
                else if (s.IsWall(n.x, n.y)) continue;
                // inside bounds and free-ish
                //if (n.x <= 0 || n.x >= GridWidth - 1 || n.y <= 0 || n.y >= GridHeight - 1) continue;
                if (!IsOccupied(n.x, n.y))
                    yield return n;
            }
        }
    }

    /// <summary>
    /// Consider treasures, enemies, player, mercenaries as blockers
    /// </summary>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <returns></returns>
    private bool IsOccupied(int x, int y)
    {
        if (Player.X == x && Player.Y == y) return true;
        if (Treasures.Any(t => t.X == x && t.Y == y)) return true;
        if (Enemies.Any(e => e.X == x && e.Y == y)) return true;
        if (Mercenaries.Any(m => m.X == x && m.Y == y)) return true;
        // walls are naturally blocked by your movement checks
        return false;
    }

    private bool IsOccupiedByCharacterOrTreasure(int x, int y) =>
        IsOccupied(x, y) || Npcs.Any(n => n.X == x && n.Y == y);

    /// <summary>
    /// Initialize the level with grid, structures, npcs, treasures, player, etc.
    /// </summary>
    private void InitializeLevel()
    {
        InitializeGrid();
        PlacePayer();
        PlaceBaseCamp();
        PlaceDungeon();
        PlaceNpc(NpcId.Armin, GridWidth / 2 + 1, GridHeight / 2 - 2);
        PlaceTreasures(_difficultyManager.GetTreasuresNumber() + 4);
        PlaceDungeonRewards();
        // Enemies only appears after X steps in the game events GameEngine
    }

    private void InitializeGrid()
    {
        for (int y = 0; y < GridHeight; y++)
        {
            for (int x = 0; x < GridWidth; x++)
            {
                Grid[y, x] = '.';
            }
        }

        for (int x = 0; x < GridWidth; x++)
        {
            Grid[0, x] = '=';
            Grid[GridHeight - 1, x] = '=';
        }

        for (int y = 0; y < GridHeight; y++)
        {
            Grid[y, 0] = '=';
            Grid[y, GridWidth - 1] = '=';
        }
    }

    /// <summary>
    /// Place a player a the center
    /// </summary>
    private void PlacePayer()
    {
        Player = PlayerFactory.CreatePlayer(GridWidth / 2, GridHeight / 2);
    }

    private void PlaceBaseCamp()
    {
        // Place base camp somewhere safe (adjust the position to the map)
        var baseCamp = BaseCampFactory.CreateBaseCamp((GridWidth / 2) - 4, (GridHeight / 2) - 3, 1000);
        Structures.Add(baseCamp);
    }

    private void PlaceDungeon()
    {
        var dungeon = DungeonFactory.CreateDungeon(GridWidth - 9, 2);
        Structures.Add(dungeon);
    }

    private void PlaceDungeonRewards()
    {
        var dungeon = Structures.FirstOrDefault(s => s.Name == Messages.Get("Dungeon"));
        if (dungeon == null) return;

        var interior = GetInteriorTiles(dungeon).ToList();
        if (interior.Count == 0) return;

        foreach (var tile in interior.OrderBy(_ => _random.Next()).Take(2))
            Treasures.Add(new Treasure { X = tile.x, Y = tile.y });

        int level = Player.Steps < 200 ? 1 : Math.Max(2, Player.Level + 1);
        var enemyBag = EnemyBags.GetByLevelAndType(level, EnemyTypes);
        var freeTiles = interior.Where(tile => !Treasures.Any(t => t.X == tile.x && t.Y == tile.y));
        foreach (var tile in freeTiles.OrderBy(_ => _random.Next()).Take(2).ToList())
        {
            Enemies.Add(EnemyFactory.CreateFromBag(enemyBag, tile.x, tile.y, level));
        }
    }

    private static IEnumerable<(int x, int y)> GetInteriorTiles(Structure structure)
    {
        for (int y = structure.Y; y < structure.Y + structure.Height; y++)
        {
            for (int x = structure.X; x < structure.X + structure.Width; x++)
            {
                if (structure.IsInterior(x, y))
                    yield return (x, y);
            }
        }
    }

    /// <summary>
    /// Find a valid tile to spawn an enemy respecting safe zone, structures and occupancy.
    /// </summary>
    private bool TryFindEnemySpawnTile(out int x, out int y, bool isEnemyBoss, int maxAttempts = 100)
    {
        for (int attempts = 0; attempts < maxAttempts; attempts++)
        {
            int sx = _random.Next(1, GridWidth - 1);
            int sy = _random.Next(1, GridHeight - 1);

            // Safe area around the *current* player position
            int safeAreaAroundPlayer = isEnemyBoss ? 10 : 4;
            if (Math.Abs(sx - Player.X) <= safeAreaAroundPlayer && Math.Abs(sy - Player.Y) <= safeAreaAroundPlayer)
                continue;

            // No spawn inside structures (walls or interior)
            if (Structures.Any(s => s.Contains(sx, sy)))
                continue;

            if (IsReservedByQuest(sx, sy)) continue;

            // Avoid overlapping with treasures or characters
            if (IsOccupiedByCharacterOrTreasure(sx, sy))
                continue;

            x = sx;
            y = sy;
            return true;
        }

        x = y = -1;
        return false;
    }

}
