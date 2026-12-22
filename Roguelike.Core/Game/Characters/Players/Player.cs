using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Players;

public partial class Player : Character
{
    public override string Name { get; set; } = Messages.Player;
    public static char Character { get; set; } = '@'; // Default player character
    public int MaxInventorySize { get; set; } = 3; // Default maximum inventory size
    public int Steps { get; set; } = 0;
    public bool IsFightingBoss { get; set; } = false; // some items only work against bosses

    private int BossItemPercent(ItemId id) => IsFightingBoss ? GetItemValue(id) : 0;

    /// <returns>The value of an item, or 0 when the player does not own it.</returns>
    public int GetItemValue(ItemId id) => Inventory.FirstOrDefault(i => i.Id == id)?.Value ?? 0;

    /// <summary>
    /// Calculates the experience points required to reach the next level.
    /// </summary>
    /// <returns>The total experience points required to advance to the next level, based on the current level.</returns>
    public int GetNextLevelXP()
    {
        // Simple formula: 20 * Level^2
        return 20 * Level * Level;
    }

    /// <summary>
    /// Adds experience points to the character and checks for level-up conditions.
    /// </summary>
    /// <param name="amount"></param>
    /// <returns>The experience really gained, faction bonus included.</returns>
    public int GainXP(int amount)
    {
        if (Faction == EnemyType.Demon) amount *= 2;

        XP += amount;
        while (XP >= GetNextLevelXP())
        {
            LevelUp();
        }
        return amount;
    }

    /// <summary>
    /// Increases the character's level and improves their attributes based on the highest current stat.
    /// </summary>
    /// <remarks>This method increments the character's level and adjusts their attributes accordingly: - The
    /// highest stat among Armor, Speed, and Strength is increased by a calculated amount. - Maximum life points and
    /// current life points are also increased proportionally.</remarks>
    public void LevelUp()
    {
        Level++;
        int gain = 1 + Level / 4;
        if (Faction == EnemyType.Demon) gain *= 2;

        // The undead do not gain speed anymore: they improve their best other stat
        int speed = Faction == EnemyType.Undead ? -1 : Speed;

        if (Armor >= Strength && Armor >= speed) Armor += gain; // Increase Armor if it's the highest stat
        else if (speed >= Armor && speed >= Strength) Speed += gain; // Increase Speed if it's the highest stat
        else Strength += gain; // Otherwise, increase Strength

        if (Faction == EnemyType.Demon) return; // demons do not gain max HP anymore

        MaxLifePoint += gain * 2; // Increase max HP on level up
        LifePoint += gain * 2;
    }

    /// <summary>
    /// Set the player vision when the for arrives. The fog minus 1 vision of the player, except some specific rules.
    /// </summary>
    public void SetPlayerVision(int vision)
    {
        // cannot go below 1, or below the minimal requirement of the GlassesOfClairvoyance
        var glassesOfClairvoyance = Inventory.FirstOrDefault(i => i.Id == ItemId.GlassesOfClairvoyance);
        int minimalPlayerVision = glassesOfClairvoyance != null ? glassesOfClairvoyance.Value : 1;
        Vision = Math.Max(minimalPlayerVision, vision);
    }
}
