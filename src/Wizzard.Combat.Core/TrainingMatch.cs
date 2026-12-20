namespace Wizzard.Combat.Core;

public static class TrainingAbility
{
    public const string Light = "tap";
    public const string Heavy = "arc";
    public const string Evade = "slip";
}

/// <summary>Example decision rules, not a behaviour tree or a model of world navigation.</summary>
public static class TrainingOpponent
{
    public const string Jab = "probe";
    public const string Sweep = "swing";
    public const int JabReachMillimetres = 1250;
    public const int SweepReachMillimetres = 2050;

    public static string? Select(Combatant actor, int distanceMillimetres)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AbilityDefinition.Check(distanceMillimetres, 0, int.MaxValue, nameof(distanceMillimetres));
        if (distanceMillimetres <= JabReachMillimetres && actor.CanStart(Jab))
            return Jab;
        if (distanceMillimetres <= SweepReachMillimetres && actor.CanStart(Sweep))
            return Sweep;
        return null;
    }
}

/// <summary>Small deterministic harness for geometry adapters. Resolve player contact before opponent contact.</summary>
public sealed class TrainingMatch
{
    private readonly CombatTrace _trace = new();
    public const int MaxBatchTicks = 120;

    public TrainingMatch()
    {
        Player = new Combatant(1,
        [
            new(TrainingAbility.Light, 9, 18, 8, 6, 12, 16, 1610, cancelRecovery: true),
            new(TrainingAbility.Heavy, 24, 49, 18, 8, 20, 33, 2250,
                staggerTicks: 14, cancelWindup: true),
            new(TrainingAbility.Evade, 12, 26, 3, 10, 9, 0, 0, evade: true)
        ], _trace, pendingWindow: 19);
        Opponent = new Combatant(2,
        [
            new(TrainingOpponent.Jab, 8, 71, 16, 5, 23, 9, TrainingOpponent.JabReachMillimetres),
            new(TrainingOpponent.Sweep, 14, 122, 30, 8, 40, 15, TrainingOpponent.SweepReachMillimetres, staggerTicks: 11)
        ], _trace, maxHealth: 92);
    }

    public Combatant Player { get; }
    public Combatant Opponent { get; }
    public long Tick => Player.Now;
    public IReadOnlyList<CombatEvent> RecentEvents => _trace;
    public bool QueuePlayer(string id) => Player.QueueAction(id);

    public void Step(int distanceMillimetres)
    {
        AbilityDefinition.Check(distanceMillimetres, 0, int.MaxValue, nameof(distanceMillimetres));
        if (Player.Now != Opponent.Now)
            throw new InvalidOperationException("In a training match, advance both actors through Step only.");

        Player.AdvanceTick();
        Opponent.AdvanceTick();

        if (Player.CurrentAttack is { } toOpponent)
            Player.TryHit(toOpponent, Opponent, distanceMillimetres);
        if (Opponent.CurrentAttack is { } toPlayer)
            Opponent.TryHit(toPlayer, Player, distanceMillimetres);

        if (Player.State != CombatState.Dead &&
            TrainingOpponent.Select(Opponent, distanceMillimetres) is { } next)
            Opponent.QueueAction(next);
    }

    /// <summary>Repeat identical single ticks. For fluctuating distances, use Step and supply each sample.</summary>
    public void Advance(int ticks, int distanceMillimetres)
    {
        AbilityDefinition.Check(ticks, 1, MaxBatchTicks, nameof(ticks));
        AbilityDefinition.Check(distanceMillimetres, 0, int.MaxValue, nameof(distanceMillimetres));
        for (var index = 0; index < ticks; index++)
            Step(distanceMillimetres);
    }

    public void Reset()
    {
        Player.Reset();
        Opponent.Reset();
        _trace.Clear();
    }
}
