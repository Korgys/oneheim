using Roguelike.Core.Configuration;
using Roguelike.Core.Game.Abstractions;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Enemies.Bosses;
using Roguelike.Core.Game.Collectables;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Quests;
using Roguelike.Core.Game.Systems.Logics;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Players
{
    public class PlayerController
    {
        private readonly LevelManager _level;
        private readonly GameSettings _settings;
        private readonly ICombatRenderer _combatUi;
        private readonly IDialogueRenderer _dialogueUi;
        private readonly ITreasurePicker _treasurePicker;
        private readonly IInventoryUI _inventoryUi;

        private bool _stopWatchUsed = false;
        private string _friendMessage = string.Empty;

        public bool HasUsedKey { get; private set; } = false;
        public bool HasMovedThisTurn { get; private set; } = false;
        public bool IsGameEnded { get; set; } = false;
        public string GameMessage { get; private set; } = string.Empty;

        public PlayerController(
            LevelManager level,
            GameSettings settings,
            ICombatRenderer combatUi,
            IDialogueRenderer dialogueUi,
            ITreasurePicker treasurePicker,
            IInventoryUI inventoryUi)
        {
            _level = level ?? throw new ArgumentNullException(nameof(level));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _combatUi = combatUi ?? new NullCombatRenderer();        // no-op renderer is fine
            _dialogueUi = dialogueUi ?? throw new ArgumentNullException(nameof(dialogueUi));
            _treasurePicker = treasurePicker ?? throw new ArgumentNullException(nameof(treasurePicker));
            _inventoryUi = inventoryUi;
        }

        public void ReadAndProcessUserInput()
        {
            // Ignore inputs while a combat is occurring
            if (_level.PlayerInCombat) return;

            if (_level.Player.LifePoint <= 0)
            {
                IsGameEnded = true;
                return;
            }

            // Ignore unknown keys and keep waiting
            while (!ProcessKey(Console.ReadKey(true).Key.ToString().ToUpperInvariant())) { }
        }

        /// <summary>
        /// Play one turn from a key. Returns false when the key is unknown.
        /// </summary>
        public bool ProcessKey(string key)
        {
            bool playerMoved;
            _friendMessage = string.Empty;
            GameMessage = string.Empty;

            // The keys of the settings can be written in any case ("Escape", "z"...)
            bool IsKey(string control) => string.Equals(key, control, StringComparison.OrdinalIgnoreCase);

            var player = _level.Player;
            var grid = _level.Grid;

            int newX = player.X;
            int newY = player.Y;

            if (IsKey(_settings.Controls.MoveUp)) newY--;
            else if (IsKey(_settings.Controls.MoveDown)) newY++;
            else if (IsKey(_settings.Controls.MoveLeft)) newX--;
            else if (IsKey(_settings.Controls.MoveRight)) newX++;
            else if (IsKey(_settings.Controls.Exit))
            {
                IsGameEnded = true;
                return true;
            }
            else
            {
#if DEBUG
                if (key == "M")
                {
                    player.Armor = 200;
                    player.Strength = 200;
                    player.Speed = 200;
                    player.Gold = 2000;
                    player.MaxLifePoint = 100;
                    player.LifePoint = player.MaxLifePoint;
                    player.Vision = 7;
                }
#endif
                return false; // unrecognized key
            }

            // NPC interaction (do not enter tile; trigger dialogue instead)
            var npc = _level.Npcs.FirstOrDefault(n => !n.IsFollowingPlayer && n.X == newX && n.Y == newY);
            if (npc != null)
            {
                NpcDialogManager.StartDialogue(npc, _level, _settings, _dialogueUi, _treasurePicker, _inventoryUi);
                GameMessage = string.Format(Messages.YouTalkedWith, npc.Name);
                return EndTurnWithoutMoving();
            }

            // Friends and companions: exchange a few words and swap places, so that they never block the way
            playerMoved = TrySwapWithFriend(newX, newY);

            // Ally/mercenary interaction (currently just a message)
            if (!playerMoved && _level.Mercenaries.Any(m => m.X == newX && m.Y == newY))
            {
                var ally = _level.Mercenaries.First(m => m.X == newX && m.Y == newY);
                GameMessage = string.Format(Messages.YouTalkedWith, ally.Name);
                return EndTurnWithoutMoving();
            }

            // Some factions are not welcome in the camp
            if (_level.IsCampClosedToPlayerAt(newX, newY))
            {
                GameMessage = Messages.Get("CampRefusesYou");
                return EndTurnWithoutMoving();
            }

            // Movement
            if (!playerMoved && CanMoveTo(newX, newY, allowMoveOnTreasure: true, allowMoveOnEnemy: true, allowMoveOnNpc: false))
            {
                grid[player.Y, player.X] = ' ';
                _level.MoveFollowersTo(player.X, player.Y);
                player.X = newX;
                player.Y = newY;
                playerMoved = true;
            }

            bool insideStructure = _level.Structures.Any(s => s.IsInterior(_level.Player.X, _level.Player.Y));

            HasUsedKey = true;
            HasMovedThisTurn = playerMoved;

            if (playerMoved)
            {
                GameMessage = _friendMessage;

                bool lootedChest = CheckTreasureUnderPlayer(); // may set GameMessage
                bool foughtEnemy = CheckEnemyUnderPlayer();     // may set GameMessage

                // Do not increment steps if inside any structure or if chest/ combat consumed the turn
                if (!insideStructure && !lootedChest && !foughtEnemy && !_level.Enemies.Any(e => e is Boss))
                {
                    // StopWatch item: skip increment on given frequency
                    var stopWatch = _level.Player.Inventory.FirstOrDefault(i => i.Id == ItemId.StopWatch);
                    if (stopWatch != null! && stopWatch.Value > 0 && _level.Player.Steps % stopWatch.Value == 0)
                    {
                        if (!_stopWatchUsed)
                        {
                            _stopWatchUsed = true;
                            return true; // skip step increment this turn
                        }
                        else
                        {
                            _stopWatchUsed = false;
                        }                        
                    }

                    _level.Player.Steps++;
                }
            }

            return true;
        }

        private bool EndTurnWithoutMoving()
        {
            HasUsedKey = true;
            HasMovedThisTurn = false;
            return true;
        }

        private bool TrySwapWithFriend(int x, int y)
        {
            Character? friend = FindFriendAt(x, y);
            if (friend == null || _level.IsCampClosedToPlayerAt(x, y)) return false;

            if (friend is Enemy monster)
                _friendMessage = $"{monster.Name}: {FactionLines.PickFriendLine(monster.Category)}";

            var player = _level.Player;
            _level.MoveFollowersTo(player.X, player.Y);
            friend.X = player.X;
            friend.Y = player.Y;
            player.X = x;
            player.Y = y;
            return true;
        }

        private Character? FindFriendAt(int x, int y)
        {
            bool IsHere(Character c) => c.X == x && c.Y == y;

            return (Character?)_level.Npcs.FirstOrDefault(n => n.IsFollowingPlayer && IsHere(n))
                ?? (Character?)_level.Mercenaries.FirstOrDefault(m => m.IsCompanion && IsHere(m))
                ?? _level.Enemies.FirstOrDefault(e => _level.IsFriendly(e) && IsHere(e));
        }

        private bool CheckTreasureUnderPlayer()
        {
            var player = _level.Player;
            var treasure = _level.Treasures.FirstOrDefault(t => t.X == player.X && t.Y == player.Y);
            if (treasure == null) return false;

            // Generate & pick using the UI-agnostic picker
            var selected = TreasureSelector.ChooseWithPicker(player, _settings, _treasurePicker, _level);

            // Apply the bonus and set feedback
            GameMessage = TreasureSelector.ApplyBonus(selected, player, _settings, _inventoryUi, _level);
            if (_level.DayCycle == DayCycle.Night && !_level.Structures.Any(s => s.IsInterior(player.X, player.Y)))
            {
                int nightGoldBonus = player.GainGold(5);
                GameMessage = $"{GameMessage}\n{string.Format(Messages.Get("NightTreasureBonus"), nightGoldBonus)}";
            }

            // Remove the chest
            _level.Treasures.Remove(treasure);
            return true;
        }

        private bool CheckEnemyUnderPlayer()
        {
            var player = _level.Player;
            var enemy = _level.Enemies.FirstOrDefault(e => e.X == player.X && e.Y == player.Y);
            if (enemy == null) return false;

            var combat = new Combat.CombatManager(_level, _combatUi);
            var report = combat.StartCombat(enemy);
            if (report.PlayerDied)
            {
                GameMessage = string.Format(Messages.YouWereKilledBy, report.EnemyName, report.EnemyLevel);
                IsGameEnded = true;
            }
            else if (report.PlayerTeleportedToCamp)
            {
                GameMessage = Messages.YouSurvivedAFatalBlowWithYourTalisman;
            }
            else
            {
                GameMessage = Messages.CombatOccurred;
            }

            return true;
        }

        private bool CanMoveTo(int x, int y, bool allowMoveOnTreasure, bool allowMoveOnEnemy, bool allowMoveOnNpc)
        {
            // Keep within the world bounds
            if (x <= 0 || x >= LevelManager.GridWidth - 1 || y <= 0 || y >= LevelManager.GridHeight - 1)
                return false;

            // Block structure walls
            if (_level.Structures.Any(s => s.IsWall(x, y)))
                return false;

            // Tile-based occupancy checks
            if (!allowMoveOnTreasure && _level.Treasures.Any(t => t.X == x && t.Y == y))
                return false;

            if (!allowMoveOnEnemy && _level.Enemies.Any(e => e.X == x && e.Y == y))
                return false;

            if (!allowMoveOnNpc && _level.Npcs.Any(n => n.X == x && n.Y == y))
                return false;

            return true;
        }
    }
}
