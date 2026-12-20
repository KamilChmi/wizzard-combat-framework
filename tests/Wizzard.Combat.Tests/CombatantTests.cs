using Wizzard.Combat.Core;
using Xunit;

namespace Wizzard.Combat.Tests;

public sealed class CombatantTests
{
    private static readonly AbilityDefinition Quick = new("quick", 13, 8, 1, 1, 1, 17, 1000, cancelWindup: true);
    private static readonly AbilityDefinition Hard = new("hard", 95, 4, 1, 3, 5, 65, 2000, staggerTicks: 7);
    private static readonly AbilityDefinition Dodge = new("dodge", 15, 5, 1, 3, 2, 0, 0, evade: true);

    [Fact]
    public void AttackTraversesExactHalfOpenBoundaries()
    {
        var actor = Actor();
        Assert.Equal(CombatState.Idle, actor.State);
        Assert.True(actor.QueueAction("quick"));
        Tick(actor); // 1
        Assert.Equal(CombatState.Windup, actor.State);
        Assert.Equal(1, actor.RemainingTicks);
        Assert.Null(actor.CurrentAttack);
        var commitment = Assert.IsType<AttackToken>(actor.CommittedAttack);
        Tick(actor); // 2
        Assert.Equal(CombatState.Active, actor.State);
        Assert.Equal(commitment, actor.CurrentAttack);
        Tick(actor); // 3
        Assert.Equal(CombatState.Recovery, actor.State);
        Assert.Null(actor.CurrentAttack);
        Tick(actor); // 4
        Assert.Equal(CombatState.Idle, actor.State);
        Assert.Null(actor.ActiveAbility);
    }

    [Theory]
    [InlineData(CombatState.Idle, CombatState.Active)]
    [InlineData(CombatState.Windup, CombatState.Recovery)]
    [InlineData(CombatState.Active, CombatState.Windup)]
    [InlineData(CombatState.Recovery, CombatState.Active)]
    [InlineData(CombatState.Dead, CombatState.Idle)]
    public void DirectInvalidTransitionsAreNotLegal(CombatState from, CombatState to) =>
        Assert.False(Combatant.IsLegalTransition(from, to));

    [Fact]
    public void SameTickFifoStartsFirstAndBuffersLatestDistinct()
    {
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("hard"));
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor);
        Assert.Equal("quick", actor.ActiveAbility);
        Assert.Equal("dodge", actor.PendingAbility);
        Assert.Equal(87, actor.Stamina);
        Assert.Equal(new[] { CombatEventKind.Started, CombatEventKind.Buffered, CombatEventKind.Replaced },
            actor.RecentEvents.Where(e => e.Kind != CombatEventKind.StateChanged).Select(e => e.Kind));
        Tick(actor, 3);
        Assert.Equal("dodge", actor.ActiveAbility);
        Assert.Equal(72, actor.Stamina);
    }

    [Fact]
    public void QueueOverflowRejectsNewestWithoutDiscardingAcceptedInputs()
    {
        var actor = Actor(queueCapacity: 2);
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("dodge"));
        Assert.False(actor.QueueAction("hard"));
        Assert.Equal(2, actor.QueuedCount);
        Tick(actor);
        Assert.Equal("quick", actor.ActiveAbility);
        Assert.Equal("dodge", actor.PendingAbility);
    }

    [Fact]
    public void FifoBacklogExpiresAtExactDeadline()
    {
        var actor = Actor(queueWindow: 1);
        for (var index = 0; index < Combatant.InputsPerTick; index++)
            Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("hard"));
        Tick(actor);
        Assert.Equal(1, actor.QueuedCount);
        Tick(actor);
        Assert.Equal(0, actor.QueuedCount);
        Assert.Equal("quick", actor.PendingAbility);
        Assert.Contains(actor.RecentEvents, e => e is { Tick: 2, Kind: CombatEventKind.Expired, Detail: "hard" });
    }

    [Fact]
    public void IdenticalPendingInputDoesNotRefreshItsExpiry()
    {
        var actor = Actor(pendingWindow: 2);
        Assert.True(actor.QueueAction("quick"));
        Tick(actor);
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor); // buffered at 2; expires at 4.
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor); // duplicate must not extend until 5.
        Assert.Equal("dodge", actor.PendingAbility);
        Tick(actor);
        Assert.Null(actor.PendingAbility);
        Assert.Equal(CombatState.Idle, actor.State);
        Assert.Contains(actor.RecentEvents, e => e is { Tick: 4, Kind: CombatEventKind.Expired, Detail: "dodge" });
    }

    [Fact]
    public void PendingPrioritisedOverNewInputAtFirstEligibleTick()
    {
        var actor = Actor(pendingWindow: 3);
        Assert.True(actor.QueueAction("quick"));
        Tick(actor);
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor, 2);
        Assert.True(actor.QueueAction("hard"));
        Tick(actor);
        Assert.Equal("dodge", actor.ActiveAbility);
        Assert.Equal("hard", actor.PendingAbility);
    }

    [Fact]
    public void BufferedUnaffordableActionIsRevalidatedWithoutAChargeOrCooldown()
    {
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("hard"));
        Tick(actor, 4);
        Assert.Equal(CombatState.Idle, actor.State);
        Assert.Equal(87, actor.Stamina);
        Assert.Equal(0, actor.CooldownRemaining("hard"));
        Assert.Contains(actor.RecentEvents, e => e is { Kind: CombatEventKind.Rejected, Detail: "pending-unaffordable-or-cooling:hard" });
    }

    [Fact]
    public void InsufficientResourceAndUnknownAbilityNeverCommit()
    {
        var actor = Actor(maxStamina: 7);
        Assert.False(actor.QueueAction("missing"));
        Assert.True(actor.QueueAction("quick"));
        Tick(actor);
        Assert.Equal(7, actor.Stamina);
        Assert.Equal(0, actor.Generation);
        Assert.Equal(0, actor.CooldownRemaining("quick"));
        Assert.Equal(CombatState.Idle, actor.State);
    }

    [Fact]
    public void CooldownStartsOnceAtCommitAndExpiresAtExactDeadline()
    {
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Assert.Equal(0, actor.CooldownRemaining("quick"));
        Tick(actor);
        Assert.Equal(8, actor.CooldownRemaining("quick"));
        Tick(actor, 7);
        Assert.Equal(1, actor.CooldownRemaining("quick"));
        Assert.False(actor.CanStart("quick"));
        Assert.True(actor.QueueAction("quick"));
        Tick(actor);
        Assert.Equal(8, actor.CooldownRemaining("quick"));
        Assert.Equal(2, actor.Generation);
        Assert.Equal(75, actor.Stamina); // Idle at tick 6 regenerates exactly one.
    }

    [Fact]
    public void RepeatedInputsDuringCooldownDoNotChargeTwice()
    {
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("quick"));
        Tick(actor, 4);
        Assert.Equal(87, actor.Stamina);
        Assert.Single(actor.RecentEvents, e => e.Kind == CombatEventKind.Started);
    }

    [Fact]
    public void CancellationRespectsPolicyAndNeverRefundsCommit()
    {
        var actor = Actor();
        Assert.False(actor.TryCancel());
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor);
        var generation = actor.Generation;
        Assert.True(actor.TryCancel());
        Assert.True(actor.Generation > generation);
        Assert.Null(actor.PendingAbility);
        Assert.Equal(87, actor.Stamina);
        Assert.Equal(8, actor.CooldownRemaining("quick"));
        Assert.True(actor.QueueAction("hard"));
        Tick(actor);
        Assert.Equal(CombatState.Idle, actor.State);
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor);
        Assert.False(actor.TryCancel());
    }

    [Fact]
    public void StunClearsSpeculativeActionsAndRejectsLateTokens()
    {
        var actor = Actor();
        var target = Actor(id: 2);
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor, 2);
        Tick(target, 2);
        var attack = Assert.IsType<AttackToken>(actor.CurrentAttack);
        Assert.True(actor.QueueAction("hard"));
        Assert.True(actor.TryStun(3));
        Assert.False(actor.TryStun(1));
        Assert.False(actor.QueueAction("dodge"));
        Assert.Null(actor.PendingAbility);
        Assert.Equal(0, actor.QueuedCount);
        Assert.Equal(HitOutcome.NoActiveAttack, actor.TryHit(attack, target, 0));
        Tick(actor, 3);
        Assert.Equal(CombatState.Idle, actor.State);
    }

    [Fact]
    public void LethalHitCancelsOldAttackAndCannotBeRevivedByTicks()
    {
        var attacker = Actor();
        var defender = Actor(id: 2, maxHealth: 10);
        Assert.True(attacker.QueueAction("quick"));
        Assert.True(defender.QueueAction("quick"));
        Tick(attacker, 2);
        Tick(defender, 2);
        var dyingToken = Assert.IsType<AttackToken>(defender.CurrentAttack);
        Assert.Equal(HitOutcome.Hit, attacker.TryHit(Assert.IsType<AttackToken>(attacker.CurrentAttack), defender, 1000));
        Assert.Equal(0, defender.Health);
        Assert.Equal(CombatState.Dead, defender.State);
        Assert.Equal(HitOutcome.NoActiveAttack, defender.TryHit(dyingToken, attacker, 200));
        Assert.False(defender.TryStun(5));
        Assert.False(defender.QueueAction("dodge"));
        Tick(defender, 100);
        Assert.Equal(CombatState.Dead, defender.State);
        Assert.Equal(0, defender.Health);
        Assert.Single(defender.RecentEvents, e => e.Kind == CombatEventKind.Died);
    }

    [Fact]
    public void HeavyStaggerUsesTheSameStateTransitionAsManualInterruption()
    {
        var attacker = Actor();
        var defender = Actor(id: 2);
        Assert.True(attacker.QueueAction("hard"));
        Assert.True(defender.QueueAction("quick"));
        Tick(attacker, 2);
        Tick(defender, 2);
        Assert.Equal(HitOutcome.Hit, attacker.TryHit(Assert.IsType<AttackToken>(attacker.CurrentAttack), defender, 2000));
        Assert.Equal(35, defender.Health);
        Assert.Equal(CombatState.Stunned, defender.State);
        Assert.Equal(7, defender.RemainingTicks);
    }

    [Fact]
    public void StaleTokenFromAnotherActionOrResetCannotLand()
    {
        var actor = Actor();
        var target = Actor(id: 2);
        Assert.True(actor.QueueAction("quick"));
        Tick(actor, 2);
        Tick(target, 2);
        var first = Assert.IsType<AttackToken>(actor.CurrentAttack);
        actor.Reset();
        target.Reset();
        Assert.True(actor.QueueAction("quick"));
        Tick(actor, 2);
        Tick(target, 2);
        var second = Assert.IsType<AttackToken>(actor.CurrentAttack);
        Assert.NotEqual(first, second);
        Assert.Equal(HitOutcome.NoActiveAttack, actor.TryHit(first, target, 400));
        Assert.Equal(HitOutcome.Hit, actor.TryHit(second, target, 400));
    }

    [Fact]
    public void HitLedgerRejectsAbaAndKeepsOnlyLegitimateDamage()
    {
        var a = Actor(id: 2);
        var b = Actor(id: 3);
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Tick(actor, 2);
        Tick(a, 2);
        Tick(b, 2);
        var token = Assert.IsType<AttackToken>(actor.CurrentAttack);
        Assert.Equal(HitOutcome.Hit, actor.TryHit(token, a, 300));
        Assert.Equal(HitOutcome.Hit, actor.TryHit(token, b, 300));
        Assert.Equal(HitOutcome.Duplicate, actor.TryHit(token, a, 300));
        Assert.Equal(83, a.Health);
        Assert.Equal(83, b.Health);
        Assert.Equal(2, actor.RegisteredHits);
    }

    [Fact]
    public void MultiHitRequiresDifferentTicksAndEnforcesConfiguredLimit()
    {
        var ability = new AbilityDefinition("pulse", 0, 0, 1, 8, 1, 5, 600, maxHitsPerTarget: 2, rehitDelayTicks: 2);
        var actor = new Combatant(1, [ability]);
        var target = Actor(id: 2);
        Assert.True(actor.QueueAction("pulse"));
        Tick(actor, 2);
        Tick(target, 2);
        var token = Assert.IsType<AttackToken>(actor.CurrentAttack);
        Assert.Equal(HitOutcome.Hit, actor.TryHit(token, target, 100));
        Assert.Equal(HitOutcome.Duplicate, actor.TryHit(token, target, 100));
        Tick(actor, 2);
        Tick(target, 2);
        Assert.Equal(HitOutcome.Hit, actor.TryHit(token, target, 100));
        Tick(actor, 2);
        Tick(target, 2);
        Assert.Equal(HitOutcome.Duplicate, actor.TryHit(token, target, 100));
        Assert.Equal(90, target.Health);
    }

    [Fact]
    public void EvasionConsumesHitOpportunityWithoutDamage()
    {
        var attacker = Actor();
        var defender = Actor(id: 2);
        Assert.True(attacker.QueueAction("quick"));
        Assert.True(defender.QueueAction("dodge"));
        Tick(attacker, 2);
        Tick(defender, 2);
        var token = Assert.IsType<AttackToken>(attacker.CurrentAttack);
        Assert.Equal(HitOutcome.Evaded, attacker.TryHit(token, defender, 250));
        Assert.Equal(HitOutcome.Duplicate, attacker.TryHit(token, defender, 250));
        Assert.Equal(100, defender.Health);
        Assert.Equal(0, attacker.RegisteredHits);
    }

    [Fact]
    public void RangeAndActorTickGuardApplyBeforeHitLedger()
    {
        var actor = Actor();
        var target = Actor(id: 2);
        Assert.True(actor.QueueAction("quick"));
        Tick(actor, 2);
        Tick(target);
        var attack = Assert.IsType<AttackToken>(actor.CurrentAttack);
        Assert.Equal(HitOutcome.WrongTarget, actor.TryHit(attack, target, 300));
        Tick(target);
        Assert.Equal(HitOutcome.OutsideRange, actor.TryHit(attack, target, 1001));
        Assert.Equal(HitOutcome.Hit, actor.TryHit(attack, target, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => actor.TryHit(attack, target, -1));
    }

    [Fact]
    public void HitLedgerHasAnExplicitMaximumAndPreservesEarlierEntries()
    {
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Tick(actor, 2);
        var token = Assert.IsType<AttackToken>(actor.CurrentAttack);
        var targets = Enumerable.Range(2, Combatant.MaxTargetsPerAction + 1).Select(i => Actor(id: i)).ToArray();
        foreach (var target in targets)
            Tick(target, 2);
        foreach (var target in targets[..^1])
            Assert.Equal(HitOutcome.Hit, actor.TryHit(token, target, 300));
        Assert.Equal(HitOutcome.LedgerFull, actor.TryHit(token, targets[^1], 300));
        Assert.Equal(HitOutcome.Duplicate, actor.TryHit(token, targets[0], 300));
    }

    [Fact]
    public void DefinitionsRejectInvalidNumericAndCompositionInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilityDefinition("a", -1, 0, 1, 1, 1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilityDefinition("a", 0, 0, 0, 1, 1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilityDefinition("a", 0, 0, 1, 1, 1, 3, 20, maxHitsPerTarget: 2));
        Assert.Throws<ArgumentException>(() => new AbilityDefinition("a", 0, 0, 1, 1, 1, 3, 0));
        Assert.Throws<ArgumentException>(() => new Combatant(1, [Quick, Quick]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Actor(maxHealth: 0));
    }

    [Fact]
    public void ResetClearsCooldownsAndPendingButInvalidatesPreviousGeneration()
    {
        var actor = Actor();
        Assert.True(actor.QueueAction("quick"));
        Assert.True(actor.QueueAction("dodge"));
        Tick(actor);
        var generation = actor.Generation;
        actor.Reset();
        Assert.Equal(0, actor.Now);
        Assert.True(actor.Generation > generation);
        Assert.Equal(100, actor.Stamina);
        Assert.Equal(0, actor.CooldownRemaining("quick"));
        Assert.Null(actor.PendingAbility);
        Assert.Null(actor.ActiveAbility);
        Assert.Equal(0, actor.QueuedCount);
    }

    private static Combatant Actor(int id = 1, int maxHealth = 100, int maxStamina = 100, int queueCapacity = 8,
        int queueWindow = 8, int pendingWindow = 14) =>
        new(id, [Quick, Hard, Dodge], maxHealth: maxHealth, maxStamina: maxStamina, queueCapacity: queueCapacity,
            queueWindow: queueWindow, pendingWindow: pendingWindow);

    private static void Tick(Combatant actor, int ticks = 1)
    {
        for (var t = 0; t < ticks; t++)
            actor.AdvanceTick();
    }
}
