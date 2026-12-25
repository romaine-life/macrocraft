using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the editor hands over when the player asks to try every value of a number.</summary>
public sealed record SweepAsk(Sweep.Spot Spot, string Phrase, float Min, float Max, float Step, string Unit, float Now, Action<float> Use)
{
    /// <summary>For something other than a number in a rule: what the card is called, what one value is, how it is written, and what the result says.</summary>
    public string Title { get; init; } = "Try every value"; public string Each { get; init; } = "value"; public string? Count { get; init; } /* What the first value is called if it means "not at all". It stands by itself on the left. */ public string? Never { get; init; } public Func<float, string>? Say { get; init; } public Func<Sweep, string>? Verdict { get; init; }
}

/// <summary>Plays the fight with every value of one number and draws how well each did. Clicking a value uses it.</summary>
public partial class SweepCard : Control
{
    readonly Sweep _s; readonly SweepAsk _q; readonly Modal _m; readonly Label _say = Ui.Label("", 21, null, true), _count = Ui.Label("", 17, Ui.Dim); readonly bool _goal; bool _over; int _hover = -1, _drawn = -1; readonly Button _use;
    const float L = 64, R = 26, T = 16, B = 46;

    public static void Open(Node host, SweepAsk q, LabFight f, int[] squads, bool goal) => Open(host, q, new Sweep(f, Profile.Tuning, squads, q.Spot, Sweep.Range(q.Min, q.Max, q.Step, q.Now)), goal);
    public static void Open(Node host, SweepAsk q, Sweep s, bool goal)
    {
        var m = new Modal(q.Title, q.Phrase, 1080); var c = new SweepCard(s, q, m, goal); m.Body.AddChild(c); var foot = new HBoxContainer(); foot.AddThemeConstantOverride("separation", 20); m.Body.AddChild(c._say); m.Body.AddChild(foot.With(c._count, c._use)); m.Closed += s.Cancel; m.On(host);
    }
    SweepCard(Sweep s, SweepAsk q, Modal m, bool goal) { (_s, _q, _m, _goal) = (s, q, m, goal); CustomMinimumSize = new(1030, 400); MouseDefaultCursorShape = CursorShape.PointingHand; MouseExited += () => { _hover = -1; QueueRedraw(); }; _say.CustomMinimumSize = new(1030, 60);
        // The way forward, once it is known: the best value, unless the one in use is as good.
        _use = MenuParts.Go(() => Take(_s.Best), 210, 46, () => (Go, "", true, 0), 22); _use.SizeFlagsVertical = SizeFlags.ShrinkCenter; _use.Visible = false; _count.AutowrapMode = TextServer.AutowrapMode.WordSmart; _count.Fill(); _count.CustomMinimumSize = new(0, 50); _count.VerticalAlignment = VerticalAlignment.Center;
    }
    string Go => _s.Values[_s.Best] < 0 && _q.Never != null ? "Leave it out" : $"Use {Say(_s.Values[_s.Best])}";
    /// <summary>What it says while the best and the one in use play again.</summary>
    string Doubt() => $"{(_s.Values[_s.Best] < 0 && _q.Never != null ? "Leaving it out" : Say(_s.Values[_s.Best]))} did better than {(_q.Now < 0 && _q.Never != null ? "leaving it out" : "your " + Say(_q.Now))} so far. Both are playing {_s.More} new starts, to see whether that was luck...";
    void Take(int i) { Sfx.Play("click"); _m.Close(); if (MathF.Abs(_s.Values[i] - _q.Now) > .001f) _q.Use(_s.Values[i]); }
    string Say(float v) => v < 0 && _q.Never != null ? _q.Never : _q.Say?.Invoke(v) ?? NumberChip.Text(v) + _q.Unit; string Verdict() => _q.Verdict?.Invoke(_s) ?? _s.Verdict(_q.Now, Say);
    float First => _q.Never == null ? L : L + 106; float X(float v) => v < 0 && _q.Never != null ? L + 34 : First + (Size.X - First - R) * (_q.Max <= _q.Min ? .5f : (v - _q.Min) / (Math.Max(_q.Max, _s.Values[^1]) - _q.Min)); float Y(float p) => T + (Size.Y - T - B) * (1 - p);

    public override void _Process(double dt)
    {
        if (_s.Done == _drawn && _s.Work.IsCompleted == _over) return; (_drawn, _over) = (_s.Done, _s.Work.IsCompleted); QueueRedraw(); if (_s.Error is { } e) GD.PushError(e.ToString()); bool done = _s.Finished;
        _use.SetMeta("says", Go); _use.Visible = done && !_s.AsGood.Any(i => MathF.Abs(_s.Values[i] - _q.Now) < .001f); _say.Text = done ? Verdict() : _s.MakingSure ? Doubt() : _s.Done < _s.Values.Length * 20 ? "Playing..." : "So far: " + Verdict(); _count.Text = $"{(_q.Count != null ? $"{_s.Played} fights{(done ? "" : " so far")}" : done ? $"{_s.Total} fights" : $"{_s.Done} of {_s.Total} fights")}: {_q.Count ?? $"every {_q.Each} plays the same {_s.Runs} starts"}{(_s.MakingSure ? $". The best and yours play {_s.More} more" : "")}. Shading shows how far luck could move a score. Click a {_q.Each} to use it.";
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
        int n = _s.Values.Length; var pass = Enumerable.Range(0, n).Select(_s.Pass).ToArray(); var on = Enumerable.Range(0, n).Where(i => pass[i].N > 0).ToArray(); var good = _s.Done >= n * 20 && pass.Max(p => p.Rate) > .02f ? _s.AsGood : []; float gap = float.MaxValue; int from = _q.Never == null ? 0 : 1; for (int i = from + 1; i < n; i++) gap = MathF.Min(gap, X(_s.Values[i]) - X(_s.Values[i - 1])); bool crowded = gap < 44; int me = Array.FindIndex(_s.Values, v => MathF.Abs(v - _q.Now) < .001f);
        var line = on.Where(i => i >= from).ToArray(); for (int k = 0; k + 1 < line.Length; k++) { int a = line[k], b = line[k + 1]; float xa = X(_s.Values[a]), xb = X(_s.Values[b]); DrawColoredPolygon([new(xa, Y(pass[a].High)), new(xb, Y(pass[b].High)), new(xb, Y(pass[b].Low) + .5f), new(xa, Y(pass[a].Low) + .5f)], Ui.Accent with { A = .16f }); }
        if (line.Length > 1) { DrawPolyline(line.Select(i => new Vector2(X(_s.Values[i]), Y(_s.Health(i)))).ToArray(), Ui.Mine.Lightened(.25f), 1.5f, true); DrawPolyline(line.Select(i => new Vector2(X(_s.Values[i]), Y(pass[i].Rate))).ToArray(), Ui.Accent, 2.5f, true); }
        for (int i = 0; i < n; i++)
        {
            float x = X(_s.Values[i]); bool now = MathF.Abs(_s.Values[i] - _q.Now) < .001f, hot = i == _hover; if (now) DrawDashedLine(new(x, T), new(x, Y(0)), Colors.White with { A = .6f }, 1.5f, 6); if (hot) DrawLine(new(x, T), new(x, Y(0)), Ui.Accent with { A = .5f }, 1.5f);
            if (pass[i].N > 0) DrawCircle(new(x, Y(pass[i].Rate)), hot ? 8 : 6, good.Contains(i) ? Ui.Good : Ui.Accent, true, -1, true); if (from == 1 && i == 0) DrawLine(new(First - 22, T), new(First - 22, Y(0)), new(1, 1, 1, .12f), 1);
            if (hot || !crowded || i < from || (i - me) % 2 == 0 && (_hover < 0 || Math.Abs(i - _hover) > 1)) Text(Say(_s.Values[i]), new(x, Y(0) + 22), hot ? Ui.Accent : now ? Colors.White : Ui.Dim, 17); if (now) Text("now", new(x, Y(0) + 40), Colors.White, 15);
        }
        // The key sits where the lines are not.
        bool low = on.Length > 0 && on.Average(i => pass[i].Rate) < .5f; float ky = low ? T + 20 : Y(0) - 16; DrawLine(new(Size.X - 330, ky - 5), new(Size.X - 306, ky - 5), Ui.Accent, 3); Text(_goal ? "Goal met" : "Won", new(Size.X - 298, ky), Ui.Text, 16, 0); DrawLine(new(Size.X - 190, ky - 5), new(Size.X - 166, ky - 5), Ui.Mine.Lightened(.25f), 2); Text("Health left", new(Size.X - 158, ky), Ui.Text, 16, 0);
        if (_hover >= 0 && pass[_hover].N > 0) { float x = X(_s.Values[_hover]); string s = $"{Say(_s.Values[_hover])}: {pass[_hover].Rate * 100:0}%, {_s.Health(_hover) * 100:0}% health left"; float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, 17).X + 20; var at = new Vector2(Math.Clamp(x + 14, L, Size.X - w - 8), Math.Clamp(Y(pass[_hover].Rate) - 44, 4, Y(0) - 40)); DrawStyleBox(Ui.Box(Ui.Panel, 0, 5, Ui.Accent), new(at, new(w, 32))); Text(s, at + new Vector2(10, 22), Colors.White, 17, 0); }
    }
}
