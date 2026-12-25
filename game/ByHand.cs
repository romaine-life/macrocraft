using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// A drill shown by hand, at half speed: the player does what they think a rule should do, however clumsily. At the end the game writes down what it saw as a
/// package and sets three results side by side: the player's hands, the same written down, and the package they came with.
/// </summary>
public partial class ByHand : BattleScreen
{
    readonly Drill _d; readonly Package? _from; readonly Package _p; CanvasLayer _layer = null!; Control? _end; Control _pace = null!; HandsCard? _card; bool _wasReplay;
    /// <summary>Whether the player asked for full speed. It stays that way for as long as the game is open.</summary>
    static bool _full;
    public ByHand(Drill d, Package? p) : base(d.ByHand()) { _d = d; _from = p; _p = (p ?? d.Starter).Clone(); }

    /// <summary>The squad the drill is about. Friends that bring a package of their own are only there to help.</summary>
    Squad Taught => _d.Scenario.Squads.Select((s, i) => s.Group == 0 ? s with { Group = i + 1 } : s).First(s => s is { Team: 0, Package: null });
    /// <summary>What the button in the lab says. Units whose work does not show in shots can be led by hand, but not written down.</summary>
    public static string Offer(Drill d) => d.Scenario.Squads.Any(s => s is { Team: 0, Package: null } && MyHands.Sees(s.Kind)) ? "Show it by hand" : "By hand";
    public static string OfferTip(Drill d) => "Fight this yourself, at half speed." + (Offer(d) == "By hand" ? "" : " What you do is written down as a package.");

    public override void _Ready() { base._Ready(); _layer = new CanvasLayer { Layer = 5 }; AddChild(_layer); _pace = new Control { Theme = Ui.Theme, MouseFilter = Control.MouseFilterEnum.Ignore }; _layer.AddChild(_pace.Full()); Pace(_full); }
    public override void _Process(double dt)
    {
        base._Process(dt); if (_end != null) _end.Visible = Over && !Replaying; _pace.Visible = !Over && !Replaying;
        if (Replaying != _wasReplay) { _wasReplay = Replaying; SetSpeed(1); } if (!Replaying) SetSpeed(_full ? 1 : .5f);
    }
    /// <summary>The switch, under the name of the drill. The keys that slow a replay down work here too.</summary>
    void Pace(bool full)
    {
        _full = full; _pace.Clear(); var box = new PanelContainer(); box.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .86f }, 6, 0, Ui.Line)); _pace.AddChild(box.At(Grid.Edge, 56)); box.AddChild(MatchupCard.Pair(null, [($"Half speed  {Keys.Map.Cap("slower")}", !_full, () => Pace(false)), ($"Full speed  {Keys.Map.Cap("faster")}", _full, () => Pace(true))]));
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if (!Replaying && !Over && Modal.Top == null && e is InputEventKey { Pressed: true, Echo: false } k && Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, KeyWhen.Replay).Id is ("slower" or "faster") and var id) { Sfx.Play("click"); Pace(id == "faster"); GetViewport().SetInputAsHandled(); return; }
        base._UnhandledInput(e);
    }

    public override void Retry() => Main.I.Show(new ByHand(_d, _from) { Again = true });
    /// <summary>The drill this came from, with the package it was left with.</summary>
    public LabScreen Drill() => new(_d, _from);
    /// <summary>Enter keeps what was written down, if it is worth keeping, and otherwise goes for another try.</summary>
    public override void GoOn() { if (_card is { Notes: null }) return; if (Worth) Keep(); else Retry(); }
    bool Worth => _card?.Notes is { Package: not null } n && (!n.Plain || _copy is { Passed: true });
    void Keep() { if (_card?.Notes?.Package is not { } p) return; Sfx.Play("package"); Main.I.Show(new LabScreen(_d, HandsCard.Keep(p, _d.Scenario.Id, _d.Title))); }

    LabResult? _copy;
    protected override void End()
    {
        bool won = World.Winner == 0; Story = Story.Of(Rec, World.T, World.Winner); int Count(int team) => World.Units.Count(u => u.Team == team && u.Kind.IsSoldier()); int At0(int team) => Rec.Frames[0].Units.Count(u => u.Team == team && u.Kind.IsSoldier());
        var mine = new LabResult(0, won, _d.Goal.Met(won, Count(0), World.Time), Count(0), At0(0), Count(1), At0(1), 0, World.Time); var theirs = _d.Fight(_p).Run(World.T, 0); _copy = null;
        Sfx.Play(won ? "win" : "lose"); Settle(); Ask(); _end?.QueueFree(); var v = EndCard.Column(); bool slim = v.CustomMinimumSize.X < 700; if (!slim) v.CustomMinimumSize = new(960, 0);
        v.AddChild(EndCard.Head(Outcome(mine), Tint(mine), "Goal: " + LabScreen.GoalText(_d)));
        // On a slim card every result takes two lines: who and how it went, then the numbers.
        Container g = slim ? new VBoxContainer() : new GridContainer { Columns = 5 }; g.AddThemeConstantOverride("separation", 8); g.AddThemeConstantOverride("h_separation", 34); g.AddThemeConstantOverride("v_separation", 6); v.AddChild(g);
        Label[] Row(string who, LabResult? r)
        {
            var l = new Label[5]; for (int i = 0; i < 5; i++) l[i] = Ui.Label(i == 0 ? who : "", slim && i > 1 ? 17 : 20, slim && i > 1 ? Ui.Dim : null, slim && i == 0); if (r != null) Set(l, r); if (!slim) { foreach (var x in l) g.AddChild(x); return l; }
            var facts = new HBoxContainer(); facts.AddThemeConstantOverride("separation", 18); var both = new VBoxContainer(); both.AddThemeConstantOverride("separation", 0); g.AddChild(both.With(new HBoxContainer().With(l[0].Fill(), l[1]), facts.With(l[2], l[3], l[4]))); return l;
        }
        static void Set(Label[] l, LabResult r) { l[1].Text = r.Passed ? "Goal met" : r.Won ? "Won only" : "Lost"; l[1].AddThemeColorOverride("font_color", Tint(r)); l[2].Text = $"{r.Left} of {r.Started} left"; l[3].Text = $"{r.EnemyLeft} of theirs left"; l[4].Text = $"{r.Seconds:0.0} s"; }
        Row("You, by hand", mine); bool sees = MyHands.Sees(Taught.Kind); var copy = sees ? Row("Your hands, written down", null) : null; Row($"{_p.Name}, which you came with", theirs); v.AddChild(new HSeparator());

        var keys = new VBoxContainer(); keys.AddThemeConstantOverride("separation", 9); var word = Ui.Label(sees ? "" : Verdict(mine, theirs), 19, null, true); word.CustomMinimumSize = new(0, !sees ? 0 : slim ? 104 : 52); _card = null;
        if (sees)
        {
            // What the drill is about is known, so it is looked at even if nobody there ever fired.
            var (d, rec, end, t, who, log) = (_d, Rec, EndTick, World.T.Clone(), new HandSquad(Taught.Group, Taught.Kind, Taught.Count, 0, 0), World.Log.ToArray()); LabResult? run = null;
            v.AddChild(_card = new(slim, stop => { var n = MyHands.Write(MyHands.Watch(rec, end, t, who, log), d.Fight, t, stop: stop); if (n.Package != null) run = d.Fight(n.Package).Run(t, 0, null, stop); return n; }));
            _card.Written += n =>
            {
                if (run != null) Set(copy!, _copy = run); else copy![1].Text = "Nothing to write"; word.Text = n.Rules.Count == 0 ? "" : Verdict(mine, run!, n); keys.Clear(); Buttons(Worth);
            };
        }
        void Buttons(bool keep)
        {
            // Until it is written down there is no telling what comes next, so the place of the amber button stays empty.
            Control first = keep ? MenuParts.GoSmall($"Keep it as {MyHands.Name}", Keep, "Enter") : !sees || _card?.Notes != null ? MenuParts.GoSmall(sees ? "Show it again" : "Try again", Retry, "Enter") : new Control { CustomMinimumSize = new(0, slim ? 40 : 0) };
            Container row = slim ? new HFlowContainer() : new HBoxContainer(); foreach (var gap in new[] { "separation", "h_separation", "v_separation" }) row.AddThemeConstantOverride(gap, slim ? 8 : 10); if (slim) keys.AddChild(first.Fill()); else if (first is Button) row.AddChild(first);
            int size = slim ? 18 : 20; if (keep) row.AddChild(Ui.Btn($"Show it again ({Keys.Map.Cap("restart")})", Retry, size)); row.With(Ui.Btn(won ? "Watch replay" : "See where it turned", () => { StartReplay(0); if (!won) GoToTurn(); }, size), Ui.Btn("Back to the drill", Main.I.Leave, size)); keys.AddChild(row);
        }
        Buttons(false); v.With(word, keys);
        _end = EndCard.Put(_layer, v);
    }
    static string Outcome(LabResult r) => r.Passed ? "Goal met" : r.Won ? "Won, but missed the goal" : "Lost";
    static Color Tint(LabResult r) => r.Passed ? Ui.Good : r.Won ? Ui.Accent : Ui.Bad;

    /// <summary>What the three rows come to, and what to do next.</summary>
    static string Verdict(LabResult me, LabResult copy, HandNotes n)
    {
        if (n.Plain) return !copy.Passed ? n.Word : (me.Passed ? "Standing and shooting is enough here." : "To stand and shoot is all I could make of it, and here that does better than your hands did.") + " See how it does in 100 runs.";
        string next = n.Package!.Attack.Find(x => x.Do is Act.BackAway or Act.Chase && x.Value > 0) is { } r ? $"The {r.Value:0.##} is my guess from what I saw. Change it in the drill and see what that does to the 100 runs." : "Try it in the drill, then change one thing and look again.";
        return (copy.Passed ? me.Passed ? "It works by hand, and it works written down, with your hands free for the rest of the battle. " : "Written down, the same idea works, because a package does it for every one of them, every time. " :
            me.Passed ? "You did something that isn't in these rules yet. What was it? Add it as a rule. " : "It copies your mistakes as faithfully as your good ideas, and this one doesn't work yet. ") + next;
    }
    /// <summary>For units that can only be led, not written down.</summary>
    static string Verdict(LabResult me, LabResult it) =>
        me.Passed && it.Passed ? "You can do it by hand. The package does it every time, and leaves your hands free for the rest of the battle." :
        me.Passed ? "Your hands know something your package doesn't yet. What did you do that it doesn't? Write that down as a rule." :
        it.Passed ? "The package gives every unit its own orders, many times a second. Nobody clicks that fast." : "Neither made it. Watch where it turned, then change one rule.";
}
