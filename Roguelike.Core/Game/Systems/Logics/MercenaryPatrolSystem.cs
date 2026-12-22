using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs.Allies;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Systems.Logics;

public sealed class MercenaryPatrolSystem : ITurnSystem
{
    public TurnPhase Phase => TurnPhase.AfterEnemiesMove;
    public string? LastMessage { get; private set; }

    public void Update(TurnContext ctx)
    {
        LastMessage = null;
        var level = ctx.Level;

        foreach (var mercenary in level.Mercenaries.ToList())
        {
            var enemy = GetAdjacentEnemy(level, mercenary);
            if (enemy != null)
            {
                int damage = Math.Max(1, mercenary.Strength - enemy.Armor);
                enemy.LifePoint = Math.Max(0, enemy.LifePoint - damage);

                if (enemy.LifePoint <= 0)
                {
                    level.Enemies.Remove(enemy);
                    level.Quests.OnEnemyKilled(enemy, byPlayer: false);
                    LastMessage = Messages.Format("MercenaryHasSlainEnemy", mercenary.Name, enemy.Name);
                }
                else
                {
                    int counterDmg = Math.Max(1, enemy.Strength - mercenary.Armor);
                    mercenary.LifePoint = Math.Max(0, mercenary.LifePoint - counterDmg);
                    if (mercenary.LifePoint <= 0)
                    {
                        level.Mercenaries.Remove(mercenary);
                        LastMessage = Messages.Format("MercenaryWasSlainByEnemy", mercenary.Name, enemy.Name);
                    }
                }

                continue;
            }

            var seen = level.Enemies
                .Where(e => IsTarget(level, mercenary, e))
                .Where(e => Math.Abs(e.X - mercenary.X) <= mercenary.Vision && Math.Abs(e.Y - mercenary.Y) <= mercenary.Vision)
                .OrderBy(e => Math.Abs(e.X - mercenary.X) + Math.Abs(e.Y - mercenary.Y))
                .FirstOrDefault();

            if (seen != null)
            {
                MoveTowards(level, mercenary, seen.X, seen.Y);
                continue;
            }

            if (mercenary.IsCompanion)
                FollowPlayer(level, mercenary);
            else
                PatrolPerimeter(level, mercenary);
        }
    }

    /// <summary>Companions spare the player's friends, camp guards spare the other humans.</summary>
    private static bool IsTarget(LevelManager level, Mercenary mercenary, Enemy enemy) =>
        mercenary.IsCompanion ? !level.IsFriendly(enemy) : enemy.Category != EnemyType.Human;

    /// <summary>Stay close to the player, and catch up directly when left too far behind.</summary>
    private static void FollowPlayer(LevelManager level, Mercenary companion)
    {
        const int maxDistance = 5;
        var player = level.Player;
        int distance = Math.Abs(player.X - companion.X) + Math.Abs(player.Y - companion.Y);

        if (distance > maxDistance && level.TryFindFreeTileNear(player.X, player.Y, out int x, out int y))
        {
            companion.X = x;
            companion.Y = y;
        }
        else if (distance > 1)
        {
            MoveTowards(level, companion, player.X, player.Y);
        }
    }

    private static Enemy? GetAdjacentEnemy(LevelManager level, Mercenary mercenary)
    {
        foreach (var e in level.Enemies.Where(e => IsTarget(level, mercenary, e)))
        {
            int dx = Math.Abs(e.X - mercenary.X);
            int dy = Math.Abs(e.Y - mercenary.Y);
            if (dx + dy == 1) return e;
        }
        return null;
    }

    private static void MoveTowards(LevelManager level, Mercenary m, int tx, int ty)
    {
        int dx = Math.Sign(tx - m.X);
        int dy = Math.Sign(ty - m.Y);

        int nx = m.X;
        int ny = m.Y;
        if (Math.Abs(tx - m.X) >= Math.Abs(ty - m.Y)) nx += dx;
        else ny += dy;

        if (CanMove(level, nx, ny)) { m.X = nx; m.Y = ny; }
    }

    /// <summary>Walk around the camp, just outside its walls, and turn back when the way is blocked.</summary>
    private static void PatrolPerimeter(LevelManager level, Mercenary m)
    {
        var camp = level.Structures.FirstOrDefault(s => s.Name == Messages.BaseCamp);
        if (camp == null) return;

        int left = camp.X - 1, right = camp.X + camp.Width;
        int top = camp.Y - 1, bottom = camp.Y + camp.Height;

        // Inside the camp: leave through the nearest entrance
        if (m.X > left && m.X < right && m.Y > top && m.Y < bottom)
        {
            int doorX = camp.X + camp.Width / 2;
            if (m.X != doorX) MoveTowards(level, m, doorX, m.Y);
            else MoveTowards(level, m, m.X, m.Y - top <= bottom - m.Y ? top : bottom);
            return;
        }

        // Too far: come back
        int nearestX = Math.Clamp(m.X, left, right), nearestY = Math.Clamp(m.Y, top, bottom);
        if (nearestX != m.X || nearestY != m.Y)
        {
            MoveTowards(level, m, nearestX, nearestY);
            return;
        }

        var (nx, ny) = m.PatrolsClockwise
            ? m.Y == top && m.X < right ? (m.X + 1, m.Y)
                : m.X == right && m.Y < bottom ? (m.X, m.Y + 1)
                : m.Y == bottom && m.X > left ? (m.X - 1, m.Y)
                : (m.X, m.Y - 1)
            : m.Y == top && m.X > left ? (m.X - 1, m.Y)
                : m.X == left && m.Y < bottom ? (m.X, m.Y + 1)
                : m.Y == bottom && m.X < right ? (m.X + 1, m.Y)
                : (m.X, m.Y - 1);

        if (CanMove(level, nx, ny)) { m.X = nx; m.Y = ny; }
        else m.PatrolsClockwise = !m.PatrolsClockwise;
    }

    private static bool CanMove(LevelManager level, int x, int y)
    {
        if (x <= 0 || x >= LevelManager.GridWidth - 1 || y <= 0 || y >= LevelManager.GridHeight - 1)
            return false;

        if (level.Structures.Any(s => s.IsWall(x, y) && !s.IsSeverelyEndomaged()))
            return false;

        if (level.Treasures.Any(t => t.X == x && t.Y == y)) return false;
        if (level.Mercenaries.Any(m => m.X == x && m.Y == y)) return false;
        if (level.Enemies.Any(e => e.X == x && e.Y == y)) return false;
        if (level.Npcs.Any(n => n.X == x && n.Y == y)) return false;
        if (level.Player.X == x && level.Player.Y == y) return false;

        return true;
    }
}
