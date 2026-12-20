using Godot;
using Wizzard.Combat.Core;

namespace Wizzard.Combat.GodotDemo;

/// <summary>Game state readout only. All geometry is original and drawn with CanvasItem primitives.</summary>
internal sealed class ArenaView(Arena canvas)
{
    private static readonly Color Ink = new("#0a101c");
    private static readonly Color Panel = new("#101a28");
    private static readonly Color Field = new("#0d1724");
    private static readonly Color Border = new("#25364b");
    private static readonly Color Quiet = new("#8499b4");
    private static readonly Color White = new("#edf4ff");
    private static readonly Color Jade = new("#67e4d3");
    private static readonly Color Amber = new("#f9bd74");
    private static readonly Color Rose = new("#fa8495");
    private static readonly Color Ice = new("#a1c5ff");
    private static readonly Color Faint = new("#1b2a3c");
    private static readonly Rect2 Floor = new(35, 205, 781, 421);
    private static readonly Rect2 Telemetry = new(837, 108, 308, 518);

    internal void Draw()
    {
        var match = canvas.Match;
        canvas.DrawRect(new Rect2(0, 0, 1180, 740), Ink);
        Txt(35, 37, "WIZZARD  /  GAMEPLAY ENGINEERING", 14, Jade);
        Txt(35, 81, "Combat Laboratory", 38, White);
        Txt(917, 43, "ENGINE-INDEPENDENT CORE", 13, Quiet);
        Txt(972, 69, "GODOT .NET  /  60 Hz", 16, White);
        canvas.DrawLine(new Vector2(35, 96), new Vector2(1145, 96), Border);

        FighterCard(new Rect2(35, 108, 380, 80), "01   OPERATOR", match.Player, Jade);
        FighterCard(new Rect2(436, 108, 380, 80), "02   TRAINING UNIT", match.Opponent, Amber);

        DrawFloor();
        DrawActor(canvas.PlayerPosition, canvas.PlayerFacing, match.Player, Jade, true);
        DrawActor(canvas.OpponentPosition, (canvas.PlayerPosition - canvas.OpponentPosition).Normalized(), match.Opponent, Amber, false);
        DrawTelemetry();
        DrawKeys();

        if (canvas.IsPaused || match.Player.State == CombatState.Dead || match.Opponent.State == CombatState.Dead)
        {
            var title = canvas.IsPaused ? "SIMULATION PAUSED"
                : match.Opponent.State == CombatState.Dead ? "DRILL COMPLETE" : "OPERATOR DOWN";
            var instruction = canvas.IsPaused ? "[P] Resume   /   [R] Reset" : "[R] Restart drill";
            Fill(new Rect2(Floor.Position, Floor.Size), WithAlpha(Ink, 0.77f));
            var card = new Rect2(232, 353, 391, 119);
            Frame(card);
            Center(427, 405, title, 26, White);
            Center(427, 447, instruction, 16, Jade);
        }
    }

    private void FighterCard(Rect2 rect, string title, Combatant actor, Color accent)
    {
        Frame(rect);
        Txt(rect.Position.X + 13, rect.Position.Y + 23, title, 14, accent);
        Txt(rect.Position.X + 222, rect.Position.Y + 23, actor.State.ToString().ToUpperInvariant(), 14, White);
        Bar(rect.Position.X + 14, rect.Position.Y + 32, 235, 8, actor.Health, actor.MaxHealth, accent);
        Bar(rect.Position.X + 14, rect.Position.Y + 54, 235, 6, actor.Stamina, actor.MaxStamina, Ice);
        Txt(rect.Position.X + 258, rect.Position.Y + 42, $"{actor.Health} / {actor.MaxHealth} HP", 14, White);
        Txt(rect.Position.X + 258, rect.Position.Y + 62, $"{actor.Stamina} / {actor.MaxStamina} EN", 14, Quiet);
    }

    private void DrawFloor()
    {
        Fill(Floor, Field);
        for (var x = 56; x < 812; x += 31)
            canvas.DrawLine(new Vector2(x, 214), new Vector2(x, 619), Faint);
        for (var y = 226; y < 617; y += 31)
            canvas.DrawLine(new Vector2(42, y), new Vector2(809, y), Faint);

        var centre = new Vector2(426, 413);
        canvas.DrawArc(centre, 112, 0, Mathf.Tau, 64, Border, 1, true);
        canvas.DrawArc(centre, 155, 0, Mathf.Tau, 64, Faint, 1, true);
        canvas.DrawLine(centre - new Vector2(13, 0), centre + new Vector2(13, 0), Border, 2, true);
        canvas.DrawLine(centre - new Vector2(0, 13), centre + new Vector2(0, 13), Border, 2, true);
        canvas.DrawRect(Floor, Border, false, 1);
        Fill(new Rect2(47, 215, 187, 25), Ink);
        Txt(57, 234, "01  /  CONTACT DRILL", 13, Quiet);
        Txt(53, 609, "MOVE INTO RANGE · COMMIT · RECOVER", 12, Quiet);
    }

    private void DrawActor(Vector2 center, Vector2 facing, Combatant actor, Color color, bool player)
    {
        facing = facing == Vector2.Zero ? Vector2.Right : facing;
        if (actor.State == CombatState.Dead)
        {
            canvas.DrawCircle(center, 16, Border);
            canvas.DrawLine(center - Vector2.One * 8, center + Vector2.One * 8, Quiet, 2, true);
            return;
        }

        canvas.DrawCircle(center + new Vector2(0, 5), 28, WithAlpha(Ink, 0.9f));
        canvas.DrawCircle(center, 23, WithAlpha(color, 0.17f));
        canvas.DrawArc(center, 23, 0, Mathf.Tau, 48, color, 2, true);
        var side = facing.Orthogonal();
        Vector2[] body = player
            ? [center + facing * 15, center - facing * 8 + side * 11, center - facing * 8 - side * 11]
            : [center + facing * 12, center + side * 10, center - facing * 12, center - side * 10];
        canvas.DrawColoredPolygon(body, color);
        canvas.DrawLine(center + facing * 26, center + facing * 35, color, 2, true);
        var angle = facing.Angle();
        var evade = actor.ActiveAbility == TrainingAbility.Evade;
        switch (actor.State)
        {
            case CombatState.Windup:
                canvas.DrawArc(center, 38, angle - 0.97f, angle + 0.97f, 27, WithAlpha(color, 0.7f), 3, true);
                break;
            case CombatState.Active:
                if (evade)
                    canvas.DrawArc(center, 39, 0, Mathf.Tau, 42, Ice, 4, true);
                else
                {
                    var r = actor.ActiveAbility == TrainingAbility.Heavy ? 87 : 72;
                    canvas.DrawArc(center, r, angle - 0.92f, angle + 0.92f, 30, WithAlpha(color, 0.38f), 12, true);
                    canvas.DrawArc(center, r, angle - 0.92f, angle + 0.92f, 30, color, 3, true);
                }
                break;
            case CombatState.Recovery:
                canvas.DrawArc(center, 32, 0, Mathf.Tau, 34, WithAlpha(color, 0.46f), 1.5f, true);
                break;
            case CombatState.Stunned:
                canvas.DrawArc(center, 32, 0, Mathf.Tau, 34, Rose, 2.5f, true);
                break;
        }

        if (canvas.IsDamaged(player))
        {
            canvas.DrawCircle(center, 20, WithAlpha(Rose, 0.50f));
            canvas.DrawArc(center, 43, 0, Mathf.Tau, 36, Rose, 2, true);
        }

        Center(center.X, center.Y + 47, player ? "OPERATOR" : "UNIT 02", 11, color);
    }

    private void DrawTelemetry()
    {
        Frame(Telemetry);
        Txt(854, 140, "RUNTIME TELEMETRY", 19, White);
        Txt(854, 166, $"TICK  {canvas.Match.Tick:000000}     RANGE  {canvas.DistanceMillimetres} mm", 14, Jade);
        canvas.DrawLine(new Vector2(854, 181), new Vector2(1127, 181), Border);

        if (!canvas.ShowDebug)
        {
            Txt(854, 212, "Debug overlay hidden", 15, Quiet);
            Txt(854, 238, "[Tab] Show state and event trace", 14, Quiet);
            return;
        }

        var p = canvas.Match.Player;
        Txt(854, 207, "PLAYER SNAPSHOT", 13, Quiet);
        Row(234, "STATE", p.State.ToString());
        Row(256, "ABILITY", p.ActiveAbility ?? "none");
        Row(278, "PENDING", p.PendingAbility ?? "none");
        Row(300, "GENERATION", p.Generation.ToString("D"));
        Row(322, "STATE TIMER", $"{p.RemainingTicks} ticks");
        Row(344, "REGISTERED HITS", p.RegisteredHits.ToString("D"));
        Row(366, "HP / STAMINA", $"{p.Health} / {p.Stamina}");
        canvas.DrawLine(new Vector2(854, 382), new Vector2(1127, 382), Border);
        Txt(854, 405, "COOLDOWNS  (TICKS)", 13, Quiet);
        Txt(854, 430, $"J  {p.CooldownRemaining(TrainingAbility.Light),3}      K  {p.CooldownRemaining(TrainingAbility.Heavy),3}      SPACE  {p.CooldownRemaining(TrainingAbility.Evade),3}", 15, Ice);
        canvas.DrawLine(new Vector2(854, 447), new Vector2(1127, 447), Border);
        Txt(854, 470, "RECENT CORE EVENTS", 13, Quiet);

        var events = canvas.Match.RecentEvents;
        var start = Math.Max(0, events.Count - 5);
        for (int i = start; i < events.Count; i++)
        {
            var entry = events[i];
            var y = 494 + (i - start) * 20;
            var kind = entry.Kind.ToString();
            var compactDetail = entry.Detail.Length > 20 ? entry.Detail[..19] + "…" : entry.Detail;
            Txt(854, y, $"{entry.Tick,4}   {(entry.ActorId == 1 ? "P" : "O")}   {kind}", 12, entry.ActorId == 1 ? Jade : Amber);
            Txt(981, y, compactDetail, 11, Quiet);
        }
        Txt(854, 610, "BOUNDED TRACE · [TAB] TOGGLE", 11, Quiet);
    }

    private void DrawKeys()
    {
        KeyCard(35, 229, "WASD / ARROWS", "Move");
        KeyCard(279, 196, "J", "Light attack");
        KeyCard(490, 197, "K", "Heavy attack");
        KeyCard(702, 164, "SPACE", "Evade");
        KeyCard(881, 264, "P / R / TAB", "Pause / Reset / Debug");
        Txt(35, 720, "TRAINING SCENE · SYNTHETIC CONTENT · NO NETWORK STATE", 12, Quiet);
        Txt(1001, 720, "FRAMEWORK  v1.0.0", 12, Quiet);
    }

    private void KeyCard(float x, float width, string binding, string label)
    {
        Frame(new Rect2(x, 643, width, 52));
        Txt(x + 11, 666, binding, 14, Jade);
        Txt(x + 11, 686, label, 13, White);
    }

    private void Row(float y, string name, string value)
    {
        Txt(854, y, name, 12, Quiet);
        Txt(997, y, value, 15, White);
    }

    private void Bar(float x, float y, float width, float height, float value, float max, Color color)
    {
        Fill(new Rect2(x, y, width, height), Border);
        if (max > 0 && value > 0)
            Fill(new Rect2(x, y, width * Mathf.Clamp(value / max, 0, 1), height), color);
    }

    private void Frame(Rect2 rect)
    {
        Fill(rect, Panel);
        canvas.DrawRect(rect, Border, false, 1);
    }

    private void Fill(Rect2 rect, Color color) => canvas.DrawRect(rect, color);
    private void Txt(float x, float y, string text, int size, Color color) =>
        canvas.DrawString(ThemeDB.FallbackFont, new Vector2(x, y), text, HorizontalAlignment.Left, -1, size, color);

    private void Center(float x, float y, string text, int size, Color color)
    {
        var measured = ThemeDB.FallbackFont.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        Txt(x - measured.X / 2, y, text, size, color);
    }

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);
}
