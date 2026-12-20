namespace Wizzard.Combat.Core;

public enum CombatState { Idle, Windup, Active, Recovery, Stunned, Dead }
public enum HitOutcome { NoActiveAttack, OutsideRange, WrongTarget, Duplicate, LedgerFull, Evaded, Hit }
public enum CombatEventKind
{
    Started, StateChanged, Buffered, Replaced, Expired, Rejected, Cancelled, Hit, Blocked, Stagger, Died
}

/// <summary>Immutable configuration. Durations are integral 60 Hz simulation ticks.</summary>
public sealed record AbilityDefinition
{
    public const int Limit = 36_000;

    public AbilityDefinition(
        string id, int cost, int cooldownTicks, int windupTicks, int activeTicks, int recoveryTicks,
        int damage, int reachMillimetres, int staggerTicks = 0, bool evade = false,
        bool cancelWindup = false, bool cancelRecovery = false, bool resistStagger = false,
        int maxHitsPerTarget = 1, int rehitDelayTicks = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.Length > 32 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ArgumentException("Use a bounded ASCII identifier.", nameof(id));
        Check(cost, 0, 1000, nameof(cost));
        Check(cooldownTicks, 0, Limit, nameof(cooldownTicks));
        Check(windupTicks, 1, Limit, nameof(windupTicks));
        Check(activeTicks, 1, Limit, nameof(activeTicks));
        Check(recoveryTicks, 1, Limit, nameof(recoveryTicks));
        Check(damage, 0, 1000, nameof(damage));
        Check(reachMillimetres, 0, Limit, nameof(reachMillimetres));
        Check(staggerTicks, 0, Limit, nameof(staggerTicks));
        Check(maxHitsPerTarget, 1, 8, nameof(maxHitsPerTarget));
        Check(rehitDelayTicks, maxHitsPerTarget == 1 ? 0 : 1, Limit, nameof(rehitDelayTicks));
        if ((damage == 0) != (reachMillimetres == 0) || (damage == 0 && staggerTicks > 0) ||
            (damage == 0 && maxHitsPerTarget > 1) || (evade && damage > 0))
            throw new ArgumentException("A damaging action needs reach and cannot also be an evade; non-damaging actions cannot stagger or multi-hit.", nameof(damage));
        Id = id;
        Cost = cost;
        CooldownTicks = cooldownTicks;
        WindupTicks = windupTicks;
        ActiveTicks = activeTicks;
        RecoveryTicks = recoveryTicks;
        Damage = damage;
        ReachMillimetres = reachMillimetres;
        StaggerTicks = staggerTicks;
        Evade = evade;
        CancelWindup = cancelWindup;
        CancelRecovery = cancelRecovery;
        ResistStagger = resistStagger;
        MaxHitsPerTarget = maxHitsPerTarget;
        RehitDelayTicks = rehitDelayTicks;
    }

    public string Id { get; }
    public int Cost { get; }
    public int CooldownTicks { get; }
    public int WindupTicks { get; }
    public int ActiveTicks { get; }
    public int RecoveryTicks { get; }
    public int Damage { get; }
    public int ReachMillimetres { get; }
    public int StaggerTicks { get; }
    public bool Evade { get; }
    public bool CancelWindup { get; }
    public bool CancelRecovery { get; }
    public bool ResistStagger { get; }
    public int MaxHitsPerTarget { get; }
    public int RehitDelayTicks { get; }

    internal static void Check(int value, int lower, int upper, string name)
    {
        if (value < lower || value > upper)
            throw new ArgumentOutOfRangeException(name, value, $"Expected a value in [{lower}, {upper}].");
    }
}

/// <summary>Carry this token with an animation or collision callback; never infer one for a late callback.</summary>
public readonly record struct AttackToken(int ActorId, long Generation);
public readonly record struct CombatEvent(
    long Tick, int ActorId, CombatEventKind Kind, string Detail, int? TargetId = null, int Damage = 0);
