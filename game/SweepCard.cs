using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the editor hands over when the player asks to try every value of a number.</summary>
public sealed record SweepAsk(Sweep.Spot Spot, string Phrase, float Min, float Max, float Step, string Unit, float Now, Action<float> Use);

/// <summary>Plays the fight with every value of one number and draws how well each did. Clicking a value uses it.</summary>
public partial class SweepCard : Control
{
    readonly Sweep _s; readonly SweepAsk _q; readonly Modal _m; readonly Label _say = Ui.Label("", 21, null, true), _count = Ui.Label("", 17, Ui.Dim); readonly bool _goal; int _hover = -1, _drawn = -1; readonly Button _use;
    const float L = 64, R = 26, T = 16, B = 46;

    public static void Open(Node host, SweepAsk q, LabFight f, int[] squads, bool goal)
    {
        var m = new Modal("Try every value", q.Phrase, 1080); var s = new Sweep(f, Profile.Tuning, squads, q.Spot, Sweep.Range(q.Min, q.Max, q.Step, q.Now)); var c = new SweepCard(s, q, m, goal); m.Body.AddChild(c); var foot = new HBoxContainer(); foot.AddThemeConstantOverride("separation", 20); m.Body.AddChild(c._say); m.Body.AddChild(foot.With(c._count, c._use)); m.Closed += s.Cancel; m.On(host);
    }
    SweepCard(Sweep s, SweepAsk q, Modal m, bool goal) { (_s, _q, _m, _goal) = (s, q, m, goal); CustomMinimumSize = new(1030, 400); MouseDefaultCursorShape = CursorShape.PointingHand; MouseExited += () => { _hover = -1; QueueRedraw(); }; _say.CustomMinimumSize = new(1030, 60);
        // The way forward, once it is known: the best value, unless the one in use is as good.
        _use = MenuParts.Go(() => Take(_s.Best), 210, 46, () => ($"Use {Say(_s.Values[_s.Best])}", "", true, 0), 22); _use.SizeFlagsVertical = SizeFlags.ShrinkCenter; _use.Visible = false; _count.AutowrapMode = TextServer.AutowrapMode.WordSmart; _count.Fill(); _count.CustomMinimumSize = new(0, 50); _count.VerticalAlignment = VerticalAlignment.Center;
    }
    void Take(int i) { Sfx.Play("click"); _m.Close(); if (MathF.Abs(_s.Values[i] - _q.Now) > .001f) _q.Use(_s.Values[i]); }
    string Say(float v) => NumberChip.Text(v) + _q.Unit;
    float X(float v) => L + (Size.X - L - R) * (_q.Max <= _q.Min ? .5f : (v - _q.Min) / (Math.Max(_q.Max, _s.Values[^1]) - _q.Min)); float Y(float p) => T + (Size.Y - T - B) * (1 - p);

    public override void _Process(double dt)
    {
        if (_s.Done == _drawn) return; _drawn = _s.Done; QueueRedraw(); if (_s.Error is { } e) GD.PushError(e.ToString()); bool done = _s.Done == _s.Total;
        _use.SetMeta("says", $"Use {Say(_s.Values[_s.Best])}"); _use.Visible = done && !_s.AsGood.Any(i => MathF.Abs(_s.Values[i] - _q.Now) < .001f); _say.Text = done ? _s.Verdict(_q.Now, Say) : _s.Done < _s.Values.Length * 20 ? "Playing..." : "So far: " + _s.Verdict(_q.Now, Say); _count.Text = $"{(done ? "" : $"{_s.Done} of ")}{_s.Total} fights: every value plays the same {_s.Runs} starts. Shading shows how far luck could move a score. Click a value to use it.";
    }
    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouse m) return; int near = Enumerable.Range(0, _s.Values.Length).MinBy(i => MathF.Abs(X(_s.Values[i]) - m.Position.X)); if (near != _hover) { _hover = near; QueueRedraw(); }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { AcceptEvent(); Take(near); }
    }
    public override void _Draw()
    {
        var f = GetThemeDefaultFont(); void Text(string s, Vector2 at, Color c, int size = 16, float align = .5f) => DrawString(f, at - new Vector2(f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X * align, 0), s, HorizontalAlignment.Left, -1, size, c);
        DrawStyleBox(Ui.Box(Ui.Ink, 0, 6), new(0, 0, Size.X, Size.Y)); foreach (float p in new[] { 0, .25f, .5f, .75f, 1 }) { DrawLine(new(L, Y(p)), new(Size.X - R, Y(p)), new(1, 1, 1, p == 0 ? .3f : .1f), 1); Text($"{p * 100:0}%", new(L - 10, Y(p) + 6), Ui.Dim, 16, 1); }
        int n = _s.Values.Length; var pass = Enumerable.Range(0, n).Select(_s.Pass).ToArray(); var on = Enumerable.Range(0, n).Where(i => pass[i].N > 0).ToArray(); var good = _s.Done >= n * 20 ? _s.AsGood : []; float gap = float.MaxValue; for (int i = 1; i < n; i++) gap = MathF.Min(gap, X(_s.Values[i]) - X(_s.Values[i - 1])); bool crowded = gap < 44;
        for (int k = 0; k + 1 < on.Length; k++) { int a = on[k], b = on[k + 1]; float xa = X(_s.Values[a]), xb = X(_s.Values[b]); DrawColoredPolygon([new(xa, Y(pass[a].High)), new(xb, Y(pass[b].High)), new(xb, Y(pass[b].Low) + .5f), new(xa, Y(pass[a].Low) + .5f)], Ui.Accent with { A = .16f }); }
        if (on.Length > 1) { DrawPolyline(on.Select(i => new Vector2(X(_s.Values[i]), Y(_s.Health(i)))).ToArray(), Ui.Mine.Lightened(.25f), 1.5f, true); DrawPolyline(on.Select(i => new Vector2(X(_s.Values[i]), Y(pass[i].Rate))).ToArray(), Ui.Accent, 2.5f, true); }
        for (int i = 0; i < n; i++)
        {
            float x = X(_s.Values[i]); bool now = MathF.Abs(_s.Values[i] - _q.Now) < .001f, hot = i == _hover; if (now) DrawDashedLine(new(x, T), new(x, Y(0)), Colors.White with { A = .6f }, 1.5f, 6); if (hot) DrawLine(new(x, T), new(x, Y(0)), Ui.Accent with { A = .5f }, 1.5f);
            if (pass[i].N > 0) DrawCircle(new(x, Y(pass[i].Rate)), hot ? 8 : 6, good.Contains(i) ? Ui.Good : Ui.Accent, true, -1, true); if (hot || now || !crowded || i % 2 == 0) Text(Say(_s.Values[i]), new(x, Y(0) + 22), hot ? Ui.Accent : now ? Colors.White : Ui.Dim, 17); if (now) Text("now", new(x, Y(0) + 40), Colors.White, 15);
        }
        // The key sits where the lines are not.
        bool low = on.Length > 0 && on.Average(i => pass[i].Rate) < .5f; float ky = low ? T + 20 : Y(0) - 16; DrawLine(new(Size.X - 330, ky - 5), new(Size.X - 306, ky - 5), Ui.Accent, 3); Text(_goal ? "Goal met" : "Won", new(Size.X - 298, ky), Ui.Text, 16, 0); DrawLine(new(Size.X - 190, ky - 5), new(Size.X - 166, ky - 5), Ui.Mine.Lightened(.25f), 2); Text("Health left", new(Size.X - 158, ky), Ui.Text, 16, 0);
        if (_hover >= 0 && pass[_hover].N > 0) { float x = X(_s.Values[_hover]); string s = $"{Say(_s.Values[_hover])}: {pass[_hover].Rate * 100:0}%, {_s.Health(_hover) * 100:0}% health left"; float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, 17).X + 20; var at = new Vector2(Math.Clamp(x + 14, L, Size.X - w - 8), Math.Clamp(Y(pass[_hover].Rate) - 44, 4, Y(0) - 40)); DrawStyleBox(Ui.Box(Ui.Panel, 0, 5, Ui.Accent), new(at, new(w, 32))); Text(s, at + new Vector2(10, 22), Colors.White, 17, 0); }
    }
}
