# Combat Laboratory · Godot adapter

Open `project.godot` with **Godot 4.7.2 .NET**, not the standard build. Install .NET SDK 10.0.405 (the repository pins it), then press **F5** for the project. If only .NET 10 is installed, start the editor from a shell with `DOTNET_ROLL_FORWARD=Major` set for that process; the 4.7.2 editor tools request .NET 8 by default. Build directly from the repository layout, since the demo references the engine-independent Core project.

| Key | Action |
|---|---|
| WASD / arrow keys | Move |
| J | Light |
| K | Heavy |
| Space | Evade |
| P | Pause/resume the simulation clock |
| R | Reset the complete match |
| Tab | Toggle the detailed runtime overlay |

Godot owns input, movement, contact distance and drawing. The adapter quantizes the measured center distance to millimetres and invokes the real Core exactly once per 60 Hz physics callback. Positions are intentionally game-view state, not part of the engine-independent replay. The visual orientation and effects do not affect hit eligibility. Hit range is an integer Core decision; rendered arcs are feedback, not hitboxes. Color-coded arcs show phase and impact feedback. All art is original CanvasItem geometry; the diagnostic overlay uses the engine's bundled fallback font.

## CLI validation

Run from the framework root. Set `GODOT` to the 4.7.2 .NET executable (use its console executable under Windows for logs). If the editor requires .NET 8 and only .NET 10 is installed, set the host roll-forward for this command only.

```bash
dotnet build demo/Wizzard.Combat.Godot/Wizzard.Combat.Godot.csproj --configuration Debug
DOTNET_ROLL_FORWARD=Major "$GODOT" --headless --path demo/Wizzard.Combat.Godot -- --smoke
```

```powershell
dotnet build demo/Wizzard.Combat.Godot/Wizzard.Combat.Godot.csproj --configuration Debug
$env:DOTNET_ROLL_FORWARD = 'Major'
& $env:GODOT --headless --path demo/Wizzard.Combat.Godot -- --smoke
Remove-Item Env:DOTNET_ROLL_FORWARD
```

The smoke scene exercises Godot input events for movement and all three abilities, verifies an actual health change from Core, freezes/resumes the clock, toggles the overlay, and verifies that restart resets the real match. It reports `GODOT_SMOKE_OK` or exits nonzero. A rendered run can add `--capture-dir=ABSOLUTE_DIRECTORY` after `--smoke` to save a sequence of engine framebuffer PNGs. The independent headless run was on Linux. A reviewed owner recording separately shows graphical play on Windows, including combat, restart and encounter completion. It does not establish full manual acceptance, controller compatibility, performance or Windows executable distribution.

For Windows export, install the matching official **4.7.2 .NET export templates**, build the demo and use the provided **Windows Desktop** preset. Disable icon/resource editing in the preset unless Windows resource tooling is installed. A Windows export must be launched on Windows before calling it a verified Windows build.
