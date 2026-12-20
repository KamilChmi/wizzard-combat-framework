namespace Wizzard.Combat.Core;

/// <summary>Single-threaded fixed-step combat model. Coordinates and animation remain engine-side.</summary>
public sealed class Combatant
{
    private readonly Dictionary<string, int> _slots = new(StringComparer.Ordinal);
    private readonly AbilityDefinition[] _abilities;
    private readonly long[] _cooldowns;
    private readonly QueuedInput[] _inputs;
    private readonly Dictionary<int, HitRecord> _hitLedger = new(MaxTargetsPerAction);
    private readonly CombatTrace _trace;
    private readonly bool _ownsTrace;
    private readonly int _queueWindow;
    private readonly int _pendingWindow;
    private long _nextSequence;
    private long _inputEpoch;
    private long _stateDeadline;
    private int _queueStart;
    private int _queueCount;
    private PendingInput? _pending;
    private AbilityDefinition? _active;

    public const int TickRate = 60;
    public const int MaxTargetsPerAction = 32;
    public const int InputsPerTick = 4;

    public Combatant(int actorId, IEnumerable<AbilityDefinition> abilities, CombatTrace? trace = null,
        int maxHealth = 100, int maxStamina = 100, int queueCapacity = 8, int queueWindow = 8, int pendingWindow = 14)
    {
        ArgumentNullException.ThrowIfNull(abilities);
        AbilityDefinition.Check(actorId, 1, int.MaxValue, nameof(actorId));
        AbilityDefinition.Check(maxHealth, 1, 1000, nameof(maxHealth));
        AbilityDefinition.Check(maxStamina, 1, 1000, nameof(maxStamina));
        AbilityDefinition.Check(queueCapacity, 1, 64, nameof(queueCapacity));
        AbilityDefinition.Check(queueWindow, 1, 240, nameof(queueWindow));
        AbilityDefinition.Check(pendingWindow, 1, 240, nameof(pendingWindow));
        _abilities = abilities.Take(33).ToArray();
        if (_abilities.Length is < 1 or > 32)
            throw new ArgumentException("Provide between one and 32 abilities.", nameof(abilities));
        for (var index = 0; index < _abilities.Length; index++)
        {
            ArgumentNullException.ThrowIfNull(_abilities[index]);
            if (!_slots.TryAdd(_abilities[index].Id, index))
                throw new ArgumentException("Ability identifiers must be unique.", nameof(abilities));
        }
        _cooldowns = new long[_abilities.Length];
        _inputs = new QueuedInput[queueCapacity];
        _queueWindow = queueWindow;
        _pendingWindow = pendingWindow;
        _ownsTrace = trace is null;
        _trace = trace ?? new();
        ActorId = actorId;
        MaxHealth = Health = maxHealth;
        MaxStamina = Stamina = maxStamina;
    }

    public int ActorId { get; }
    public long Now { get; private set; }
    public CombatState State { get; private set; }
    public int Health { get; private set; }
    public int MaxHealth { get; }
    public int Stamina { get; private set; }
    public int MaxStamina { get; }
    public long Generation { get; private set; }
    public int RemainingTicks => (int)Math.Max(0, _stateDeadline - Now);
    public string? ActiveAbility => _active?.Id;
    public string? PendingAbility => _pending is { } p ? _abilities[p.Slot].Id : null;
    public int RegisteredHits { get; private set; }
    public int QueuedCount => _queueCount;
    public IReadOnlyList<CombatEvent> RecentEvents => _trace;
    /// <summary>Capture at commitment while queuing an animation callback. Only active attacks can hit.</summary>
    public AttackToken? CommittedAttack => State is (CombatState.Windup or CombatState.Active) && _active is { Damage: > 0 }
        ? new AttackToken(ActorId, Generation) : null;
    public AttackToken? CurrentAttack => State == CombatState.Active ? CommittedAttack : null;

    public int CooldownRemaining(string id) => id is not null && _slots.TryGetValue(id, out var slot)
        ? (int)Math.Max(0, _cooldowns[slot] - Now) : 0;

    public bool CanStart(string id) => id is not null && _slots.TryGetValue(id, out var slot) && CanStart(slot);

    private bool CanStart(int slot) => State == CombatState.Idle && Stamina >= _abilities[slot].Cost && Now >= _cooldowns[slot];

    /// <summary>Queue in arrival order for the next local tick. False means unaccepted, not unbuffered.</summary>
    public bool QueueAction(string id)
    {
        if (id is null || !_slots.TryGetValue(id, out var slot))
            return Reject("unknown-ability");
        if (State is CombatState.Dead or CombatState.Stunned)
            return Reject("actor-unavailable");
        if (_queueCount == _inputs.Length)
            return Reject("fifo-full");
        _inputs[(_queueStart + _queueCount) % _inputs.Length] = new(
            slot, checked(++_nextSequence), Now + _queueWindow + 1L, _inputEpoch);
        _queueCount++;
        return true;
    }

    /// <summary>One integral tick. Expire phases and buffers before consuming prior pending and new inputs.</summary>
    public void AdvanceTick()
    {
        // Headroom keeps all upcoming finite deadlines representable.
        if (Now >= long.MaxValue - AbilityDefinition.Limit - 1L)
            throw new InvalidOperationException("Simulation tick limit reached.");
        Now++;
        if (Now >= _stateDeadline)
        {
            switch (State)
            {
                case CombatState.Windup:
                    Transition(CombatState.Active, _active!.ActiveTicks);
                    break;
                case CombatState.Active:
                    _hitLedger.Clear();
                    Transition(CombatState.Recovery, _active!.RecoveryTicks);
                    break;
                case CombatState.Recovery:
                case CombatState.Stunned:
                    _active = null;
                    Transition(CombatState.Idle, 0);
                    break;
            }
        }

        if (_pending is { } p && (p.Deadline <= Now || p.Epoch != _inputEpoch))
        {
            _pending = null;
            Emit(CombatEventKind.Expired, _abilities[p.Slot].Id);
        }

        if (State == CombatState.Idle)
        {
            if (Now % 6 == 0 && Stamina < MaxStamina)
                Stamina++;
            if (_pending is { } pending)
            {
                _pending = null;
                if (CanStart(pending.Slot))
                    Begin(pending.Slot);
                else
                    Reject("pending-unaffordable-or-cooling:" + _abilities[pending.Slot].Id);
            }
        }

        for (var processed = 0; processed < InputsPerTick && _queueCount > 0; processed++)
        {
            var input = _inputs[_queueStart];
            _queueStart = (_queueStart + 1) % _inputs.Length;
            _queueCount--;
            var id = _abilities[input.Slot].Id;
            if (input.Deadline <= Now || input.Epoch != _inputEpoch)
            {
                Emit(CombatEventKind.Expired, id);
                continue;
            }

            if (State == CombatState.Idle)
            {
                if (CanStart(input.Slot))
                    Begin(input.Slot);
                else
                    Reject("unaffordable-or-cooling:" + id);
                continue;
            }

            // Deferred candidates may become affordable/unlocked; revalidate only on commitment.
            if (State is CombatState.Windup or CombatState.Active or CombatState.Recovery)
            {
                if (_pending is { } existing && (existing.Slot == input.Slot || existing.Sequence >= input.Sequence))
                    continue; // Identical button repeats never renew the pending TTL.
                var kind = _pending.HasValue ? CombatEventKind.Replaced : CombatEventKind.Buffered;
                _pending = new(input.Slot, input.Sequence, Now + _pendingWindow, input.Epoch);
                Emit(kind, id);
            }
        }
    }

    /// <summary>Voluntary cancellation is only legal where the current ability expressly allows it. No refund.</summary>
    public bool TryCancel()
    {
        if (_active is null || !((State == CombatState.Windup && _active.CancelWindup) ||
                                 (State == CombatState.Recovery && _active.CancelRecovery)))
            return false;
        Emit(CombatEventKind.Cancelled, _active.Id);
        InvalidateAction();
        Transition(CombatState.Idle, 0);
        return true;
    }

    public bool TryStun(int ticks)
    {
        AbilityDefinition.Check(ticks, 1, AbilityDefinition.Limit, nameof(ticks));
        if (State == CombatState.Dead || (State is (CombatState.Windup or CombatState.Active) && _active is { ResistStagger: true }))
            return false;
        if (State == CombatState.Stunned && RemainingTicks >= ticks)
            return false; // A shorter stun may not truncate the current one.
        InvalidateAction();
        Transition(CombatState.Stunned, ticks);
        Emit(CombatEventKind.Stagger, "stagger");
        return true;
    }

    /// <summary>Use the captured token while the simulation says it is active and both actors are at the same tick.</summary>
    public HitOutcome TryHit(AttackToken token, Combatant target, int distanceMillimetres)
    {
        ArgumentNullException.ThrowIfNull(target);
        AbilityDefinition.Check(distanceMillimetres, 0, int.MaxValue, nameof(distanceMillimetres));
        if (CurrentAttack != token || _active is not { } ability)
            return HitOutcome.NoActiveAttack;
        if (target.ActorId == ActorId || target.Now != Now || target.State == CombatState.Dead)
            return HitOutcome.WrongTarget;
        if (distanceMillimetres > ability.ReachMillimetres)
            return HitOutcome.OutsideRange;
        var seen = _hitLedger.TryGetValue(target.ActorId, out var record);
        if (seen && (record.Count >= ability.MaxHitsPerTarget ||
                     Now - record.LastTick < Math.Max(1, ability.RehitDelayTicks)))
            return HitOutcome.Duplicate;
        if (!seen && _hitLedger.Count == MaxTargetsPerAction)
            return HitOutcome.LedgerFull;
        if (target.State == CombatState.Active && target._active is { Evade: true })
        {
            // Evading consumes this particular hit opportunity. A configured multi-hit can try again later.
            _hitLedger[target.ActorId] = new(record.Count + 1, Now);
            Emit(CombatEventKind.Blocked, ability.Id, target.ActorId);
            return HitOutcome.Evaded;
        }

        _hitLedger[target.ActorId] = new(record.Count + 1, Now);
        RegisteredHits++;
        Emit(CombatEventKind.Hit, ability.Id, target.ActorId, Math.Min(target.Health, ability.Damage));
        target.ApplyDamage(ability.Damage, ability.StaggerTicks);
        return HitOutcome.Hit;
    }

    /// <summary>Reinitialise for an explicit new match. Keeping the generation increasing rejects pre-reset callbacks.</summary>
    public void Reset()
    {
        InvalidateAction();
        Now = 0;
        Health = MaxHealth;
        Stamina = MaxStamina;
        Array.Clear(_cooldowns);
        State = CombatState.Idle;
        _stateDeadline = 0;
        if (_ownsTrace)
            _trace.Clear();
    }

    private void ApplyDamage(int damage, int staggerTicks)
    {
        Health = Math.Max(0, Health - damage);
        if (Health == 0)
        {
            InvalidateAction();
            Transition(CombatState.Dead, 0);
            Emit(CombatEventKind.Died, "health-zero");
        }
        else if (staggerTicks > 0)
        {
            TryStun(staggerTicks);
        }
    }

    private void Begin(int slot)
    {
        var ability = _abilities[slot];
        Generation = checked(Generation + 1);
        _hitLedger.Clear();
        RegisteredHits = 0;
        Stamina -= ability.Cost;
        _cooldowns[slot] = Now + ability.CooldownTicks;
        _active = ability;
        Transition(CombatState.Windup, ability.WindupTicks);
        Emit(CombatEventKind.Started, ability.Id);
    }

    private void Transition(CombatState next, int duration)
    {
        if (!IsLegalTransition(State, next))
            throw new InvalidOperationException($"Illegal combat transition: {State} to {next}.");
        State = next;
        _stateDeadline = Now + duration;
        Emit(CombatEventKind.StateChanged, next.ToString());
    }

    public static bool IsLegalTransition(CombatState from, CombatState to) => (from, to) switch
    {
        (CombatState.Idle, CombatState.Windup or CombatState.Stunned or CombatState.Dead) => true,
        (CombatState.Windup, CombatState.Active or CombatState.Idle or CombatState.Stunned or CombatState.Dead) => true,
        (CombatState.Active, CombatState.Recovery or CombatState.Stunned or CombatState.Dead) => true,
        (CombatState.Recovery, CombatState.Idle or CombatState.Stunned or CombatState.Dead) => true,
        (CombatState.Stunned, CombatState.Idle or CombatState.Stunned or CombatState.Dead) => true,
        _ => false
    };

    private void InvalidateAction()
    {
        Generation = checked(Generation + 1);
        _inputEpoch = checked(_inputEpoch + 1);
        _active = null;
        _pending = null;
        _queueStart = 0;
        _queueCount = 0;
        _hitLedger.Clear();
        RegisteredHits = 0;
    }

    private bool Reject(string reason)
    {
        Emit(CombatEventKind.Rejected, reason);
        return false;
    }

    private void Emit(CombatEventKind kind, string detail, int? targetId = null, int damage = 0) =>
        _trace.Add(new CombatEvent(Now, ActorId, kind, detail, targetId, damage));

    private readonly record struct QueuedInput(int Slot, long Sequence, long Deadline, long Epoch);
    private readonly record struct PendingInput(int Slot, long Sequence, long Deadline, long Epoch);
    private readonly record struct HitRecord(int Count, long LastTick);
}
