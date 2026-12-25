using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>The endless run being played, kept between rounds, and the most rounds ever beaten in one.</summary>
    public EndlessRun? Endless { get; set; } public int EndlessBest { get; set; }
}

/// <summary>
/// The pages round the fights of an endless run, laid out like the main menu: picking an army, the camp between two rounds, and the end of a run.
/// The picture shows the round to come with your own army in it, and the strip along the bottom how far the run has got.
/// </summary>
public partial class EndlessScreen : FightRoom
{
    static EndlessRun? Run => Profile.I.Endless;
    int _choice; readonly List<(Button B, Control Face)> _plates = new(); readonly Dictionary<int, Scenario> _ahead = new(); Scenario _fight = null!;

    public static Node Battle(bool again) => Run is { Over: false, Owed: false } r ? new EndlessBattle(r.Fight(Profile.Tuning)) { Again = again } : new EndlessScreen();
    /// <summary>For scripted runs: a run that lost nobody up to this round and let each kind of help join in turn.</summary>
    /// <param name="owed">Stop where somebody still has to be picked.</param>
    public static Node At(int round, int start = 0, bool owed = false)
    {
        var r = Profile.I.Endless = EndlessRun.New(start); while (r.Round < round) { r.Round++; r.Owed = true; if (!owed || r.Round < round) r.Take(r.Round % 3, Profile.Tuning); } return new EndlessScreen();
    }
    public static string Rounds(int n) => n == 0 ? "no rounds" : n == 1 ? "1 round" : $"{n} rounds";

    protected override Rect2 Picture => new(X(3), Top, Across(6), BodyTall);
    protected override (string, string, string) Heading => ("Endless", "One army against round after round, each bigger than the last.", "The dead stay dead, and a few join you after every win.");
    bool Going => Run is { Over: false }; bool Picking => Going && Run!.Owed;
    protected override string Keys => Picking || !Going ? "1, 2 or 3 chooses   ·   Enter goes on   ·   Esc goes back to the main menu" : "Enter starts   ·   F4 opens your packages   ·   Esc goes back to the main menu, and your run waits here";
    protected override string Verb => !Going ? "Start" : Picking ? "Take them" : "Fight";
    protected override void Enter()
    {
        if (Going && !Picking) { Main.I.Fight(_fight); return; }
        if (Picking) Run!.Take(_choice, Profile.Tuning); else Profile.I.Endless = EndlessRun.New(_choice, (int)(GD.Randi() >> 1)); _choice = 0; Profile.Save(); Again();
    }
    protected override bool Pressed(Key k)
    {
        if (_plates.Count == 0) return false; int n = (int)k - (int)Key.Key1; if (k is Key.Up or Key.Left) n = _choice - 1; if (k is Key.Down or Key.Right) n = _choice + 1; if (n < 0 || n >= _plates.Count) return k is Key.Up or Key.Down or Key.Left or Key.Right; if (n != _choice) { Sfx.Play("hover"); Pick(n); } return true;
    }

    protected override void Build() { _plates.Clear(); _ahead.Clear(); _choice = Math.Clamp(_choice, 0, 2); if (Picking) Offers(Run!); else if (Going) Camp(Run!); else Muster(); }

    /// <summary>A round as it looks from here. Nobody carries a flag in it: which ones come is for the player to find out in the fight.</summary>
    static Scenario Ahead(List<Troop> army, int round) { var s = new EndlessRun { Army = army, Round = round }.Fight(Profile.Tuning); for (int i = 0; i < s.Squads.Count; i++) s.Squads[i] = s.Squads[i] with { Captain = Flag.None, Band = 0 }; return s; }
    static string Name(Scenario s) => s.Title[(s.Title.IndexOf(':') + 2)..];
    static string Tries(int n) => n == 1 ? "1 try left" : $"{n} tries left";
    static string Record(int beaten) => Profile.I.EndlessBest is var best && best > beaten ? $"Your best is {Rounds(best)}" : beaten > 0 ? "Your best yet" : "";

    // ------------------------------------------------------------------ three to choose from, always on the left

    void Choices(IEnumerable<(string Name, string About, Troop[] Who)> all)
    {
        float h = (BodyTall - 16) / 3, w = Across(3); foreach (var (name, about, who) in all)
        {
            int n = _plates.Count; var (b, f) = MenuParts.Plate(name, () => Pick(n), w, h); Place(Left, b, X(0), Top + n * (h + 8)); _plates.Add((b, f)); b.GuiInput += e => { if (e is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left } && _choice == n) Enter(); };
            var l = Ui.Label(about, 17, Ui.Dim.Lightened(.12f), true); l.AddThemeConstantOverride("line_spacing", 0); f.With(Ui.Label(name, MenuParts.Fit(ThemeDB.FallbackFont, name, w - 96, 27)).At(24, 14), l.At(24, 52, w - 48, 72), Ui.Army(who.Select(a => (a.Kind, a.Count)), 0, 84).At(24, h - 100));
            f.Draw += () => MenuParts.Cap(f, new(f.Size.X - 20, 33), $"{n + 1}", _choice == n ? Ui.Accent : Ui.Quiet);
        }
    }
    void Pick(int n)
    {
        _choice = n; for (int i = 0; i < _plates.Count; i++) { MenuParts.Stand(_plates[i].B, i == n, false); _plates[i].Face.QueueRedraw(); }
        if (!_ahead.TryGetValue(n, out var s)) { var r = Picking ? new EndlessRun { Army = Run!.Army.ToList(), Round = Run.Round, Owed = true } : EndlessRun.New(n); r.Take(n, Profile.Tuning); _ahead[n] = s = Ahead(r.Army, r.Round); }
        Show(s); Words.Clear(); if (Picking) Won(Run!, s); else Begin(s); Armies(s);
    }

    // ------------------------------------------------------------------ before a run, and after one

    void Muster() { Choices(EndlessRun.Starts); Track(EndlessRun.Starts[_choice].Army.ToList(), 1); Pick(_choice); }
    void Begin(Scenario s)
    {
        int best = Profile.I.EndlessBest; string name = EndlessRun.Starts[_choice].Name;
        if (Run is { Over: true } was) { bool top = was.Beaten >= best && was.Beaten > 0; Title("The run is over", top ? Ui.Good : Ui.Bad, Record(was.Beaten), $"You beat {Rounds(was.Beaten)}", ""); Tell($"Go again with {char.ToLowerInvariant(name[0])}{name[1..]}, or pick another army on the left. The same rounds come, but not under the same flags."); }
        else { Title("New run", Ui.Accent, Record(0), name, _choice == 0 ? "The easiest army to start with." : "Harder to start with than the line."); Tell("Pick an army on the left. It has to last you."); }
        Rule(); Row("1", "Beat a round, and everybody still standing is patched up.", 24, Ui.Accent, 9); Row("2", "Then pick who joins you for the next one.", 24, Ui.Accent, 9); Row("3", $"You have {MenuText.Number(EndlessRun.MaxTries)} tries. A lost round costs one, and every {EndlessRun.Relief}th round you beat gives one back.", 24, Ui.Accent, 9);
    }

    // ------------------------------------------------------------------ between two rounds

    static readonly string[] Kinds = ["Guns, for hurting them from far off.", "Muscle, to stand in front of the rest.", "Something odd, for a trick or two."];
    void Offers(EndlessRun r) { var three = r.Offers(Profile.Tuning); Choices(three.Select((who, i) => (Troop.List(who), Kinds[i], who))); Track(r.Army, r.Round); Pick(_choice); }
    void Won(EndlessRun r, Scenario s) { Title($"Round {r.Beaten} won", Ui.Good, Record(r.Beaten), "Who joins you?", "Your wounded are patched up."); Tell("Pick one group on the left. Whoever you lose from now on stays lost."); Rule(); Row("Next", $"Round {r.Round}. {Name(s)}"); Row("Tries", $"{Tries(r.Tries)}, of {MenuText.Number(EndlessRun.MaxTries)}"); Row("Army", $"{MenuText.Everyone(s, 0)}"); }

    void Camp(EndlessRun r)
    {
        var camp = new PanelContainer(); Left.AddChild(camp.At(X(0), Top, Across(3), BodyTall)); var v = Inside(camp, 0); void Room(float h) => v.AddChild(new Control { CustomMinimumSize = new(0, h) }); static Label Middle(Label l) { l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.ExpandFill; return l; }
        int all = r.Army.Sum(a => a.Count); v.AddChild(new HBoxContainer().With(MenuParts.Small("Your army", MenuParts.Steel).Fill(), Ui.Label(all == 1 ? "1 unit" : $"{all} units", 17, Ui.Dim))); Room(12); float face = Math.Clamp(440f / Math.Max(1, r.Army.Count) - 8, 38, 68);
        // Every kind is one squad with the same number in every round, so the number stands first.
        foreach (var a in r.Army) { var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); var key = Middle(Ui.Label($"{EndlessRun.Number(a.Kind)}", 20, MenuParts.Shut)); key.CustomMinimumSize = new(14, 0); v.AddChild(row.With(key, UnitPicture.Framed(a.Kind, 0, face), Middle(Ui.Label(a.ToString(), 20)))); Room(8); }
        v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); v.AddChild(new Hairline(Ui.Line)); Room(10); v.AddChild(new HBoxContainer().With(Middle(Ui.Label("Tries left", 20)).Fill(), new TryMarks(r.Tries))); Room(4);
        var rule = Ui.Label($"Losing a round costs one, and so does walking out. Every {EndlessRun.Relief}th round you beat gives one back.", 17, Ui.Dim, true); rule.AddThemeConstantOverride("line_spacing", 0); v.AddChild(rule); Room(14); v.AddChild(Ui.Btn("Give up this run", GiveUp, 18)); Track(r.Army, r.Round);

        var s = _fight = r.Fight(Profile.Tuning); Show(Ahead(r.Army, r.Round)); Title($"Round {r.Round}", Ui.Accent, Record(r.Beaten), Name(s), ""); Tell(s.Brief); Space(6); Tell(s.Hint, 17, Ui.Dim.Lightened(.12f)); Rule();
        // Which flag it will be is for the player to see in the fight. Here they only learn that there is one, and what each of them means.
        if (s.Squads.Any(q => q.Captain != Flag.None)) { Tell("Their captains carry flags. You'll see which when they come.", 17); Space(6); foreach (var flag in new[] { Flag.Hound, Flag.Ram }) { string says = Flags.Says(flag); int at = says.IndexOf(':'); Row(says[..at], char.ToUpperInvariant(says[at + 2]) + says[(at + 3)..], 72, Ui.Accent, 2); } }
        Armies(s);
    }

    void GiveUp()
    {
        var ask = new Modal("Give up this run?", $"You've beaten {Rounds(Run!.Beaten)}. Your army goes home, and you start over from round 1.", 520); ask.Body.AddChild(new HBoxContainer().With(Ui.Btn("Give up", () => { ask.Close(); Profile.I.Endless!.Tries = 0; Profile.Save(); Again(); }, 20), Ui.Btn("Keep going", ask.Close, 20))); ask.On(this);
    }

    // ------------------------------------------------------------------ the rounds along the bottom

    /// <summary>Twelve rounds side by side. Those that have been reached in any run show what they are, because the order never changes.</summary>
    void Track(List<Troop> army, int now)
    {
        int best = Profile.I.EndlessBest, from = Math.Max(1, now - 7); var name = Ui.Label("The rounds come in the same order every time", 17, new("b4bfc7")); Strip.AddChild(name.At(X(0), Base + 14)); float left = name.GetCombinedMinimumSize().X + 14; Strip.AddChild(new Hairline(Ui.Line).At(X(0) + left, Base + 27, Across(12) - left, 2));
        for (int i = 0; i < 12; i++) { int n = from + i; Strip.AddChild(new RoundTile(n, n <= Math.Max(now, best + 1) ? Ahead(army, n) : null, n.CompareTo(now)).At(X(i), Base + 48, Cell, 152)); }
    }

    /// <summary>One round: behind the player, the one to come, or still out of reach.</summary>
    sealed partial class RoundTile : Control
    {
        readonly int _n, _side; readonly Scenario? _s;
        public RoundTile(int n, Scenario? s, int side) { _n = n; _s = s; _side = side; MouseFilter = MouseFilterEnum.Ignore; var l = Ui.Label(s == null ? "" : Name(s), 17, side > 0 ? MenuParts.Shut : null, true); l.AddThemeConstantOverride("line_spacing", -2); this.With(l.At(12, 97, Cell - 18, 48), Ui.Label($"{n}", 20, side > 0 ? MenuParts.Shut : null).At(12, 4)); }
        public override void _Draw()
        {
            var f = ThemeDB.FallbackFont; DrawStyleBox(Ui.Theme.GetStylebox(_side == 0 ? "pressed" : _side < 0 ? "normal" : "disabled", "Button"), new(Vector2.Zero, Size)); if (_s != null) MenuParts.Plan(this, new(10, 34, Size.X - 20, 58), _s, _side > 0 ? .55f : 1); else DrawString(f, new(0, 74), "?", HorizontalAlignment.Center, Size.X, 26, Ui.Quiet);
            if (_side < 0) IconBtn.Paint(this, Glyph.Tick, new(Size.X - 18, 18), 5.5f, Ui.Good); else { bool back = _n % EndlessRun.Relief == 0; string t = _side == 0 ? "Next" : back ? "+1 try" : ""; DrawString(f, new(Size.X - 12 - MenuParts.Width(f, t, 16), 24), t, HorizontalAlignment.Left, -1, 16, _side == 0 ? Ui.Accent : MenuParts.Shut); }
            if (_side == 0) DrawRect(new(1, -1, Size.X - 2, 4), Ui.Accent);
        }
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
