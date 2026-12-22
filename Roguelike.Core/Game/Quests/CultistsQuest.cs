using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>1. Eat corpses. 2. Bring the merchant to the altar, then sacrifice or spare them.</summary>
public class CultistsQuest : Quest
{
    public const int CorpsesToEat = 30;
    public const int MerchantArrivalStep = 66;
    public const int SparedMerchantDiscount = 30;

    public CultistsQuest() : base(EnemyType.Cultist, NpcId.Malek) { }

    public override bool RequiresCamp => true;

    /// <summary>True when the merchant can be asked to follow the player.</summary>
    public bool CanEscort(Npc merchant) => Status == QuestStatus.Active && Stage == 2 && !merchant.IsFollowingPlayer;

    protected override string DescribeStage(LevelManager level)
    {
        if (Stage == 1) return Messages.Format("QuestCultistEat", Progress, CorpsesToEat);

        return FindMerchant(level)?.IsFollowingPlayer == true
            ? Messages.Format("QuestCultistAltar", level.Quests.DirectionToNearestPoint(this))
            : Messages.Get("QuestCultistFetchMerchant");
    }

    public override void OnCorpseEaten(LevelManager level)
    {
        if (Stage != 1) return;
        if (++Progress >= CorpsesToEat) GoToStage(2, level);
    }

    protected override void OnTurn(LevelManager level)
    {
        if (level.Player.Steps > MerchantArrivalStep && FindMerchant(level) == null)
        {
            level.Quests.Fail(this, Messages.Get("QuestCultistMerchantDead"));
            return;
        }

        if (Stage == 2 && !level.QuestPoints.Any(p => p.Quest == this))
            level.PlaceQuestPoint(this, QuestPointKind.Altar);
    }

    public override void OnPlayerOnPoint(QuestPoint point, LevelManager level)
    {
        if (FindMerchant(level)?.IsFollowingPlayer == true) CompleteObjectives(level);
    }

    public override void OnRefused(LevelManager level)
    {
        var owned = level.Player.Inventory.FirstOrDefault(i => i.Id == ItemId.FidelityCard);
        if (owned != null)
        {
            owned.Value = Math.Max(owned.Value, SparedMerchantDiscount);
            return;
        }

        var card = ItemFactory.CreateItem(ItemId.FidelityCard);
        card.Value = SparedMerchantDiscount;
        card.Rarity = ItemRarity.Rare;
        level.Quests.GiveItem(card);
    }

    public override void OnEnded(LevelManager level)
    {
        var merchant = FindMerchant(level);
        if (merchant == null) return;

        if (Status == QuestStatus.Joined)
            level.Npcs.Remove(merchant);
        else if (merchant.IsFollowingPlayer)
            level.SendNpcToBaseCamp(merchant);
    }

    private static Npc? FindMerchant(LevelManager level) => level.Npcs.FirstOrDefault(n => n.Id == NpcId.Ichem);
}
