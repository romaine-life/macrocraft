using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Everything about the base during a fight: training, putting up buildings, overtime and the build plan. Only present in fights with a base.</summary>
public partial class BasePanel : Control
{
    readonly BattleScreen _b; readonly PanelContainer _planBox = new(); readonly VBoxContainer _plan = new(); readonly Marks _marks; readonly Portraits _faces = new(); BaseCard _card = null!; BaseInfo _info = null!; SeenBar _seen = null!;
    bool _menu, _learning, _open; UnitKind? _placing; Models.Mini? _ghost; Action<V2>? _spot; V2 _at; bool _fits, _danger;
    readonly BuildPlan?[] _plans; int _using; readonly List<(Label L, int I)> _lines = new(); Label _head = null!; string _planFor = "?"; readonly HashSet<int> _placed = new();
    public static BasePanel? Now;
    /// <summary>The buttons on the card: five big ones for what can be made, and the smaller row under them.</summary>
    public List<BaseButton> Cells = new(), Extras = new();
    World W => _b.World; bool Full => W.FullBase; bool Live => !_b.Replaying && !_b.Over; public float Money => W.Minerals[0];
    /// <summary>Whether the base has taken the place of the command card, and of the unit portraits.</summary>
    /// <summary>For the tips above the panels.</summary>
    public IEnumerable<Drawn> Tiles => [_card, _info];
    public bool CardUp { get; private set; } public bool InfoUp { get; private set; }

    /// <summary>With several kinds of building selected, the card starts with the first of these.</summary>
    public static readonly UnitKind[] Order = [UnitKind.Barracks, UnitKind.Workshop, UnitKind.Depot, UnitKind.Tower];

    public BasePanel(BattleScreen b) { _b = b; Now = this; _plans = Profile.PlansFor(b.Sc); _using = Profile.PlanOn(b.Sc); _marks = new Marks(this); }

    public override void _Ready()
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; this.With(_faces, _marks.Full(), _card = new(_b, this, _faces), _info = new(_b, this, _faces), _seen = new(_b, _faces)); _card.Visible = _info.Visible = _seen.Visible = false;
        _planBox.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .95f }, 10, 0, Ui.Line)); _planBox.Position = new(Grid.Edge, 54); _plan.AddThemeConstantOverride("separation", 4); AddChild(_planBox.With(_plan)); Send();
        // Every building answers to one number, so a base can be run without the mouse.
        if (Full) foreach (var u in W.Units) if (u.Team == 0) _placed.Add(u.Id);
    }
    public override void _ExitTree() { if (Now == this) Now = null; }
    static string Cap(string id) => Keys.Map.Cap(id);
    public void Say(string s) => _b.Say(s, 2.6f);
    /// <summary>Goes through the selected kinds of building in the order they are listed, from the lit one.</summary>
    bool NextKind(bool back)
    {
        var kinds = Order.Where(o => Mine().Any(u => u.Kind == o)).ToList(); if (Kind() is not { } now || kinds.Count < 2) return false; _b.Kind = kinds[(kinds.IndexOf(now) + (back ? kinds.Count - 1 : 1)) % kinds.Count]; _learning = false; return true;
    }

    // ------------------------------------------------------------------ plans

    BuildPlan? Using => _using >= 0 && _using < _plans.Length ? _plans[_using] : null;
    void Send()
    {
        if (Using is { } p) W.Issue(new(0, OrderKind.Idle, [], Plan: p.Clone().With(Profile.Available(_b.Sc)), StandingOn: true)); else W.Issue(new(0, OrderKind.Idle, [], StandingOn: false)); _planFor = "?";
    }
    /// <summary>Plans were edited or moved to other keys.</summary>
    public void PlansChanged() { var p = Profile.PlansFor(_b.Sc); for (int i = 0; i < _plans.Length; i++) _plans[i] = p[i]; _using = Profile.PlanOn(_b.Sc); Send(); }
    /// <summary>Starts a plan. The key of the plan that is running stops it.</summary>
    public void Use(int i)
    {
        if (!Live) return; if (i >= 0 && _plans[i] == null) { Say($"No plan on that key. Press {Cap("orders")}, then Change plans."); return; }
        if (i == _using) i = -1; _using = i; Profile.SetPlanOn(_b.Sc, i); Send(); Sfx.Play(i < 0 ? "manual" : "package"); Say(i < 0 ? "Build plan stopped. The base waits for you." : $"Build plan: {_plans[i]!.Name}");
    }
    public void Toggle() { _open = !_open; _planFor = "?"; Sfx.Play("click"); }

    void DrawPlan()
    {
        bool run = W.Bases[0].PlanOn && Using != null; var st = W.Bases[0].States; string id = $"{_open} {_using} {string.Join(',', _plans.Select(p => p?.Name))}";
        if (id != _planFor)
        {
            _planFor = id; _plan.Clear(); _lines.Clear(); 
            _head = Ui.Label("", 16, null, true); _head.CustomMinimumSize = new(_open ? 400 : 260, 0); _head.SizeFlagsVertical = SizeFlags.ShrinkCenter; var top = new HBoxContainer(); top.With(_head.Fill(), Ui.Btn(_open ? $"Hide ({Cap("orders")})" : Cap("orders"), Toggle, 14, "Show the build plan")); _plan.AddChild(top); if (!_open) return;
            var keys = new HFlowContainer(); _plan.AddChild(keys); for (int i = 0; i < 3; i++) { int k = i; if (_plans[i] is not { } p) continue; var b = Ui.Btn($"{Cap("plan" + (i + 1))}  {p.Name}", () => Use(k), 15, i == _using ? "Running. Click or press again to stop it." : "Run this plan instead."); if (i == _using) b.AddThemeColorOverride("font_color", Ui.Accent); keys.AddChild(b); }
            if (Using is { } u) for (int i = 0; i < u.Lines.Count; i++) { var l = Ui.Label("", 15, null, true); l.CustomMinimumSize = new(400, 0); _plan.AddChild(l); _lines.Add((l, i)); }
            _plan.AddChild(Ui.Btn("Change plans", () => PlanScreen.Open(), 16));
        }
        string Line(int i) => Using!.Lines[i].Do switch { PlanAct.Train or PlanAct.Build => RuleText.TypeName(Using.Lines[i].Make), PlanAct.Learn => PlanText.Name(Using.Lines[i].Doctrine).ToLowerInvariant(), _ => "" };
        int now = run ? Array.FindIndex(st, s => s == LineState.Saving) : -1; _head.Text = !run ? "No build plan is running" : now >= 0 && now < Using!.Lines.Count ? $"{Using.Name}: saving for {Line(now)}" : $"{Using!.Name}: under way"; _head.AddThemeColorOverride("font_color", run ? Ui.Text : Ui.Dim);
        // Finished lines step aside so the list shows what is still to come.
        int shown = 0; foreach (var (l, i) in _lines)
        {
            var s = i < st.Length ? st[i] : LineState.NotYet; bool quiet = Using!.Lines[i].Do is PlanAct.SendNew or PlanAct.HideWorkers; l.Visible = s is not (LineState.Done or LineState.Off) && !quiet && shown < 9; if (l.Visible) shown++; else continue;
            l.Text = PlanText.Describe(Using.Lines[i]) + (_b.Started ? $"  ({PlanText.Say(s, Using.Lines[i])})" : ""); l.AddThemeColorOverride("font_color", s == LineState.Saving ? Ui.Accent : s == LineState.Active ? Ui.Good : s == LineState.Full ? Ui.Bad : Ui.Dim);
        }
    }

    /// <summary>Lets the player click a place on the table for a plan to build at.</summary>
    public void PickSpot(UnitKind k, Action<V2> got) { Stop(); _spot = got; _placing = k; MakeGhost(k); Say($"Click where the {k.ToString().ToLowerInvariant()} should go."); }
    /// <summary>What the running plan says about soldiers of these kinds, if anything.</summary>
    public string? JoinLine(UnitKind[] kinds)
    {
        if (!W.Bases[0].PlanOn || Using is not { } p) return null; var l = p.Lines.Where(l => l.On && l.Do == PlanAct.SendNew && kinds.Contains(l.Make)).ToList(); if (l.Count == 0) return null;
        var squads = l.Select(x => x.Squad).Distinct().ToList(); return squads.Count == 1 ? $"The plan puts new soldiers in squad {squads[0]}" : "The plan sorts new soldiers into squads";
    }
    /// <summary>Depots and towers have no use for a package. A barracks hands it to its soldiers.</summary>
    public static bool TakesPackage(Unit u) => u.Kind is not (UnitKind.Depot or UnitKind.Tower);
    public float MineralsNear(Unit depot) { float n = 0; if (W.NodeSize > 0) for (int i = 0; i < W.MineralNodes.Count; i++) if (V2.Distance(W.MineralNodes[i], depot.Pos) < 10) n += W.NodeLeft[i]; return n; }

    // ------------------------------------------------------------------ the card for what is selected

    public List<Unit> Mine() => _b.Sel.Select(W.Get).Where(u => u is { Team: 0 }).Select(u => u!).ToList();
    List<Unit> Of(UnitKind? k) => Mine().Where(u => u.Kind == k).OrderBy(u => u.Id).ToList();
    public UnitKind? Kind()
    {
        var m = Mine(); if (m.Count == 0 || m.Any(u => u.Kind.IsSoldier())) return null; if (_b.Kind is { } k && Order.Contains(k) && m.Any(u => u.Kind == k)) return k;
        foreach (var o in Order) if (m.Any(u => u.Kind == o)) return o; return null;
    }
    int[] Ids() => Of(Kind()).Select(u => u.Id).ToArray();

    void DrawCard()
    {
        var sel = Mine(); var kind = Kind(); bool workers = Full && kind == null && sel.Count > 0 && sel.All(u => u.Kind == UnitKind.Worker), build = Full && (_menu || workers || (_placing != null && _spot == null)); var those = Of(kind);
        bool raw = those.Count > 0 && those.All(u => !u.Ready); if (kind != UnitKind.Workshop || W.Knows(0) != null) _learning = false;
        CardUp = Live && _spot == null && (build || kind != null); InfoUp = Live && kind != null; _card.Visible = CardUp; _info.Visible = InfoUp; Cells = new(); Extras = new(); if (!CardUp) return;
        if (build) foreach (var k in World.Buildings) { int have = W.CountOf(k, 0); Cells.Add(new("", k.ToString(), About(k), () => k == UnitKind.Workshop && !W.Has(UnitKind.Barracks, 0) ? "You need a barracks before a workshop." : Poor(W.T[k].Cost), () => Place(k), k, W.T[k].Cost, On: _placing == k)); }
        else if (raw) { }
        else if (_learning) foreach (var d in Enum.GetValues<Doctrine>()) Cells.Add(new("", PlanText.Name(d), PlanText.Help(d, W.T) + " You can only ever learn one.", () => Poor(W.T.DoctrineCost), () => { W.Issue(new(0, OrderKind.Idle, Ids(), Learn: d)); _learning = false; }, null, W.T.DoctrineCost));
        else if (kind is { } c)
        {
            foreach (var k in W.MadeBy(c))
            {
                int n = those.Sum(u => u.Making.Count(m => m == k)); float share = -1; foreach (var u in those) if (u.Making.Count > 0 && u.Making[0] == k) share = Math.Max(share, 1 - u.MakeLeft / W.T[k].BuildTime);
                Cells.Add(new("", k.ToString(), About(k), () => Poor(W.T[k].Cost) ?? (W.People(0) >= W.Room(0) ? "Your depots can't feed any more. Build another one." : null), () => W.Issue(new(0, OrderKind.Idle, Ids(), Train: k)), k, W.T[k].Cost, n, share));
            }
            if (c == UnitKind.Workshop) Cells.Add(W.Knows(0) is { } known ? new("", PlanText.Name(known), PlanText.Help(known, W.T), () => W.Bases[0].Doctrine == null ? "It's being worked on." : "You already know it. One is all you get.", () => { }) : new("", "Learn", "One lasting improvement for the whole army. You can only ever pick one.", () => null, () => _learning = true));
        }
        if (build && kind == null || _menu || _placing != null) { if (_menu || _placing != null) Extras.Add(new("menu", "Back", "Put it away.", () => null, Stop)); }
        else if (_learning) Extras.Add(new("menu", "Back", "", () => null, Stop));
        else if (Full) Extras.Add(new("build", "Build", "Choose a building, then click where it goes. The nearest free worker puts it up.", () => null, () => { Stop(); _menu = true; }));
        if (kind != null && !build && !_learning)
        {
            if (Full && !raw && W.MadeBy(kind.Value).Length > 0) { float left = those.Max(u => u.OvertimeLeft), rest = those.Min(u => u.OvertimeWait); Extras.Add(new("overtime", left > 0 ? "Overtime!" : "Overtime", (kind == UnitKind.Depot ? $"For {W.T.OvertimeFor:0} seconds, minerals brought here count {W.T.OvertimePay:0.#} times and workers are trained twice as fast." : $"Trains twice as fast for {W.T.OvertimeFor:0} seconds.") + " Then it needs a rest. Only you can order this: no build plan can.", () => rest > 0 ? "It needs a rest first." : null, Overtime, On: left > 0, Share: rest > 0 ? 1 - rest / W.T.OvertimeRest : -1)); }
            Extras.Add(new("cancel", "Cancel", raw ? "Take it down and get most of the money back." : "Takes back the last thing you ordered, for a full refund.", () => those.Any(u => !u.Ready || u.Making.Count > 0 || u.Learning != null) ? null : "Nothing to cancel.", Cancel));
        }
        int idle = Idle().Count; if (idle > 0) Extras.Add(new("idle", $"{idle} idle", "Go to the next worker with nothing to do.", () => null, NextIdle));
    }
    /// <summary>Presses one of the card's buttons, or says why it can't be done.</summary>
    public void Do(BaseButton c) { if (c.Why() is { } no) { Say(no); Sfx.Play("manual", .6f); return; } if (!_b.Started) _b.Begin(); c.Do(); Sfx.Play("click"); }

    string? Poor(float cost) => W.Minerals[0] < cost ? $"Not enough minerals. You need {cost:0}." : null;
    public static float Share(Unit u) => u.Ready ? 1 : 1 - u.BuildLeft / u.S.BuildTime;
    static string About(UnitKind k) => k switch
    {
        UnitKind.Depot => "Workers bring minerals here, and it feeds more people. Lose your last one and you lose.", UnitKind.Barracks => "Trains rifles, brawlers, shieldbearers, runners and medics.", UnitKind.Workshop => "Makes lobbers, kegs, harpooners and jammers, and can learn one lasting improvement. Needs a barracks.", UnitKind.Tower => "Shoots whatever comes close. Good for guarding workers.",
        UnitKind.Worker => "Brings in minerals and puts up buildings.", UnitKind.Rifle => "Shoots from a distance. Reloads slowly if it stands still.", UnitKind.Brawler => "Tough up close. Hits harder when the target is surrounded.", UnitKind.Runner => "Fast. Deadly to anything running away, and to workers.",
        UnitKind.Shieldbearer => "Stops most of the damage from the front.", UnitKind.Lobber => "Lobs shells from far away. Slow and fragile.", UnitKind.Keg => "Rolls into a crowd and blows up.", UnitKind.Harpooner => "Hooks an enemy and drags it over.", UnitKind.Medic => "Mends one friend at a time.", UnitKind.Jammer => "Raises a field that switches off enemy packages.", _ => "",
    };

    void Overtime() { var u = Of(Kind()).Where(x => x.OvertimeWait <= 0 && x.Ready).OrderByDescending(x => x.Making.Count).Select(x => x.Id).Take(1).ToArray(); if (u.Length > 0) { W.Issue(new(0, OrderKind.Idle, u, Overtime: true)); Sfx.Play("package"); } }
    void Cancel() { var u = Of(Kind()).Where(x => !x.Ready || x.Making.Count > 0 || x.Learning != null).OrderByDescending(x => x.Making.Count).Take(1).Select(x => x.Id).ToArray(); if (u.Length > 0) W.Issue(new(0, OrderKind.Idle, u, Cancel: true)); }

    // ------------------------------------------------------------------ placing

    void Place(UnitKind k) { _menu = false; _spot = null; _placing = k; MakeGhost(k); }
    void MakeGhost(UnitKind k) { _ghost?.Root.QueueFree(); _ghost = Models.Build(k, 0, W.T[k].Radius); foreach (var m in new[] { _ghost.Body, _ghost.Arm, _ghost.Base }) m.Transparency = .45f; _b.View.AddChild(_ghost.Root); }
    /// <summary>The fight is over: put everything away.</summary>
    public void Close() => Stop();
    void Stop() { _menu = _learning = false; _placing = null; _spot = null; _ghost?.Root.QueueFree(); _ghost = null; }

    void Aim()
    {
        if (_placing is not { } k || _ghost == null) return; if (!Live) { Stop(); return; } _at = _b.View.Ground(_b.Mouse);
        // A depot slides into the best place beside the minerals when it is nearly there.
        if (k == UnitKind.Depot) foreach (var s in W.BaseSites) if (V2.Distance(s, _at) < 3.5f) _at = s;
        _fits = W.CanPlace(k, 0, _at); _ghost.Root.Position = BattleView.W(_at); _ghost.Body.SetInstanceShaderParameter("flash", _fits ? .12f : -.55f);
    }

    /// <summary>Mouse clicks while placing. Returns whether the click was used.</summary>
    public bool Click(InputEventMouseButton b)
    {
        if (_placing is not { } k || b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return false; if (b.ButtonIndex == MouseButton.Right) { Stop(); return true; } Aim();
        if (!_fits) { Say(k == UnitKind.Depot ? "It doesn't fit there. The rings show good places." : "It doesn't fit there."); Sfx.Play("manual", .6f); return true; }
        if (_spot is { } got) { got(_at); Stop(); Say("The plan will build there."); return true; }
        if (Poor(W.T[k].Cost) is { } no) { Say(no); Sfx.Play("manual", .6f); return true; }
        W.Issue(new(0, OrderKind.Idle, _b.Sel.ToArray(), _at, Build: k)); if (!_b.Started) _b.Begin(); Sfx.Play("order", .6f); if (!b.ShiftPressed) Stop(); return true;
    }

    // ------------------------------------------------------------------ keys

    public bool Press(InputEventKey k)
    {
        if (k.Keycode == Key.Escape) { if (!_menu && !_learning && _placing == null) return false; Stop(); return true; }
        if (Live && Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, KeyWhen.Fight).Id == "kind" && NextKind(k.ShiftPressed)) return true;
        if (Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, KeyWhen.Base).Id is not { } id) return false;
        if (id == "orders") { Toggle(); return true; } if (!Live) return false; if (id.StartsWith("plan")) { Use(id[^1] - '1'); return true; } if (id == "idle") { NextIdle(); return true; }
        if (id == "build" && Full) { bool was = _menu; Stop(); _menu = !was; return true; }
        // Orders can be given faster than the screen is drawn, so the card is brought up to date first.
        DrawCard(); if (!CardUp) return false; int n = id.StartsWith("train") ? id[^1] - '1' : -1; if (n >= 0) { if (n < Cells.Count) Do(Cells[n]); return true; }
        if (Extras.Find(c => c.Key == id) is { } e) { Do(e); return true; } return false;
    }

    int _idle; void NextIdle()
    {
        var idle = Idle(); if (idle.Count == 0) { Say("Every worker is busy."); return; } var u = idle[_idle++ % idle.Count]; _b.Sel.Clear(); _b.Sel.Add(u.Id); _b.Kind = null; _b.LookAt(u.Pos);
    }
    List<Unit> Idle() => W.Units.Where(u => u.Team == 0 && u.IsIdleWorker).ToList();

    public override void _Process(double d)
    {
        Visible = !_b.Replaying; if (_b.Replaying) { Stop(); CardUp = InfoUp = false; return; } Aim(); DrawCard(); DrawPlan(); if (_planBox.Size != _planBox.GetCombinedMinimumSize()) _planBox.ResetSize(); _marks.QueueRedraw(); if (!Full) return;
        // New soldiers join the squad the plan sorted them into, and new buildings join the base's number.
        foreach (var u in W.Units) if (u.Team == 0 && (u.Squad > 0 || u.S.Building && u.Kind != UnitKind.Tower) && _placed.Add(u.Id)) _b.Groups.Add(u.S.Building ? 5 : u.Squad, [u.Id]);
        bool hit = W.UnderAttack(0); if (hit && !_danger && Live && !_b.OnScreen(W.Bases[0].Danger)) { _b.Alert = W.Bases[0].Danger; _b.Say($"Your base is under attack. {Cap("alert")} to look.", 4); Sfx.Play("alert"); } _danger = hit; _seen.Visible = !_b.Over; if (Live) News();
    }

    World? _known; readonly HashSet<int> _up = new(); bool _learned; int _fullAt = -9999, _dull = -1, _dullAt = -9999; readonly HashSet<int> _empty = new();
    /// <summary>Says once when something is finished, when the depots can feed no more, and when a patch runs out.</summary>
    void News()
    {
        // Taking over a replay swaps the whole world, and what was finished long ago is no news.
        bool quiet = !ReferenceEquals(_known, W); _known = W; if (quiet) { _up.Clear(); _empty.Clear(); } string? s = null;
        foreach (var u in W.Units) if (u.Team == 0 && u.S.Building && u.Ready) { if (_up.Add(u.Id)) s = $"{u.S.Name} finished."; if (u.Kind == UnitKind.Depot && MineralsNear(u) < 1 && W.MineralNodes.Any(m => V2.Distance(m, u.Pos) < 10) && _empty.Add(u.Id)) s = "A depot has run out of minerals. Its workers move to the nearest patch."; }
        if (W.Bases[0].Doctrine.HasValue != _learned) { _learned = !_learned; if (W.Bases[0].Doctrine is { } d) s = $"{PlanText.Name(d)} learned. {PlanText.Help(d, W.T)}"; } if (s != null && !quiet) { _b.Say(s, 3.2f); Sfx.Play("mend", 2); return; }
        // Plenty of money, and not one building at work.
        if (Money > 400 && W.People(0) < W.Room(0) && !W.Units.Any(u => u.Team == 0 && (u.Making.Count > 0 || u.Learning != null))) { if (_dull < 0) _dull = W.Tick; if (W.Tick - _dull > 10 * World.Rate && W.Tick - _dullAt > 75 * World.Rate) { _dullAt = W.Tick; _b.Say($"{Money:0} minerals and nobody in training. {Cap("squad5")} picks your base.", 3.5f); Sfx.Play("alert"); } } else _dull = -1;
        if (W.People(0) >= W.Room(0) && Money > 150 && W.Tick - _fullAt > 45 * World.Rate) { _fullAt = W.Tick; _b.Say("Your depots can't feed any more people. Build another one.", 3.5f); Sfx.Play("alert"); }
    }

    /// <summary>What the clock panel says about the base.</summary>
    public static string Summary(BattleScreen b)
    {
        var w = b.World; if (b.Replaying) return $"{b.Now.Minerals:0} minerals"; int idle = w.Units.Count(u => u.Team == 0 && u.IsIdleWorker), workers = w.Units.Count(u => u.Team == 0 && u.Kind == UnitKind.Worker);
        return $"{b.Now.Minerals:0} minerals    {workers} workers" + (idle > 0 ? $", {idle} idle ({Cap("idle")})" : "") + (w.FullBase ? $"    {w.People(0)} of {w.Room(0)} fed" : "");
    }
    /// <summary>What to call a numbered group of buildings.</summary>
    public static string GroupName(List<UnitFrame> us) { var k = us.Select(u => u.Kind).Distinct().ToList(); if (k.Count != 1) return "Base"; string s = us.Count == 1 ? k[0].ToString() : RuleText.TypeNames(k[0]); return char.ToUpperInvariant(s[0]) + s[1..]; }

    /// <summary>Progress bars, rally lines and the outline of a building about to be placed.</summary>
    sealed partial class Marks : Control
    {
        readonly BasePanel _p; public Marks(BasePanel p) { _p = p; ZIndex = -1; MouseFilter = MouseFilterEnum.Ignore; } // Below every panel of the battle display.
        void Ring(V2 at, float r, Color c, float width = 2) { var v = _p._b.View; var pts = new Vector2[33]; for (int i = 0; i <= 32; i++) pts[i] = v.Screen(at + new V2(MathF.Cos(i * MathF.Tau / 32), MathF.Sin(i * MathF.Tau / 32)) * r, .05f); DrawPolyline(pts, c, width, true); }
        public override void _Draw()
        {
            var b = _p._b; var w = _p.W; if (b.Over) return;
            foreach (var u in w.Units)
            {
                if (u.Team != 0 || !u.S.Building) continue; bool sel = b.Sel.Contains(u.Id); float share = !u.Ready ? Share(u) : u.Learning != null ? 1 - u.LearnLeft / w.T.DoctrineTime : u.Making.Count > 0 ? 1 - u.MakeLeft / w.T[u.Making[0]].BuildTime : -1;
                if (share >= 0) { var p = b.View.Screen(u.Pos + new V2(0, u.S.Radius), .1f); DrawRect(new(p.X - 31, p.Y + 3, 62, 8), new(0, 0, 0, .75f)); DrawRect(new(p.X - 30, p.Y + 4, 60 * Math.Clamp(share, 0, 1), 6), !u.Ready ? new("d9b36a") : u.OvertimeLeft > 0 ? Colors.White : Ui.Accent); }
                if (sel && u.Ready && V2.Distance(u.Rally, u.Pos) > 1.5f) { var to = b.View.Screen(u.Rally); DrawDashedLine(b.View.Screen(u.Pos), to, Ui.Good with { A = .5f }, 2, 8); DrawRect(new(to.X - 1, to.Y - 20, 2, 20), Colors.White); DrawColoredPolygon([to + new Vector2(1, -20), to + new Vector2(14, -15), to + new Vector2(1, -10)], Ui.Good); }
            }
            foreach (var plot in w.Bases[0].Plots) Ring(plot.Pos, w.T[plot.Kind].Radius, Ui.Accent with { A = .6f });
            if (_p._open && _p.Using is { } plan) foreach (var l in plan.Lines) if (l.Do == PlanAct.Build && l.Where == Macrocraft.Sim.Place.Spot) Ring(new(l.X, l.Y), w.T[l.Make].Radius, new Color("9fd0ff") with { A = .5f });
            if (_p._placing is not { } k) return; if (k == UnitKind.Depot) foreach (var s in w.BaseSites) if (w.CanPlace(k, 0, s)) Ring(s, 1.9f, Colors.White with { A = .55f }); Ring(_p._at, w.T[k].Radius + .15f, _p._fits ? Ui.Good : Ui.Bad, 3);
        }
    }
}

public partial class BattleScreen
{
    /// <summary>A short line over the squads, for the rest of the battle display to use.</summary>
    public void Say(string s, float secs = 2.2f) => _hud.Say(s, secs);
}
