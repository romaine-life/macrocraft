using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>The endless run being played, kept between rounds, and the most rounds ever beaten in one.</summary>
    public EndlessRun? Endless { get; set; } public int EndlessBest { get; set; }
}

/// <summary>Between the rounds of an endless run: your army on the left, who comes next on the right, and who may join you.</summary>
public partial class EndlessScreen : Control
{
    readonly Portraits _faces = new(); readonly List<Action> _pick = new(); Action? _enter; VBoxContainer _page = null!;
    static EndlessRun? Run => Profile.I.Endless;

    public static Node Battle(bool again) => Run is { Over: false, Owed: false } r ? new EndlessBattle(r.Fight(Profile.Tuning)) { Again = again } : new EndlessScreen();
    /// <summary>For scripted runs: a run that lost nobody up to this round and let each kind of help join in turn.</summary>
    public static Node At(int round, int start = 0)
    {
        var r = Profile.I.Endless = EndlessRun.New(start); while (r.Round < round) { r.Round++; r.Owed = true; r.Take(r.Round % 3, Profile.Tuning); } return new EndlessScreen();
    }
    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; AddChild(_faces); AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); foreach (var s in new[] { "top", "bottom" }) pad.AddThemeConstantOverride("margin_" + s, 40); AddChild(pad.Full());
        pad.AddChild(_page = Col(24)); Build();
    }

    void Build()
    {
        _page.Clear(); _pick.Clear(); _enter = null; int best = Profile.I.EndlessBest;
        _page.AddChild(new HBoxContainer().With(ChallengesScreen.Head("Endless", "One army against round after round, each bigger than the last. The dead stay dead, and a few join you after every win."), ChallengesScreen.Top("Packages (F4)", PackagesScreen.Toggle), ChallengesScreen.Top("Main menu", Main.I.ShowMenu)));
        if (Run is not { Over: false } r) { Choose(Run is { Over: true } was ? was : null, best); return; }
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; cols.AddThemeConstantOverride("separation", 40); _page.AddChild(cols);

        var left = Col(14); left.CustomMinimumSize = new(430, 0); cols.AddChild(Plate(left)); left.With(Ui.Label("Your army", 28)); int face = Math.Clamp(420 / Math.Max(1, r.Army.Count) - 14, 34, 60); foreach (var a in r.Army) left.AddChild(Row(a, face)); if (r.Army.Count == 0) left.AddChild(Ui.Label("Nobody left.", 20, Ui.Dim));
        left.With(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }, new HBoxContainer().With(Ui.Label("Tries left", 20).Fill(), new TryMarks(r.Tries)), Ui.Label($"Losing a round costs one, and so does walking out. Every {EndlessRun.Relief}th round you beat gives one back.", 17, Ui.Dim, true), new HSeparator(), Ui.Label($"Rounds beaten: {r.Beaten}. Best so far: {best}.", 19), Ui.Btn("Give up this run", GiveUp, 17));

        var s = r.Fight(Profile.Tuning); var right = Col(12); cols.AddChild(Plate(right).Fill()); right.With(Ui.Label(s.Title, 38), Ui.Label(s.Brief, 22, null, true), Ui.Label(s.Hint, 19, Ui.Dim, true));
        // Which flag it will be is for the player to see in the fight. Here they only learn that there is one, and what each of them means.
        if (s.Squads.Any(q => q.Captain != Flag.None)) right.AddChild(Ui.Label($"Their captains carry flags, and you'll only see which when they come. {Flags.Says(Flag.Hound)} {Flags.Says(Flag.Ram)}", 19, null, true));
        var them = new HBoxContainer(); them.AddThemeConstantOverride("separation", 26); them.AddChild(Middle(Ui.Label("They bring", 20, Ui.Dim))); foreach (var t in EndlessRounds.Enemies(s)) them.AddChild(Face(t, 1, 60)); right.AddChild(them);
        right.AddChild(new MapPicture(s) { SizeFlagsVertical = SizeFlags.ExpandFill, Them = true });
        if (r.Owed)
        {
            right.AddChild(Ui.Label("Round won, and your wounded are patched up. Pick who joins you.", 22, Ui.Accent)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); right.AddChild(row); var offers = r.Offers(Profile.Tuning);
            for (int i = 0; i < offers.Count; i++) { int n = i; void Take() { r.Take(n, Profile.Tuning); Profile.Save(); Build(); } _pick.Add(Take); row.AddChild(Card($"{i + 1}", offers[i], Take, 104)); }
            return;
        }
        var go = Ui.Btn("Fight", _enter = () => Main.I.Fight(s), 28); go.CustomMinimumSize = new(240, 62); right.AddChild(new HBoxContainer().With(go, new Control { CustomMinimumSize = new(12, 0) }, Middle(Ui.Label("Change packages and keys as much as you like first. The army stays as it is.", 19, Ui.Dim, true)).Fill()));
    }

    void Choose(EndlessRun? was, int best)
    {
        if (was != null) _page.AddChild(Plate(Col(6).With(Ui.Label($"The run is over. You beat {Rounds(was.Beaten)}.", 34), Ui.Label(was.Beaten >= best && was.Beaten > 0 ? "That's your best yet. The same rounds come every time, but not under the same flags." : $"Your best is {Rounds(best)}. The same rounds come every time, but not under the same flags.", 20, Ui.Dim, true)))); else if (best > 0) _page.AddChild(Ui.Label($"Your best is {Rounds(best)}.", 22));
        _page.AddChild(Ui.Label("Pick an army to start with", 26)); var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; row.AddThemeConstantOverride("separation", 26); _page.AddChild(row);
        for (int i = 0; i < EndlessRun.Starts.Length; i++)
        {
            var (name, help, army) = EndlessRun.Starts[i]; int n = i; void Go() { Profile.I.Endless = EndlessRun.New(n, (int)(GD.Randi() >> 1)); Profile.Save(); Build(); } _pick.Add(Go); var v = Col(14); v.With(Ui.Label(name, 34), Ui.Label(help, 20, Ui.Dim, true)); foreach (var a in army) v.AddChild(Row(a, 84));
            var go = Ui.Btn($"Start with {name.ToLowerInvariant()} ({i + 1})", Go, 22); go.CustomMinimumSize = new(0, 58); v.With(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }, go); row.AddChild(Plate(v).Fill());
        }
    }
    public static string Rounds(int n) => n == 0 ? "no rounds" : n == 1 ? "1 round" : $"{n} rounds";

    void GiveUp()
    {
        var ask = new Modal("Give up this run?", $"You've beaten {Rounds(Run!.Beaten)}. Your army goes home, and you start over from round 1.", 520); ask.Body.AddChild(new HBoxContainer().With(Ui.Btn("Give up", () => { ask.Close(); Profile.I.Endless!.Tries = 0; Profile.Save(); Build(); }, 20), Ui.Btn("Keep going", ask.Close, 20))); ask.On(this);
    }

    static VBoxContainer Col(int gap) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap); return v; }
    static PanelContainer Plate(Control v) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 26, 2, Ui.Line)); return p.With(v); }
    static Label Middle(Label l) { l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.ExpandFill; return l; }
    TextureRect Picture(UnitKind k, int team, int size) => new() { Texture = _faces.Of(k, team), CustomMinimumSize = new(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
    HBoxContainer Face(Troop t, int team, int size) { var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; h.AddThemeConstantOverride("separation", 6); return h.With(Picture(t.Kind, team, size), Middle(Ui.Label(t.ToString(), 20))); }
    /// <summary>One kind in your army, with the number its squad always has.</summary>
    HBoxContainer Row(Troop t, int size) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 14); return h.With(Middle(Ui.Label(EndlessRun.Number(t.Kind).ToString(), 24, Ui.Dim)), Picture(t.Kind, 0, size), Middle(Ui.Label(t.ToString(), 22))); }
    Button Card(string key, Troop[] who, Action take, int size)
    {
        var b = Ui.Btn("", take); b.CustomMinimumSize = new(0, size + 56); b.Fill(); var v = Col(2); v.MouseFilter = MouseFilterEnum.Ignore; v.Alignment = BoxContainer.AlignmentMode.Center; b.AddChild(v.Full()); var faces = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center }; foreach (var t in who) faces.AddChild(Picture(t.Kind, 0, size));
        var l = Ui.Label($"{Troop.List(who)} ({key})", 21); l.HorizontalAlignment = HorizontalAlignment.Center; v.With(faces, l); return b;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || e is not InputEventKey { Pressed: true, Echo: false } k) return; int n = (int)k.Keycode - (int)Key.Key1; if (k.Keycode == Key.Escape) Main.I.ShowMenu(); else if (k.Keycode is Key.Enter or Key.Space && _enter != null) _enter(); else if (n >= 0 && n < _pick.Count) _pick[n](); else return; GetViewport()?.SetInputAsHandled();
    }
}

/// <summary>One mark for each try, lit while it is still there.</summary>
public partial class TryMarks : Control
{
    readonly int _n; public TryMarks(int n) { _n = n; CustomMinimumSize = new(28 * EndlessRun.MaxTries, 26); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() { for (int i = 0; i < EndlessRun.MaxTries; i++) { var at = new Vector2(14 + i * 28, Size.Y / 2); bool on = i < _n; DrawCircle(at, 9, on ? Ui.Accent : Ui.Inset, true, -1, true); DrawArc(at, 9, 0, MathF.Tau, 24, on ? Ui.Accent.Lightened(.35f) : Ui.Line, 1.5f, true); } }
}

/// <summary>One round of an endless run. The try is spent once the clock starts, and winning gives it back.</summary>
public partial class EndlessBattle : BattleScreen
{
    bool _spent; Control? _end; CanvasLayer _layer = null!; static EndlessRun Run => Profile.I.Endless!;
    public EndlessBattle(Scenario s) : base(s) { }
    public override void _Ready() { base._Ready(); AddChild(_layer = new CanvasLayer { Layer = 5 }); }
    protected override void BeforeStep() { if (_spent || TookOverAt != null || Over) return; _spent = true; Run.Begin(); Profile.Save(); }
    public override void _Process(double dt) { base._Process(dt); if (_end != null) _end.Visible = !Replaying && Over; }

    /// <summary>After the round: on with the run. In the middle of it, starting over costs the try, so it asks.</summary>
    public override void Retry()
    {
        if (!Started) return; if (Over && World.Winner == 0 || TookOverAt != null || Over && Run.Over) { Main.I.Show(new EndlessScreen()); return; } if (Over) { Main.I.Fight(Sc, true); return; }
        bool was = Paused; Paused = true; var ask = new Modal("Start this round over?", Run.Over ? "This was your last try, so the run would end here." : $"That costs the try. {Left} would be left.", 520); bool gone = false; ask.Closed += () => { if (!gone) Paused = was; };
        ask.Body.AddChild(new HBoxContainer().With(Ui.Btn(Run.Over ? "End the run" : "Start over", () => { gone = true; ask.Close(); if (Run.Over) Main.I.Show(new EndlessScreen()); else Main.I.Fight(Sc, true); }, 20), Ui.Btn("Keep fighting", ask.Close, 20))); ask.On(this);
    }
    static string Left => Run.Tries == 1 ? "1 try" : $"{Run.Tries} tries";

    protected override void End()
    {
        bool won = World.Winner == 0, real = TookOverAt == null, best = false; int had = Run.Army.Sum(a => a.Count); Story = Story.Of(Rec, World.T, World.Winner, World.Protect); World.TellGoal(Story);
        if (real && won) { Run.Win(World); best = Run.Beaten > Profile.I.EndlessBest; if (best) Profile.I.EndlessBest = Run.Beaten; } Profile.Save(); Sfx.Play(won ? "win" : "lose"); Settle(); _end?.QueueFree();
        int left = World.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()); var v = new VBoxContainer { CustomMinimumSize = new(900, 0) }; v.AddThemeConstantOverride("separation", 12); var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", 18); head.AddChild(Ui.Label(won ? "Won" : "Lost", 44, won ? Ui.Good : Ui.Bad));
        var facts = Ui.Label($"{Sc.Title}   {Hud.Clock(World.Time)}   {left} of your {had} left", 17, Ui.Dim).Fill(); facts.HorizontalAlignment = HorizontalAlignment.Right; facts.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; v.AddChild(head.With(facts));
        foreach (var line in Story.Lines) v.AddChild(Ui.Label(line, 21, null, true)); if (Story.Squads.Count > 0) v.AddChild(new EndPanel.Squads(Story) { CustomMinimumSize = new(0, 30 + Story.Squads.Count * 30) });
        string note = !real ? "You took over partway, so this one was practice and changes nothing." : won ? (best ? $"Your best run yet: {EndlessScreen.Rounds(Run.Beaten)}. " : "") + (left < had ? $"{had - left} won't be coming along to the next round." : "Everybody lives to see the next round.") : Run.Over ? $"That was your last try. The run ends with {EndlessScreen.Rounds(Run.Beaten)} beaten." : $"{Left} left. The same enemies come again, and your army is back as it was before this round.";
        v.With(new HSeparator(), Ui.Label(note, 18, won && best && real ? Ui.Accent : Ui.Dim, true)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10);
        row.AddChild(Ui.Btn(!real ? "Back to the run (Enter)" : won ? "Go on (Enter)" : Run.Over ? "See the run (Enter)" : "Try again (Enter)", Retry, 20)); if (real && !won && !Run.Over) row.With(Ui.Btn("Edit packages (F4)", PackagesScreen.Toggle, 20)); row.With(Ui.Btn(won ? "Watch replay" : "See where it turned", () => { StartReplay(0); if (!won) GoToTurn(); }, 20), Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(this)), 20), Ui.Btn("Leave", Main.I.Leave, 20)); v.AddChild(row);
        var m = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme }; m.AddThemeConstantOverride("margin_bottom", (int)Grid.Edge); _layer.AddChild(m.Full()); var box = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; box.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .97f }, 24, 0, Ui.Line)); m.AddChild(box.With(v)); _end = m;
    }
}
