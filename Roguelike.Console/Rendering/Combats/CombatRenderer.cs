namespace Roguelike.Console.Rendering.Combats;

using Roguelike.Core.Game.Abstractions;
using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Combat;
using Roguelike.Core.Properties.i18n;
using System;
using System.Collections.Generic;

public sealed class ConsoleCombatRenderer : ICombatRenderer
{
    public void OnCombatStart(bool isBoss)
    {
        CombatAnimations.Blink(isBoss);
    }

    public void RenderTurn(Enemy enemy, Player player, IReadOnlyCollection<string> logLines)
    {
        Console.Clear();

        int colWidthTitle = 24;
        int colWidth = 20;
        var enemyHP = $"{enemy.LifePoint}/{enemy.MaxLifePoint}";
        var playerHP = $"{player.LifePoint}/{player.MaxLifePoint}";

        Console.WriteLine(Messages.Fight);
        Console.WriteLine();

        string playerTitle = $"{Player.Character} {player.Name} ({Messages.Lvl} {player.Level})";
        string enemyTitle = $"{enemy.Name} ({Messages.Lvl} {enemy.Level})";
        Console.WriteLine($"{playerTitle.PadRight(colWidthTitle)}{enemyTitle.PadLeft(colWidthTitle)}");
        Console.WriteLine();
        Console.WriteLine($"{Messages.HP}: {playerHP}".PadRight(colWidth) + $"{Messages.HP}: {enemyHP}".PadLeft(colWidth));

        PrintStat(Messages.Strength, player.EffectiveStrength, enemy.Strength, colWidth);
        PrintStat(Messages.Armor, player.EffectiveArmor, enemy.Armor, colWidth);
        PrintStat(Messages.Speed, player.EffectiveSpeed, enemy.Speed, colWidth);

        Console.WriteLine();
        foreach (var line in logLines)
            Console.WriteLine(line);
    }

    public void OnCombatEnd(Enemy enemy, Player player, IReadOnlyCollection<string> finalLogLines, CombatReport combatReport)
    {
        // Show final state + logs and wait for key
        RenderTurn(enemy, player, finalLogLines);

        if (combatReport.EnemyDied && !combatReport.PlayerDied)
        {
            RenderRewards(combatReport);
            Console.WriteLine($"{Messages.Lvl}: {player.Level} | {Messages.XP}: {player.XP}/{player.GetNextLevelXP()}");
        }

        Console.WriteLine();
        Console.WriteLine(Messages.PressAnyKeyToContinue);
        Console.ReadKey(true);
    }

    private static void RenderRewards(CombatReport combatReport)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(Messages.Rewards);
        Console.ResetColor();

        Console.WriteLine($"- {combatReport.Gold} {Messages.Gold}");
        if (combatReport.ItemGold > 0)
            Console.WriteLine($"- {combatReport.ItemGold} {Messages.Gold} ({Messages.EnchantedPouch})");

        Console.WriteLine($"- {combatReport.Xp} {Messages.XP}");
        if (combatReport.ItemXp > 0)
            Console.WriteLine($"- {combatReport.ItemXp} {Messages.XP} ({Messages.SealOfWisdom})");

        Console.WriteLine();
    }

    private static void PrintStat(string label, int playerStat, int enemyStat, int colWidth)
    {
        string playerText = $"{label}: {playerStat}".PadRight(colWidth);
        string enemyText = $"{label}: {enemyStat}".PadLeft(colWidth);

        Console.ForegroundColor = ConsoleColor.White;
        Console.Write(playerText);

        Console.ForegroundColor = CombatDisplayRules.GetColorStatsGap(enemyStat - playerStat);
        Console.WriteLine(enemyText);

        Console.ResetColor();
    }
}
