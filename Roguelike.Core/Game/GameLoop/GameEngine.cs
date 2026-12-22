using Roguelike.Core.Configuration;
using Roguelike.Core.Game.Abstractions;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Collectables;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Systems;
using Roguelike.Core.Game.Systems.Logics;

namespace Roguelike.Core.Game.GameLoop;

public sealed class GameEngine
{
    private readonly IRenderer _renderer;
    private readonly IClock _clock;

    private readonly TurnSystemRunner _runner;
    private readonly LevelManager _level;
    private readonly PlayerController _playerController;
    private readonly EnemyManager _enemyManager;
    private readonly DifficultyManager _difficultyManager;
    private readonly GameSettings _settings;

    private string _gameMessage = string.Empty;
    private bool _isGameEnded = false;

    public GameEngine(
        GameSettings settings, 
        IRenderer renderer, 
        IClock clock, 
        ICombatRenderer combatRenderer, 
        IDialogueRenderer dialogueRenderer,
        ITreasurePicker treasurePicker,
        IInventoryUI inventoryUI)
    {
        _renderer = renderer;
        _clock = clock;

        _settings = settings;

        _level = new LevelManager(settings);
        _level.Quests.ItemGiver = item => TreasureSelector.TryAddItem(_level.Player, item, settings, inventoryUI);
        _playerController = new PlayerController(_level, settings, combatRenderer, dialogueRenderer, treasurePicker, inventoryUI);
        _difficultyManager = new DifficultyManager(settings.Difficulty);

        var siegeSystem = new StructureSiegeSystem();
        _runner = new TurnSystemRunner();
        _runner.Register(siegeSystem);
        _runner.Register(new WaveAndFogSystem(_playerController));
        _runner.Register(new NpcSpawnSystem());
        _runner.Register(new DayAndNightSystem());
        _runner.Register(new MercenaryPatrolSystem());
        _runner.Register(new QuestSystem(dialogueRenderer));
        _runner.Register(new FactionSystem()); // after the quests: joining a faction may expel the player from the camp

        _enemyManager = new EnemyManager(_level, siegeSystem, combatRenderer);
    }

    public void Run()
    {
        while (!_isGameEnded)
        {
            // 1) Render current frame (include current message + end state + input hint)
            var view = GameStateView.From(
                _level,
                _settings,
                currentMessage: _gameMessage,
                isGameEnded: _isGameEnded,
                hasUsedKey: _playerController.HasUsedKey,
                isBaseCampUnderAttack: _level.IsBaseCampUnderAttack()
            );
            _renderer.RenderFrame(view);

            // 2) Read/handle player action via controller
            _playerController.ReadAndProcessUserInput();
            var messages = new List<string> { _playerController.GameMessage };
            _gameMessage = _playerController.GameMessage;

            if (_playerController.IsGameEnded)
            {
                _isGameEnded = true;
                break;
            }

            // 3) Run "before enemies move" systems
            var ctx = new TurnContext(_level, _settings, _difficultyManager);
            messages.AddRange(_runner.Run(TurnPhase.BeforeEnemiesMove, ctx));

            // 4) Enemy movement + eventual combats
            _enemyManager.MoveEnemies();
            messages.Add(_enemyManager.CombatMessage ?? string.Empty);
            _gameMessage = JoinMessages(messages);
            if (_level.Player.LifePoint <= 0)
            {
                _isGameEnded = true;
                break;
            }

            // 5) Run "after enemies move" systems
            messages.AddRange(_runner.Run(TurnPhase.AfterEnemiesMove, ctx));
            _gameMessage = JoinMessages(messages);

            // The last boss is dead: show the end screen right now
            if (_playerController.IsGameEnded)
            {
                _isGameEnded = true;
                break;
            }

            // 6) Let the renderer surface any consolidated message line(s)
            if (!string.IsNullOrWhiteSpace(_gameMessage))
                _renderer.ShowMessages(new[] { _gameMessage });

            // 7) Small tick pacing (UI can override/ignore)
            _clock.Delay(1);
        }

        // Final frame (typically game over / end screen)
        var endView = GameStateView.From(
            _level,
            _settings,
            currentMessage: _gameMessage,
            isGameEnded: _isGameEnded,
            hasUsedKey: true,
            isBaseCampUnderAttack: _level.IsBaseCampUnderAttack()
        );
        _renderer.RenderFrame(endView);
    }

    private static string JoinMessages(IEnumerable<string> messages) =>
        string.Join("\n", messages.Where(m => !string.IsNullOrWhiteSpace(m)).Distinct());
}
