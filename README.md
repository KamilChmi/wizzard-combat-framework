# WIZZARD Combat Framework 1.0.0

[![Windows and Linux CI](https://github.com/KamilChmi/wizzard-combat-framework/actions/workflows/wizzard-combat-framework.yml/badge.svg?branch=main)](https://github.com/KamilChmi/wizzard-combat-framework/actions/runs/50603436826)

Queue an attack during a committed move, then resolve it against timing, range and target state. The same 60 Hz combat model drives a repeatable console replay and an interactive Godot arena.

**[Inspect the core](src/Wizzard.Combat.Core)** · **[Read the timing contract](docs/ARCHITECTURE.md)** · **[Open the xUnit suite](tests/Wizzard.Combat.Tests)** · **[CI results: 33 tests per OS](https://github.com/KamilChmi/wizzard-combat-framework/actions/runs/50603436826)**

I commissioned this standalone sample independently of FORSAKEN. Godot handles input, movement, geometry and presentation; the engine-independent C# core owns combat decisions.

## Quick start

Install [.NET SDK 10.0.405](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). The global.json pins that SDK. From the repository root, build and run the replay without opening Godot:

~~~sh
dotnet restore Wizzard.Combat.Framework.slnx --locked-mode
dotnet build Wizzard.Combat.Framework.slnx -c Release --no-restore -warnaserror
dotnet test Wizzard.Combat.Framework.slnx -c Release --no-build
dotnet run --project src/Wizzard.Combat.Demo -c Release --no-build -- --replay examples/training.replay
~~~

Windows: run **scripts/verify-core.ps1** from PowerShell. Linux: **bash scripts/verify-core.sh**. The core solution deliberately excludes Godot.

## Architecture

~~~text
Player input or opponent rule
             |
       bounded FIFO --> one pending action --> commit eligibility
             |
       fixed-tick combat state machine
             |
       active token + target ID + observed distance
             |
       bounded hit ledger --> damage / evade / stagger / death
             |
       bounded diagnostic trace
~~~

- **Core** has no game-engine or third-party runtime dependency.
- **Console Demo** drives the same model from replay files.
- **Tests** exercise the real .NET model.
- **Godot Demo** handles input, movement, geometry, views and the overlay. It calls Core; it does not calculate substitute damage.

## Windows gameplay

[<img src="https://raw.githubusercontent.com/KamilChmi/KamilChmi/fc25cf970a194b7c4562ae4e5c5ff0cc6d9e14df/assets/evidence/combat-framework/WIZZARD-Combat-Framework-Gameplay.png" alt="Godot Combat Laboratory on Windows: two fighters, health, stamina and live combat telemetry." width="680">](https://github.com/KamilChmi/KamilChmi/blob/fc25cf970a194b7c4562ae4e5c5ff0cc6d9e14df/assets/evidence/combat-framework/WIZZARD-Combat-Framework-Gameplay.png)

**[Open the gameplay video (20 s)](https://github.com/KamilChmi/KamilChmi/blob/fc25cf970a194b7c4562ae4e5c5ff0cc6d9e14df/assets/evidence/combat-framework/WIZZARD-Combat-Framework-Windows-LIVE-Gameplay-Only.mp4)** · [Victory frame](https://github.com/KamilChmi/KamilChmi/blob/fc25cf970a194b7c4562ae4e5c5ff0cc6d9e14df/assets/evidence/combat-framework/WIZZARD-Combat-Framework-Victory.png)

An owner-recorded run shows movement, combat and state telemetry, followed by defeat, restart and victory. The clip starts inside the game and has no audio.

## Inspect the API

~~~csharp
using Wizzard.Combat.Core;

var match = new TrainingMatch();
match.QueuePlayer(TrainingAbility.Light); // Accepted into FIFO, not yet committed.
match.Step(1_500);                        // Start at tick 1 (distance in millimetres).
match.Advance(8, 1_500);                  // Arrive at the first active tick.
Console.WriteLine($"{match.Player.State}: target HP {match.Opponent.Health}");
foreach (var entry in match.RecentEvents)
    Console.WriteLine($"{entry.Tick} {entry.ActorId}: {entry.Kind} {entry.Detail}");
~~~

A separate geometry adapter can supply callback contacts using a previously captured AttackToken. The included training adapter checks distance itself each tick. See [the full contracts](docs/ARCHITECTURE.md).

## Play the Godot lab

Install [Godot 4.7.2 **.NET**](https://godotengine.org/download/archive/4.7.2-stable/), import **demo/Wizzard.Combat.Godot/project.godot**, and run the project. Move with WASD or arrows, use **J** light, **K** heavy, **Space** evade, **P** pause, **R** restart, **Tab** debug. [Engine smoke and export instructions](demo/Wizzard.Combat.Godot/README.md).

## Verification and scope

[Standalone Windows and Linux CI](https://github.com/KamilChmi/wizzard-combat-framework/actions/runs/50603436826) passed locked restore, a warning-free Release build and all 33 xUnit tests on each OS. CI covers the core, not the Godot editor or a distributable game. The Godot demo also passed a separate Linux engine smoke test in headless mode. The reviewed owner recording shows Windows graphical gameplay: movement, combat and telemetry, followed by defeat, restart and victory. These observations cover that session, not a fully tested Windows build or distributable executable.

[Architecture and timing](docs/ARCHITECTURE.md) · [Diagnostics](docs/DEBUGGING.md) · [Verification of this package](docs/VERIFICATION.md) · [Provenance](docs/PROVENANCE.md)

No network replication, rollback, animation authoring, navigation, full game or anti-cheat. The deterministic contract applies to the integral combat inputs, not rendering or Godot's floating-point movement. The opponent is a distance/cooldown heuristic.
