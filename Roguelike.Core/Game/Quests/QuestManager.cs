using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Collectables.Items;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

public readonly record struct PendingDialogue(Quest Quest, string Speaker, DialogueNode Node);

/// <summary>
/// Holds the quests of the game and applies their outcome.
/// </summary>
public class QuestManager
{
    public const int QuestsPerGame = 2;

    private readonly LevelManager _level;
    private readonly List<string> _messages = new();
    private readonly Queue<PendingDialogue> _dialogues = new();

    public QuestManager(LevelManager level, IEnumerable<Quest> quests)
    {
        _level = level;
        Quests = quests.ToList();
    }

    public List<Quest> Quests { get; }

    /// <summary>Gives an item to the player. Set by the engine, which knows how to ask what to drop.</summary>
    public Func<Item, string>? ItemGiver { get; set; }

    /// <summary>Draw the quests among the monster families of the game, plus the vampires.</summary>
    public static List<Quest> DrawQuests(IEnumerable<EnemyType> enemyTypes, Random random) =>
        enemyTypes
            .Append(EnemyType.Vampire)
            .Distinct()
            .OrderBy(_ => random.Next())
            .Take(QuestsPerGame)
            .Select(CreateQuest)
            .ToList();

    public static Quest CreateQuest(EnemyType faction) => faction switch
    {
        EnemyType.Undead => new UndeadQuest(),
        EnemyType.Wild => new WildsQuest(),
        EnemyType.Outlaws => new OutlawsQuest(),
        EnemyType.Cultist => new CultistsQuest(),
        EnemyType.Demon => new DemonsQuest(),
        EnemyType.Vampire => new VampiresQuest(),
        _ => throw new ArgumentOutOfRangeException(nameof(faction), faction, null)
    };

    public Quest? FindByGiver(NpcId npcId) => Quests.FirstOrDefault(q => q.GiverId == npcId);
    public T? Find<T>() where T : Quest => Quests.OfType<T>().FirstOrDefault();

    // ---------- Messages and dialogues shown by the QuestSystem ----------

    public void Notify(string message) => _messages.Add(message);

    public string? TakeMessages()
    {
        if (_messages.Count == 0) return null;
        var text = string.Join("\n", _messages);
        _messages.Clear();
        return text;
    }

    public void QueueDialogue(Quest quest, string speaker, DialogueNode node) =>
        _dialogues.Enqueue(new PendingDialogue(quest, speaker, node));

    public bool TryTakeDialogue(out PendingDialogue dialogue)
    {
        while (_dialogues.TryDequeue(out dialogue))
        {
            if (!dialogue.Quest.IsOver) return true; // the quest may have failed in the meantime
        }
        return false;
    }

    // ---------- Events ----------

    public void OnEnemyKilled(Enemy enemy, bool byPlayer)
    {
        if (AreCorpsesUseful() && LeavesACorpse(enemy))
            _level.Corpses.Add(new Corpse { X = enemy.X, Y = enemy.Y, DroppedAtStep = _level.Player.Steps });

        foreach (var quest in Quests)
            quest.NotifyEnemyKilled(enemy, byPlayer, _level);
    }

    public static bool LeavesACorpse(Enemy enemy) =>
        enemy.Category is EnemyType.Wild or EnemyType.Outlaws or EnemyType.Cultist or EnemyType.Human;

    /// <summary>Corpses would only clutter the map of a player who has no use for them.</summary>
    private bool AreCorpsesUseful() =>
        _level.Player.Faction is EnemyType.Cultist or EnemyType.Vampire
        || Find<CultistsQuest>() is { Status: QuestStatus.Active, Stage: 1 };

    // ---------- Outcomes ----------

    public string Join(Quest quest)
    {
        if (quest.IsOver) return string.Empty;

        quest.Status = QuestStatus.Joined;
        End(quest);
        _level.Player.JoinFaction(quest.Faction);
        _level.RefreshCompanions();

        // One faction at a time: a quest already started is lost. The demons are also banished from the camp.
        foreach (var other in Quests.Where(q => !q.IsOver))
        {
            bool impossible = other.RequiresCamp && quest.Faction == EnemyType.Demon;
            if (other.Status != QuestStatus.Available || impossible)
                Fail(other, Messages.Format("QuestFailedOtherFaction", NpcFactory.GetName(other.GiverId)));
        }

        return Messages.Get($"{quest.Faction}Joined");
    }

    public string Refuse(Quest quest)
    {
        if (quest.IsOver) return string.Empty;

        quest.Status = QuestStatus.Refused;
        End(quest);

        var player = _level.Player;
        int gold = player.GainGold(150 + 30 * player.Level);
        int xp = player.GainXP(30 * player.Level);
        quest.OnRefused(_level);

        return $"{Messages.Get($"{quest.Faction}Refused")}\n{Messages.Format("QuestReward", gold, xp)}";
    }

    public void Fail(Quest quest, string? message)
    {
        if (quest.IsOver) return;

        quest.Status = QuestStatus.Failed;
        End(quest);
        if (message != null) Notify(message);
    }

    public void GiveItem(Item item)
    {
        var player = _level.Player;
        if (ItemGiver != null) Notify(ItemGiver(item));
        else if (player.Inventory.Count < player.MaxInventorySize) player.Inventory.Add(item);
    }

    /// <summary>Remove everything the quest put on the map.</summary>
    private void End(Quest quest)
    {
        quest.OnEnded(_level);
        _level.QuestPoints.RemoveAll(p => p.Quest == quest);
        _level.Enemies.RemoveAll(e => e.Quest == quest);
        _level.Npcs.RemoveAll(n => n.Id == quest.GiverId);
    }

    // ---------- Objectives ----------

    public IReadOnlyList<string> GetObjectives()
    {
        var lines = new List<string>();
        foreach (var quest in Quests)
        {
            if (quest.Status == QuestStatus.Active)
                lines.Add($"! {quest.GetObjective(_level)}");
            else if (quest.Status == QuestStatus.Available && _level.Npcs.Any(n => n.Id == quest.GiverId))
                lines.Add($"? {Messages.Format("QuestGiverWaiting", NpcFactory.GetName(quest.GiverId), DirectionToNpc(quest.GiverId))}");
        }
        return lines;
    }

    public string DirectionToNpc(NpcId id) =>
        DirectionToNearest(_level.Npcs.Where(n => n.Id == id).Select(n => (n.X, n.Y)));

    public string DirectionToNearestPoint(Quest quest) =>
        DirectionToNearest(_level.QuestPoints.Where(p => p.Quest == quest).Select(p => (p.X, p.Y)));

    public string DirectionToNearestEnemy(Quest quest) =>
        DirectionToNearest(_level.Enemies.Where(e => e.Quest == quest).Select(e => (e.X, e.Y)));

    public string DirectionTo(int x, int y)
    {
        int dx = x - _level.Player.X;
        int dy = y - _level.Player.Y;
        if (Math.Abs(dx) + Math.Abs(dy) <= 1) return Messages.Get("DirectionHere");

        // Ignore an axis when the other one clearly dominates
        string vertical = Math.Abs(dy) * 2 < Math.Abs(dx) ? "" : dy < 0 ? "North" : "South";
        string horizontal = Math.Abs(dx) * 2 < Math.Abs(dy) ? "" : dx < 0 ? "West" : "East";
        return Messages.Get($"Direction{vertical}{horizontal}");
    }

    private string DirectionToNearest(IEnumerable<(int X, int Y)> tiles)
    {
        var player = _level.Player;
        var sorted = tiles.OrderBy(t => Math.Abs(t.X - player.X) + Math.Abs(t.Y - player.Y)).ToList();
        return sorted.Count == 0 ? "?" : DirectionTo(sorted[0].X, sorted[0].Y);
    }
}
