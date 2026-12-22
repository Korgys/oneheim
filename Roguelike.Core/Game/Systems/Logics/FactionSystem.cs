using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Quests;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Systems.Logics;

/// <summary>
/// Applies the faction effects that happen on the map: corpses, sunlight, poison, companions, camp ban.
/// </summary>
public sealed class FactionSystem : ITurnSystem
{
    public const double CultistBonusChance = 0.15;
    public const double PoisonChance = 0.5;
    public const int PoisonDuration = 5;

    private readonly Random _random;
    private readonly List<string> _messages = new();
    private DayCycle _lastDayCycle = DayCycle.Sunset;
    private int _lastSteps = 0;

    public FactionSystem(Random? random = null) => _random = random ?? new Random();

    public TurnPhase Phase => TurnPhase.AfterEnemiesMove;
    public string? LastMessage { get; private set; }

    public void Update(TurnContext ctx)
    {
        LastMessage = null;
        _messages.Clear();
        var level = ctx.Level;
        var player = level.Player;
        if (player.LifePoint <= 0) return;

        EatCorpseUnderPlayer(level);

        if (player.Steps != _lastSteps)
        {
            _lastSteps = player.Steps;
            ApplyStepDamage(player);
        }

        // Fallen companions are replaced at dawn
        if (level.DayCycle == DayCycle.Sunrise && _lastDayCycle != DayCycle.Sunrise)
            level.RefreshCompanions();
        _lastDayCycle = level.DayCycle;

        if (level.ExpelBannedPlayerFromCamp())
            _messages.Add(Messages.Get("ExpelledFromCamp"));

        if (_messages.Count > 0) LastMessage = string.Join("\n", _messages);
    }

    private void ApplyStepDamage(Player player)
    {
        if (player.Faction == EnemyType.Vampire && player.DayCycle == DayCycle.Day)
        {
            player.LoseLifeWithoutDying(percent: 2);
            _messages.Add(Messages.Get("SunlightBurnsYou"));
        }

        if (player.PoisonedSteps > 0)
        {
            player.PoisonedSteps--;
            player.LoseLifeWithoutDying(percent: 2);
            _messages.Add(Messages.Get("PoisonHurtsYou"));
        }
    }

    private void EatCorpseUnderPlayer(LevelManager level)
    {
        var player = level.Player;
        var corpse = level.Corpses.FirstOrDefault(c => c.X == player.X && c.Y == player.Y);
        if (corpse == null) return;

        bool rotten = corpse.IsRotten(player.Steps);
        var quest = level.Quests.Find<CultistsQuest>();
        bool eatenForQuest = quest is { Status: QuestStatus.Active, Stage: 1 };

        if (player.Faction == EnemyType.Vampire && !rotten)
        {
            int healed = player.Heal(Math.Max(1, player.MaxLifePoint * 5 / 100));
            _messages.Add(Messages.Format("FreshBloodHealsYou", healed));
        }
        else if (player.Faction == EnemyType.Cultist)
        {
            EatAsCultist(player, rotten);
        }
        else if (!eatenForQuest)
        {
            return; // nothing to do with this corpse
        }

        level.Corpses.Remove(corpse);
        if (eatenForQuest)
        {
            quest!.OnCorpseEaten(level);
            _messages.Add(quest.GetObjective(level));
        }
    }

    private void EatAsCultist(Player player, bool rotten)
    {
        if (rotten && _random.NextDouble() < PoisonChance)
        {
            player.PoisonedSteps = PoisonDuration;
            _messages.Add(Messages.Get("RottenMeatPoisonsYou"));
            return;
        }

        if (_random.NextDouble() >= CultistBonusChance)
        {
            _messages.Add(Messages.Get("YouEatACorpse"));
            return;
        }

        string stat;
        switch (_random.Next(4))
        {
            case 0: player.Strength++; stat = Messages.Strength; break;
            case 1: player.Armor++; stat = Messages.Armor; break;
            case 2: player.Speed++; stat = Messages.Speed; break;
            default: player.MaxLifePoint++; player.LifePoint++; stat = Messages.MaxHp; break;
        }
        _messages.Add(Messages.Format("CorpseGivesBonus", stat));
    }
}
