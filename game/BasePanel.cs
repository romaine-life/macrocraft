using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Everything about the base during a fight: training, putting up buildings, overtime and the build plan. Only present in fights with a base.</summary>
public partial class BasePanel : Control
{
    readonly BattleScreen _b; readonly PanelContainer _planBox = new(); readonly VBoxContainer _plan = new(); readonly Marks _marks; readonly Portraits _faces = new(); BaseCard _card = null!; BaseInfo _info = null!; SeenBar _seen = null!;
    bool _menu, _learning, _open; UnitKind? _placing; Models.Mini? _ghost; Action<V2>? _spot; V2 _at; bool _fits, _danger;
    readonly BuildPlan?[] _plans; int _using; readonly List<(Label L, int I)> _lines = new(); Label _head = null!; string _planFor = "?"; readonly Dictionary<int, int> _placed = new(); // Who has been given a squad, and when.
    public static BasePanel? Now;
    /// <summary>The buttons on the card: five big ones for what can be made, and the smaller row under them.</summary>
    public List<BaseButton> Cells = new(), Extras = new();
    /// <summary>The building in the player's hand, looking for its place.</summary>
    public UnitKind? Placing => _placing;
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
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; _purse = new(this); this.With(_faces, _marks.Full(), _purse.Full(), _card = new(_b, this, _faces), _info = new(_b, this, _faces), _seen = new(_b, _faces)); _card.Visible = _info.Visible = _seen.Visible = false;
        _planBox.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .95f }, 10, 0, Ui.Line)); _planBox.Position = new(Grid.Edge, 54); _plan.AddThemeConstantOverride("separation", 4); AddChild(_planBox.With(_plan)); Send();
        // Every building answers to one number, so a base can be run without the mouse.
        if (Full) foreach (var u in W.Units) if (u.Team == 0) _placed[u.Id] = 0;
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

    /// <summary>The plan that runs the base, or null when the player does.</summary>
    public BuildPlan? Using => _using >= 0 && _using < _plans.Length ? _plans[_using] : null;
    void Send()
    {
        Command c = Using is { } p ? new(0, OrderKind.Idle, [], Plan: Profile.Ready(p, _b.Sc), StandingOn: true) : new(0, OrderKind.Idle, [], StandingOn: false); if (_b.Started) _b.Give(c); else W.Issue(c); _planFor = "?";
    }
    /// <summary>Plans were edited or moved to other keys.</summary>
    public void PlansChanged() { var p = Profile.PlansFor(_b.Sc); for (int i = 0; i < _plans.Length; i++) _plans[i] = p[i]; if (!_b.Started) _using = Profile.PlanOn(_b.Sc); Send(); }
    /// <summary>Starts a plan, or with -1 hands the base to the player. The key of the plan that is running never stops it.</summary>
    public void Use(int i)
    {
        if (!Live || _b.Waits()) return; var (runs, what) = PlanKeys.Press(Using == null ? -1 : _using, i, i >= 0 && _plans[i] != null); string name = runs < 0 ? "" : _plans[runs]!.Name;
        if (what == PlanPress.NothingThere) { Say($"No plan on that key. Press {Cap("orders")}, then Change plans."); return; }
        if (what is PlanPress.AlreadyRuns or PlanPress.NoneRuns) { Say(what == PlanPress.AlreadyRuns ? $"{name} is already running. {Cap("byhand")} stops it." : "No plan is running. The base is yours."); Sfx.Play("click"); return; }
        // What is stopped or swapped in the middle of a game is for that game only. The next one starts as it was set up.
        if (!_b.Started || (runs >= 0 && !Full)) Profile.SetPlanOn(_b.Sc, runs); _last = Math.Max(runs, _using); _using = runs; Send(); Sfx.Play(runs < 0 ? "manual" : "package"); Say(runs < 0 ? "Plan stopped. The base is yours." : $"The plan \"{name}\" runs your base now.");
    }
    /// <summary>The plan to offer when none is running: the one that ran last, or the first there is.</summary>
    int Offer => _last >= 0 && _last < _plans.Length && _plans[_last] != null ? _last : Array.FindIndex(_plans, p => p != null); int _last = -1;
    string? StartsPlan => Offer is >= 0 and var i ? $"{Cap("plan" + (i + 1))} starts the plan \"{_plans[i]!.Name}\"." : null;
    /// <summary>What the running plan is holding its money for, or nothing.</summary>
    string? SavingFor
    {
        get
        {
            if (!W.Bases[0].PlanOn || Using is not { } p) return null; int i = Array.FindIndex(W.Bases[0].States, s => s == LineState.Saving); if (i < 0 || i >= p.Lines.Count) return null;
            return p.Lines[i].Do switch { PlanAct.Train or PlanAct.Build => RuleText.TypeName(p.Lines[i].Make), PlanAct.Learn => PlanText.Name(p.Lines[i].Doctrine).ToLowerInvariant(), _ => null };
        }
    }
    public void Toggle() { _open = !_open; _planFor = "?"; Sfx.Play("click"); }

    void DrawPlan()
    {
        bool run = W.Bases[0].PlanOn && Using != null; var st = W.Bases[0].States; string id = $"{_open} {_using} {string.Join(',', _plans.Select(p => p?.Name))} {Keys.Map.Print}";
        if (id != _planFor)
        {
            _planFor = id; _plan.Clear(); _lines.Clear(); 
            _head = Ui.Label("", 16, null, true); _head.CustomMinimumSize = new(_open ? 400 : 260, 0); _head.SizeFlagsVertical = SizeFlags.ShrinkCenter; var top = new HBoxContainer(); top.With(_head.Fill(), Ui.Btn(_open ? $"Hide ({Cap("orders")})" : Cap("orders"), Toggle, 14, "Show the build plan")); _plan.AddChild(top); if (!_open) return;
            var keys = new HFlowContainer(); _plan.AddChild(keys); for (int i = 0; i < 3; i++) { int k = i; if (_plans[i] is not { } p) continue; var b = Ui.Btn($"{Cap("plan" + (i + 1))}  {p.Name}", () => Use(k), 15, i == _using ? "This one is running." : "Let this plan run the base."); if (i == _using) b.AddThemeColorOverride("font_color", Ui.Accent); keys.AddChild(b); }
            var hand = Ui.Btn($"{Cap("byhand")}  By hand", () => Use(-1), 15, "Stop the plan and run the base yourself."); if (Using == null) hand.AddThemeColorOverride("font_color", Ui.Accent); keys.AddChild(hand);
            if (Using is { } u) for (int i = 0; i < u.Lines.Count; i++) { var l = Ui.Label("", 15, null, true); l.CustomMinimumSize = new(400, 0); _plan.AddChild(l); _lines.Add((l, i)); }
            _plan.AddChild(Ui.Btn("Change plans", () => PlanScreen.Open(), 16));
        }
        _head.Text = !run ? $"Base by hand. {StartsPlan}" : SavingFor is { } what ? $"{Using!.Name}: saving for {what}" : $"{Using!.Name}: under way"; _head.AddThemeColorOverride("font_color", run ? Ui.Text : Lazy != Slack.None ? Ui.Accent : Ui.Dim);
        // Finished lines step aside so the list shows what is still to come.
        int shown = 0; bool fresh = st.All(x => x == LineState.Off); /* not read for the first time yet */ foreach (var (l, i) in _lines)
        {
            var s = i < st.Length ? st[i] : LineState.NotYet; if (fresh && Using!.Lines[i].On) s = LineState.Waiting; bool quiet = Using!.Lines[i].Do is PlanAct.SendNew or PlanAct.HideWorkers; l.Visible = s is not (LineState.Done or LineState.Off) && !quiet && shown < 9; if (l.Visible) shown++; else continue;
            l.Text = PlanText.Describe(Using.Lines[i]) + (_b.Started ? $"  ({PlanText.Say(s, Using.Lines[i])})" : ""); l.AddThemeColorOverride("font_color", s == LineState.Saving ? Ui.Accent : s == LineState.Active ? Ui.Good : s == LineState.Full ? Ui.Bad : Ui.Dim);
        }
    }

    /// <summary>Lets the player click a place on the table for a plan to build at.</summary>
    public void PickSpot(UnitKind k, Action<V2> got) { Stop(); Hold(k); _spot = got; Say($"Click where the {k.ToString().ToLowerInvariant()} should go."); }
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
        else if (_learning) foreach (var d in Enum.GetValues<Doctrine>()) Cells.Add(new("", PlanText.Name(d), PlanText.Help(d, W.T) + " You can only ever learn one.", () => Poor(W.T.DoctrineCost), () => { Give(new(0, OrderKind.Idle, Ids(), Learn: d)); _learning = false; }, null, W.T.DoctrineCost));
        else if (kind is { } c)
        {
            foreach (var k in W.MadeBy(c))
            {
                int n = those.Sum(u => u.Making.Count(m => m == k)); float share = -1; foreach (var u in those) if (u.Making.Count > 0 && u.Making[0] == k) share = Math.Max(share, 1 - u.MakeLeft / W.T[k].BuildTime);
                Cells.Add(new("", k.ToString(), About(k), () => Poor(W.T[k].Cost) ?? (W.People(0) >= W.Room(0) ? "Your depots can't feed any more. Build another one." : null), () => Give(new(0, OrderKind.Idle, Ids(), Train: k)), k, W.T[k].Cost, n, share));
            }
            if (c == UnitKind.Workshop) Cells.Add(W.Knows(0) is { } known ? new("", PlanText.Name(known), PlanText.Help(known, W.T), () => W.Bases[0].Doctrine == null ? "It's being worked on." : "You already know it. One is all you get.", () => { }) : new("", "Learn", "One lasting improvement for the whole army. You can only ever pick one.", () => null, () => _learning = true));
        }
        if (build && kind == null || _menu || _placing != null) { if (_menu || _placing != null) Extras.Add(new("menu", "Back", "Put it away.", () => null, Stop)); }
        else if (_learning) Extras.Add(new("menu", "Back", "", () => null, Stop));
        else if (Full) Extras.Add(new("build", "Build", "Choose a building, then click where it goes. The nearest free worker puts it up, and more hands finish it sooner. Hold Shift to place several.", () => null, () => { Stop(); _menu = true; }));
        if (kind != null && !build && !_learning)
        {
            if (Full && !raw && W.MadeBy(kind.Value).Length > 0) { float left = those.Max(u => u.OvertimeLeft), rest = those.Min(u => u.OvertimeWait); Extras.Add(new("overtime", left > 0 ? "Overtime!" : "Overtime", (kind == UnitKind.Depot ? $"For {W.T.OvertimeFor:0} seconds, minerals brought here count {W.T.OvertimePay:0.#} times and workers are trained twice as fast." : $"Trains twice as fast for {W.T.OvertimeFor:0} seconds.") + " Then it needs a rest. Only you can order this: no build plan can.", () => rest > 0 ? "It needs a rest first." : null, Overtime, On: left > 0, Share: rest > 0 ? 1 - rest / W.T.OvertimeRest : -1)); }
            Extras.Add(new("cancel", "Cancel", raw ? "Take it down and get most of the money back." : "Takes back the last thing you ordered, for a full refund.", () => those.Any(u => Undoes(u, raw)) ? null : "Nothing to cancel.", Cancel));
        }
        int idle = Idle().Count; if (idle > 0) Extras.Add(new("idle", $"{idle} idle", "Go to the next worker with nothing to do.", () => null, NextIdle));
    }
    void No(string why) { Say(why); Sfx.Play("manual", .6f); }
    /// <summary>Presses one of the card's buttons, or says why it can't be done.</summary>
    public void Do(BaseButton c) { if (c.Key != "idle" && _b.Waits()) return; if (c.Why() is { } no) { No(no); return; } c.Do(); Sfx.Play("click"); }
    /// <summary>An order to the base starts the fight, as any other does. Turning to another page of the card is none.</summary>
    void Give(Command c) { if (!_b.Started) _b.Begin(); _b.Give(c); }

    string? Poor(float cost) => W.Minerals[0] < cost ? $"Not enough minerals. You need {cost:0}." : null;
    public static float Share(Unit u) => u.Ready ? 1 : 1 - u.BuildLeft / u.S.BuildTime;
    public static string About(UnitKind k) => k switch
    {
        UnitKind.Depot => "Workers bring minerals here, and it feeds more people. Lose your last one and you lose.", UnitKind.Barracks => "Trains rifles, brawlers, shieldbearers, runners and medics.", UnitKind.Workshop => "Makes lobbers, kegs, harpooners and jammers, and can learn one lasting improvement. Needs a barracks.", UnitKind.Tower => "Shoots whatever comes close. Good for guarding workers. Can't go up close to an enemy's depot.",
        UnitKind.Worker => "Brings in minerals and puts up buildings.", UnitKind.Rifle => "Shoots from a distance. Reloads slowly if it stands still.", UnitKind.Brawler => "Tough up close. Hits harder when the target is surrounded.", UnitKind.Runner => "Fast. Deadly to anything running away, and to workers.",
        UnitKind.Shieldbearer => "Stops most of the damage from the front.", UnitKind.Lobber => "Lobs shells from far away. Slow and fragile.", UnitKind.Keg => "Rolls into a crowd and blows up.", UnitKind.Harpooner => "Hooks an enemy and drags it over.", UnitKind.Medic => "Mends one friend at a time, until its bandages run out.", UnitKind.Jammer => "Raises a field that switches off enemy packages.", _ => "",
    };

    void Overtime() { var u = Of(Kind()).Where(x => x.OvertimeWait <= 0 && x.Ready).OrderByDescending(x => x.Making.Count).Select(x => x.Id).Take(1).ToArray(); if (u.Length > 0) { Give(new(0, OrderKind.Idle, u, Overtime: true)); Sfx.Play("package"); } }
    /// <summary>What the button takes back. A building that is going up only comes down when nothing finished is selected with it, as the button says.</summary>
    static bool Undoes(Unit x, bool raw) => raw ? !x.Ready : x.Making.Count > 0 || x.Learning != null;
    void Cancel() { var those = Of(Kind()); bool raw = those.All(x => !x.Ready); var u = those.Where(x => Undoes(x, raw)).OrderByDescending(x => x.Making.Count).Take(1).Select(x => x.Id).ToArray(); if (u.Length > 0) Give(new(0, OrderKind.Idle, u, Cancel: true)); }

    // ------------------------------------------------------------------ placing

    void Place(UnitKind k) { _menu = false; _spot = null; Hold(k); }
    /// <summary>The hand holds one thing at a time: a building takes the place of an order that still waited for its click, and the other way round.</summary>
    void Hold(UnitKind k)
    {
        _b.Aim = BattleScreen.Cursor.None; _placing = k; _ghost?.Root.QueueFree(); _ghost = Models.Build(k, 0, W.T[k].Radius); foreach (var m in new[] { _ghost.Body, _ghost.Arm, _ghost.Base }) m.Transparency = .45f; _b.View.AddChild(_ghost.Root);
    }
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
        if (!_fits) { Say(W.AtTheirDepot(k, 0, _at) ? "Towers can't go up this close to an enemy's depot." : k == UnitKind.Depot ? "It doesn't fit there. The rings show good places." : "It doesn't fit there."); Sfx.Play("manual", .6f); return true; }
        if (_spot is { } got) { got(_at); Stop(); Say("The plan will build there."); return true; }
        if (_b.Waits()) return true; if (Poor(W.T[k].Cost) is { } no) { Say(no); Sfx.Play("manual", .6f); return true; }
        if (!W.Units.Any(u => u.Team == 0 && u.Kind == UnitKind.Worker)) { Say("You have no worker left to build it."); Sfx.Play("manual", .6f); return true; }
        Give(new(0, OrderKind.Idle, _b.Sel.ToArray(), _at, Queue: b.ShiftPressed, Build: k)); Sfx.Play("order", .6f); if (!b.ShiftPressed) Stop(); return true;
    }

    // ------------------------------------------------------------------ keys

    /// <summary>Escape: puts away what is in the hand, or else what is open. Says whether there was anything.</summary>
    public bool PutAway() { if (_menu || _learning || _placing != null) { Stop(); return true; } if (!_open || !Live) return false; Toggle(); return true; }
    /// <summary>Does what a key stands for, if that is the base's business.</summary>
    public bool Press(string id, bool shift)
    {
        if (id == "kind") return Live && NextKind(shift); if (!KeyMap.ForBase(id)) return false;
        if (id == "orders") { Toggle(); return true; } if (!Live) return false; if (id == "byhand") { Use(-1); return true; } if (id.StartsWith("plan")) { Use(id[^1] - '1'); return true; } if (id == "idle") { NextIdle(); return true; }
        if (id == "build") { if (_b.Waits()) return true; if (!Full) { No("Nothing can be built in this fight."); return true; } bool was = _menu; Stop(); _menu = !was; return true; }
        // Orders can be given faster than the screen is drawn, so the card is brought up to date first.
        DrawCard(); if (!CardUp) { if (id == "overtime" || id.StartsWith("train")) { if (!_b.Waits()) No($"Pick a building first. {Cap("squad5")} picks your base."); return true; } return false; } int n = id.StartsWith("train") ? id[^1] - '1' : -1; if (n >= 0) { if (n < Cells.Count) Do(Cells[n]); return true; }
        if (Extras.Find(c => c.Key == id) is { } e) { Do(e); return true; } return false;
    }

    int _idle; void NextIdle()
    {
        var idle = Idle(); if (idle.Count == 0) { Say("Every worker is busy."); return; } var u = idle[_idle++ % idle.Count]; _b.Sel.Clear(); _b.Sel.Add(u.Id); _b.Kind = null; _b.LookAt(u.Pos);
    }
    List<Unit> Idle() => W.Units.Where(u => u.Team == 0 && u.IsIdleWorker).ToList();

    World? _of;
    /// <summary>Taking over from a replay puts an earlier world in place. It has the plan that ran at that moment, and whoever came later is still to come.</summary>
    void Settle()
    {
        if (ReferenceEquals(_of, W)) return; bool first = _of == null; _of = W; if (first) return; foreach (int id in _placed.Where(x => x.Value > W.Tick).Select(x => x.Key).ToList()) _placed.Remove(id);
        var on = W.Bases[0].PlanOn ? W.Bases[0].Plan : null; _using = on == null ? -1 : Array.FindIndex(_plans, p => p?.Name == on.Name); _planFor = "?";
        // A plan that was changed or put away since then goes by how it is now.
        static string Lines(BuildPlan p) => string.Join("|", p.Lines.Select(l => PlanText.Describe(l) + l.On)); if (on != null && (Using is not { } now || Lines(now) != Lines(on))) Send();
    }
    public override void _Process(double d)
    {
        _b.Rec.Pack(); /* a whole game is long, and its recording should not be */ Visible = !_b.Replaying; if (_b.Replaying) { Stop(); CardUp = InfoUp = false; return; } Settle(); Aim(); DrawCard(); DrawPlan(); Watch(); _planBox.Visible = !_b.Over; if (_planBox.Size != _planBox.GetCombinedMinimumSize()) _planBox.ResetSize(); _marks.QueueRedraw(); if (!Full) return;
        // New soldiers join the squad the plan sorted them into, and new buildings join the base's number.
        foreach (var u in W.Units) if (u.Team == 0 && (u.Squad > 0 || u.S.Building && u.Kind != UnitKind.Tower) && _placed.TryAdd(u.Id, W.Tick)) _b.Groups.Add(u.S.Building ? 5 : u.Squad, [u.Id]);
        bool hit = W.UnderAttack(0); if (hit && !_danger && Live && !_b.OnScreen(W.Bases[0].Danger)) { _b.Alert = W.Bases[0].Danger; _b.Say($"Your base is under attack. {Cap("alert")} to look.", 4); Sfx.Play("besieged", .85f); } _danger = hit; _seen.Visible = !_b.Over; if (Live) News();
    }

    /// <summary>Why minerals are lying about, once they have been for a moment.</summary>
    public Slack Lazy; Slack _slack; int _slackAt, _rang = -9999; Purse _purse = null!;
    void Watch()
    {
        var now = Live && _b.Started ? W.Unspent(0) : Slack.None; if (now != _slack || W.Tick < _slackAt) { _slack = now; _slackAt = W.Tick; } var was = Lazy; Lazy = _slack == Slack.None || W.Tick - _slackAt >= 1.5f * World.Rate ? _slack : Lazy;
        if (Lazy != Slack.None && (was == Slack.None && W.Tick - _rang > 5 * World.Rate || W.Tick - _rang > 25 * World.Rate || W.Tick < _rang)) { _rang = W.Tick; Sfx.Play("notice", .6f); } _purse.QueueRedraw();
    }
    /// <summary>What is wrong and which key puts it right.</summary>
    string Trouble() => Lazy switch
    {
        Slack.NobodyRuns => $"{Money:0} minerals and nobody building. {StartsPlan ?? $"{Cap("squad5")} picks your base."}", Slack.DepotsFull => $"Your depots can't feed any more people. {Cap("build")}, then {Cap("train1")}, puts up another.",
        Slack.TooSlow when Full => $"{Money:0} minerals unspent. {Cap("build")}, then {Cap("train2")}, puts up another barracks.", Slack.TooSlow => $"{Money:0} minerals unspent. {Cap("squad5")} picks your base.", _ => "",
    };
    /// <summary>The colour of trouble with money: amber, and beating red once there is a lot of it.</summary>
    Color Alarm => W.Minerals[0] < W.T.IdleMoney * 2 ? Ui.Accent : Ui.Bad.Lerp(Colors.White, .45f * Options.Beat(.008f));
    /// <summary>How the mineral count is drawn: calm, or in the colour of the warning under it.</summary>
    public static Color MoneyTint(BattleScreen b) => Now is { } p && p._b == b && p.Lazy != Slack.None ? p.Alarm : Ui.Accent;
    /// <summary>Whether the warning about money is on screen, so that other warnings keep clear of it.</summary>
    public static bool Warns(BattleScreen b) => Now is { } p && p._b == b && p.Lazy != Slack.None;
    /// <summary>What a numbered group of buildings is doing, for its tab.</summary>
    public static string Doing(BattleScreen b, List<UnitFrame> us) { int n = us.Count(u => u.Making > 0); return n > 0 ? n == us.Count ? "training" : $"{n} training" : us.Any(u => b.World.Get(u.Id)?.Learning != null) ? "learning" : Rests(b); }
    /// <summary>Why nobody is in training: the plan is putting money aside, or nothing at all is going on.</summary>
    public static string Rests(BattleScreen b, bool first = false) => (first ? "S" : "s") is var c && Now is { } p && p._b == b && p.SavingFor is { } s ? $"{c}aving for {s}" : first ? "Doing nothing" : "doing nothing";
    /// <summary>These buildings have the money and the room to train somebody, no plan is seeing to it, and still they do nothing.</summary>
    public static bool CouldTrain(BattleScreen b, List<UnitFrame> us)
    {
        if (Now is not { } p || p._b != b || !p.Live || us.Any(u => u.Making > 0)) return false; var w = b.World; if (p.Lazy != Slack.None) return true; if (p.Using != null && w.Bases[0].PlanOn) return false;
        return b.Started && w.People(0) < w.Room(0) && us.Any(u => w.Get(u.Id) is { Ready: true } x && w.MadeBy(x.Kind).Any(k => w.T[k].Cost <= w.Minerals[0]));
    }

    /// <summary>Under the mineral count: money that is lying about, and what to do about it.</summary>
    sealed partial class Purse : Control
    {
        readonly BasePanel _p; public Purse(BasePanel p) { _p = p; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            if (_p.Lazy == Slack.None || _p._b.Over || _p._b.Replaying) return; string s = _p.Trouble(); var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float w = font.GetStringSize(s, HorizontalAlignment.Left, -1, 19).X + 50; var r = new Rect2(Size.X - Grid.Edge - w, 54, w, 38); var c = _p.Alarm;
            DrawRect(r, Ui.Panel with { A = .96f }); DrawRect(r, c with { A = .12f }); DrawRect(r, c, false, 2); var at = r.Position + new Vector2(18, 19); DrawColoredPolygon([at + new Vector2(0, -10), at + new Vector2(10, 8), at + new Vector2(-10, 8)], c); DrawString(font, at + new Vector2(-2.5f, 6), "!", HorizontalAlignment.Left, -1, 14, Ui.Ink); DrawString(font, r.Position + new Vector2(38, 26), s, HorizontalAlignment.Left, -1, 19, Colors.White);
        }
    }

    World? _known; readonly HashSet<int> _up = new(); bool _learned, _looking; readonly HashSet<int> _empty = new(), _led = new(); readonly HashSet<Flag> _flags = new();
    /// <summary>Says once when something is finished, when a captain comes into view, and when a patch runs out.</summary>
    void News()
    {
        // Taking over a replay swaps the whole world, and what was finished long ago is no news.
        bool quiet = !ReferenceEquals(_known, W); _known = W; if (quiet) { _up.Clear(); _empty.Clear(); _led.Clear(); _found.Clear(); _ending.Clear(); _ending.UnionWith(W.Finales()); while (Found() != null) { } } string? s = null; bool bad = false;
        foreach (var u in W.Units) if (u.Team == 0 && u.S.Building && u.Ready) { if (_up.Add(u.Id)) s = $"{u.S.Name} finished."; if (u.Kind == UnitKind.Depot && MineralsNear(u) < 1 && W.MineralNodes.Any(m => V2.Distance(m, u.Pos) < 10) && _empty.Add(u.Id)) (s, bad) = ("A depot has run out of minerals. Its workers move to the nearest patch.", true); }
        // An enemy captain has come into view. What a flag means is said once for each, and after that it is up to the player to look.
        foreach (var h in W.Horns) if (h.Team == 1 && W.Get(h.Captain) is { } c && W.Sees(0, c) && _led.Add(c.Id) && !quiet) { _b.Say(_flags.Add(h.Flag) ? $"A captain leads them. His flag is the {Flags.Name(h.Flag).ToLowerInvariant()}: he {Flags.Says(h.Flag).Split(": ")[1]}" : "Another captain leads them. Look at his flag.", 5); Sfx.Play("notice", .9f); if (!_b.OnScreen(c.Pos)) _b.Alert = c.Pos; return; }
        if (W.Bases[0].Refused is { Tick: > 0 } no && no.Tick != _refused) { _refused = no.Tick; bad = true; s = no.Kind == UnitKind.Tower ? "The tower can't go up there: a depot of theirs is close by, or the place is taken. The money is back." : $"There is no room for the {no.Kind.ToString().ToLowerInvariant()} after all. The money is back."; }
        if (W.Bases[0].Doctrine.HasValue != _learned) { _learned = !_learned; if (W.Bases[0].Doctrine is { } d) s = $"{PlanText.Name(d)} learned. {PlanText.Help(d, W.T)}"; } if (W.Units.Any(u => u.Team == 0 && u.Scouting) != _looking) { _looking = !_looking; if (_looking) s ??= "A worker sets out to look at their base."; } if (s != null && !quiet) { _b.Say(s, 3.2f); Sfx.Play(bad ? "badnews" : "built"); return; }
        if (!quiet && Full && Ending() is { } end) { _b.Say(end, 6); Sfx.Play("notice", .9f); return; }
        if (!quiet && Full && Found() is { } about) { _b.Say(about, 5); Sfx.Play("notice", .6f); }
    }
    /// <summary>What the plan in charge does about an early attack, or what would help if it does nothing.</summary>
    string Answer() { const string help = "A tower and a few rifles at home would help."; return !W.Bases[0].PlanOn || W.Bases[0].Plan is not { } p ? help : PlanText.Answer(p) ?? "Your plan has no answer to that. " + help; }
    readonly HashSet<Finale> _ending = new(); int _asked;
    /// <summary>A game has to end, so the moments that decide it are called out, each of them once.</summary>
    string? Ending()
    {
        if (Math.Abs(W.Tick - _asked) < 15) return null; _asked = W.Tick;
        foreach (var f in W.Finales()) if (_ending.Add(f)) return f switch
        {
            Finale.Everything => "They are coming with everything they have.", Finale.TheirWorkers => "Even their workers are coming. This is all they have.", Finale.Broken => "You broke their big attack. Go now, before they send more.",
            Finale.OursGone => "The last minerals by your depots are gone. Finish it.", _ => "Nobody has fought for a minute. Go for them, before they come for you.",
        };
        return null;
    }
    readonly HashSet<Tell> _found = new(); int _refused;
    /// <summary>What a look at their base gives away, each thing the first time somebody sees it.</summary>
    string? Found()
    {
        bool early = W.Time < 270;
        foreach (var t in W.Tells(0)) if (_found.Add(t)) return t switch
        {
            Tell.Growing => "No barracks yet. They are growing first, so few soldiers for now.", Tell.Coming => $"Brawlers this early. They mean to attack soon. {Answer()}", Tell.TwoBarracks => _found.Contains(Tell.Coming) ? "They have two barracks now, and no second depot." : $"Two barracks and no second depot. They mean to attack early. {Answer()}",
            Tell.SecondDepot => early ? "They have a second depot already, so few soldiers for now." : "They have a second depot.", Tell.Tower => early ? "They have a tower. They will hardly come early, so this is a good time to grow." : "They have a tower.", _ => "They have a workshop. Lobbers will follow.",
        };
        return null;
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
                if (sel && u.Ready && V2.Distance(u.Rally, u.Pos) > 1.5f) { var to = b.View.Screen(u.Rally); DrawDashedLine(b.View.Screen(u.Pos), to, Ui.Good with { A = .5f }, 2, 8); /* Tens of thousands of pixels away the corners of the flag all fall on one spot, which the engine can't draw. */ if (GetViewportRect().Grow(40).HasPoint(to)) { DrawRect(new(to.X - 1, to.Y - 20, 2, 20), Colors.White); DrawColoredPolygon([to + new Vector2(1, -20), to + new Vector2(14, -15), to + new Vector2(1, -10)], Ui.Good); } }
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
