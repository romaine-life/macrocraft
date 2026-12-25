using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>One unit's page: itself on the stand, its numbers beside everyone else's, what sets it apart, how to use it, its packages, and how it does against each of the others.</summary>
public partial class GuideUnit : GuidePage
{
    readonly UnitKind _k; UnitKind _foe; /// <summary>The enemy picked by hand, which stays picked from page to page.</summary>
    static UnitKind? _picked; Package _pack = null!; readonly List<(Button B, Control Face, UnitKind Kind)> _tiles = new(); readonly List<(Button B, Package P)> _keys = new(); readonly Label _note = Ui.Label("", 17, new("b4bfc7"), true); readonly GuideRules _rules = new(); Button _keep = null!; Label _under = null!; UnitGuide.Page _w = null!;
    public GuideUnit(UnitKind k) => _k = k;
    public override string Keys => "Up and Down turn the page   ·   Left and Right pick an enemy   ·   Enter tries it in the lab   ·   Esc closes";

    public override void _Ready()
    {
        _w = UnitGuide.Of(_k, Profile.Tuning); var s = Profile.Tuning[_k]; Stand.Doing = null; Stand.Show((_k, 0, Flag.None)); var p = GuideScreen.Picture; AddChild(Ui.Label(s.Name, 46).At(p.Position.X + 24, p.Position.Y + 12)); AddChild(Ui.Label($"{s.Cost:0} minerals", 18, new("b4bfc7")).At(p.Position.X + 26, p.Position.Y + 76)); Caption(_w.Role, "");
        var v = Words(); Head(v, "Next to the others"); v.AddChild(new GuideBars(_k, Say) { CustomMinimumSize = new(0, 122) }); Space(v, 14); v.AddChild(new Hairline(Ui.Line)); Space(v, 12);
        bool active = AbilityBar.Active([_k]) != null; Head(v, active ? "Its ability" : "What sets it apart"); var title = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; title.AddThemeConstantOverride("separation", 10); if (active) title.AddChild(Key(Game.Keys.Map.Cap("ability"))); title.AddChild(Ui.Label(_w.Trick, 20)); v.AddChild(title); Space(v, 2); var what = Ui.Label(_w.What, 18, new("c9d2d9"), true); what.AddThemeConstantOverride("line_spacing", 0); v.AddChild(what); Space(v, 14);
        Head(v, "By hand"); foreach (var line in _w.Hand) { Point(v, Game.Keys.Map.InWords(line)); Space(v, 2); } Space(v, 12); v.AddChild(new Hairline(Ui.Line)); Space(v, 12);
        var have = Profile.Shelf.Game().Concat(Profile.Shelf.Foes()).Select(x => x.P.Name).ToHashSet(); /* The usual one is what the numbers were measured with, so it always stands here. The others come as they are handed out. */ var packs = UnitGuide.Packs(_k).Where((p, i) => i == 0 || have.Contains(p.Name)).ToList(); Head(v, packs.Count == 1 ? "Its package" : "Packages for it"); _chips.AddThemeConstantOverride("h_separation", 6); _chips.AddThemeConstantOverride("v_separation", 6); v.AddChild(_chips); foreach (var x in packs) Chip(x); if (packs.Count < UnitGuide.Packs(_k).Count) { var more = Ui.Label($" {UnitGuide.Packs(_k).Count - packs.Count} more to find", 17, Ui.Dim); more.SizeFlagsVertical = SizeFlags.ShrinkCenter; more.MouseFilter = MouseFilterEnum.Pass; more.TooltipText = "Fights hand them out, and so does every drill you solve."; _chips.AddChild(more); } Yours(); Space(v, 8); _note.AddThemeConstantOverride("line_spacing", 0); v.AddChild(_note);
        Space(v, 8); v.AddChild(_rules); Space(v, 10); _keep = Ui.Btn("Keep a copy", Keep, 17); v.AddChild(new HBoxContainer().With(Ui.Btn("Read its rules", () => PackagePicker.Read(this, _pack), 17), _keep));
        Row(); var go = Go("Try it in the lab", X(10), Across(2)); _under = go.Under; Choose(_keys.Select(q => q.P).FirstOrDefault(p => p.Name == _chosen) ?? packs[0]); Face(_picked is { } was && was != _k ? was : Closest());
    }

    static Control Key(string cap) { var p = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore }; var box = Ui.Box(new(1, 1, 1, .07f), 0, 2, MenuParts.Steel); box.ContentMarginLeft = box.ContentMarginRight = 9; box.ContentMarginTop = 1; box.ContentMarginBottom = 2; p.AddThemeStyleboxOverride("panel", box); return p.With(Ui.Label(cap, 18, Colors.White)); }
    /// <summary>The enemy it does most evenly against, where a better package would tell.</summary>
    UnitKind Closest() => Strengths.Kinds.Where(k => k != _k).MinBy(k => Math.Abs((Strengths.Of(_k, k)?.All.Wins ?? 100) - 50));

    // ------------------------------------------------------------------ how it does with this package

    StrengthRun? _run; int _seen = -1; bool _changed; Action<string> _rowSays = _ => { }; static readonly List<System.Threading.Tasks.Task> Going = new(); static bool _minded;
    /// <summary>Wins in a hundred: as measured beforehand for the usual package and the game's own numbers, and otherwise as they are being played now.</summary>
    int? Wins(UnitKind k) => _run != null ? _run.Wins(k) : Strengths.Of(_k, k)?.All.Wins;
    void Measure()
    {
        _run?.Cancel(); _run = null; _seen = -1; _changed = Changed; if (_changed || Own(_pack) || _pack.Name != Packages.Usual(_k, false)?.Name)
        {
            _run = new(_k, _pack, Profile.Tuning); Going.RemoveAll(t => t.IsCompleted); Going.Add(_run.Work);
            // The game may be closed at any moment. Nothing of ours may still be running while the engine is taken apart.
            if (!_minded) { _minded = true; GetTree().Root.TreeExiting += () => { try { System.Threading.Tasks.Task.WaitAll(Going.ToArray(), 1000); } catch (AggregateException) { } }; }
        }
        SayRow();
    }
    void SayRow()
    {
        string with = Strengths.Beside(_k) is null ? "" : $", {GuideWords.Army(Strengths.Setup(_k, _k, Profile.Tuning).Ours)} together"; int each = _run == null ? 0 : _run.Done / Math.Max(1, _run.Total / StrengthRun.Runs);
        _rowSays($"Against the others for the same money{with}, on {_pack.Name}{(_changed ? " and with your numbers" : "")}. {(_run == null ? "Wins of 100 measured fights" : _run.Finished ? $"Wins of 100, going by {StrengthRun.Runs} fights played just now" : $"Playing them now, {each} of {StrengthRun.Runs}")}");
    }
    public override void _Process(double d) { if (_run == null) return; int now = _run.Done + (_run.Finished ? 1 : 0); if (now == _seen) return; _seen = now; SayRow(); foreach (var (_, face, _) in _tiles) face.QueueRedraw(); }
    public override void _ExitTree() => _run?.Cancel();

    // ------------------------------------------------------------------ packages

    readonly HFlowContainer _chips = new(); Label? _yours; static string? _chosen;
    void Chip(Package x) { var b = Ui.Btn(x.Name, () => Choose(x), 17); _chips.AddChild(b); _keys.Add((b, x)); }
    /// <summary>The player's own packages for this unit, the newest ones, after those of the game.</summary>
    void Yours()
    {
        foreach (var x in UnitGuide.Yours(_k, Profile.Mine).TakeLast(3)) if (!_keys.Any(q => ReferenceEquals(q.P, x))) { if (_yours == null) { _yours = Ui.Label(" Yours", 17, Ui.Dim); _yours.SizeFlagsVertical = SizeFlags.ShrinkCenter; _chips.AddChild(_yours); } Chip(x); }
    }
    static bool Own(Package p) => Profile.Mine.Any(q => ReferenceEquals(q, p));
    void Choose(Package p)
    {
        _pack = p; _chosen = p.Name; foreach (var (b, x) in _keys) { MenuParts.Stand(b, x == p, false); b.AddThemeColorOverride("font_color", x == p ? Ui.Accent : Ui.Text); } _note.Text = p.Note; _rules.Show(p); _keep.Text = Own(p) ? "Change it" : "Keep a copy"; _keep.TooltipText = Own(p) ? "Opens it among your packages." : "Puts it among your own packages, to use or change."; Measure(); foreach (var (_, face, _) in _tiles) face.QueueRedraw(); Under();
    }
    void Keep()
    {
        if (Own(_pack)) { string name = _pack.Name; GuideScreen.Toggle(); PackagesScreen.Open(name); return; }
        var c = _pack.Clone(); c.Name = PackageEditor.FreeName(_pack.Name); Profile.Mine.Add(c); Profile.Save(); Yours(); Choose(c); Say($"“{c.Name}” is yours now. Change it, come back, and see what that did to its results.");
    }

    // ------------------------------------------------------------------ against the others

    void Row()
    {
        var t = Profile.Tuning; _rowSays = RowName("", X(0), Across(10)); const float h = 152; var f = ThemeDB.FallbackFont;
        for (int i = 0; i < Strengths.Kinds.Length; i++)
        {
            var k = Strengths.Kinds[i]; var (b, face) = MenuParts.Plate("v " + GuideWords.Name(k), () => { _picked = k == _k ? null : k; Face(k); }, MenuScreen.Cell, h); AddChild(b.At(X(i % 10), GuideScreen.Base + 48)); _tiles.Add((b, face, k)); face.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            Explain(b, () => k == _k ? "The same on both sides. Good for trying one package against another." : Wins(k) is { } n ? GuideWords.Result(Strengths.Setup(_k, k, t), n, _run != null) + (_run == null && Strengths.Beside(_k) is { } a && a.Kind != k && Strengths.Of(a.Kind, k) is { } alone ? $" For the same money without them, {RuleText.TypeNames(a.Kind)} win {alone.All.Wins}." : "") : "Not played yet.");
            face.Draw += () =>
            {
                bool on = _foe == k; float w = face.Size.X; if (k != _k && Wins(k) is { } got)
                {
                    // Still being played: the number is there, but pale.
                    var (word, tint) = GuideWords.Verdict(got); if (_run is { Finished: false }) tint.A = .5f; face.DrawString(f, new(12, 25), word, HorizontalAlignment.Left, -1, 17, tint); string n = $"{got}"; face.DrawString(f, new(w - 12 - MenuParts.Width(f, n, 17), 25), n, HorizontalAlignment.Left, -1, 17, Ui.Text with { A = tint.A }); face.DrawRect(new(12, 33, w - 24, 4), new("4a2a22")); face.DrawRect(new(12, 33, (w - 24) * got / 100f, 4), tint);
                }
                else face.DrawString(f, new(12, 25), k == _k ? "Itself" : "...", HorizontalAlignment.Left, -1, 17, MenuParts.Shut);
                face.DrawTextureRect(UnitPicture.Whole(k, 1), new(w / 2 - 44, 37, 88, 88), false, new(1, 1, 1, k == _k ? .45f : 1)); face.DrawString(f, new(0, h - 11), GuideWords.Name(k), HorizontalAlignment.Center, w, 17, on ? Colors.White : k == _k ? MenuParts.Shut : new("c9d2d9")); if (on) face.DrawRect(new(1, -1, w - 2, 4), Ui.Accent);
            };
        }
    }
    void Face(UnitKind k) { _foe = k; foreach (var (b, face, x) in _tiles) { MenuParts.Stand(b, x == k, false); face.QueueRedraw(); } Under(); }
    public override void Side(int by) { int i = Array.IndexOf(Strengths.Kinds, _foe); var k = Strengths.Kinds[Math.Clamp(i + by, 0, Strengths.Kinds.Length - 1)]; _picked = k == _k ? null : k; Face(k); }

    Matchup Fight() => Strengths.Setup(_k, _foe, Profile.Tuning, _pack);
    void Under() { if (_under == null) return; var m = Fight(); _under.Text = $"{GuideWords.Army(m.Ours)} on {_pack.Name}, against {GuideWords.Army(m.Theirs)}"; }
    public override void Enter() => Lab(Fight());
}

/// <summary>The first rules of a package, as many as there is room for.</summary>
public partial class GuideRules : Control
{
    Package? _p; public GuideRules() { MouseFilter = MouseFilterEnum.Ignore; SizeFlagsVertical = SizeFlags.ExpandFill; }
    public void Show(Package p) { _p = p; QueueRedraw(); }
    public override void _Draw()
    {
        if (_p is not { } p) return; var f = ThemeDB.FallbackFont; var rules = p.Attack.Count > 0 ? p.Attack : p.LeftAlone; const int size = 17; const float line = 23; float y = 0, wide = Size.X - 26;
        for (int i = 0; i < rules.Count; i++)
        {
            string s = RuleText.Describe(rules, i); float high = MathF.Ceiling(f.GetMultilineStringSize(s, HorizontalAlignment.Left, wide, size).Y / f.GetHeight(size) - .01f) * line; int left = rules.Count - i;
            // The last line says how many there are still to come.
            if (y + high + (left > 1 ? line : 0) > Size.Y) { if (y + line <= Size.Y) DrawString(f, new(26, y + 17), i == 0 ? $"{left} {(left == 1 ? "rule" : "rules")}." : $"and {left} more.", HorizontalAlignment.Left, -1, size, MenuParts.Shut); return; }
            DrawString(f, new(2, y + 17), $"{i + 1}", HorizontalAlignment.Left, -1, size, MenuParts.Steel); DrawMultilineString(f, new(26, y + 17), s, HorizontalAlignment.Left, wide, size, -1, new("b4bfc7")); y += high;
        }
    }
}

/// <summary>One unit's numbers beside everyone else's: five small charts, with a bar for each unit in the order of the list.</summary>
public partial class GuideBars : Control
{
    readonly UnitKind _k; readonly Action<string?> _say; int _on = -1, _bar = -1; float _t;
    public GuideBars(UnitKind k, Action<string?> say) { _k = k; _say = say; MouseFilter = MouseFilterEnum.Pass; }
    static float Rate(UnitStats s) => s.Damage / MathF.Max(.1f, s.Cooldown); static float Reach(UnitStats s) => MathF.Max(s.Range, s.Reach); static string N(float v) => v.ToString("0.##");
    static readonly (string Name, Func<UnitStats, float> Of, Func<UnitStats, UnitKind, string> Big, Func<UnitStats, UnitKind, string> Says)[] Charts =
    [
        ("Health", s => s.Hp, (s, _) => N(s.Hp), (s, _) => $"{N(s.Hp)} health."),
        ("Damage", Rate, (s, k) => s.Damage <= 0 ? "none" : k == UnitKind.Keg ? $"{N(s.Damage)} once" : $"{Rate(s):0.#} /s", (s, k) => s.Damage <= 0 ? "It doesn't hurt anybody by itself." : k == UnitKind.Keg ? $"{N(s.Damage)} damage to everyone in the blast, once." : $"{N(s.Damage)} damage every {N(s.Cooldown)} seconds{(s.Splash > 0 ? ", to every enemy in the blast" : "")}{(s.PlantedReload < 1 ? ", if it keeps moving" : "")}."),
        ("Reach", Reach, (s, _) => Reach(s) < 1 ? "close" : N(Reach(s)), (s, k) => k switch { UnitKind.Harpooner => $"The hook reaches {N(s.Reach)}. Its own blows only reach {N(s.Range)}.", UnitKind.Medic => $"Its beam reaches {N(s.Reach)}.", UnitKind.Jammer => $"Its field reaches {N(s.Reach)}.", _ => Reach(s) < 1 ? "It has to stand right beside its target." : $"It hits from up to {N(s.Range)} away{(s.MinRange > 0 ? $", but not closer than {N(s.MinRange)}" : "")}. It sees {N(s.Sight)}." }),
        ("Speed", s => s.Speed, (s, _) => N(s.Speed), (s, _) => $"It walks {N(s.Speed)} a second."),
        ("Cost", s => s.Cost, (s, _) => N(s.Cost), (s, _) => $"{N(s.Cost)} minerals."),
    ];
    const float Gap = 16; float Wide => (Size.X - Gap * (Charts.Length - 1)) / Charts.Length;
    public override void _Process(double d) { if (_t < 1) { _t = MathF.Min(1, _t + (float)d * 4); QueueRedraw(); } }
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseMotion m) { int i = Math.Clamp((int)(m.Position.X / (Wide + Gap)), 0, Charts.Length - 1), n = Strengths.Kinds.Length, bar = m.Position.Y < 54 ? -1 : (int)((m.Position.X - i * (Wide + Gap)) / (Wide / n)); if (bar >= n) bar = -1; if (i == _on && bar == _bar) return; (_on, _bar) = (i, bar); var k = bar < 0 ? _k : Strengths.Kinds[bar]; string says = Charts[i].Says(Profile.Tuning[k], k); _say(k == _k ? says : $"{GuideWords.Name(k)}: {char.ToLowerInvariant(says[0])}{says[1..]}"); QueueRedraw(); } }
    public override void _Notification(int what) { if (what == NotificationMouseExit) { _on = _bar = -1; _say(null); QueueRedraw(); } }
    public override void _Draw()
    {
        var f = ThemeDB.FallbackFont; var t = Profile.Tuning; float w = Wide, px = MenuParts.Px(this), floor = Size.Y - 2; float On(float v) => MathF.Round(v * px) / px; float ease = 1 - MathF.Pow(1 - _t, 3);
        for (int c = 0; c < Charts.Length; c++)
        {
            var (name, of, big, _) = Charts[c]; float x = c * (w + Gap); DrawString(f, new(x, 17), name, HorizontalAlignment.Left, -1, 17, _on == c ? Colors.White : Ui.Dim.Lightened(.1f)); DrawString(Ui.Heading, new(x, 48), big(t[_k], _k), HorizontalAlignment.Left, -1, 28, Colors.White);
            // A bomb that goes off once is off this scale, so it only fills it.
            float most = Strengths.Kinds.Where(k => c != 1 || k != UnitKind.Keg).Max(k => of(t[k])), step = w / Strengths.Kinds.Length;
            for (int i = 0; i < Strengths.Kinds.Length; i++) { var k = Strengths.Kinds[i]; float v = MathF.Min(1, of(t[k]) / MathF.Max(.01f, most)), h = MathF.Max(2, v * (floor - 60) * (k == _k ? ease : 1)); DrawRect(new(On(x + i * step), On(floor - h), On(step - 3), On(h)), k == _k ? Ui.Mine.Lightened(.28f) : _on == c && _bar == i ? new("8fa1ae") : new("3f4d59")); }
            DrawRect(new(x, On(floor), w - 3, 1 / px), Ui.Line);
        }
    }
}
