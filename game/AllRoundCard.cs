using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>One package against a range of enemies: where it is strong, where it is weak, and how much of that is the package's doing. Clicking a row opens that fight.</summary>
public partial class AllRoundCard : VBoxContainer
{
    static readonly UnitKind[] Kinds = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Lobber, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer, UnitKind.Decoy];
    /// <summary>What each package scored last time, and the time before its latest change.</summary>
    static readonly Dictionary<(string, UnitKind), (string Print, int[] Rates, int[]? Before)> Known = new();

    Package _p; readonly Modal? _m; UnitKind _kind; public UnitKind Kind => _kind;
    /// <summary>Inside a page: the row that is being shown there, and what to do when another is clicked.</summary>
    public string Shown = Last; static string Last = "brawlers"; public Action? Picked; public bool Talks = true; bool Small => _m == null; readonly List<(Button B, string Id)> _keys = new(); AllRound _t = null!; int _drawn = -1; bool _kept; int[]? _was; string _print = ""; readonly HBoxContainer _who = new(); readonly VBoxContainer _rows = new(); readonly Label _say = Ui.Label("", 20, null, true), _foot = Ui.Label("", 17, Ui.Dim, true); readonly List<(Bar Bar, Label Rate, Label Was)> _cells = new();

    public static void Open(Node host, Package p, UnitKind? kind)
    {
        var m = new Modal($"{p.Name}, against everyone", $"Every fight costs both sides about the same. {AllRound.Runs} varied starts each, so give or take 15 points.", 1260); var c = new AllRoundCard(p, kind is { } k && Kinds.Contains(k) ? k : AllRound.For(p), m); m.Body.AddChild(c); m.Closed += () => c._t.Cancel(); m.On(host);
    }
    AllRoundCard(Package p, UnitKind kind, Modal m) { (_p, _kind, _m) = (p, kind, m); AddThemeConstantOverride("separation", 12); }
    /// <summary>For the side of a page.</summary>
    public AllRoundCard(Package p, UnitKind? kind) { _p = p; _kind = Best(p, kind); AddThemeConstantOverride("separation", 8); }
    static UnitKind Best(Package p, UnitKind? kind) => kind is { } k && Kinds.Contains(k) ? k : AllRound.For(p);
    /// <summary>Another package, or the same one after a change.</summary>
    public void Take(Package p, UnitKind? kind) { bool same = ReferenceEquals(p, _p) || p.Name == _p.Name; _p = p; if (!same) _kind = Best(p, kind); if (IsInsideTree()) Start(); }
    public void Stop() => _t?.Cancel();
    /// <summary>Closing the game with the table still playing: its last fights end before our code is gone.</summary>
    public override void _ExitTree() { Stop(); try { _t?.Work.Wait(2000); } catch (AggregateException) { } }
    /// <summary>The fight of the row being shown.</summary>
    public Matchup Fight() => AllRound.Setup(_kind, _p, AllRound.Foes.FirstOrDefault(f => f.Id == Shown) ?? AllRound.Foes[0], Profile.Tuning);

    public override void _Ready()
    {
        _who.AddThemeConstantOverride("separation", 6); _rows.AddThemeConstantOverride("separation", Small ? 3 : 4); if (Small) _say.AddThemeFontSizeOverride("font_size", 17); _say.CustomMinimumSize = new(Small ? 540 : 1200, Small ? 70 : 58); if (Small) _say.AddThemeConstantOverride("line_spacing", 0); _say.Visible = Talks; _say.VerticalAlignment = VerticalAlignment.Center; this.With(_who, _rows, _say, _foot); Start();
    }

    void Start()
    {
        _t?.Cancel(); _keys.Clear(); _t = new AllRound(_kind, _p, Profile.Tuning); _drawn = -1; _kept = false; _cells.Clear(); _who.Clear(); _rows.Clear(); var bare = _p.Clone(); bare.Name = bare.Note = ""; _print = bare.ToJson() + Profile.Tuning.ToJson(); _was = Known.TryGetValue((_p.Name, _kind), out var old) ? old.Print == _print ? old.Before : old.Rates : null;
        if (!Small) { var by = Ui.Label("Run by", 18, Ui.Dim); by.SizeFlagsVertical = SizeFlags.ShrinkCenter; _who.AddChild(by); } int face = Small ? 49 : 54; foreach (var k in Kinds) { var x = k; var b = new Button { CustomMinimumSize = new(face, face), FocusMode = FocusModeEnum.None, TooltipText = Small ? $"Run by {RuleText.TypeNames(k)}" : Plural(k) }; b.SetMeta("says", "Run by " + RuleText.TypeNames(k)); if (k == _kind) Skin.On(b); b.Pressed += () => { Sfx.Play("click"); if (_kind == x) return; _kind = x; Start(); Picked?.Invoke(); }; var pic = Ui.Portrait(k, 0, face - 12); b.AddChild(pic); pic.Position = new(6, 6); _who.AddChild(b); }
        var ours = Ui.Label("  " + string.Join(" and ", _t.Rows[0].Fight.Ours.Select(e => $"{e.Count} {(e.Count == 1 ? e.Kind.ToString().ToLowerInvariant() : RuleText.TypeNames(e.Kind))}")), 20); ours.SizeFlagsVertical = SizeFlags.ShrinkCenter; if (Small) ours.QueueFree(); else _who.AddChild(ours);
        bool open = Small || Main.I.Current is not BattleScreen; foreach (var r in _t.Rows) _rows.AddChild(Row(r, open)); _foot.Visible = !Small; Mark(); _foot.Text = $"The white line is the same units with no package.{(_was != null ? " \"Was\" is this package before you changed it." : "")}{(open ? " Click a row to open that fight and work on it." : "")}";
    }
    static string Plural(UnitKind k) { string s = RuleText.TypeNames(k); return char.ToUpperInvariant(s[0]) + s[1..]; }

    Button Row(AllRound.Row r, bool open)
    {
        var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new(0, Small ? 31 : 46), Disabled = !open, MouseDefaultCursorShape = open ? CursorShape.PointingHand : CursorShape.Arrow }; b.SetMeta("says", r.Foe.Name); foreach (var s in new[] { "normal", "disabled" }) b.AddThemeStyleboxOverride(s, Ui.Box(Ui.Raised, 4, 3, Ui.Line)); b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Hover, 4, 3, Ui.Accent)); b.Pressed += () => { Sfx.Play("click"); if (!Small) { Go(r.Foe); return; } Shown = Last = r.Foe.Id; Mark(); Picked?.Invoke(); }; _keys.Add((b, r.Foe.Id));
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; h.AddThemeConstantOverride("separation", Small ? 8 : 12); b.AddChild(h.Full()); h.OffsetLeft = 8; h.OffsetRight = -14; var who = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new(Small ? 108 : 134, 0) }; who.AddThemeConstantOverride("separation", Small ? 3 : 5);
        foreach (var e in r.Fight.Theirs) { who.AddChild(Ui.Portrait(e.Kind, 1, Small ? 27 : 36)); var n = Ui.Label(e.Count.ToString(), Small ? 16 : 18, Ui.Dim); n.CustomMinimumSize = new(Small ? 20 : 24, 0); n.SizeFlagsVertical = SizeFlags.ShrinkCenter; who.AddChild(n); }
        Label Cell(string s, float w, int size, Color c, HorizontalAlignment al) { var l = Ui.Label(s, size, c); l.CustomMinimumSize = new(w, 0); l.HorizontalAlignment = al; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; l.MouseFilter = MouseFilterEnum.Ignore; return l; }
        var bar = new Bar { SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new(Small ? 60 : 300, Small ? 16 : 20), MouseFilter = MouseFilterEnum.Ignore }.Fill(); var rate = Cell("", Small ? 48 : 66, Small ? 17 : 21, Ui.Text, HorizontalAlignment.Right); var was = Cell("", Small ? 58 : 84, Small ? 15 : 17, Ui.Dim, HorizontalAlignment.Left); h.With(who, Cell(char.ToUpperInvariant(r.Foe.Name[0]) + r.Foe.Name[1..], Small ? 220 : 270, Small ? 17 : 19, Ui.Text, HorizontalAlignment.Left), bar, rate, was); _cells.Add((bar, rate, was)); return b;
    }

    /// <summary>Lights the row whose fight is on show.</summary>
    void Mark() { if (Small) foreach (var (b, id) in _keys) b.AddThemeStyleboxOverride("normal", id == Shown ? Ui.Box(Ui.Lit, 4, 3, Ui.Accent) : Ui.Box(Ui.Raised, 4, 3, Ui.Line)); }

    public override void _Process(double dt)
    {
        if (_t.Error is { } e) { GD.PushError(e.ToString()); return; } if (_t.Done == _drawn) return; _drawn = _t.Done; bool done = _drawn == _t.Total;
        for (int i = 0; i < _cells.Count; i++)
        {
            var r = _t.Rows[i]; var (bar, rate, was) = _cells[i]; if (r.N == 0) continue; int pc = (int)MathF.Round(r.Rate * 100); var c = r.Rate >= .6f ? Ui.Good : r.Rate >= .4f ? Ui.Accent : Ui.Bad; (bar.Rate, bar.Bare, bar.Tint) = (r.Rate, r.BareRate, done ? c : c.Darkened(.25f)); bar.QueueRedraw(); rate.Text = $"{pc}%"; rate.AddThemeColorOverride("font_color", done ? c : Ui.Dim);
            if (done && _was != null) { was.Text = _was[i] == pc ? "same" : $"was {_was[i]}%"; was.AddThemeColorOverride("font_color", pc > _was[i] + 10 ? Ui.Good : pc < _was[i] - 10 ? Ui.Bad : Ui.Dim); }
        }
        _say.Text = done ? _p.Attack.Count + _p.Reflexes.Count == 0 ? "This is how they do by themselves. A package has to beat these numbers." : _t.Verdict(Small) : $"Playing: {_drawn} of {_t.Total} fights..."; _say.AddThemeColorOverride("font_color", done ? Ui.Text : Ui.Dim);
        if (done && !_kept) { _kept = true; Known[(_p.Name, _kind)] = (_print, _t.Rows.Select(r => (int)MathF.Round(r.Rate * 100)).ToArray(), _was); }
    }

    /// <summary>Opens the fight of one row in the lab, with the very package that was tested, so a change there is a change to it.</summary>
    void Go(AllRound.Foe foe) { _m?.Close(); InLab(AllRound.Setup(_kind, _p, foe, Profile.Tuning)); }
    public static void InLab(Matchup x) { Profile.I.Matchup = x.ToJson(); Profile.Save(); PackagesScreen.Hide(); Main.I.Show(new LabScreen(x.Build())); }

    sealed partial class Bar : Control
    {
        public float Rate, Bare; public Color Tint = Ui.Dim;
        public override void _Draw() { DrawRect(new(0, 3, Size.X, Size.Y - 6), Ui.Inset); DrawRect(new(0, 3, Size.X * Rate, Size.Y - 6), Tint with { A = .75f }); foreach (float q in new[] { .25f, .5f, .75f }) DrawLine(new(Size.X * q, 3), new(Size.X * q, Size.Y - 3), new(0, 0, 0, .35f), 1); float x = Math.Clamp(Size.X * Bare, 1, Size.X - 1); DrawLine(new(x, 0), new(x, Size.Y), Colors.White, 2); }
    }
}
