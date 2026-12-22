using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Enemies.Mobs.Humans;

public class Hunter : Enemy
{
    public Hunter(int x, int y, int level) : base(x, y, level)
    {
        LifePoint = (12 + _random.Next(3)) * level;
        MaxLifePoint = LifePoint;
        Armor = 4 * level;
        Strength = (8 + _random.Next(3)) * level;
        Speed = 5 * level;
        Vision = 5;
        Name = Messages.Get("Hunter");
        Category = EnemyType.Human;
    }
}
