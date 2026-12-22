using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Enemies.Mobs.Humans;

public class CampGuard : Enemy
{
    public CampGuard(int x, int y, int level) : base(x, y, level)
    {
        LifePoint = (12 + _random.Next(3)) * level;
        MaxLifePoint = LifePoint;
        Armor = (4 + _random.Next(2)) * level;
        Strength = (6 + _random.Next(2)) * level;
        Speed = 4 * level;
        Vision = 30; // sent to hunt the player down
        Name = Messages.OneheimGuard;
        Category = EnemyType.Human;
    }
}
