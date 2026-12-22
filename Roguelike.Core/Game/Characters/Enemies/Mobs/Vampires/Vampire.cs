using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Enemies.Mobs.Vampires;

public class Vampire : Enemy
{
    public Vampire(int x, int y, int level) : base(x, y, level)
    {
        LifePoint = (12 + _random.Next(3)) * level;
        MaxLifePoint = LifePoint;
        Armor = 5 * level;
        Strength = (9 + _random.Next(3)) * level;
        Speed = (7 + _random.Next(2)) * level;
        Vision = 5;
        StepsPerTurn = 2; // fast night predator
        Name = Messages.Get("Vampire");
        Category = EnemyType.Vampire;
    }
}
