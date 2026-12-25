using Godot; using Macrocraft.Sim; using System.Threading.Tasks;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>The fight in the menu's picture: whichever one is chosen, played by the packages it hands out and nobody's hands, over and over.</summary>
public partial class MenuStage : Node3D
{
    World _w = null!; BattleView _view = null!; Frame _a = null!, _b = null!; Node3D? _table; SpotLight3D _lamp = null!; Scenario? _now, _want; double _acc; float _wait = .02f, _settle = .34f, _over; int _runs, _squad; bool _again;
    (Scenario S, int Squad, Task<World> Work)? _making;

    /// <summary>1 while the table is being changed, 0 once it can be seen.</summary>
    public float Cover { get; private set; } = 1;
    /// <summary>Where the middle of the picture is, measured from the middle of the screen in 1080ths of its height.</summary>
    public Vector2 Middle;
    /// <summary>Soldiers in the picture on each side, and how much of the strength in the picture is ours.</summary>
    public int Ours, Theirs; public float Share = .5f;
    /// <summary>What the player is looking at: a sentence, and a second one about it.</summary>
    public (string Main, string More) Caption { get; private set; } = ("", "");

    /// <summary>For stages that draw something more on the table.</summary>
    protected Scenario? Playing => _now; protected BattleView Table => _view; protected World Fight => _w; protected Frame Moment => _b; protected SpotLight3D Lamp => _lamp;

    /// <summary>Changes the fight. Stepping quickly through several only ever sets the last one.</summary>
    public void Show(Scenario s) { if (_want == s) return; _want = s; if (_now != null) _wait = .14f; }

    // ------------------------------------------------------------------ setting a table

    static List<int> Groups(Scenario s) => s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).Select(q => q.Group).Distinct().Order().ToList();

    /// <summary>Gets a fight ready on another thread, so the menu never stops for it: set up, and played to just before the two sides meet.</summary>
    Task<World> Prepare(Scenario s, int squad, int run, Tuning tuning) { BattleView.Ready(); return Task.Run(() =>
    {
        BattleView.Ready(s);
        var w = Make(s, run, tuning); Lead(w, s, true); for (int i = 0; i < 900 && w.Winner < 0 && Apart(w, squad) > (s.Economy ? 15 : 11.5f); i++) { w.Step(); Lead(w, s, i % 45 == 0); } return w;
    }); }
    /// <summary>The fight itself, before anyone has moved. Called on another thread, and again for every showing.</summary>
    protected virtual World Make(Scenario s, int run, Tuning tuning) { var w = s.Build(tuning, 1, 0, q => q.Team == 0 ? Given(s, q) : q.Package); w.NoFog = true; if (s.Economy) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 16 }])); return w; }
    /// <summary>Whoever gives the orders. Called for every step, and due every second and a half.</summary>
    protected virtual void Lead(World w, Scenario s, bool due) { if (due) Command(w, s); }

    void SetUp(Scenario s, int squad, World w)
    {
        var t = AutoPlay.Clock; if (_table != null) { RemoveChild(_table); _table.QueueFree(); } _runs = s == _now ? _runs + 1 : 1; _now = s; _again = false; _over = 0; _acc = 0; _w = w; _squad = squad; _in.Clear(); AddChild(_table = new Node3D());
        _a = _b = Frame.Of(_w); _table.AddChild(_view = new BattleView()); _view.SetUp(s); _view.Low = 1.7f; /* low enough to see soldiers instead of helmets */ AutoPlay.Cost("the table in the picture", t); Watch(); var (at, zoom) = Aim(); _view.Zoom = zoom * 1.12f; _view.Focus = new(at.X, at.Y); Caption = Words(s); Shift(); // Starts a little far back and closes in.
        // A lamp hangs over whoever is being watched, and the room round it is darker than in a fight.
        foreach (var sun in _view.GetChildren().OfType<DirectionalLight3D>()) sun.LightEnergy *= .58f; _table.AddChild(_lamp = new SpotLight3D { SpotRange = 30, SpotAngle = 33, SpotAngleAttenuation = 1.1f, SpotAttenuation = .35f, LightEnergy = 5.5f, LightColor = new("ffdcae"), RotationDegrees = new(-76, 0, 0), Position = Over(at) }); AutoPlay.Cost("the whole picture", t);
    }
    static Vector3 Over(V2 at) => new(at.X, 14, at.Y + 3.4f);

    /// <summary>What a squad runs here: what the fight hands out, so nothing is given away.</summary>
    internal static Package? Given(Scenario s, Squad q)
    {
        if (q.Kind == UnitKind.Worker || q.Kind == UnitKind.Depot || s.Given.Count == 0) return q.Package; Package? G(string name) => s.Given.Find(p => p.Name == name);
        bool shelled = s.Squads.Any(e => e.Team == 1 && e.Kind == UnitKind.Lobber && MathF.Abs(e.Y - q.Y) < 9 && !s.Economy);
        return q.Kind switch { UnitKind.Brawler => G("Encircle"), UnitKind.Runner => G("Headhunter") ?? G("Shield breaker"), UnitKind.Rifle when shelled => G("Sidestep"), UnitKind.Rifle when s.HasPost(new(q.X, q.Y)) => G("Guard") ?? s.Given[0], UnitKind.Rifle or UnitKind.Barracks => s.Given[0], _ => null } ?? Packages.Usual(q.Kind, false);
    }

    // ------------------------------------------------------------------ playing it

    static IEnumerable<Unit> Army(World w) => w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier());
    static V2 Mean(IReadOnlyCollection<Unit> us) => us.Aggregate(V2.Zero, (a, u) => a + u.Pos) / Math.Max(1, us.Count);
    static float Apart(World w, int squad) { float best = 999; bool any = false; foreach (var u in w.Units) if (u.Team == 0 && u.Tag == squad && u.Kind.IsSoldier()) { any = true; foreach (var e in w.Units) if (e.Team == 1) best = MathF.Min(best, V2.Distance(e.Pos, u.Pos)); } return any ? best : 0; }

    /// <summary>One plain attack order for every squad with nothing to do. The rest is up to its package.</summary>
    internal static void Command(World w, Scenario s)
    {
        foreach (var g in Army(w).GroupBy(u => u.Tag))
        {
            var us = g.ToList(); if (us.Any(u => u.Order.Kind != OrderKind.Idle)) continue; var c = Mean(us); var foes = w.Units.Where(u => u.Team == 1).ToList(); if (w.MindPost(s, us, foes)) continue; var foe = foes.MinBy(u => V2.DistanceSquared(u.Pos, c));
            var to = s.Holds ? s.SpotAt(w.Time) : s.Economy ? (s.Rally ?? c) + new V2(4, 0) : foe?.Pos ?? new(s.Width * .7f, c.Y); if (V2.Distance(to, c) > 2) w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), to));
        }
    }

    // ------------------------------------------------------------------ the camera

    readonly HashSet<int> _in = new(); V2 _mid;
    /// <summary>Decides who is in the picture: the squad being followed, whoever it is up against, and anyone close by. The camera, the bar and the numbers all go by this, so they never disagree.</summary>
    void Watch()
    {
        var us = Army(_w).Where(u => u.Tag == _squad).ToList(); if (us.Count == 0) us = Army(_w).ToList(); var foes = _w.Units.Where(u => u.Team == 1).ToList(); if (us.Count == 0) us = foes; if (us.Count == 0) return; var c = Mean(us);
        var foe = foes.MinBy(u => V2.DistanceSquared(u.Pos, c)); _mid = foe != null && V2.Distance(foe.Pos, c) < 18 ? V2.Lerp(c, Mean(foes.Where(u => V2.Distance(u.Pos, foe.Pos) < 5).ToList()), .42f) : c;
        // Whoever is in stays in a little longer than it takes to get in, so nobody flickers at the edge.
        var had = _in.ToHashSet(); _in.Clear(); Ours = Theirs = 0; float a = 0, b = 0; foreach (var u in _w.Units)
        {
            if (!u.Kind.IsSoldier() || V2.Distance(u.Pos, _mid) > (had.Contains(u.Id) ? 15 : 12)) continue; _in.Add(u.Id); float worth = u.S.Cost * u.HpShare; if (u.Team == 0) { Ours++; a += worth; } else { Theirs++; b += worth; }
        }
        Share = a + b > 0 ? a / (a + b) : .5f;
    }
    /// <summary>Where to look and from how far, so that everyone in the picture fits in it.</summary>
    protected virtual (V2 At, float Zoom) Aim()
    {
        var all = _w.Units.Where(u => _in.Contains(u.Id)).Select(u => u.Pos).ToList(); if (all.Count == 0) return (_mid, 28); if (Theirs == 0) return _now!.Economy ? (_mid - new V2(5, 0), 29) : (_mid + new V2(2, 0), 25);
        V2 lo = all.Aggregate(V2.Min), hi = all.Aggregate(V2.Max), half = (hi - lo) / 2 + new V2(1.2f, 1.3f); return ((lo + hi) / 2, Math.Clamp(MathF.Max(half.X * 3.7f, half.Y * 4.8f), 22, 48));
    }
    /// <summary>Puts the middle of the view in the middle of the picture instead of the middle of the screen.</summary>
    void Shift() { float unit = (GetParent() is Control page ? page.GetGlobalTransformWithCanvas().Scale.X : 1) / _view.PixelsPerUnit; _view.Cam.HOffset = -Middle.X * unit; _view.Cam.VOffset = Middle.Y * unit; }

    protected virtual (string, string) Words(Scenario s)
    {
        var squads = s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).ToList(); var runs = squads.Select(q => Given(s, q)).OfType<Package>().DistinctBy(p => p.Name).ToList(); var kinds = squads.Select(q => q.Kind).Distinct().ToList(); string who = kinds.Count == 1 ? RuleText.TypeNames(kinds[0]) : "squads"; bool later = Profile.ByHand(s);
        int roads = s.Economy ? 1 : squads.Select(q => (int)(q.Y / 15)).Distinct().Count(); string road = roads > 1 && s.Walls.Length > 0 ? $"This is one of {MenuText.Number(roads)} roads." : "";
        if (runs.Count == 0) return ("Nobody is steering.", road); if (runs.Count > 1) return ($"Nobody is steering. Your squads are following packages: {MenuText.List(runs.Select(p => p.Name).ToList())}.", road);
        return ($"Nobody is steering. {(later ? "These" : "Your")} {who} are following a package called {runs[0].Name}.", MenuText.NewPlayer ? "A package is a short list of rules. You get this one after your first try." : later ? "You get it after your first try." : road != "" ? road : runs[0].Note is { Length: > 0 } note ? $"{runs[0].Name}: {char.ToLowerInvariant(note[0])}{note[1..]}" : "");
    }

    public override void _Process(double d)
    {
        float dt = (float)Math.Min(d, .1); _wait -= dt; _settle -= dt; bool change = _want != null && (_want != _now || _again); Cover = Mathf.MoveToward(Cover, change ? 1 : 0, dt * (change ? 9 : 3));
        // On maps with several roads each showing follows a different squad.
        if (change && _wait <= 0 && _making?.S != _want) { var g = Groups(_want!); int run = _want == _now ? _runs : 0, squad = g.Count > 0 ? g[run % g.Count] : 0; _making = (_want!, squad, Prepare(_want!, squad, run, Profile.Tuning.Clone())); }
        if (change && _settle <= 0 && Cover >= 1 && _making is { } m && m.S == _want && m.Work.IsCompleted) { _making = null; SetUp(m.S, m.Squad, m.Work.Result); }
        if (_now == null) return; _acc += dt * .85f; while (_acc >= World.Dt) { _acc -= World.Dt; Lead(_w, _now, _w.Tick % 45 == 0); _w.Step(); _a = _b; _b = Frame.Of(_w); _view.Play(_b, false); Watch(); }
        var (at, zoom) = Aim(); float t = Time.GetTicksMsec() / 1000f; at += new V2(MathF.Sin(t * .21f) * .5f, MathF.Cos(t * .17f) * .3f); _view.Zoom = Mathf.Lerp(_view.Zoom, zoom, 1 - MathF.Exp(-dt * (zoom > _view.Zoom ? 2.4f : .5f))); Shift(); _view.Focus = _view.Focus.Lerp(new(at.X, at.Y), 1 - MathF.Exp(-dt * 1.5f)); _lamp.Position = Over(new(_view.Focus.X, _view.Focus.Y)); _view.Draw(_a, _b, (float)(_acc / World.Dt), dt, true);
        if (_w.Winner >= 0 && (_over += dt) > 2.6f) _again = true;
    }
}
