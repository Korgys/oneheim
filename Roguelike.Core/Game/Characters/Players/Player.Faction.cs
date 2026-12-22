using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Systems.Logics;

namespace Roguelike.Core.Game.Characters.Players;

/// <summary>
/// Bonuses and maluses given by the faction joined at the end of a quest.
/// </summary>
public partial class Player
{
    private const int VampireBonusThreshold = 75;

    /// <summary>Faction joined by the player. Unknown means none.</summary>
    public EnemyType Faction { get; private set; } = EnemyType.Unknown;
    public bool IsVampireSlayer { get; set; } = false;
    public int PoisonedSteps { get; set; } = 0;

    /// <summary>Current moment of the day, kept up to date by the level.</summary>
    public DayCycle DayCycle { get; set; } = DayCycle.Sunset;

    public override int EffectiveStrength => ApplyPercent(Strength, WildPercent + VampirePercent + UndeadRagePercent + BossItemPercent(ItemId.BladeOfHeroes));
    public override int EffectiveArmor => ApplyPercent(Armor, VampirePercent + BossItemPercent(ItemId.ShieldOfChampion));
    public override int EffectiveSpeed => ApplyPercent(Speed, WildPercent + VampirePercent);

    public int EffectiveVision => Faction switch
    {
        EnemyType.Undead => 1,
        EnemyType.Wild when DayCycle == DayCycle.Night => Vision + 1,
        _ => Vision
    };

    /// <summary>+20% at night, -20% at day.</summary>
    private int WildPercent => Faction != EnemyType.Wild ? 0 : DayCycle switch
    {
        DayCycle.Night => 20,
        DayCycle.Day => -20,
        _ => 0
    };

    /// <summary>+1% for each percent of life above 75%.</summary>
    private int VampirePercent => Faction != EnemyType.Vampire || MaxLifePoint <= 0
        ? 0
        : Math.Clamp(LifePoint * 100 / MaxLifePoint - VampireBonusThreshold, 0, 100 - VampireBonusThreshold);

    /// <summary>+20% strength below half life.</summary>
    private int UndeadRagePercent => Faction == EnemyType.Undead && LifePoint * 2 < MaxLifePoint ? 20 : 0;

    public void JoinFaction(EnemyType faction)
    {
        Faction = faction;

        // Price paid once, when joining
        if (faction == EnemyType.Undead)
        {
            Speed = Math.Max(1, Speed / 2);
        }
        else if (faction == EnemyType.Demon)
        {
            MaxLifePoint = Math.Max(1, MaxLifePoint / 2);
            LifePoint = Math.Min(LifePoint, MaxLifePoint);
        }
    }

    /// <summary>Is the base camp open to the player right now?</summary>
    public bool CanEnterBaseCamp => Faction switch
    {
        EnemyType.Demon => false,
        EnemyType.Outlaws => DayCycle != DayCycle.Day,
        EnemyType.Wild or EnemyType.Vampire => DayCycle != DayCycle.Night,
        _ => true
    };

    /// <summary>The undead cannot be healed by the people of the camp.</summary>
    public bool CanBeHealedByNpcs => Faction != EnemyType.Undead;

    public int ReduceDamageTaken(int damage) =>
        Faction == EnemyType.Undead ? Math.Max(1, ApplyPercent(damage, -20)) : damage;

    public int IncreaseDamageDealt(int damage, Character target) =>
        IsVampireSlayer && target is Enemy { Category: EnemyType.Vampire } ? ApplyPercent(damage, 25) : damage;

    /// <returns>The gold really gained, faction bonus included.</returns>
    public int GainGold(int amount)
    {
        if (Faction == EnemyType.Outlaws) amount = ApplyPercent(amount, 20);
        Gold += amount;
        return amount;
    }

    /// <returns>The life really restored.</returns>
    public int Heal(int amount)
    {
        int healed = Math.Clamp(amount, 0, Math.Max(0, MaxLifePoint - LifePoint));
        LifePoint += healed;
        return healed;
    }

    /// <summary>Lose a percentage of the max life (at least 1 HP) but always keep the last HP.</summary>
    public void LoseLifeWithoutDying(int percent)
    {
        int loss = Math.Max(1, MaxLifePoint * percent / 100);
        LifePoint = Math.Max(Math.Min(1, LifePoint), LifePoint - loss);
    }

    private static int ApplyPercent(int value, int percent) =>
        (int)Math.Round(value * (100 + percent) / 100.0, MidpointRounding.AwayFromZero);
}
