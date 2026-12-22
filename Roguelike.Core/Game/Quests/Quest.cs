using Roguelike.Core.Game.Characters.Enemies;
using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Characters.NPCs.Dialogues;
using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Quests;

/// <summary>
/// A faction quest: a small state machine made of stages. Each faction has its own subclass.
/// </summary>
public abstract class Quest
{
    private EnemyId? _bossToSpawn;
    private Enemy? _boss;

    protected Quest(EnemyType faction, NpcId giverId)
    {
        Faction = faction;
        GiverId = giverId;
    }

    public EnemyType Faction { get; }
    public NpcId GiverId { get; }
    public QuestStatus Status { get; set; } = QuestStatus.Available;
    public int Stage { get; private set; } = 0;
    public int Progress { get; protected set; } = 0;

    /// <summary>True when the quest cannot be done by someone banished from the base camp.</summary>
    public virtual bool RequiresCamp => false;

    public bool IsOver => Status is QuestStatus.Joined or QuestStatus.Refused or QuestStatus.Failed;

    /// <summary>Name of the character who offers to join the faction.</summary>
    public virtual string OfferSpeaker => NpcFactory.GetName(GiverId);

    public void Start(LevelManager level)
    {
        if (Status != QuestStatus.Available) return;
        Status = QuestStatus.Active;
        GoToStage(1, level);
    }

    /// <summary>Called once per turn.</summary>
    public void Update(LevelManager level)
    {
        if (Status != QuestStatus.Active) return;

        TrySpawnPendingBoss(level);
        OnTurn(level);
    }

    public void NotifyEnemyKilled(Enemy enemy, bool byPlayer, LevelManager level)
    {
        if (Status != QuestStatus.Active) return;

        if (enemy == _boss)
            CompleteObjectives(level);
        else
            OnEnemyKilled(enemy, byPlayer, level);
    }

    /// <summary>One-line objective shown under the map.</summary>
    public string GetObjective(LevelManager level) => _boss != null
        ? Messages.Format("QuestDefeatBoss", _boss.Name, level.Quests.DirectionTo(_boss.X, _boss.Y))
        : DescribeStage(level);

    /// <summary>What the quest giver says while the quest is active.</summary>
    public virtual DialogueNode BuildActiveDialogue(LevelManager level) =>
        QuestDialogues.Say(() => GetObjective(level));

    public virtual void OnPlayerOnPoint(QuestPoint point, LevelManager level) { }
    public virtual void OnCorpseEaten(LevelManager level) { }

    /// <summary>Extra reward when the player refuses to join.</summary>
    public virtual void OnRefused(LevelManager level) { }

    /// <summary>Called when the quest ends, whatever the outcome.</summary>
    public virtual void OnEnded(LevelManager level) { }

    protected abstract string DescribeStage(LevelManager level);
    protected virtual void OnStageStarted(LevelManager level) { }
    protected virtual void OnTurn(LevelManager level) { }
    protected virtual void OnEnemyKilled(Enemy enemy, bool byPlayer, LevelManager level) { }

    protected void GoToStage(int stage, LevelManager level)
    {
        Stage = stage;
        Progress = 0;
        OnStageStarted(level);
    }

    protected void SpawnBoss(EnemyId bossId, LevelManager level)
    {
        _bossToSpawn = bossId;
        TrySpawnPendingBoss(level);
    }

    /// <summary>All objectives are done: the player now has to choose.</summary>
    protected void CompleteObjectives(LevelManager level)
    {
        Status = QuestStatus.AwaitingChoice;
        level.Quests.QueueDialogue(this, OfferSpeaker, QuestDialogues.BuildOffer(this, level));
    }

    private void TrySpawnPendingBoss(LevelManager level)
    {
        if (_bossToSpawn is not { } bossId) return;

        // Level 3 at least, otherwise an early boss would be trivial
        int bossLevel = Math.Clamp(level.Player.Steps / 100, 3, 15);
        var boss = level.SpawnEnemy(bossId, this, bossLevel, isBoss: true);
        if (boss == null) return; // no free tile, retry next turn

        _boss = boss;
        _bossToSpawn = null;
        level.Quests.Notify(Messages.Format("QuestBossAppears", boss.Name));
    }
}
