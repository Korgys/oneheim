using Roguelike.Core.Game.Characters.Enemies.Bosses;
using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Characters.Players;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Game.Structures;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.NPCs.Services;

/// <summary>
/// Domain service that encapsulates Armin's healing and camp repair logic.
/// It exposes side-effecting actions (deduct gold, modify HP) as Func<string>
/// to plug directly into DialogueOption.Action.
/// </summary>
public sealed class ArminService
{
    private readonly LevelManager _level;

    public ArminService(LevelManager level) => _level = level;

    private Player Player => _level.Player;
    private Structure? BaseCamp => _level.Structures.FirstOrDefault(s => s.Name == Messages.BaseCamp);

    public bool CanHealNow =>
        Player.CanBeHealedByNpcs &&
        Player.LifePoint < Player.MaxLifePoint &&
        HealAmount > 0;

    public int HealAmount
    {
        get
        {
            int missing = Math.Max(0, Player.MaxLifePoint - Player.LifePoint);
            return Math.Min(Player.Gold / HealUnitPrice, missing);
        }
    }
    public int HealCost => HealAmount * HealUnitPrice;
    private int HealUnitPrice => Math.Max(1, Player.Steps / 300); // gold per HP
    public string HealAction()
    {
        if (!Player.CanBeHealedByNpcs) return Messages.Get("UndeadCannotBeHealed");
        if (Player.LifePoint >= Player.MaxLifePoint) return Messages.AlreadyFullHealth;
        if (!CanHealNow) return Messages.NotEnoughGold;

        int cost = HealCost;
        int amount = HealAmount;

        int before = Player.LifePoint;
        Player.LifePoint = Math.Min(Player.MaxLifePoint, Player.LifePoint + amount);
        Player.Gold -= cost;

        int healed = Player.LifePoint - before;
        return string.Format(Messages.HealedHpForGold, healed, cost);
    }
    public string HealPitchText() => !Player.CanBeHealedByNpcs
        ? Messages.Get("UndeadCannotBeHealed")
        : Player.LifePoint != Player.MaxLifePoint
            ? string.Format(Messages.ArminHealPitch, HealCost, HealAmount)
            : Messages.ArminHealPitchPlayerFullLife;

    private int MissingCampHp => BaseCamp is null ? 0 : Math.Max(0, BaseCamp.MaxHp - BaseCamp.Hp);
    public bool CanRepairNow =>
        BaseCamp is not null &&
        BaseCamp.Hp < BaseCamp.MaxHp &&
        RepairAmount > 0;
    public int RepairAmount =>
        BaseCamp is null ? 0 : Math.Min(Player.Gold * 5, MissingCampHp);
    public int RepairCost => (int)Math.Ceiling(RepairAmount / 5m); // 1 gold = 5 HP
    public string RepairAction()
    {
        if (BaseCamp is null) return Messages.NoCampToRepair;
        if (BaseCamp.Hp >= BaseCamp.MaxHp) return Messages.CampAlreadyRepair;
        if (!CanRepairNow) return Messages.NotEnoughGold;

        int cost = RepairCost;
        int amount = RepairAmount;

        int before = BaseCamp.Hp;
        BaseCamp.Hp = Math.Min(BaseCamp.MaxHp, BaseCamp.Hp + amount);
        Player.Gold -= cost;

        int repaired = BaseCamp.Hp - before;
        return string.Format(Messages.RepairedCampForHpCost, repaired, cost);
    }
    public string RepairPitchText()
    {
        if (BaseCamp is null) return Messages.NothingToRepair;
        int missing = MissingCampHp;
        return missing == 0
            ? Messages.TheCampIsAlreadyFullyRepair
            : string.Format(Messages.ArminRepairPitch, RepairCost, RepairAmount);
    }

    public string PickOther()
    {
        if (!ArminInteractions.HasExplainedWhereWeAre && Player.Steps < 115)
            return Messages.WhereAreWe;

        if (!ArminInteractions.HasPreventedForTheSiege && Player.Steps < 300 && _level.Structures.Any(s => s.Name == Messages.BaseCamp))
            return Messages.AreWeSafeHere;

        return Messages.JustTalking;
    }
    public (DialogueNode Hub, DialogueNode Heal, DialogueNode Repair, DialogueNode Other) BuildServiceNodes(string otherText)
    {
        var hub = new DialogueNode { Text = () => Messages.WhatElseCanIDo };

        var healNode = new DialogueNode { Text = HealPitchText };
        if (Player.CanBeHealedByNpcs && Player.LifePoint != Player.MaxLifePoint)
        {
            healNode.Options.Add(new DialogueOption
            {
                Label = Messages.PayAndHeal,
                Action = HealAction,
                Next = hub
            });
        }
        healNode.Options.Add(new DialogueOption { Label = Messages.MaybeLater, Next = hub });

        var repairNode = new DialogueNode { Text = RepairPitchText };
        if (BaseCamp is not null && BaseCamp.Hp < BaseCamp.MaxHp)
        {
            repairNode.Options.Add(new DialogueOption
            {
                Label = Messages.PayAndRepair,
                Action = RepairAction,
                Next = hub
            });
        }
        repairNode.Options.Add(new DialogueOption { Label = Messages.MaybeLater, Next = hub });

        var other = new DialogueNode 
        { 
            Text = () =>
            {
                if (otherText == Messages.WhereAreWe)
                {
                    if (ArminInteractions.HasExplainedWhereWeAre) return Messages.ArminAreYouSerious;
                    else
                    {
                        ArminInteractions.HasExplainedWhereWeAre = true;
                        return Messages.ArminOneheimWasASmallVillage;
                    }
                }
                else if (otherText == Messages.AreWeSafeHere)
                {
                    ArminInteractions.HasPreventedForTheSiege = true;
                    var baseCamp = _level.Structures.First(s => s.Name == Messages.BaseCamp);
                    return string.Format(Messages.ArminPreventionForTheSiege, baseCamp.Hp, baseCamp.MaxHp);
                }
                else if (otherText == Messages.JustTalking)
                {
                    // Specific contextual sayings
                    var boss = _level.Enemies.FirstOrDefault(e => e is Boss);
                    if (boss != null)
                    {
                        return string.Format(Messages.ArminTalkingAboutBoss, boss.Name);
                    }

                    // Random saying
                    var sayings = new[]
                    {
                        Messages.ArminJustTalking1,
                        Messages.ArminJustTalking2,
                        // TODO: will add more later
                    };
                    var rand = new Random();
                    int idx = rand.Next(sayings.Length);
                    return sayings[idx];
                }
                else return "";
            }
        };
        other.Options.Add(new DialogueOption { Label = Messages.Ok, Next = hub });

        // Hub gets the standard entries; caller may add more
        AddStandardOptions(hub, healNode, repairNode, other);

        return (hub, healNode, repairNode, other);
    }

    private void AddStandardOptions(DialogueNode node, DialogueNode heal, DialogueNode repair, DialogueNode other)
    {
        node.Options.Add(new DialogueOption { Label = Messages.NeedHealing, Next = heal });
        node.Options.Add(new DialogueOption { Label = Messages.RepairTheCamp, Next = repair });
        node.Options.Add(new DialogueOption { Label = PickOther(), Next = other });
        node.Options.Add(new DialogueOption { Label = Messages.Goodbye, Next = null });        
    }
}
