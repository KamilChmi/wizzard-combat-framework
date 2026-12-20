# Architecture contracts

## Responsibilities

Combatant owns one fighter's immutable ability definitions, cooldown slots, input ring, hit ledger, state and resources. TrainingMatch is an example coordinator, not a singleton. It shares a bounded CombatTrace between two actors and establishes contact order explicitly. The console builds a trace from replay files; Godot translates keys and a measured distance into the same inputs.

## States and legal transitions

~~~text
Idle -> Windup -> Active -> Recovery -> Idle
          |                    |
          +-> Idle (opt-in)    +-> Idle (opt-in)

Idle / Windup / Active / Recovery -> Stunned -> Idle
                                       |
                                       +-> Stunned (only if extending)

Idle / Windup / Active / Recovery / Stunned -> Dead
Dead has no ordinary outgoing transition.
Reset explicitly starts a new match and invalidates earlier callbacks.
~~~

A definition can opt into windup/recovery cancellation; the active phase cannot voluntarily cancel. During windup or active, a configured stagger-resistant action can reject a stun but never death. Commit happens once when entering windup. A rejected queued action spends no stamina and activates no cooldown. Cancellation, stun and death do not refund an action that already committed. Stamina regenerates on every sixth simulation tick only while idle. Synthetic ability IDs are tap, arc, and slip (evade).

## Time and input ordering

Use integer ticks at 60 Hz. Step advances exactly one tick; Advance repeats 1–120 ticks at an identical input distance. With a changing distance, pass it once per Step. Do not pass wall-clock deltas; the adapter owns scheduling. No step means no timers advance. Invalid range, duration and batch inputs fail before mutating simulation state. Integer time/range/health APIs cannot encode NaN or infinity; the renderer checks and quantizes physical measurements before calling the model.

Each match step advances both actors, resolves player contact then opponent contact, and queues the opponent's next decision. A player stagger may invalidate the opponent's contact on that tick; simultaneous trades are not promised. Within an actor step: advance the clock, finish expired states, expire the pending action, attempt existing pending if idle, then drain up to four FIFO events in arrival order. Default FIFO capacity is eight; reject newest when full. Raw input at tick T can be consumed at T+1 through T+queueWindow inclusive if the epoch still matches. The busy-state pending slot keeps the newest different action, but identical repeats do not renew its deadline. Pending is valid before its deadline, not at it; consumption rechecks state, stamina and cooldown. Stun/cancel/death/reset clear both buffers. These choices favor predictable timing and bounded latency over accepting every mash.

## Contact contract

Capture CommittedAttack during windup or active; CurrentAttack is available only in the active phase. Carry the original AttackToken(ActorId, Generation) with the contact; never recover the latest token for a late animation callback. A token must still be current; source and target must be on the same tick, distinct, with stable unique positive actor IDs for the lifetime of a match. The adapter supplies the measured range. No hits in windup or recovery; the active phase is half-open. An out-of-range event does not consume a hit opportunity.

The ledger is per active action, capped at 32 target IDs. Without explicit multi-hit configuration, A–B–A produces two accepted contacts and one duplicate. For multi-hit, both per-target count and minimum tick spacing apply. Evade spends that hit opportunity. Health uses bounded integers and clamps to zero, which transitions to Dead and invalidates pending/old contacts. Recovery, invalidation and reset clear the active hit ledger. Generation values survive resets, preventing a pre-reset token from becoming valid again in the same model instance.

## Determinism and cost

Identical starting match state and ordered inputs/distances produce identical event kinds, timing and health/stamina under the same .NET implementation. No time, random source or external engine state is read in Core. The training opponent chooses a close probe when available, otherwise a sweep within range if eligible, otherwise waits. No boss phase, network determinism, lockstep or multithreaded access is claimed.

The FIFO, hit ledger and trace are bounded; cooldowns use array slots, not a per-tick search of all abilities. Storage is allocated on creation. Trace strings and enumeration still allocate; the lab does not claim zero allocations or measured throughput.
