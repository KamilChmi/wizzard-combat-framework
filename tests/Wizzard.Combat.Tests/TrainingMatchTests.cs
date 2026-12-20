using Wizzard.Combat.Core;
using Xunit;

namespace Wizzard.Combat.Tests;

public sealed class TrainingMatchTests
{
    [Fact]
    public void SeedlessReplayMatchesAcrossSingleTicksAndSupportedBatches()
    {
        var single = new TrainingMatch();
        var batched = new TrainingMatch();
        var schedule = new (int Ticks, int Distance, string? Input)[]
        {
            (11, 1500, TrainingAbility.Light), (44, 1970, TrainingAbility.Heavy),
            (17, 1000, TrainingAbility.Evade), (55, 1900, TrainingAbility.Heavy),
            (28, 1400, TrainingAbility.Light), (15, 3500, null)
        };
        foreach (var (ticks, distance, input) in schedule)
        {
            if (input is not null)
                Assert.Equal(single.QueuePlayer(input), batched.QueuePlayer(input));
            for (var i = 0; i < ticks; i++)
                single.Step(distance);
            batched.Advance(ticks, distance);
        }

        Assert.True(single.Opponent.Health < single.Opponent.MaxHealth);
        Assert.Equal(single.Tick, batched.Tick);
        Assert.Equal(single.Player.Health, batched.Player.Health);
        Assert.Equal(single.Opponent.Health, batched.Opponent.Health);
        Assert.Equal(single.Player.Stamina, batched.Player.Stamina);
        Assert.Equal(single.Player.State, batched.Player.State);
        Assert.Equal(single.Player.Generation, batched.Player.Generation);
        Assert.Equal(single.RecentEvents.ToArray(), batched.RecentEvents.ToArray());
    }

    [Fact]
    public void InvalidTimeOrDistanceNeverAdvancesSimulation()
    {
        var match = new TrainingMatch();
        Assert.Throws<ArgumentOutOfRangeException>(() => match.Advance(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.Advance(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.Advance(121, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.Advance(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.Step(-1));
        Assert.Equal(0, match.Tick);
        match.Advance(120, 10_000);
        Assert.Equal(120, match.Tick);
        Assert.Equal(match.Opponent.MaxHealth, match.Opponent.Health);
        Assert.Equal(match.Player.MaxHealth, match.Player.Health);
    }

    [Fact]
    public void TrainingOpponentUsesDistanceCooldownAndRecovery()
    {
        var match = new TrainingMatch();
        var opponent = match.Opponent;
        Assert.Null(TrainingOpponent.Select(opponent, 2051));
        Assert.Equal(TrainingOpponent.Sweep, TrainingOpponent.Select(opponent, 1251));
        Assert.Equal(TrainingOpponent.Jab, TrainingOpponent.Select(opponent, 1250));
        match.Step(1000); // heuristic queues jab for the next tick.
        Assert.Equal(CombatState.Idle, opponent.State);
        match.Step(5000);
        Assert.Equal(TrainingOpponent.Jab, opponent.ActiveAbility);
        Assert.Null(TrainingOpponent.Select(opponent, 1000));
        match.Advance(44, 5000);
        Assert.Equal(CombatState.Idle, opponent.State);
        Assert.False(opponent.CanStart(TrainingOpponent.Jab));
        Assert.Equal(TrainingOpponent.Sweep, TrainingOpponent.Select(opponent, 1000));
    }

    [Fact]
    public void BothActorsUseRealDamagePipelineAndAutoContactsCannotDuplicate()
    {
        var match = new TrainingMatch();
        Assert.True(match.QueuePlayer(TrainingAbility.Light));
        match.Advance(23, 1000);
        Assert.Equal(76, match.Opponent.Health);
        Assert.Equal(91, match.Player.Health);
        Assert.Equal(2, match.RecentEvents.Count(e => e.Kind == CombatEventKind.Hit));
    }

    [Fact]
    public void FirstContactCanInterruptOpponentsAlreadyCommittedWindup()
    {
        var match = new TrainingMatch();
        Assert.True(match.QueuePlayer(TrainingAbility.Heavy));
        match.Advance(19, 1800);
        Assert.Equal(CombatState.Stunned, match.Opponent.State);
        Assert.Equal(59, match.Opponent.Health);
        Assert.Equal(100, match.Player.Health);
        Assert.Contains(match.RecentEvents, e => e.ActorId == 2 && e.Kind == CombatEventKind.Stagger);
    }

    [Fact]
    public void RecentTraceIsBoundedAndResetClearsIt()
    {
        var match = new TrainingMatch();
        for (var index = 0; index < 85; index++)
        {
            match.Step(4000);
            Assert.False(match.QueuePlayer("unregistered"));
        }
        Assert.Equal(64, match.RecentEvents.Count);
        Assert.Equal(22, match.RecentEvents[0].Tick);
        Assert.Equal(85, match.RecentEvents[^1].Tick);
        match.Reset();
        Assert.Empty(match.RecentEvents);
        Assert.Equal(0, match.Tick);
        Assert.Equal(match.Opponent.MaxHealth, match.Opponent.Health);
    }
}
