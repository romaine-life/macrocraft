using Godot; using Macrocraft.Sim; using System.Diagnostics; using System.Threading.Tasks;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>
/// Shows the same few seconds of the biggest fight in the game at each level of picture quality, in this window and on this PC, and says how fast each ran.
/// Every level is shown twice, there and back, so something else the PC is busy with does not count against one of them alone.
/// </summary>
public partial class SpeedTest : CanvasLayer
{
    /// <summary>What a level managed: frames a second on average, the milliseconds that nine frames in ten took less than, and how long the graphics card worked on one.</summary>
    public readonly record struct Result(float Frames, float Slow, float Card);
    /// <summary>What the last test found, by level, for as long as the game is open.</summary>
    public static Result[]? Found; public static string Fight = "";
    const float Settle = .5f, Look = 1.4f; const int Long = 120; static readonly Detail[] Order = [Detail.Low, Detail.Medium, Detail.High, Detail.High, Detail.Medium, Detail.Low];

    readonly Action _done; readonly SubViewport _port = new() { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false }; BattleView? _view; Task<(Scenario S, List<Frame> F, V2 At)>? _work; List<Frame> _f = new();
    readonly List<float>[] _ms = [new(), new(), new()], _card = [new(), new(), new()]; int _at, _step = -1; float _t; double _acc; long _last; readonly Label _says = Ui.Label("Setting up the biggest fight...", 20); readonly ColorRect _bar = new() { Color = Ui.Accent }; Detail _was; bool _had3D; TextureRect _picture = null!;
    public SpeedTest(Action done) { _done = done; Layer = 90; ProcessMode = ProcessModeEnum.Always; }

    public override void _Ready()
    {
        var back = new ColorRect { Color = Ui.Ink, Theme = Ui.Theme }; AddChild(back.Full()); AddChild(_port); _port.Size = GetWindow().Size; back.AddChild((_picture = new TextureRect { Texture = _port.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false }).Full());
        var card = new PanelContainer(); back.AddChild(card); var v = new VBoxContainer { CustomMinimumSize = new(520, 0) }; _says.HorizontalAlignment = HorizontalAlignment.Center; var line = new Control { CustomMinimumSize = new(0, 4) }; line.AddChild(_bar); _bar.Size = new(0, 4); var stop = Ui.Label("Esc stops the test.", 17, Ui.Dim); stop.HorizontalAlignment = HorizontalAlignment.Center; card.AddChild(v.With(_says, line, stop));
        card.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom); card.GrowHorizontal = Control.GrowDirection.Both; card.GrowVertical = Control.GrowDirection.Begin; card.OffsetTop = card.OffsetBottom = -40;
        // What lies behind is not part of the test. Nothing may hold the frames back either.
        _was = Quality.Now; _had3D = GetTree().Root.Disable3D; GetTree().Root.Disable3D = true; Engine.MaxFps = 0; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); RenderingServer.ViewportSetMeasureRenderTime(_port.GetViewportRid(), true); var t = Profile.Tuning.Clone(); _work = Task.Run(() => Record(t));
    }
    public override void _ExitTree() { GetTree().Root.Disable3D = _had3D; Quality.Use(_was); Options.Apply(); }
    void End() { QueueFree(); _done(); }
    public override void _Input(InputEvent e) { if (e is not (InputEventKey or InputEventMouseButton)) return; GetViewport().SetInputAsHandled(); if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) End(); }

    /// <summary>Plays the fight with the most soldiers in it, each side by its packages, and keeps the four seconds with the most going on.</summary>
    static (Scenario, List<Frame>, V2) Record(Tuning t)
    {
        var s = Campaign.All.Concat(Challenges.All).MaxBy(s => s.Squads.Where(q => q.Kind.IsSoldier()).Sum(q => q.Count))!; var w = s.Build(t, 1, 0, q => q.Team == 0 ? MenuStage.Given(s, q) : q.Package); var all = new List<Frame>();
        for (int i = 0; i < 2400 && w.Winner < 0; i++) { if (i % 45 == 0) MenuStage.Command(w, s); w.Step(); all.Add(Frame.Of(w)); }
        int Busy(Frame f) => f.Units.Length * 2 + f.Events.Length; int n = Math.Min(Long, all.Count), at = 0, sum = all.Take(n).Sum(Busy), best = sum; for (int i = n; i < all.Count; i++) { sum += Busy(all[i]) - Busy(all[i - n]); if (sum > best) (best, at) = (sum, i - n + 1); }
        var part = all.GetRange(at, n); var us = part[n / 2].Units.Where(u => u.Kind.IsSoldier()).ToList(); return (s, part, us.Aggregate(V2.Zero, (a, u) => a + u.Pos) / Math.Max(1, us.Count));
    }

    public override void _Process(double d)
    {
        if (_view == null)
        {
            if (_work is not { IsCompleted: true } done) return; if (done.IsFaulted) { GD.PushError("The speed test could not set up its fight: " + done.Exception); End(); return; }
            var (s, f, at) = done.Result; _f = f; Fight = s.Title; _port.AddChild(_view = new BattleView()); _view.SetUp(s); _view.Focus = new(at.X, at.Y); _view.Zoom = 27; _picture.Visible = true; Next(); return;
        }
        long now = Stopwatch.GetTimestamp(); float ms = (float)Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds; _last = now; _t += ms / 1000; _bar.Size = new((_step + Math.Min(1, _t / (Settle + Look))) / Order.Length * (_bar.GetParent<Control>().Size.X), 4);
        if (_t > Settle) { int q = (int)Order[_step]; _ms[q].Add(ms); _card[q].Add((float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(_port.GetViewportRid())); }
        if (_t > Settle + Look) { Next(); if (_step >= Order.Length) return; }
        _acc += Math.Min(d, .1); while (_acc >= World.Dt) { _acc -= World.Dt; if (++_at >= _f.Count) { _at = 1; _view.Reset(); } _view.Play(_f[_at], false); } _view.Draw(_f[Math.Max(0, _at - 1)], _f[_at], (float)(_acc / World.Dt), (float)Math.Min(d, .1), false);
    }
    void Next()
    {
        _t = 0; _last = Stopwatch.GetTimestamp(); if (++_step < Order.Length) { _at = 0; _acc = 0; _view!.Reset(); Quality.Use(Order[_step]); _says.Text = $"Testing: {Order[_step].ToString().ToLowerInvariant()} quality"; return; }
        Found = Enumerable.Range(0, 3).Select(q => { var ms = _ms[q].Order().ToList(); return ms.Count == 0 ? default : new Result(1000 / ms.Average(), ms[(int)(ms.Count * .9f)], _card[q].Order().ElementAt(_card[q].Count / 2)); }).ToArray();
        if (Main.Auto != null) GD.Print($"auto: speed in \"{Fight}\", {_f.Max(f => f.Units.Length)} units, at {_port.Size.X}x{_port.Size.Y}: " + string.Join("; ", Found.Select((r, q) => $"{(Detail)q} {r.Frames:0} frames a second, 9 in 10 under {r.Slow:0.0} ms, the card {r.Card:0.00} ms ({_ms[q].Count} frames)")));
        _was = Best; Profile.I.Set.Detail = _was; End();
    }
    /// <summary>The best picture that still moves smoothly: nine frames in ten fast enough for 60 a second.</summary>
    static Detail Best => new[] { Detail.High, Detail.Medium }.FirstOrDefault(q => Found![(int)q].Slow is > 0 and < 17.5f, Detail.Low);
}
