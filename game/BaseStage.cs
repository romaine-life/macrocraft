using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>The picture on the skirmish page: your base growing by the plan that is chosen, several times as fast as in a game. The enemy only mines, so nothing gets in the way.</summary>
public partial class BaseStage : Node3D
{
    /// <summary>How much faster than in a game, and how long to watch before starting again.</summary>
    const float Speed = 8, Until = 420;
    World _w = null!; BattleView? _view; Frame _a = null!, _b = null!; Node3D? _table; BuildPlan? _plan; Level _level; bool _want; (Level For, Task Work)? _ground; double _acc; int _dealt = -1;
    /// <summary>1 while the table is being changed, 0 once it can be seen.</summary>
    public float Cover { get; private set; } = 1;
    /// <summary>Where the middle of the picture is, measured from the middle of the screen in 1080ths of its height.</summary>
    public Vector2 Middle;
    /// <summary>The clock in the picture, and what the plan is doing with the money.</summary>
    public (string Clock, string Doing) Caption { get; private set; } = ("", "");

    /// <summary>Shows a base run by this plan, or by nobody, on the ground where this kind of enemy is met.</summary>
    public void Show(BuildPlan? plan, Level level) { if (_view != null && _plan?.ToJson() == plan?.ToJson() && _level == level) return; _plan = plan?.Clone(); _level = level; _want = true; }

    void SetUp()
    {
        _want = false; if (_table != null) { RemoveChild(_table); _table.QueueFree(); } var s = Skirmish.Make(_level, Opening.Steady); s.EnemyPlan = new() { Lines = { new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 8 } } };
        _w = s.Build(Profile.Tuning.Clone()); _w.NoFog = true; if (_plan != null) _w.SetPlan(0, _plan.Clone().With(Profile.Available(s))); _acc = 0; _dealt = -1; _a = _b = Frame.Of(_w); AddChild(_table = new Node3D()); _table.AddChild(_view = new BattleView()); _view.SetUp(s); var (at, zoom) = Aim(); _view.Zoom = zoom * 1.1f; _view.Focus = new(at.X, at.Y); Shift(); Tell();
    }

    /// <summary>The ground is made on another thread, so the page is there at once and the picture a moment later. True when it is ready.</summary>
    bool Ground()
    {
        if (_ground is not { } g || g.For != _level) { BattleView.Ready(); var s = Skirmish.Make(_level, Opening.Steady); _ground = g = (_level, Task.Run(() => BattleView.Ready(s))); }
        return g.Work.IsCompleted;
    }

    /// <summary>Where to look and from how far, so that everything built so far fits in the picture.</summary>
    (V2 At, float Zoom) Aim()
    {
        // A depot far from the first would make everything too small, so the picture stays with the first one.
        V2 lo = Skirmish.Home - new V2(8.5f, 8), hi = Skirmish.Home + new V2(6, 7); foreach (var u in _w.Units) if (u.Team == 0 && u.Kind != UnitKind.Worker && V2.Distance(u.Pos, Skirmish.Home) < 24) { lo = V2.Min(lo, u.Pos); hi = V2.Max(hi, u.Pos); }
        var half = (hi - lo) / 2 + new V2(1.5f, 1.5f); return ((lo + hi) / 2, Math.Clamp(MathF.Max(half.X * 3.1f, half.Y * 4), 30, 60));
    }
    /// <summary>Puts the middle of the view in the middle of the picture instead of the middle of the screen.</summary>
    void Shift() { float unit = (GetParent() is Control page ? page.GetGlobalTransformWithCanvas().Scale.X : 1) / _view!.PixelsPerUnit; _view.Cam.HOffset = -Middle.X * unit; _view.Cam.VOffset = Middle.Y * unit; }

    void Tell()
    {
        string doing = "Nothing is built until you order it."; if (_plan != null) { var side = _w.Bases[0]; int i = Array.FindIndex(side.States, s => s == LineState.Saving); doing = i < 0 || i >= side.Plan!.Lines.Count ? "" : side.Plan.Lines[i] is var l && l.Do == PlanAct.Learn ? $"Saving for {PlanText.Name(l.Doctrine).ToLowerInvariant()}" : l.Do is PlanAct.Train or PlanAct.Build ? $"Saving for {RuleText.TypeName(l.Make)}" : ""; }
        int men = _w.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()), workers = _w.CountOf(UnitKind.Worker, 0); if (doing == "") doing = $"{workers} workers, {men} soldiers"; else if (_plan != null) doing = $"{workers} workers, {men} soldiers. {doing}."; Caption = (PlanText.Clock(_w.Time), doing);
    }

    public override void _Process(double d)
    {
        float dt = (float)Math.Min(d, .1); bool change = _want || _view != null && _w.Time > Until; Cover = Mathf.MoveToward(Cover, change ? 1 : 0, dt * (change ? 8 : 3)); if (change && Cover >= 1 && Ground()) SetUp(); if (_view == null) return;
        _acc += dt * Speed; for (int i = 0; _acc >= World.Dt && i < 40; i++) { _acc -= World.Dt; _w.Step(); _a = _b; _b = Frame.Of(_w); _view.Play(_b, false); } if (_w.Tick / 10 != _dealt) { _dealt = _w.Tick / 10; Tell(); }
        var (at, zoom) = Aim(); _view.Zoom = Mathf.Lerp(_view.Zoom, zoom, 1 - MathF.Exp(-dt * 1.2f)); Shift(); _view.Focus = _view.Focus.Lerp(new(at.X, at.Y), 1 - MathF.Exp(-dt * 1.2f)); _view.Draw(_a, _b, (float)(_acc / World.Dt), dt, true);
    }
}
