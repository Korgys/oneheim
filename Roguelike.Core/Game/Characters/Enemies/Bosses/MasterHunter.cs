using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.Enemies.Bosses;

public class MasterHunter : Boss
{
    public MasterHunter(int x, int y, int level) : base(x, y, level)
    {
        LifePoint = 9 * level * level;
        MaxLifePoint = LifePoint;
        Armor = 10 * level;
        Strength = 15 * level;
        Speed = 9 * level;
        Name = Messages.Get("MasterHunter");
        Category = EnemyType.Human;
    }
}
