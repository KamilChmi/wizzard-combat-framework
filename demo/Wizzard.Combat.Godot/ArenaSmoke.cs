using Godot;
using Wizzard.Combat.Core;

namespace Wizzard.Combat.GodotDemo;

/// <summary>Private runtime QA helper. Injects key events through Godot's ordinary input path.</summary>
internal sealed class ArenaSmoke(Arena arena, string? captureDirectory)
{
    private int _frames;
    private int _phase;
    private int _phaseFrame;
    private long _pauseTick;
    private Vector2 _start;
    private bool _finished;
    private int _captureCount;
    private readonly bool _capture = !string.IsNullOrWhiteSpace(captureDirectory)
        && DisplayServer.GetName() != "headless";

    internal bool BeforePhysics()
    {
        if (_finished)
            return false;
        _frames++;
        if (_frames > 660)
            return Fail("Timed out in phase " + _phase.ToString(System.Globalization.CultureInfo.InvariantCulture));

        var match = arena.Match;
        switch (_phase)
        {
            case 0:
                _start = arena.PlayerPosition;
                KeyEvent(Key.D, true);
                Next();
                break;
            case 1 when arena.DistanceMillimetres < 1040:
                KeyEvent(Key.D, false);
                if (arena.PlayerPosition.X <= _start.X + 32)
                    return Fail("The physical movement key did not move the character");
                Tap(Key.J);
                Next();
                break;
            case 2 when HasStarted(TrainingAbility.Light):
                Next();
                break;
            case 3 when match.Player.State == CombatState.Idle:
                Tap(Key.K);
                Next();
                break;
            case 4 when HasStarted(TrainingAbility.Heavy):
                Next();
                break;
            case 5 when match.Player.State == CombatState.Idle:
                if (match.Opponent.Health >= match.Opponent.MaxHealth)
                    return Fail("No actual Core hit reached the training opponent");
                Tap(Key.Space);
                Next();
                break;
            case 6 when HasStarted(TrainingAbility.Evade):
                _pauseTick = match.Tick;
                Tap(Key.P);
                if (!arena.IsPaused)
                    return Fail("Pause key did not pause the demo");
                Next();
                break;
            case 7 when _frames - _phaseFrame >= 10:
                if (match.Tick != _pauseTick)
                    return Fail("Core advanced while paused");
                Tap(Key.P);
                Next();
                break;
            case 8 when _frames - _phaseFrame >= 18:
                if (match.Tick <= _pauseTick)
                    return Fail("Core did not resume");
                Tap(Key.Tab);
                if (arena.ShowDebug)
                    return Fail("Debug overlay toggle failed");
                Tap(Key.Tab);
                Tap(Key.R);
                if (match.Tick != 0 || match.Player.Health != match.Player.MaxHealth
                    || match.Opponent.Health != match.Opponent.MaxHealth
                    || !arena.PlayerPosition.IsEqualApprox(_start)
                    || match.RecentEvents.Any(e => e.Kind == CombatEventKind.Hit))
                    return Fail("Restart did not reset the arena and live Core state");
                GD.Print($"GODOT_SMOKE_OK engine={Engine.GetVersionInfo()["string"]} runtime={System.Environment.Version} checks=movement,light,heavy,evade,hit,pause,resume,debug,restart physics_frames={_frames}");
                if (_capture)
                    GD.Print($"GODOT_CAPTURE_FRAMES={_captureCount}");
                _finished = true;
                arena.GetTree().Quit();
                return false;
        }
        return true;
    }

    internal void AfterPhysics()
    {
        if (!_capture || captureDirectory is null || _frames % 2 != 0)
            return;
        Directory.CreateDirectory(captureDirectory);
        RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw,
            Callable.From(CaptureFrame), (uint)GodotObject.ConnectFlags.OneShot);
    }

    private void CaptureFrame()
    {
        if (captureDirectory is null || _finished)
            return;
        using var image = arena.GetViewport().GetTexture().GetImage();
        if (image.IsEmpty())
            return;
        var result = image.SavePng(Path.Combine(captureDirectory, $"frame-{_captureCount:D4}.png"));
        if (result == Error.Ok)
            _captureCount++;
    }

    private bool HasStarted(string ability) =>
        string.Equals(arena.Match.Player.ActiveAbility, ability, StringComparison.Ordinal);

    private bool Fail(string reason)
    {
        GD.PushError($"GODOT_SMOKE_FAILED {reason}; tick={arena.Match.Tick} player={arena.Match.Player.State} " +
            $"opponent={arena.Match.Opponent.State} distance={arena.DistanceMillimetres}");
        _finished = true;
        arena.GetTree().Quit(1);
        return false;
    }

    private void Next()
    {
        _phase++;
        _phaseFrame = _frames;
    }

    private static void Tap(Key key)
    {
        KeyEvent(key, true);
        KeyEvent(key, false);
    }

    private static void KeyEvent(Key key, bool pressed)
    {
        using var inputEvent = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed };
        Input.ParseInputEvent(inputEvent);
        Input.FlushBufferedEvents();
    }
}
