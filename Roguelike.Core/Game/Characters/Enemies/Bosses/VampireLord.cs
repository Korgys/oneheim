using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Enemies.Bosses;

public class VampireLord : Boss
{
    public VampireLord(int x, int y, int level) : base(x, y, level)
    {
        LifePoint = 9 * level * level;
        MaxLifePoint = LifePoint;
        Armor = 9 * level;
        Strength = 16 * level;
        Speed = 11 * level;
        Name = Messages.Get("VampireLord");
        Category = EnemyType.Vampire;
    }
}
