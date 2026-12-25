using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>The short war being played, the most fights ever won in one, and the rule a lost war left for the next.</summary>
    public ShortWar? War { get; set; } public int WarBest { get; set; } public Rule? WarGift { get; set; }
}

/// <summary>
/// The pages of a short war, laid out like the main menu: picking an army, the fight to come with your two keys, taking one rule from whoever was beaten, and the end.
/// The picture plays the fight to come with nobody steering, and the strip along the bottom shows all seven who have to be beaten.
/// </summary>
public partial class ShortWarScreen : FightRoom
{
    static ShortWar? War => Profile.I.War is { Sound: true } w ? w : null; static Tuning T => Profile.Tuning;
    int _choice, _key, _gone = -1; bool _busy; List<Rule> _spoils = new(); readonly List<(Button B, Control Face)> _plates = new(); readonly string[] _names = ["", ""]; readonly Dictionary<(int, int, int), Scenario> _ahead = new(); Control? _lands, _leaves;

    public static Node Battle(bool again) => War is { Over: false, Owed: false } w ? new ShortWarBattle(w.Fight(T)) { Again = again } : new ShortWarScreen();
    public static int Beaten(ShortWar w) => w.Won ? ShortWar.Fights : w.Round + (w.Owed ? 1 : 0);
    static string Fights(int n) => n == 1 ? "1 fight" : $"{n} fights";
    static string Best => Profile.I.WarBest switch { 0 => "", ShortWar.Fights => "You have won a whole war", var n => $"Your best: {Fights(n)}" };
    static string Cap(int key) => Macrocraft.Game.Keys.Map.Cap("package" + (key + 1)); static string Name(int key) => key == 0 ? "First key" : "Second key";
    bool Picking => War is { Over: false, Owed: true }; bool Ended => War is { Over: true };

    protected override Rect2 Picture => new(X(3), Top, Across(6), BodyTall);
    protected override (string, string, string) Heading => ("Short war", "Seven even fights. Only your rules and your hands decide.", "Beat somebody, and take one rule from their package.");
    protected override string Keys => War == null ? "Up and Down choose an army   ·   Enter starts   ·   Esc goes back to the main menu" : Picking ? "Up and Down choose a rule   ·   Left and Right choose the key   ·   1, 2 or 3 choose what goes out   ·   Enter takes it" : Ended ? "Enter goes on   ·   Esc goes back to the main menu" : $"Enter starts   ·   {Cap(0)} and {Cap(1)} show each key in the picture   ·   Esc goes back to the main menu, and your war waits here";
    protected override string Verb => War == null ? "Start the war" : Ended ? War!.Won ? "Keep them" : "Go on" : Picking ? _spoils.Count == 0 ? "Go on" : "Take it" : "Fight";

    protected override void Enter()
    {
        if (_busy) return; if (War is not { } w) { Profile.I.War = ShortWar.New(_choice, (int)(GD.Randi() >> 1), Profile.I.WarGift); Profile.I.WarGift = null; Turn(); }
        else if (w.Over) { Keep(w); Profile.I.War = null; Turn(); } else if (!w.Owed) Main.I.Fight(w.Fight(T)); else if (_spoils.Count == 0) { w.Leave(); Turn(); } else Carry(w);
    }
    /// <summary>On to the next page.</summary>
    void Turn() { _choice = _key = 0; _gone = -1; _busy = false; Profile.Save(); Again(); }
    protected override bool Pressed(Key k)
    {
        if (_busy || Ended) return false; int by = k == Key.Up ? -1 : k == Key.Down ? 1 : 0;
        if (by != 0) { int n = Math.Clamp(_choice + by, 0, Math.Max(0, _plates.Count - 1)); if (n != _choice) { Sfx.Play("hover"); Point(n); } return true; }
        if (Picking && k is Key.Left or Key.Right or Key.Q or Key.W) { Aim(k is Key.Left or Key.Q ? 0 : 1); return true; } if (Picking && k is >= Key.Key1 and <= Key.Key3) { Out((int)(k - Key.Key1)); return true; }
        if (War is { Owed: false } && k is Key.Q or Key.W) { _key = k == Key.Q ? 0 : 1; Sfx.Play("hover"); Play(); return true; } return false;
    }
    void Aim(int key) { if (_key == key || _spoils.Count == 0) return; _key = key; _gone = -1; Sfx.Play("hover"); Point(_choice); }
    void Out(int place) { if (War is not { } w || _spoils.Count == 0 || w.Room(_key) || w.Clash(_key, _spoils[_choice]) >= 0 || place >= w.On(_key).Count) return; _gone = place; Sfx.Play("hover"); Point(_choice); }

    protected override void Build() { _plates.Clear(); _ahead.Clear(); _lands = _leaves = null; Track(); if (War is not { } w) Muster(); else if (w.Over) End(w); else if (w.Owed) Spoils(w); else Camp(w); }

    // ------------------------------------------------------------------ the picture

    /// <summary>A fight with one package on everybody of ours, as nobody's hands would play it.</summary>
    Scenario Shown(ShortWar w, Package p, int round) { var s = w.Fight(T, round); s.Given.Clear(); p.Name = p.Name == "First" ? Name(0) : Name(1); for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i].Team == 0) s.Squads[i] = s.Squads[i] with { Package = p }; return s; }
    void Play() { if (War is { } w) Show(Shown(w, w.Key(_key), w.Round)); }

    // ------------------------------------------------------------------ picking an army

    void Muster()
    {
        var all = ShortWar.Starts; float h = (BodyTall - 8 * (all.Length - 1)) / all.Length, wide = Across(3); for (int i = 0; i < all.Length; i++)
        {
            int n = i; var a = all[i]; var (b, f) = MenuParts.Plate(a.Name, () => Point(n), wide, h); Place(Left, b, X(0), Top + n * (h + 8)); _plates.Add((b, f)); b.GuiInput += e => { if (e is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left }) Enter(); };
            f.With(Ui.Label(a.Name, 27).At(24, 10), Lines(a.About, 17, Ui.Dim.Lightened(.12f)).At(24, 46, wide - 48, 46), Ui.Army(a.Army.Select(x => (x.Kind, x.Count)), 0, 64).At(24, 94), Lines("Its own rule: " + Low(RuleText.Describe(a.Own)), 16, Ui.Accent).At(24, h - 52, wide - 48, 44));
        }
        Point(_choice);
    }
    static Label Lines(string s, int size, Color? c = null) { var l = Ui.Label(s, size, c, true); l.AddThemeConstantOverride("line_spacing", 0); return l; }
    static string Low(string s) => s == "" ? s : char.ToLowerInvariant(s[0]) + s[1..];

    /// <summary>The keyboard or the mouse is on one of the plates on the left.</summary>
    void Point(int n)
    {
        _choice = n; for (int i = 0; i < _plates.Count; i++) { MenuParts.Stand(_plates[i].B, i == n, false); _plates[i].Face.QueueRedraw(); }
        if (War is { } w) { Offer(w); return; } var fresh = ShortWar.New(n, 1, Profile.I.WarGift); if (!_ahead.TryGetValue((n, 0, 0), out var s)) _ahead[(n, 0, 0)] = s = Shown(fresh, fresh.Key(0), 0); Show(s); Words.Clear();
        Title("New war", Ui.Accent, Best, ShortWar.Starts[n].Name, ""); Tell("The same army on both sides, seven times."); Rule(); Row("1", $"You own one rule. {Cap(0)} and {Cap(1)} have {MenuText.Number(ShortWar.Places)} places each.", 24, Ui.Accent, 9); Row("2", "Beat somebody and take one rule from them. A full key loses one for good.", 24, Ui.Accent, 9); Row("3", $"A lost fight can be played again. That works {MenuText.Number(ShortWar.Chances)} times in a war.", 24, Ui.Accent, 9);
        if (Profile.I.WarGift is { } gift) Row("+", "From your last war: " + Low(RuleText.Describe(gift)) + ".", 24, Ui.Good, 9); Armies(s);
    }

    // ------------------------------------------------------------------ before a fight

    void Camp(ShortWar w)
    {
        var s = w.Fight(T); var box = new PanelContainer(); Left.AddChild(box.At(X(0), Top, Across(3), BodyTall)); var v = Inside(box, 8); for (int k = 0; k < 2; k++) { v.AddChild(Hold(w, k, true)); if (k == 0) v.AddChild(new Hairline(Ui.Line)); } v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); v.AddChild(new HBoxContainer().With(Ui.Label("Second chances", 18).Fill(), new Candles(w.Left)));
        var e = w.Enemy; Words.AddChild(RivalPicture.Framed(e.Id, new(WordsWide, 170))); Space(8); Title($"Fight {w.Round + 1} of {ShortWar.Fights}", Ui.Accent, Best, e.Name, ""); Tell($"“{e.Line}”", 18); if (w.Changed != "") { Space(6); Tell($"“{w.Changed}”", 18, Ui.Accent); }
        if (w.News(w.Round) is { Length: > 0 } news) { Space(6); Tell(RivalWords.Cap(news) + ".", 17, Ui.Good); }
        if (s.Squads.Select(q => q.Captain).FirstOrDefault(f => f != Flag.None) is var flag && flag != Flag.None) { Space(8); Words.AddChild(FlagArt.Note(flag)); }
        Rule(); Armies(s); Play();
    }
    /// <summary>One key and its three places. The numbers can be dragged at any time.</summary>
    Control Hold(ShortWar w, int key, bool open)
    {
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 6); var held = w.On(key); v.AddChild(new HBoxContainer().With(Ui.Label(Cap(key), 24, Ui.Slots[key]), new Control { CustomMinimumSize = new(6, 0) }, Ui.Label(Name(key), 19).Fill(), Ui.Label(held.Count == 0 ? "empty" : $"{held.Count} of {ShortWar.Places}", 17, Ui.Dim)));
        for (int i = 0; i < ShortWar.Places; i++) { var spot = new PanelContainer { CustomMinimumSize = new(0, open ? 44 : 38) }; var look = Ui.Box(i < held.Count ? Ui.Raised : Ui.Inset, 8, 3, Ui.Line); spot.AddThemeStyleboxOverride("panel", look); v.AddChild(spot); if (i < held.Count) spot.AddChild(new RuleLine(held[i], () => { Profile.Save(); Play(); })); else spot.AddChild(Ui.Label("Room for a rule", 16, Ui.Quiet)); }
        v.AddChild(Ui.Label("Then: attack whoever is nearest", 16, Ui.Quiet)); return v;
    }

    // ------------------------------------------------------------------ after a win

    void Spoils(ShortWar w)
    {
        _spoils = w.Spoils(); var e = w.Enemy; var head = MenuParts.Small($"{e.Name}'s package", Ui.Theirs.Lightened(.3f)); float pic = _spoils.Count > 5 ? 0 : 176; if (pic > 0) Left.AddChild(RivalPicture.Framed(e.Id, new(Across(3), pic)).At(X(0), Top, Across(3), pic)); Left.AddChild(head.At(X(0) + 4, Top + pic + 10)); float top = Top + pic + 40, h = Math.Min(104, (BodyTall - pic - 40) / Math.Max(1, _spoils.Count) - 8); float wide = Across(3); var packs = w.Packs(w.Round); if (_spoils.Count < 4) Left.AddChild(Lines("The rest is what everybody does anyway: attack whoever is nearest.", 17, MenuParts.Shut).At(X(0) + 6, top + _spoils.Count * (h + 8) + 6, wide - 12, 50));
        for (int i = 0; i < _spoils.Count; i++)
        {
            int n = i; string says = RuleText.Describe(_spoils[i]); bool small = h < 80; var (b, f) = MenuParts.Plate(says, () => { if (_choice == n) Enter(); else Point(n); }, wide, h); b.MouseEntered += () => { if (!_busy && _choice != n) Point(n); }; Place(Left, b, X(0), top + n * (h + 8)); _plates.Add((b, f)); var l = Lines(says, small ? 16 : 18); l.VerticalAlignment = VerticalAlignment.Center; var whose = packs.Where(p => p.Value.Attack.Concat(p.Value.Reflexes).Any(x => WarRules.Same(x, _spoils[n]))).Select(p => RuleText.TypeNames(p.Key)).ToList(); f.With(Ui.Label(whose.Count == 0 ? "" : "Their " + MenuText.List(whose), 15, Ui.Theirs.Lightened(.3f)).At(22, 5), l.At(22, 24, wide - 44, h - 28)); f.Draw += () => f.DrawRect(new(1, 1, 4, f.Size.Y - 2), _choice == n ? Ui.Accent : Ui.Theirs.Darkened(.2f));
            b.Modulate = new(1, 1, 1, 0); var t = CreateTween(); t.TweenInterval(.08 * i); t.TweenProperty(b, "modulate:a", 1f, .25f);
        }
        if (_spoils.Count > 0) { Point(0); return; } Title($"Fight {w.Round + 1} won", Ui.Good, "", e.Name, ""); Tell($"“{e.Beaten}”"); Rule(); Tell("You already hold every rule in this package."); Show(Shown(w, w.Key(0), w.Round + 1));
    }
    /// <summary>What the chosen rule would do on the chosen key, and what it would push out.</summary>
    void Offer(ShortWar w)
    {
        var r = _spoils[_choice]; int clash = w.Clash(_key, r); if (clash >= 0) _gone = clash; else if (w.Room(_key)) _gone = -1; else if (_gone < 0) _gone = ShortWar.Places - 1; var next = ShortWar.Enemies[w.Round + 1];
        if (!_ahead.TryGetValue((_choice, _key, _gone), out var s)) _ahead[(_choice, _key, _gone)] = s = Shown(w, w.With(_key, r, _gone), w.Round + 1); Show(s); Words.Clear(); Title($"Fight {w.Round + 1} won", Ui.Good, $"Next: {next.Name}", "Take one rule", ""); Tell($"{w.Enemy.Name}: “{w.Enemy.Beaten}”", 17, MenuParts.Steel.Lightened(.25f)); Space(12);
        for (int k = 0; k < 2; k++)
        {
            int key = k; bool here = k == _key; var held = w.On(k); var head = MenuParts.Tool($"{Cap(k)}   {Name(k)}", "", () => Aim(key), "", () => _key == key); Words.AddChild(head); _lands = here ? null : _lands;
            for (int i = 0; i < ShortWar.Places; i++)
            {
                int place = i; bool goes = here && i == _gone, lands = here && (goes || _gone < 0 && i == held.Count); var b = Ui.Btn("", () => { if (_key != key) Aim(key); else Out(place); }, 15); b.CustomMinimumSize = new(0, 50); b.ClipContents = true; var l = Lines(goes ? $"{RuleText.Describe(held[i])}. Goes out for good" : i < held.Count ? RuleText.Describe(held[i]) : lands ? "It goes here" : "Room for a rule", 15, goes ? Ui.Bad.Lightened(.2f) : lands ? Ui.Accent : i < held.Count ? null : Ui.Quiet); l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore; b.AddChild(l.Full()); l.OffsetLeft = 10; l.OffsetRight = -8; Words.AddChild(b); Space(4); if (lands) _lands = b; if (goes) _leaves = b;
            }
            Space(8);
        }
        if (_gone < 0) _leaves = null; if (clash >= 0) Tell("Those two can't stand on one key, so the old one goes.", 16, Ui.Dim);
    }
    /// <summary>The rule flies to its key, and whatever it pushes out burns and falls.</summary>
    void Carry(ShortWar w)
    {
        _busy = true; var from = _plates[_choice].B.GetGlobalRect(); var to = _lands is { } spot && IsInstanceValid(spot) ? spot.GetGlobalRect() : from; var r = _spoils[_choice]; int key = _key, gone = _gone;
        var fly = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 20 }; fly.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Lit, 10, 5, Ui.Accent)); fly.AddChild(Lines(RuleText.Describe(r), 17)); AddChild(fly); fly.Size = from.Size; fly.GlobalPosition = from.Position; _plates[_choice].B.Modulate = new(1, 1, 1, .15f); Sfx.Play("order");
        if (_leaves is { } old && IsInstanceValid(old)) { var burn = old.CreateTween().SetParallel(); burn.TweenProperty(old, "modulate", new Color(1.6f, .55f, .15f, 0), .5f); burn.TweenProperty(old, "position:y", old.Position.Y + 46, .5f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In); }
        var t = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut); t.TweenProperty(fly, "global_position", to.Position, .45f); t.Parallel().TweenProperty(fly, "size", to.Size, .45f); t.TweenCallback(Callable.From(() => Sfx.Play("package"))); t.TweenProperty(fly, "modulate", new Color(1.5f, 1.35f, 1, 1), .08f); t.TweenProperty(fly, "modulate:a", 0f, .22f); t.TweenCallback(Callable.From(() => { fly.QueueFree(); w.Take(r, key, gone); Turn(); }));
    }

    // ------------------------------------------------------------------ the end

    void End(ShortWar w)
    {
        var box = new PanelContainer(); Left.AddChild(box.At(X(0), Top, Across(3), BodyTall)); var v = Inside(box, 8); for (int k = 0; k < 2; k++) { v.AddChild(Hold(w, k, false)); if (k == 0) v.AddChild(new Hairline(Ui.Line)); } var e = w.Enemy; Words.AddChild(RivalPicture.Framed(e.Id, new(WordsWide, 170))); Space(8);
        if (w.Won)
        {
            Title("The war is won", Ui.Good, "", "They are yours now", ""); Tell($"{e.Name}: “{e.Beaten}”", 17, MenuParts.Steel.Lightened(.25f)); Rule(); Tell("Both packages join your own for good. Give them a name.", 17); Space(8);
            for (int k = 0; k < 2; k++) { int key = k; if (w.On(k).Count == 0) { _names[k] = ""; continue; } _names[k] = PackageEditor.FreeName(k == 0 ? "War's first" : "War's second"); var name = new LineEdit { Text = _names[k], MaxLength = 28, CustomMinimumSize = new(0, 40) }; name.TextChanged += x => _names[key] = x; name.TextSubmitted += _ => Enter(); Words.With(Ui.Label(Name(k), 16, Ui.Dim), name); Space(6); }
        }
        else
        {
            int n = Beaten(w); Title("The war is over", Ui.Bad, Best, n == 0 ? "Nobody beaten" : $"{n} of {ShortWar.Fights} beaten", ""); Tell($"{e.Name} ended it: “{e.Won}”", 18); Rule(); if (w.Gift is { } gift) { Tell("This rule of theirs starts the next war with you:", 17, Ui.Dim); Space(6); Tell(RuleText.Describe(gift) + ".", 19, Ui.Accent); }
        }
        Show(Shown(w, w.Key(0), w.Round));
    }
    void Keep(ShortWar w)
    {
        if (!w.Won) { Profile.I.WarGift = w.Gift; return; } for (int k = 0; k < 2; k++) if (w.On(k).Count > 0) { var p = w.Key(k); p.Name = PackageEditor.FreeName(_names[k].Trim() is { Length: > 0 } said ? said : Name(k)); p.Note = "Won in a short war."; Profile.Mine.Add(p); }
    }

    // ------------------------------------------------------------------ the seven along the bottom

    void Track()
    {
        var w = War ?? ShortWar.New(_choice, 1); int won = War == null ? 0 : Beaten(w), now = War == null ? 0 : w.Round; float wide = (Across(12) - 6 * Gap) / 7; var name = Ui.Label("All seven, one after the other", 17, new("b4bfc7")); Strip.AddChild(name.At(X(0), Base + 14)); float left = name.GetCombinedMinimumSize().X + 14; Strip.AddChild(new Hairline(Ui.Line).At(X(0) + left, Base + 27, Across(12) - left, 2));
        for (int i = 0; i < ShortWar.Fights; i++) Strip.AddChild(new Seat(w, i, i < won, i == now && i >= won).At(Edge + i * (wide + Gap), Base + 48, wide, 152));
    }
    /// <summary>One of the seven: a face, a name and who they bring. The last one stays in shadow until it is their turn.</summary>
    sealed partial class Seat : Control
    {
        readonly bool _won, _now; readonly int _n;
        public Seat(ShortWar w, int n, bool won, bool now)
        {
            _n = n; _won = won; _now = now; MouseFilter = MouseFilterEnum.Ignore; var e = ShortWar.Enemies[n]; bool dark = n == ShortWar.Fights - 1 && !now && !won; var face = RivalPicture.Framed(e.Id, new(104, 104), true); face.Modulate = dark ? new(.16f, .18f, .22f) : won ? new(.5f, .5f, .5f) : now ? Colors.White : new(.8f, .8f, .8f);
            var name = Ui.Label(dark ? "The last" : e.Name, 21, won || dark ? MenuParts.Shut : null); var says = Lines(dark ? "Watches the other six" : won ? "Beaten" : now ? w.Over ? "Ended your war" : "Next" : w.News(n) is { Length: > 0 } ? "More join both sides" : "", 15, won ? Ui.Good : now ? Ui.Accent : MenuParts.Shut); this.With(face.At(12, 36, 104, 104), name.At(126, 34), says.At(126, 62, 112, 40)); if (!dark) AddChild(Ui.Army(w.Army(n).Select(a => (a.Kind, a.Count)), 1, 30).At(126, 106));
        }
        public override void _Draw() { DrawStyleBox(Ui.Theme.GetStylebox(_now ? "pressed" : _won ? "disabled" : "normal", "Button"), new(Vector2.Zero, Size)); DrawString(ThemeDB.FallbackFont, new(12, 25), $"{_n + 1}", HorizontalAlignment.Left, -1, 19, _now ? Ui.Accent : MenuParts.Shut); if (_won) IconBtn.Paint(this, Glyph.Tick, new(Size.X - 18, 18), 5.5f, Ui.Good); if (_now) DrawRect(new(1, -1, Size.X - 2, 4), Ui.Accent); }
    }
}

/// <summary>A rule as a sentence whose numbers can be dragged, wrapped like text.</summary>
public partial class RuleLine : HFlowContainer
{
    public RuleLine(Rule r, Action changed)
    {
        AddThemeConstantOverride("h_separation", 4); AddThemeConstantOverride("v_separation", 0); int said = 0; void Word(string s) { foreach (string w in s.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var l = Ui.Label(w, 16); l.CustomMinimumSize = new(0, 28); l.VerticalAlignment = VerticalAlignment.Center; AddChild(l); } }
        foreach (var c in r.When.Where(c => c.Kind != Cond.Always)) { Word(said++ == 0 ? "If" : "and"); var i = RuleText.Conds[c.Kind]; Say(i.Text, i, c.Value, c.Within, c.Type, v => c.Value = v, v => c.Within = v); } var act = RuleText.Acts[r.Do]; void Set(float v) => r.Value = v;
        foreach (var n in RuleText.Needs(r)) { Word(said++ == 0 ? "If" : "and"); Say(n.Text, act, r.Value, 0, r.Type, Set, _ => { }); } string does = RuleText.ActText(r); if (said > 0) { if (GetChild(GetChildCount() - 1) is Label last) last.Text += ","; else Word(","); } else does = char.ToUpperInvariant(does[0]) + does[1..]; Say(does, act, r.Value, 0, r.Type, Set, _ => { });
        void Say(string s, RuleText.Info info, float value, float within, UnitKind? type, Action<float> setV, Action<float> setW)
        {
            while (s.Length > 0)
            {
                int at = s.IndexOf('{'); Word(at < 0 ? s : s[..at]); if (at < 0) break; int end = s.IndexOf('}', at); string tag = s[(at + 1)..end], unit = ""; s = s[(end + 1)..]; if (s.StartsWith('%')) { unit = "%"; s = s[1..]; }
                if (tag is "v" or "w") { bool v = tag == "v"; var chip = v ? new NumberChip(value, info.Min, info.Max, info.Step, unit, 70) : new NumberChip(within, 1, 14, .5f, "", 70); chip.CustomMinimumSize = new(70, 28); chip.Moved += (x, done) => { if (v) setV(x); else setW(x); if (done) changed(); }; AddChild(chip); } else Word(RuleText.KindWord(tag, type));
            }
        }
    }
}

/// <summary>One candle for each second chance. One that has just been used burns down and goes out.</summary>
public partial class Candles : Control
{
    readonly int _lit; readonly bool _goes; float _t; public Candles(int lit, bool goes = false) { _lit = lit; _goes = goes; CustomMinimumSize = new(28 * ShortWar.Chances, 40); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) { _t += (float)d; QueueRedraw(); }
    public override void _Draw()
    {
        for (int i = 0; i < ShortWar.Chances; i++)
        {
            float x = 14 + i * 28, y = Size.Y; bool on = i < _lit, going = _goes && i == _lit; float burn = on ? 1 : going ? Math.Clamp(1.2f - _t, 0, 1) : 0; DrawRect(new(x - 5, y - 22, 10, 20), new(on || burn > 0 ? new Color("cfc4a8") : new Color("4a4d50"))); DrawRect(new(x - 8, y - 3, 16, 3), MenuParts.Steel); DrawLine(new(x, y - 22), new(x, y - 26), new("22201c"), 1.5f);
            if (burn > 0) { float w = 3.6f * burn, h = 12 * burn, lean = MathF.Sin(_t * 3 + i) * .8f; DrawCircle(new(x, y - 30), 11 * burn, Ui.Accent with { A = .14f }); DrawColoredPolygon([new(x - w, y - 27), new(x, y - 25), new(x + w, y - 27), new(x + lean, y - 27 - h)], new("ffcf6b")); }
            else if (going && _t < 4) { float s = _t - 1.2f; for (int k = 0; k < 4; k++) DrawCircle(new(x + MathF.Sin(s * 2 + k) * 2, y - 27 - k * 3 - s * 4), 1.6f, new Color("b4bfc7") with { A = Math.Clamp(.5f - s * .16f, 0, 1) }); }
        }
    }
}

/// <summary>One fight of a short war. Only the two keys of the war are there, and a lost fight costs a second chance.</summary>
public partial class ShortWarBattle : BattleScreen
{
    static ShortWar War => Profile.I.War!; Control? _end; CanvasLayer _layer = null!; public ShortWarBattle(Scenario s) : base(s) { }
    public override void _Ready() { base._Ready(); AddChild(_layer = new CanvasLayer { Layer = 5 }); }
    public override void _Process(double dt) { base._Process(dt); if (_end != null) _end.Visible = !Replaying && Over; }
    static void Back() => Main.I.Show(new ShortWarScreen()); bool Free => Over || !Started || TookOverAt != null; public override Action Home => Back;
    public override void Retry() { if (TookOverAt != null || Over && (World.Winner == 0 || War.Over)) Back(); else if (Over) Main.I.Fight(Sc, true); else if (Started) GiveUp("Start this fight over?", "Start over", () => { if (War.Over) Back(); else Main.I.Fight(Sc, true); }); }
    public override void Depart(Action go) { if (Free) go(); else GiveUp("Leave this fight?", "Leave", go); }
    void GiveUp(string ask, string yes, Action go) { bool was = Paused; Paused = true; Modal.Ask(this, ask, War.Left > 0 ? "It counts as lost and costs a second chance." : "It counts as lost, and that would end the war.", yes, "Keep fighting", () => { War.Lose(Rec, Profile.Tuning); Profile.Save(); go(); }).Closed += () => Paused = was; }

    protected override void End()
    {
        bool won = World.Winner == 0, real = TookOverAt == null; int had = World.StartGroups.Values.Sum(g => g.Count()), left = World.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()); var e = War.Enemy; Story = Story.Of(Rec, World.T, World.Winner, World.Protect); World.TellGoal(Story);
        if (real) { if (won) War.Win(Rec, Profile.Tuning); else War.Lose(Rec, Profile.Tuning); Profile.I.WarBest = Math.Max(Profile.I.WarBest, ShortWarScreen.Beaten(War)); Profile.Save(); } Sfx.Play(won ? "win" : "lose"); Settle(); Ask(); _end?.QueueFree();
        var v = EndCard.Column(); v.AddChild(EndCard.Head(won ? "Won" : "Lost", won ? Ui.Good : Ui.Bad, $"{Sc.Title}   {Hud.Clock(World.Time)}   {left} of your {had} left")); v.AddChild(new WhyLines(this)); if (Story.Squads.Count > 0) v.AddChild(new EndPanel.Squads(Story)); v.AddChild(new HSeparator());
        string note = !real ? "You took over partway, so this one was practice and changes nothing." : won ? War.Over ? "That was the seventh. The war is yours." : $"{e.Name}'s package is open. One of its rules is yours." : War.Over ? $"There was no second chance left. {e.Name} ends your war." : War.Left == 0 ? "That was your last second chance. The same fight comes again." : "One second chance is gone. The same fight comes again.";
        var foot = new HBoxContainer().With(Ui.Label(note, 18, won && real ? Ui.Accent : Ui.Dim, true).Fill()); if (real && !won) foot.AddChild(new Candles(War.Left, !War.Over)); v.AddChild(foot);
        v.AddChild(ResultCard.Buttons(!real ? "Back to the war" : won ? War.Over ? "Go on" : "Take a rule" : War.Over ? "See the war" : "Again", Retry, Ui.Btn(won ? "Watch replay" : "See where it turned", () => { StartReplay(0); if (!won) GoToTurn(); }, 18), Ui.Btn("Leave (Esc)", Main.I.Leave, 18)));
        _end = EndCard.Put(_layer, v);
    }
}

public partial class AutoPlay
{
    /// <summary>Any page of a short war: war (picking an army) | war camp N [ARMY] (before fight N) | war spoils N [ARMY] (after winning it) | war won | war lost N.</summary>
    void WarPage(string arg)
    {
        var a = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries); Profile.I.War = null; _wait = .8; if (a.Length > 0)
        {
            int n = a.Length > 1 ? int.Parse(a[1]) - 1 : ShortWar.Fights - 1; var w = Profile.I.War = ShortWar.New(a.Length > 2 ? int.Parse(a[2]) : 0, 1); void Win() => w.Win(new Recording(), Profile.Tuning);
            while (w.Round < n) { Win(); var l = w.Spoils(); if (l.Count > 0) w.Take(l[0], w.Round % 2, ShortWar.Places - 1); else w.Leave(); } if (a[0] is "spoils" or "won") Win(); if (a[0] == "lost") while (!w.Over) w.Lose(new Recording(), Profile.Tuning);
        }
        Main.I.Show(new ShortWarScreen());
    }
}
