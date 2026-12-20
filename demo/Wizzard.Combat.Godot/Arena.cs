using Godot;
using Wizzard.Combat.Core;

namespace Wizzard.Combat.GodotDemo;

/// <summary>Physics-frame adapter. Visual/movement data belongs here; action, timing and damage rules belong to Core.</summary>
public partial class Arena : Node2D
{
    internal const float PixelsPerMetre = 114f;
    private const float Speed = 3.25f * PixelsPerMetre / 60f;
    private const float DroneSpeed = 1.65f * PixelsPerMetre / 60f;
    private const string MoveLeft = "training_move_left";
    private const string MoveRight = "training_move_right";
    private const string MoveUp = "training_move_up";
    private const string MoveDown = "training_move_down";
    // The margin keeps cosmetic effects inside the field, including at the edges.
    private static readonly Rect2 MoveBounds = new(124, 294, 603, 243);
    private readonly TrainingMatch _match = new();
    private ArenaView? _view;
    private ArenaSmoke? _smoke;
    private long _playerFlashUntil;
    private long _opponentFlashUntil;

    internal TrainingMatch Match => _match;
    internal Vector2 PlayerPosition { get; private set; }
    internal Vector2 OpponentPosition { get; private set; }
    internal Vector2 PlayerFacing { get; private set; } = Vector2.Right;
    internal bool IsPaused { get; private set; }
    internal bool ShowDebug { get; private set; } = true;
    internal int DistanceMillimetres => Mathf.RoundToInt(PlayerPosition.DistanceTo(OpponentPosition) * 1000f / PixelsPerMetre);
    internal bool IsDamaged(bool player) => _match.Tick < (player ? _playerFlashUntil : _opponentFlashUntil);

    public override void _Ready()
    {
        RegisterMovement(MoveLeft, Key.A, Key.Left);
        RegisterMovement(MoveRight, Key.D, Key.Right);
        RegisterMovement(MoveUp, Key.W, Key.Up);
        RegisterMovement(MoveDown, Key.S, Key.Down);
        _view = new ArenaView(this);
        ResetArena();
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--smoke", StringComparer.Ordinal))
        {
            var captureArgument = args.FirstOrDefault(arg => arg.StartsWith("--capture-dir=", StringComparison.Ordinal));
            _smoke = new ArenaSmoke(this, captureArgument?["--capture-dir=".Length..]);
        }
    }

    private static void RegisterMovement(string name, params Key[] keys)
    {
        if (InputMap.HasAction(name))
            return;
        InputMap.AddAction(name);
        foreach (var key in keys)
        {
            using var inputEvent = new InputEventKey { PhysicalKeycode = key };
            InputMap.ActionAddEvent(name, inputEvent);
        }
    }

    public override void _UnhandledKeyInput(InputEvent inputEvent)
    {
        if (inputEvent is not InputEventKey { Pressed: true, Echo: false } keyEvent)
            return;
        Key key = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;
        switch (key)
        {
            case Key.P:
                IsPaused = !IsPaused;
                break;
            case Key.Tab:
                ShowDebug = !ShowDebug;
                break;
            case Key.R:
                ResetArena();
                break;
            case Key.J when !IsPaused:
                _match.QueuePlayer(TrainingAbility.Light);
                break;
            case Key.K when !IsPaused:
                _match.QueuePlayer(TrainingAbility.Heavy);
                break;
            case Key.Space when !IsPaused:
                _match.QueuePlayer(TrainingAbility.Evade);
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_smoke?.BeforePhysics() == false)
            return;

        if (!IsPaused)
        {
            bool live = _match.Player.State != CombatState.Dead && _match.Opponent.State != CombatState.Dead;
            if (live)
            {
                var direction = Input.GetVector(MoveLeft, MoveRight, MoveUp, MoveDown);
                if (direction.LengthSquared() > 0.01f)
                {
                    if (_match.Player.State == CombatState.Idle)
                        PlayerFacing = direction.Normalized();
                    var scale = MoveScale(_match.Player);
                    PlayerPosition = StepPosition(PlayerPosition, OpponentPosition, direction * Speed * scale);
                }

                const int droneSpacingMm = 820;
                if (DistanceMillimetres > droneSpacingMm)
                {
                    var offset = PlayerPosition - OpponentPosition;
                    OpponentPosition = StepPosition(OpponentPosition, PlayerPosition,
                        offset.Normalized() * DroneSpeed * MoveScale(_match.Opponent));
                }
            }

            var playerHealth = _match.Player.Health;
            var droneHealth = _match.Opponent.Health;
            _match.Step(DistanceMillimetres);
            // Presentation faces the contact. No view orientation participates in the Core hit rule.
            if (_match.Player.State == CombatState.Windup
                && _match.Player.ActiveAbility is not null and not TrainingAbility.Evade)
                PlayerFacing = (OpponentPosition - PlayerPosition).Normalized();
            if (_match.Player.Health < playerHealth)
                _playerFlashUntil = _match.Tick + 10;
            if (_match.Opponent.Health < droneHealth)
                _opponentFlashUntil = _match.Tick + 10;
            QueueRedraw();
        }

        _smoke?.AfterPhysics();
    }

    private static float MoveScale(Combatant actor) => actor.State switch
    {
        CombatState.Idle => 1,
        CombatState.Recovery => 0.30f,
        _ => 0
    };

    private static Vector2 StepPosition(Vector2 position, Vector2 other, Vector2 velocity)
    {
        var candidate = (position + velocity).Clamp(MoveBounds.Position, MoveBounds.End);
        const float spacing = 42f;
        return candidate.DistanceSquaredTo(other) < spacing * spacing
            && candidate.DistanceSquaredTo(other) < position.DistanceSquaredTo(other)
            ? position : candidate;
    }

    private void ResetArena()
    {
        _match.Reset();
        PlayerPosition = new Vector2(284, 435);
        OpponentPosition = new Vector2(567, 435);
        PlayerFacing = Vector2.Right;
        IsPaused = false;
        _playerFlashUntil = 0;
        _opponentFlashUntil = 0;
        QueueRedraw();
    }

    public override void _Draw() => _view?.Draw();
}
