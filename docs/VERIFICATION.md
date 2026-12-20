# Verification

| Gate | Evidence |
|---|---|
| Core | .NET 10.0.405 on Linux x64; locked restore and Release build with 0 warnings and 0 errors; 33 xUnit cases passed locally. The console demo ran the bundled training replay. |
| Godot | Godot 4.7.2 .NET compiled in Debug and Release. The actual engine ran headlessly on Linux against the same Core: movement, all three abilities, Core damage, pause, resume, debug toggle and reset. |
| Standalone hosted builds | [GitHub Actions](https://github.com/KamilChmi/wizzard-combat-framework/actions/runs/50603436826) passed locked restore, warning-free Release builds and 33/33 xUnit tests on both Windows and Linux. It does not launch Godot. |
| Hosted builds (portfolio baseline) | [GitHub Actions run](https://github.com/KamilChmi/KamilChmi/actions/runs/48812363475): 33 xUnit cases passed on Windows and 33 on Linux, with zero Release build warnings and errors. The jobs cover the engine-independent core, not Godot. |
| Windows gameplay (reviewed owner recording) | A Windows screen recording shows the graphical arena, movement, combat, changing health and stamina, runtime telemetry, defeat, restart and completion. [Approved gameplay clip](https://github.com/KamilChmi/KamilChmi/blob/fc25cf970a194b7c4562ae4e5c5ff0cc6d9e14df/assets/evidence/combat-framework/WIZZARD-Combat-Framework-Windows-LIVE-Gameplay-Only.mp4). The session was observed on video, not independently repeated or tied to a packaged executable hash. |
| Scope still open | Full manual acceptance, graphics performance, wider Windows compatibility and a distributable Godot executable were not verified. No executable is included. |

The tests and engine QA can be repeated from the [setup instructions](../README.md) and [Godot demo instructions](../demo/Wizzard.Combat.Godot/README.md).
