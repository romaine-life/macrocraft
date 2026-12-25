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
    const float Look = 1.4f; /* Whatever shows up for the first time takes the card longer, so that has to be over first. */ float Settle => _step == 0 ? 1.6f : .5f; const int Long = 120; static readonly Detail[] Order = [Detail.Low, Detail.Medium, Detail.High, Detail.High, Detail.Medium, Detail.Low];

    readonly Action _done; readonly SubViewport _port = new() { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false }; BattleView? _view; Task<(Scenario S, World From, V2 At)>? _work; Scenario _s = null!; World _from = null!, _live = null!; Frame _a = null!, _b = null!;
    readonly List<float>[] _ms = [new(), new(), new()], _card = [new(), new(), new()], _labour = [new(), new(), new()]; double _before; int _step = -1; float _t; double _acc; long _last; readonly Label _says = Ui.Label("Setting up the biggest fight...", 20); readonly ColorRect _bar = new() { Color = Ui.Accent }; Detail _was; bool _had3D; TextureRect _picture = null!;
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

    /// <summary>Plays the fight with the most soldiers in it, each side by its packages, and finds the four seconds with the most going on: how things stood when they began, and where to look.</summary>
    static (Scenario, World, V2) Record(Tuning t)
    {
        var s = Campaign.All.Concat(Challenges.All).MaxBy(s => s.Squads.Where(q => q.Kind.IsSoldier()).Sum(q => q.Count))!; var w = s.Build(t, 1, 0, q => q.Team == 0 ? MenuStage.Given(s, q) : q.Package); var busy = new List<int>(); var stood = new List<World>(); const int every = 30, look = 120;
        for (int i = 0; i < 2400 && w.Winner < 0; i++) { if (i % 45 == 0) MenuStage.Command(w, s); if (i % every == 0) stood.Add(w.Fork(w.Map)); w.Step(); busy.Add((w.Events.Count + w.Shells.Count) * 6 + w.Units.Count); }
        int best = Enumerable.Range(0, stood.Count).MaxBy(k => busy.Skip(k * every).Take(look).Sum()); var from = stood[best]; var then = from.Fork(from.Map); for (int i = 0; i < look / 2 && then.Winner < 0; i++) then.Step();
        var us = then.Units.Where(u => u.Kind.IsSoldier()).ToList(); int Near(Unit u, bool foes) => us.Count(x => (!foes || x.Team != u.Team) && V2.Distance(x.Pos, u.Pos) < 9); return (s, from, us.Count == 0 ? new(s.Width / 2f, s.Height / 2f) : us.MaxBy(u => Math.Min(Near(u, true), 12) * 20 + Near(u, false))!.Pos);
    }

    public override void _Process(double d)
    {
        if (_view == null)
        {
            if (_work is not { IsCompleted: true } done) return; if (done.IsFaulted) { GD.PushError("The speed test could not set up its fight: " + done.Exception); End(); return; }
            (_s, _from, var at) = done.Result; Fight = _s.Title; _port.AddChild(_view = new BattleView()); _view.SetUp(_s); _view.Focus = new(at.X, at.Y); _view.Zoom = 27; _picture.Visible = true; Next(); return;
        }
        long now = Stopwatch.GetTimestamp(); float ms = (float)Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds; _last = now; _t += ms / 1000; _bar.Size = new((_step + Math.Min(1, _t / (Settle + Look))) / Order.Length * (_bar.GetParent<Control>().Size.X), 4);
        if (_t > Settle) { int q = (int)Order[_step]; _ms[q].Add(ms); _card[q].Add((float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(_port.GetViewportRid())); _labour[q].Add((float)(FrameTimes.Work - _before)); }
        _before = FrameTimes.Work;
        if (_t > Settle + Look) { Next(); if (_step >= Order.Length) return; }
        // The fight goes on for real, because working that out is part of what the PC has to do.
        _acc += Math.Min(d, .1); while (_acc >= World.Dt) { _acc -= World.Dt; if (_live.Winner >= 0) break; if (_live.Tick % 45 == 0) MenuStage.Command(_live, _s); _live.Step(); (_a, _b) = (_b, Frame.Of(_live)); _view.Play(_b, false); } _view.Draw(_a, _b, (float)(_acc / World.Dt), (float)Math.Min(d, .1), false);
    }
    void Next()
    {
        _t = 0; _last = Stopwatch.GetTimestamp(); if (++_step < Order.Length) { _acc = 0; _live = _from.Fork(_from.Map); _a = _b = Frame.Of(_live); _view!.Reset(); Quality.Use(Order[_step]); _says.Text = $"Testing: {Order[_step].ToString().ToLowerInvariant()} quality"; return; }
        Found = Enumerable.Range(0, 3).Select(q => { var ms = _ms[q].Order().ToList(); return ms.Count == 0 ? default : new Result(1000 / ms.Average(), ms[(int)(ms.Count * .9f)], _card[q].Order().ElementAt(_card[q].Count / 2)); }).ToArray();
        if (Main.Auto != null) GD.Print($"auto: speed in \"{Fight}\", {_from.Units.Count} units, at {_port.Size.X}x{_port.Size.Y}: " + string.Join("; ", Found.Select((r, q) => $"{(Detail)q} {r.Frames:0} frames a second, 9 in 10 under {r.Slow:0.0} ms, the card {r.Card:0.00} ms, {_card[q].Order().ElementAt(_card[q].Count / 10):0.00} at its best, the processor {_labour[q].Average():0.0} ms ({_ms[q].Count} frames)")));
        _was = Best; Profile.I.Set.Detail = _was; End();
    }
    /// <summary>The best picture that still moves smoothly: nine frames in ten in under 19 milliseconds, which is 60 a second with a little room for a busy moment.</summary>
    static Detail Best => new[] { Detail.High, Detail.Medium }.FirstOrDefault(q => Found![(int)q].Slow is > 0 and < 19, Detail.Low);
}
