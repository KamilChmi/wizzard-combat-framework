using System.Collections;

namespace Wizzard.Combat.Core;

/// <summary>Bounded, allocation-free storage on event insertion. Read on the simulation thread.</summary>
public sealed class CombatTrace : IReadOnlyList<CombatEvent>
{
    private readonly CombatEvent[] _events;
    private int _first;

    public CombatTrace(int capacity = 64)
    {
        AbilityDefinition.Check(capacity, 4, 512, nameof(capacity));
        _events = new CombatEvent[capacity];
    }

    public int Count { get; private set; }

    public CombatEvent this[int index] => index >= 0 && index < Count
        ? _events[(_first + index) % _events.Length]
        : throw new ArgumentOutOfRangeException(nameof(index));

    internal void Add(CombatEvent e)
    {
        if (Count == _events.Length)
        {
            _events[_first] = e;
            _first = (_first + 1) % _events.Length;
        }
        else
        {
            _events[(_first + Count) % _events.Length] = e;
            Count++;
        }
    }

    internal void Clear()
    {
        Array.Clear(_events);
        _first = 0;
        Count = 0;
    }

    public IEnumerator<CombatEvent> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
            yield return this[index];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
