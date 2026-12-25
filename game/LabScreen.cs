using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The workbench: a package on the left, what it does on the right, and a hundred varied runs keeping score.</summary>
public partial class LabScreen : Control
{
    readonly LabFight _fight; readonly Drill? _drill; int _sel; Scenario Sc => _fight.Scenario; Squad At(int place) => Sc.Squads[_fight.Seats[place].Squad]; bool Known => _drill != null || Sc.Id == Matchup.Id || Profile.I.UnlockAll || Profile.Knows(Sc);
    // What is on show.
    Take? _a, _b; readonly LabView _va = new() { Sound = true }, _vb = new(); int _at; double _acc; bool _play = true; float _speed = 1; ulong _seed; Task<(Take, Take?)>? _job; bool _toTurn; string _shownPrint = "";
    // Compared with: the setup before the last change, or one squad with a chosen package. It stays that way while the rules of another squad are being read.
    bool _side; enum Other { Before, Chosen } Other _other = Other.Before; Package? _chosen; Version? _past, _pastShown; int _sideOf;
    // Keeping score.
    sealed class Test { public Batch B = null!; public Task<LabResult> Fixed = null!; public string Print = ""; public readonly ulong Since = Time.GetTicksMsec(); public ulong At; public float Took => (At - Since) / 1000f; public int Pass => (int)MathF.Round(B.PassRate * 100); public bool Ready => B.Finished && Fixed.IsCompletedSuccessfully; }
    sealed class Version { public int No; public Package P = null!; public Package?[] All = []; public BuildPlan? Plan; public IReadOnlyDictionary<int, int>? Orders; public string Print = ""; public Test? T; }
    Test? _test, _running, _testB, _runningB; bool _dirty; readonly List<Version> _versions = new(); Version? _cur, _before;

    // What each rule is worth, measured once a version has its score and nothing else is going on.
    Worth? _worth; string _worthKey = ""; ulong _weighAt; const float WorthLimit = 25; // Seconds of work a fight may ask for before this is left out.
    // "What if": the run being changed, and the frame it changes from.
    Take? _base; int _fork = -1; bool _forkDirty, _forkPlay; bool Two => _side || _fork >= 0; Button _forkBtn = null!, _otherBtn = null!, _readBtn = null!;
    // What the picked unit was thinking.
    Task<Dictionary<int, Thinking>>? _thinkJob; string _thinkAsked = "", _thinkKey = "", _whyKey = ""; Dictionary<int, Thinking>? _thoughts; readonly PanelContainer _whyBox = new() { Visible = false }; readonly VBoxContainer _why = new();
    readonly Dictionary<int, (List<Version> L, Version? Cur, Version? Before)> _lines = new();

    static Button[] Free(Button b) { b.Free(); return []; }
    bool _near, _drawnPlay; Button _nearBtn = null!;
    readonly PackageEditor _edit = new() { ShowsUse = true }; readonly HFlowContainer _squads = new(); readonly Label _shared = Ui.Label("", 16, Ui.Dim, true); Label _hint = null!, _labelA = null!, _labelB = null!, _clock = null!, _banner = null!; PanelContainer _bannerBox = null!; Control _wrapB = null!; Timeline _time = null!; IconBtn _playBtn = null!; Button _sideBtn = null!; readonly HBoxContainer _speeds = new();
    readonly VBoxContainer _score = new(), _history = new(); RunGrid _grid = null!; Button _solvedBtn = null!, _nextBtn = null!; Label _goal = null!, _because = null!; bool _replay; Label _big = null!, _luck = null!, _bigSub = null!, _change = null!, _bigMore = null!; int _hintAt = -1; string _scoreKey = "", _historyKey = "", _lightKey = "";

    /// <summary>Where the back button leads, when it is not the lab's front page.</summary>
    public Action? Home; void Leave() { if (Home != null) Home(); else Main.I.Show(new LabHome()); }

    /// <summary>A drill opens with the package the player was last working on there.</summary>
    public LabScreen(Drill d, Package? p = null) : this(d.Fight(p ?? (Profile.I.DrillPackage.TryGetValue(d.Id, out var name) ? Profile.Mine.Find(x => x.Name == name) : null))) { _drill = d; }
    /// <summary>The package on the bench, for the packages page when it opens over the lab.</summary>
    public Package? Editing => _fight.Packages[_sel];
    Package? Ourselves => _fight.Packages[Ours(Sc).First(i => Sc.Squads[i].Package == null)];
    void Keep() { if (_drill == null) return; if (Ourselves is { } p && PackageEditor.Owned(p)) Profile.I.DrillPackage[_drill.Id] = p.Name; else Profile.I.DrillPackage.Remove(_drill.Id); }
    /// <summary>What was changed here belongs to the matchup from now on, so that "Change the matchup" goes on from it.</summary>
    void KeepMatchup() { if (Sc.Id == Matchup.Id && _drill == null && Matchup.FromJson(Profile.I.Matchup) is var m && m.Take(_fight)) Profile.I.Matchup = m.ToJson(); }
    /// <summary>A fight holds a copy of a package for each squad. On the bench our squads with the same one share it, and if it is one of the player's own, that is the one they share: a change here is a change to it.</summary>
    void Share()
    {
        var ours = new List<Package>(); for (int i = 0; i < _fight.Packages.Length; i++) if (At(i).Team == 0 && _fight.Packages[i] is { } p) { p = Profile.Live(p); if (ours.Find(x => ShareText.Same(x, p)) is { } same) p = same; else ours.Add(p); _fight.Packages[i] = p; }
    }
    public LabScreen(LabFight f) { _fight = f; Share(); if (Sc.Id == FightMaker.Id) Home = () => Main.I.Show(new MakerScreen()); if (Sc.Economy && !f.FollowsPlayer) f.Plan ??= Standing(); _sel = Sc.Squads.FindIndex(s => s.Team == 0 && s.Kind.IsSoldier()); if (_sel < 0) _sel = f.Trained.Select(x => x.Place).DefaultIfEmpty(0).First(); }
    /// <summary>The kind of unit that runs the package at a place, if it is only one.</summary>
    UnitKind? KindAt(int place) => _fight.Seats[place].Trained ? _fight.Trained.FirstOrDefault(x => x.Place == place).Kinds is { Length: 1 } k ? k[0] : null : At(place).Kind.IsSoldier() ? At(place).Kind : null;
    string CalledAt(int place) => _fight.Seats[place].Trained ? "new " + string.Join(" and ", (_fight.Trained.FirstOrDefault(x => x.Place == place).Kinds ?? []).Select(k => RuleText.TypeNames(k)).DefaultIfEmpty("units")) : At(place).Kind.IsSoldier() ? Called(At(place)) : "new units";

    /// <summary>The last real fights, so that opening one from the lab's own list still finds the orders that were given.</summary>
    static readonly Dictionary<string, LabFight> Fought = new();
    /// <summary>A campaign fight: as it was last played, or with the packages on its keys, dealt to the squads that suit them best.</summary>
    public static LabScreen ForCampaign(Scenario s)
    {
        if (Fought.TryGetValue(s.Id, out var was) && ReferenceEquals(was.Scenario, s)) return new(was);
        var f = Fight(s); f.Deal(Profile.Keyed(s).InOrder); return new(f);
    }
    static IEnumerable<int> Ours(Scenario s) => Enumerable.Range(0, s.Squads.Count).Where(i => s.Squads[i].Team == 0 && s.Squads[i].Kind.IsSoldier());
    // Squads on different roads are too far apart to watch at once.
    bool Spread() { var ys = Ours(Sc).Select(i => Sc.Squads[i].Y).ToList(); return ys.Count > 1 && ys.Max() - ys.Min() > 16; }
    static LabFight Fight(Scenario s) => new(s, null, s.SurviveFor > 0 ? LabOrder.LeftAlone : LabOrder.Attack);

    /// <summary>The fight that was just played: the same orders at the same moments, with the packages that were in use open for changes.</summary>
    public static LabScreen FromBattle(BattleScreen b)
    {
        if (b is RivalBattle { Started: false } next) return RivalScreen.InLab(next);
        var have = Profile.Available(b.Sc);
        // The battle runs on copies. If the package has not been edited since, the real one takes its place, so a change here reaches the next fight.
        var f = LabFight.AsPlayed(b.Sc, b.World.Log.ToArray(), b.EndTick, b.World.T.Clone(), p => have.Find(x => x.Name == p.Name) is { } live && RulesOf(live) == RulesOf(p) ? live : p); if (Campaign.All.Contains(b.Sc) || Challenges.All.Contains(b.Sc)) Fought[b.Sc.Id] = f; return new(f) { Home = b is OwnFight ? OwnFight.Beyond : b.Home, _told = b.Asking || b.Rec.Names != null /* The lab calls the squads by their numbers in the fight. */ ? null : b.Story, _toldPrint = f.Fingerprint() };
    }

    public static string GoalText(Drill d) => d.Goal.Words;

    // ------------------------------------------------------------------ building the page

    static StyleBox Pane => Skin.Plate(14);
    public override void _Ready()
    {
        _bare = Simple; if (_bare) _edit.Lone = _drill!.Knob;
        this.Full(); Theme = Ui.Theme; AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right", "bottom" }) pad.AddThemeConstantOverride("margin_" + s, 14); pad.AddThemeConstantOverride("margin_top", 70); AddChild(pad.Full()); var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 10); pad.AddChild(page);
        AddChild(new PageBar(58, "Lab", 20, 14, [Ui.Label(Sc.Title, 28), new Control { CustomMinimumSize = new(14, 0) }, MenuParts.Small(Kind(), Ui.Dim, 15)], [.. _bare ? Array.Empty<Button>() : [MenuParts.Tool("Field guide", "F9", GuideScreen.Toggle, "", () => false), MenuParts.Tool("Packages", "F4", PackagesScreen.Toggle, "", () => false), MenuParts.Tool("Tuning", "F10", TuningPanel.Toggle, "", () => false), MenuParts.Tool("Main menu", "", Main.I.ShowMenu, "", () => false)], MenuParts.Tool(Sc.Id == FightMaker.Id ? "Back to the drawing" : Home != null ? "Back to the match" : "Back to the lab", "Esc", Leave, "", () => false)]));
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 12); page.AddChild(body);

        var left = new PanelContainer { CustomMinimumSize = new(702, 0) }; left.AddThemeStyleboxOverride("panel", Pane); body.AddChild(left); var lv = new VBoxContainer(); lv.AddThemeConstantOverride("separation", 10); left.AddChild(lv); _squads.AddThemeConstantOverride("h_separation", 6); _squads.AddThemeConstantOverride("v_separation", 6); _edit.SizeFlagsVertical = SizeFlags.ExpandFill; _whyBox.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Inset, 10, 5, Ui.Line)); _whyBox.AddChild(_why); _why.AddThemeConstantOverride("separation", 2); if (_bare) Bare(lv); else lv.With(_squads, _shared, new HSeparator(), _whyBox, _edit);
        _edit.Empty = "These units have no package. They walk up and fight, and nothing more."; _edit.Choose = ChoosePackage; _edit.Changed += () => { if (_bare) _drag.Modulate = Colors.Transparent; Dirty(); }; _edit.Sweeps = q => { if (_fight.Packages[_sel] is { } p) SweepCard.Open(this, q, _fight, Enumerable.Range(0, _fight.Packages.Length).Where(i => ReferenceEquals(_fight.Packages[i], p)).ToArray(), _drill != null); }; _edit.Moving += () => { if (_bare) _drag.Modulate = Colors.Transparent; _dirty = true; _forkDirty = _fork >= 0; }; _edit.Copied += Swapped; _edit.Duplicated += p => { Give(p); }; _edit.Deleted += Gone;

        var right = new VBoxContainer().Fill(); right.AddThemeConstantOverride("separation", 10); body.AddChild(right); if (!_bare) right.AddChild(Strip());
        if (_drill != null && !_bare && !Profile.I.LabMore && Profile.I.DrillsDone.Count >= 3) { Profile.I.LabMore = true; _hint.Visible = true; _hint.Text = "From here on you have the whole lab. Add rules, move them, take them out, and compare two packages side by side."; }
        var views = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; views.AddThemeConstantOverride("separation", 8); right.AddChild(views); _labelA = Ui.Label("", 18); _labelB = Ui.Label("", 18); _near = Spread(); _nearBtn = Ui.Btn(_near ? "Show everyone" : "Follow this squad", () => { _near = !_near; _nearBtn.Text = _near ? "Show everyone" : "Follow this squad"; }, 16); views.AddChild(Window(_va, _labelA, Ui.Mine, Ours(Sc).Count() > 1 ? [_nearBtn] : Free(_nearBtn))); views.AddChild(_wrapB = Window(_vb, _labelB, Ui.Accent, _otherBtn = Ui.Btn("Compare with...", ChooseOther, 16), _readBtn = Ui.Btn("Read it", () => { if (OtherPackage() is { } p) PackagePicker.Read(this, p, "Use this one instead", () => { if (_other == Other.Before && _fight.Packages[_sel] is { } cur && PackageEditor.Owned(cur)) _edit.Restore(p); else Give(p); }); }, 16))); _wrapB.Visible = false;
        if (!_bare) _va.Clicked += PickUnit; _vb.Clicked += id => _vb.Picked = id;
        _banner = Ui.Label("", 24); _because = Ui.Label("", 18, null, true); _because.CustomMinimumSize = new(560, 0); _banner.HorizontalAlignment = _because.HorizontalAlignment = HorizontalAlignment.Center; _solvedBtn = MenuParts.GoSmall("Next drill", NextDrill, "Enter"); _solvedBtn.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _bannerBox = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false }; _bannerBox.AddThemeStyleboxOverride("panel", Ui.Box(new(.05f, .07f, .08f, .88f), 12, 6)); var said = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; said.AddThemeConstantOverride("separation", 4); _bannerBox.AddChild(said.With(_banner, _because, _solvedBtn)); _va.AddChild(_bannerBox); _bannerBox.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); _bannerBox.GrowVertical = GrowDirection.Begin; _bannerBox.GrowHorizontal = GrowDirection.Both; _bannerBox.GrowVertical = GrowDirection.Begin; _bannerBox.OffsetBottom = -14; _bannerBox.OffsetTop = -14;
        if (_bare) _spare.With(_squads, _shared, _whyBox, Controls(), _score, _history, _hands, _piles); else right.With(Controls(), Bottom()); AddChild(_spare); Pick(_sel); Retest(true); Since(); Rerun(0);
    }

    /// <summary>
    /// The player has changed a package since this fight was played. The fight as it was is the first version, and the package as it is now makes the second, as if it had been changed here.
    /// So the two can be compared, and nobody goes on working on rules that their keys no longer have.
    /// </summary>
    void Since()
    {
        var changed = new List<string>(); foreach (var old in _fight.Packages.Where((p, i) => At(i).Team == 0).OfType<Package>().Distinct().ToList()) if (Profile.Now(old) is { } now && now != old) { Swapped(old, now); if (RulesOf(old) != RulesOf(now)) changed.Add(now.Name); }
        _edit.Show(_fight.Packages[_sel]); if (changed.Count == 0) return; Dirty(); _edit.Say($"You've changed {string.Join(" and ", changed)} since this fight. Version 1 is how it was.");
    }

    /// <summary>
    /// The first three drills: the goal, one rule with one number, a hundred squares right under it, and the fight. Everything else waits behind
    /// "More" until three drills are solved.
    /// </summary>
    bool _bare; readonly Control _spare = new() { Visible = false }; double _rest; Control _drag = null!; Label? _given; Button? _less;
    bool Early => _drill?.Knob != null && Profile.I.DrillsDone.Count < 3; bool Simple => Early && !Profile.I.LabMore && OnlyNumber(Ourselves);
    /// <summary>Whether a package is the drill's own one with nothing but its number changed.</summary>
    bool OnlyNumber(Package? p) { if (p == null || _drill!.Knob is not var (part, i)) return false; if (p[part].Count <= i) return false; var c = p.Clone(); c[part][i].Value = _drill.Starter[part][i].Value; return RulesOf(c) == RulesOf(_drill.Starter); }
    void Bare(VBoxContainer v)
    {
        void Gap(float h) => v.AddChild(new Control { CustomMinimumSize = new(0, h) });
        v.With(MenuParts.Small("Goal", Ui.Accent, 15), _goal = Ui.Label("", 27, Ui.Accent, true), Ui.Label(_drill!.Idea, 19, null, true)); Gap(4); v.AddChild(new Hairline(Ui.Line) { CustomMinimumSize = new(0, 2) }); Gap(4);
        v.AddChild(MenuParts.Small("Your rule", Ui.Dim, 15)); _edit.SizeFlagsVertical = SizeFlags.ShrinkBegin; _edit.CustomMinimumSize = new(0, 124); v.AddChild(_edit); v.AddChild(_drag = Ui.Label("Drag the number and watch the squares.", 19, Ui.Accent, true)); Gap(4); v.AddChild(new Hairline(Ui.Line) { CustomMinimumSize = new(0, 2) }); Gap(4);
        v.AddChild(Skin.Cap("The same fight from 100 different starts")); _grid = new RunGrid(33); _grid.Clicked += seed => Rerun(seed); v.AddChild(_grid); v.AddChild(RunGrid.Key(true));
        _big = Ui.Label("", 56); _luck = Ui.Label("", 16, Ui.Dim); _luck.Visible = false; _bigSub = Ui.Label("", 20); _change = Ui.Label("", 18); _bigMore = Ui.Label("", 16); _bigMore.Visible = false; _bigSub.SizeFlagsVertical = _change.SizeFlagsVertical = SizeFlags.ShrinkCenter; var rate = new HBoxContainer(); rate.AddThemeConstantOverride("separation", 14); v.With(rate.With(_big, _bigSub, _change), _luck, _bigMore);
        _nextBtn = MenuParts.GoSmall("Next drill", NextDrill, "Enter"); _nextBtn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; _nextBtn.Visible = false; Gap(2); v.With(_given = Ui.Label("", 19, null, true), _nextBtn); _given.Visible = false;
        v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); _hint = Ui.Label("", 19, Ui.Text, true); _hint.Visible = false; v.AddChild(_hint); var hint = Ui.Btn("Hint", () => { }); hint.Pressed += () => Hint(hint);
        v.AddChild(new HBoxContainer().With(hint, ShowIt(), new Control().Fill(), Ui.Btn("More", () => More(true), 18, "Shows everything the lab can do")));
    }
    /// <summary>For those who know what they want but not what it is called: they do it, and it is written down for them.</summary>
    Button ShowIt() => Ui.Btn(ByHand.Offer(_drill!), () => Main.I.Show(new ByHand(_drill!, Ourselves)), 18, ByHand.OfferTip(_drill!));
    /// <summary>Shows or hides the rest of the lab, with the drill as it is now.</summary>
    void More(bool on) { Profile.I.LabMore = on; Keep(); Profile.Save(); bool same = on || OnlyNumber(Ourselves); var next = new LabScreen(_drill!, same ? Ourselves : _drill!.Starter) { Home = Home }; if (same) { (next._cur, next._before) = (_cur, _before); next._versions.AddRange(_versions); } Main.I.Show(next); }
    void Hint(Button b) { _hintAt = Math.Min(_hintAt + 1, _drill!.Hints.Length - 1); _hint.Visible = true; _hint.Text = $"Hint {_hintAt + 1} of {_drill.Hints.Length}: {_drill.Hints[_hintAt]}"; b.Text = _hintAt + 1 < _drill.Hints.Length ? "Another hint" : "No more hints"; b.Disabled = _hintAt + 1 >= _drill.Hints.Length; }

    /// <summary>What sort of fight this is, for the top of the page.</summary>
    string Kind() => _drill != null ? $"Drill {Drills.All.ToList().IndexOf(_drill) + 1} of {Drills.All.Count}" : Sc.Id == Matchup.Id ? "Your own matchup" : Campaign.All.Contains(Sc) ? $"Campaign fight {Campaign.All.ToList().IndexOf(Sc) + 1}" : Challenges.All.Contains(Sc) ? "Harder fight" : Sc.Id == FightMaker.Id ? "Your own fight" : "";

    Control Window(LabView v, Label label, Color tint, params Button[] more)
    {
        var p = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true }.Fill(); p.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Inset, 2, 4, tint with { A = .6f })); p.AddChild(v); var bar = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore }; var pad = Ui.Box(new(.05f, .07f, .08f, .8f), 6, 0); pad.ContentMarginLeft = 14; bar.AddThemeStyleboxOverride("panel", pad); v.AddChild(bar); bar.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; label.ClipText = true; h.AddChild(label.Fill()); foreach (var b in more) h.AddChild(b); bar.AddChild(h); v.AddChild(new SteelFrame(-1).Full()); return p;
    }

    Control Strip()
    {
        var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Pane); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 16); p.AddChild(row); var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 3); row.AddChild(words);
        var about = Ui.Label("", 19, null, true); void About() => about.Text = Macrocraft.Game.Keys.Map.InWords(_drill?.Idea ?? (_fight.FollowsPlayer ? "The fight you played, with your orders at the moments you gave them. Change a rule, or drag an order under the timeline, and see what it would have changed." : Sc.Id == Matchup.Id ? $"{Side(0)} against {Side(1)}." : Sc.Economy ? $"{(Sc.SurviveFor > 0 ? $"Hold out for {Sc.SurviveFor:0} seconds. " : "")}Your base trains by its standing orders, and new units {(_fight.Trained.Any() ? "get the packages named there. You can change those here too." : "run the package of the building that made them.")}" : Sc.HasObjective ? $"{(Sc.Id == FightMaker.Id ? MakerScreen.Goal(Sc) : Profile.Spelled(Sc, Sc.Brief))} Packages can't see that goal. Fight it yourself once, and your own orders come along." : Sc.Id == FightMaker.Id ? MakerScreen.Goal(Sc) : Profile.Spelled(Sc, Sc.Brief))); About(); words.AddChild(about); words.AddChild(new OnKeys(About)); if (_drill != null) words.AddChild(_goal = Ui.Label("Goal: " + GoalText(_drill), 20, Ui.Accent, true)); _hint = Ui.Label("", 18, Ui.Text, true); _hint.Visible = false; words.AddChild(_hint);
        var act = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter }; row.AddChild(act);
        if (_drill != null)
        {
            var hint = Ui.Btn("Hint", () => { }); hint.Pressed += () => Hint(hint); var row2 = new HBoxContainer(); if (Early) row2.AddChild(_less = Ui.Btn("Less", () => More(false), 18, "Only the goal, the rule and the squares"));
            act.AddChild(row2.With(hint, ShowIt(), Ui.Btn("Compare with an answer", () => { _other = Other.Chosen; _chosen = _drill.Answer; Compare(true); }), _nextBtn = Ui.Btn("Next drill", NextDrill))); _nextBtn.AddThemeColorOverride("font_color", Ui.Good); _nextBtn.Visible = false;
        }
        else
        {
            var orders = new HBoxContainer(); void Fill() { orders.Clear(); orders.AddChild(MatchupCard.Pair("Your orders", [.. _fight.Played == null ? Array.Empty<(string, bool, Action)>() : [("As you played", _fight.Order == LabOrder.AsPlayed, () => Set(LabOrder.AsPlayed))], ("Attack", _fight.Order == LabOrder.Attack, () => Set(LabOrder.Attack)), ("Stay put", _fight.Order == LabOrder.LeftAlone, () => Set(LabOrder.LeftAlone))])); } void Set(LabOrder o) { if (_fight.Order == o) return; _fight.Order = o; KeepMatchup(); PlanFor(o); Fill(); About(); if (_fight.Seats[_sideOf].From > 0) EndSide(); if (_fight.Seats[_sel].From > 0) _sel = _fight.Seats[_sel].Squad; Settle(); EndFork(); Pick(_sel); NewLine(); Rerun(0); Retest(true); } Fill(); act.AddChild(orders);
            if (Sc.Economy) { _planBtn = Ui.Btn("", () => LabPlan.Open(this, _fight.Plan ?? _fight.PlanPlayed ?? Standing(), Replan), 18, "What your base trains and builds by itself"); act.AddChild(_planBtn); PlanName(); }
            if (Sc.Id == Matchup.Id) act.AddChild(new HBoxContainer().With(MenuParts.GoSmall("Fight it yourself", () => OwnFight.Begin(_fight, Home), "", "You give the orders. The packages from here are on your squads and on your keys."), Ui.Btn("Change the matchup", () => MatchupCard.Open(this)))); else act.AddChild(MenuParts.GoSmall(Sc.CanEdit ? "Fight it yourself with these" : "Fight it yourself", ToBattle, "", Sc.Id == RivalScreen.Place ? "The same round once more, with these packages on your squads and on your keys. It's practice, and doesn't count for the match." : Sc.CanEdit ? "Every squad begins with the package it has here. Your keys stay as they are." : Sc.Id == FightMaker.Id ? "You give the orders." : "The squads begin with these packages, as this fight hands them out. You can bring your own from fight 5 on."));
        }
        return p;
    }
    string Side(int team) => string.Join(" and ", Sc.Squads.Where(s => s.Team == team).Select(Called)); static string Called(Squad s) => s.Count == 1 ? "1 " + s.Kind.ToString().ToLowerInvariant() : $"{s.Count} {RuleText.TypeNames(s.Kind)}";

    /// <summary>Right under the timeline and exactly as wide, for whatever belongs to a moment of the run. Empty, it takes no room.</summary>
    readonly VBoxContainer _under = new();
    Control Controls()
    {
        var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Skin.Plate(8)); var stack = new VBoxContainer(); p.AddChild(stack); _time = new Timeline().Fill(); _time.Sought += i => { Seek(i); _play = false; }; stack.AddChild(Marked(_time)); stack.AddChild(_under); var row = new HBoxContainer(); stack.AddChild(row); row.AddChild(Ui.Btn("Run again (R)", () => Rerun(_seed), 19));
        _playBtn = new IconBtn(() => _play ? Glyph.Pause : Glyph.Play, "Play or pause (Space)", TogglePlay, 40); row.With(new IconBtn(Glyph.First, "Back to the start", () => { Seek(0); _play = true; }, 40), new IconBtn(Glyph.StepBack, "A moment earlier (Left)", () => Nudge(-3), 40), _playBtn, new IconBtn(Glyph.StepOn, "A moment later (Right)", () => Nudge(3), 40));
        _clock = Ui.Label("", 18, Ui.Dim); _clock.CustomMinimumSize = new(62, 0); row.AddChild(_clock); row.AddChild(_speeds); Speeds(); row.AddChild(new Control().Fill()); _forkBtn = Ui.Btn("What if, from here", () => WhatIf(), 18, "Change a rule and see the rest of this run play out from this moment (F)"); row.AddChild(_forkBtn); row.AddChild(Ui.Btn("Where it turned", () => { Turn(); }, 18, "Jump to the moment the losing side fell behind for good (T)")); _sideBtn = Ui.Btn("Side by side", () => Compare(!_side), 18, "Watch two packages in the same fight (C)"); row.AddChild(_sideBtn); return p;
    }
    void Speeds() { _speeds.Clear(); _speeds.AddChild(MatchupCard.Pair(null, new[] { .5f, 1, 2, 4 }.Select(s => (s == .5f ? "½×" : $"{s:0}×", _speed == s, (Action)(() => { _speed = s; Speeds(); }))).ToArray())); }

    Control Bottom()
    {
        var row = new HBoxContainer { CustomMinimumSize = new(0, 250) }; row.AddThemeConstantOverride("separation", 10); PanelContainer Box(Control c, float w) { var p = new PanelContainer { CustomMinimumSize = new(w, 0) }; p.AddThemeStyleboxOverride("panel", Pane); p.AddChild(c); row.AddChild(p); return p; }
        _score.AddThemeConstantOverride("separation", 5); _history.AddThemeConstantOverride("separation", 4); Box(_score, 256); var both = new VBoxContainer(); both.AddThemeConstantOverride("separation", 6); Box(both, 0).Fill(); var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", 7); both.AddChild(line.With(_wins, _really)); var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 18); both.AddChild(h);
        _big = Ui.Label("", 44); _luck = Ui.Label("", 16, Ui.Dim); _luck.SizeFlagsVertical = SizeFlags.ShrinkEnd; _luck.CustomMinimumSize = new(0, 34); var rate = new HBoxContainer(); rate.AddThemeConstantOverride("separation", 10); _bigSub = Ui.Label("", 18, null, true); _change = Ui.Label("", 18, null, true); _bigMore = Ui.Label("", 16, Ui.Dim, true); var v = new VBoxContainer { CustomMinimumSize = new(206, 0) }; v.AddThemeConstantOverride("separation", 2); h.AddChild(v.With(rate.With(_big, _luck), _change, _bigMore)); _spare.AddChild(_bigSub);
        _grid = new RunGrid(real: Real); _grid.Clicked += Open; var g = new VBoxContainer().Fill(); g.AddThemeConstantOverride("separation", 5); _piles.AddThemeConstantOverride("separation", 1); h.AddChild(g.With(_grid, RunGrid.Key(_drill != null), _hands, _piles)); Box(_history, 243); return row;
    }

    // ------------------------------------------------------------------ squads and packages

    void Pick(int squad) { _lines[_sel] = (_versions.ToList(), _cur, _before); _sel = squad; Squads(); _edit.For = KindAt(_sel); _edit.Theirs = At(_sel).Team != 0; _edit.Against = Sc.Squads.Where(s => s.Team != At(_sel).Team).Select(s => s.Kind).ToHashSet(); _edit.Show(_fight.Packages[_sel]); _versions.Clear(); (_cur, _before) = (null, null); if (_lines.TryGetValue(squad, out var l)) { _versions.AddRange(l.L); (_cur, _before) = (l.Cur, l.Before); } _historyKey = _lightKey = _scoreKey = ""; Mark(); Titles(); }
    void Squads()
    {
        // Ours first, each squad followed by whatever it was switched to later.
        _squads.Clear(); var trained = _fight.Trained.Select(x => x.Place).ToHashSet(); int groups = Sc.Squads.Where(s => s.Team == 0 && s.Kind.IsSoldier()).Count(), halls = Sc.Squads.Count(s => s.Team == 0 && s.Kind == UnitKind.Barracks), hallNo = 0; foreach (int k in Enumerable.Range(0, _fight.Packages.Length).OrderBy(i => (At(i).Team, _fight.Seats[i].Squad, i)))
        {
            var s = At(k); var seat = _fight.Seats[k]; bool ours = s.Team == 0, on = k == _sel, known = ours || Known, fresh = seat.Trained, later = k >= Sc.Squads.Count && !fresh, hall = s.Kind == UnitKind.Barracks && ours && !fresh; if (_fight.Never(k) && later) continue; if (fresh ? !trained.Contains(k) : !s.Kind.IsSoldier() && !hall && !later || later && !_fight.FollowsPlayer) continue;
            string pkg = !known ? "unknown" : _fight.Never(k) ? "no package" : _fight.Packages[k]?.Name ?? "no package", num = ours && groups > 1 && s.Group > 0 && !hall ? $"{s.Group}.  " : "", who = fresh ? char.ToUpperInvariant(CalledAt(k)[0]) + CalledAt(k)[1..] : later ? $"{(s.Kind.IsSoldier() ? num : "New units ")}from {(int)seat.From / 60}:{(int)seat.From % 60:00}" : num + (hall ? halls > 1 ? $"New units {++hallNo}" : "New units" : s.At > 0 ? $"{s.Count} more {(s.Count == 1 ? s.Kind.ToString().ToLowerInvariant() : RuleText.TypeNames(s.Kind))} at {(int)s.At / 60}:{(int)s.At % 60:00}" : Called(s)); var b = Ui.Btn($"{who}: {pkg}", () => { if (known) Pick(k); else Unknown(); }, 17, ours ? later ? "The package this squad was switched to" : "Show this squad's package" : "Read this enemy's package"); if (known && !_fight.Never(k) && _fight.Packages[k] != null) b.Icon = PackageFlag.Icon(_fight.Packages[k], 22, null, ours ? FlagLook.Ours : FlagLook.Theirs);
            var c = ours ? Ui.Mine : Ui.Theirs; b.AddThemeStyleboxOverride("normal", Ui.Box(on ? c.Darkened(.35f) : c.Darkened(.75f), 7, 5, on ? Colors.White : c with { A = .6f })); _squads.AddChild(b);
        }
        _squads.AddChild(Ui.Btn("Change package", ChoosePackage, 17)); if (_fight.Packages[_sel] != null && At(_sel).Team == 0) _squads.AddChild(Ui.Btn("Against everyone", () => { if (_fight.Packages[_sel] is { } p) AllRoundCard.Open(this, p, KindAt(_sel)); }, 17, "Shows which enemies this package is good and bad against")); if (_drill == null && _fight.Packages[_sel] != null && At(_sel).Team == 0 && EveryFightCard.Any) _squads.AddChild(Ui.Btn("Every fight", () => { EveryFightCard.On = true; PackagesScreen.Toggle(); }, 17, "Shows how many of your fights this package wins with nobody steering")); int same = _fight.Packages[_sel] == null ? 0 : _fight.Packages.Count(p => ReferenceEquals(p, _fight.Packages[_sel])); _shared.Visible = same > 1 && _drill == null; _shared.Text = $"{same} squads use this package, so a change reaches all of them. Make a copy to change only this squad.";
    }
    void Unknown() { var m = new Modal("You haven't seen this one yet", "Finish this fight in the campaign, won or lost, and you can read what its enemies run.", 560); m.Body.AddChild(new HBoxContainer().With(Ui.Btn("All right", m.Close, 19))); m.On(this); }
    IEnumerable<Package> Here() => (_drill != null ? [_drill.Starter] : Array.Empty<Package>()).Concat(Sc.Given).Concat(Known ? Sc.Squads.Where(s => s.Team == 1 && s.Package != null).Select(s => s.Package!) : []);
    void ChoosePackage() => PackagePicker.Open(this, $"Package for {CalledAt(_sel)}", null, _fight.Packages[_sel], Give, Here());
    void Give(Package? p)
    {
        // Both sides may run the same package, but changing yours must not change theirs.
        if (p != null) p = Profile.Live(p); if (p != null && !Profile.Mine.Contains(p) && Enumerable.Range(0, _fight.Packages.Length).Any(i => At(i).Team != At(_sel).Team && ReferenceEquals(_fight.Packages[i], p))) p = p.Clone();
        _fight.Packages[_sel] = p; Pick(_sel); NewLine(); Dirty(); if (_fork < 0) Rerun(_seed);
    }
    /// <summary>The packages screen was open over the lab and may have changed what is on show, or what another squad runs.</summary>
    public void Reread()
    {
        bool here = _edit.Reread(); if (!ReferenceEquals(_edit.P, _fight.Packages[_sel])) { _edit.Show(_fight.Packages[_sel]); here = true; } Squads(); if (!here && (_running ?? _test)?.Print == Print()) return; Dirty(); if (_fork < 0) Rerun(_seed);
    }
    /// <summary>A package of the game's that our squads run was changed on that screen, which made a copy of the player's own. They run the copy from now on, as if it had been changed here.</summary>
    public void Took(Package old, Package now) => _fight.Replace(old, now);
    /// <summary>A package was deleted, here or there. Whoever ran it has none.</summary>
    public void Gone(Package p) { for (int i = 0; i < _fight.Packages.Length; i++) if (ReferenceEquals(_fight.Packages[i], p)) _fight.Packages[i] = null; Pick(_sel); NewLine(); Dirty(); }
    void Swapped(Package old, Package now) { for (int i = 0; i < _fight.Packages.Length; i++) if (ReferenceEquals(_fight.Packages[i], old)) _fight.Packages[i] = now; Squads(); }

    // ------------------------------------------------------------------ the base

    Button? _planBtn; BuildPlan? _replanned;
    void PlanName() { if (_planBtn != null) _planBtn.Text = $"Standing orders: {(_fight.Plan ?? (_fight.FollowsPlayer ? null : Standing()))?.Name ?? "as you played"}"; }
    /// <summary>The plan on this fight's keys, or one that at least keeps units coming.</summary>
    BuildPlan Standing() => Profile.Ready(Profile.PlansFor(Sc).ElementAtOrDefault(Math.Max(0, Profile.PlanOn(Sc))) ?? Profile.PlansFor(Sc).FirstOrDefault(p => p != null) ?? Profile.ShippedPlans[^1], Sc);
    /// <summary>A version is the whole setup, so every squad gets back the rules it had then.</summary>
    void GoBack(Version v)
    {
        if (_marks != null) Reorder(v.Orders); if (!ReferenceEquals(v.Plan, _fight.Plan)) { _replanned = _fight.Plan = v.Plan; PlanName(); } bool others = false; var mine = _fight.Packages[_sel];
        for (int i = 0; i < Math.Min(v.All.Length, _fight.Packages.Length); i++) if (_fight.Packages[i] is { } p && !ReferenceEquals(p, mine) && v.All[i] is { } was && RulesOf(p) != RulesOf(was)) { PackageEditor.Rewrite(p, was); others = true; }
        if (others) Profile.Save(); if (mine != null && v.P != null && RulesOf(mine) != RulesOf(v.P)) _edit.Restore(v.P); else Dirty(); if (others) _edit.Say($"Version {v.No} is back, and with it the rules the other squads had then.");
    }
    void Replan(BuildPlan p) { _replanned = _fight.Plan = Profile.Ready(p, Sc); PlanName(); int was = _sel; Settle(); if (_sel != was) Pick(_sel); Dirty(); }
    /// <summary>Another plan may not hand out the package that was on show.</summary>
    void Settle() { if (!_fight.Seats[_sel].Trained || _fight.Trained.Any(x => x.Place == _sel)) return; EndSide(); _sel = _fight.Trained.Select(x => x.Place).DefaultIfEmpty(Math.Max(0, Sc.Squads.FindIndex(s => s.Team == 0 && s.Kind.IsSoldier()))).First(); }
    /// <summary>Following the player means their plan too, until it is changed here.</summary>
    void PlanFor(LabOrder o) { if (Sc.Economy) _fight.Plan = _replanned ?? (o == LabOrder.AsPlayed ? null : Standing()); PlanName(); }

    // ------------------------------------------------------------------ versions

    /// <summary>A different package or squad starts a new list of versions.</summary>
    void NewLine() { if (_other == Other.Before) EndSide(); _lines.Clear(); _versions.Clear(); _cur = _before = null; _historyKey = ""; Mark(); }
    string Print() => _fight.Fingerprint() + Profile.Tuning.ToJson();
    /// <summary>Notes the package as it is now. Going back to an earlier version makes that one current again.</summary>
    void Mark()
    {
        var p = _fight.Packages[_sel]; if (p == null && _marks == null) return; string print = Print(); var v = _cur?.Print == print ? _cur : _versions.Find(x => x.Print == print);
        // This setup may have been tested already, or be at it: for another squad's list, or while a number was still being dragged.
        var test = _running?.Print == print ? _running : _test?.Print == print ? _test : null; if (v != null) v.T ??= test; if (v != null && v == _cur) return;
        if (v == null) { _versions.Add(v = new() { No = _versions.Count == 0 ? 1 : _versions[^1].No + 1, P = p?.Clone()!, All = _fight.Snapshot().Packages, Plan = _fight.Plan, Orders = _fight.Played?.Moves, Print = print, T = test }); if (_versions.Count > 60) _versions.RemoveAt(0); } _before = _cur; _cur = v; _historyKey = "";
    }
    void Dirty()
    {
        var was = _cur; Keep(); KeepMatchup(); Mark(); _dirty = true; Squads(); if (_side && _past != null && _cur != was && _before != null) (_past, _sideOf) = (_before, _sel); if (_fork >= 0) { _forkDirty = _forkPlay = true; return; }
        // The change is shown at once. Only a unit being asked about keeps its moment, because the answer changes with the rule.
        _replay = _va.Picked == 0 || _play;
    }
    Package? OtherPackage() => _other == Other.Chosen ? _chosen : _before?.P;
    /// <summary>Our answer can be watched at any time, but it can only be read and used once the drill is solved. The question comes first.</summary>
    bool Sealed => _drill != null && _other == Other.Chosen && !Profile.I.DrillsDone.Contains(_drill.Id) && RulesOf(_chosen) == RulesOf(_drill.Answer);
    void Seal() { bool shut = Sealed; if (_readBtn.Disabled == shut) return; _readBtn.Disabled = shut; _readBtn.Text = shut ? "Opens once you solve this" : "Read it"; _readBtn.TooltipText = shut ? "Solve the drill your own way first. Then you can read our answer and use it." : ""; }
    /// <summary>What stands on the right, as it goes in the middle of a sentence. While another squad is on show, the numbers in its list of versions mean something else.</summary>
    string Versus(Version? past) => past != null ? _sel == _sideOf ? $"version {past.No}" : "before your last change" : _sel == _sideOf ? _chosen?.Name ?? "no package" : _chosen == null ? "without a package" : $"with {_chosen.Name}";
    /// <summary>The fight to compare with: everything as it was at the earlier version, or a chosen package in the squad that was being edited.</summary>
    LabFight OtherFight()
    {
        var f = _fight.With(Enumerable.Range(0, _fight.Packages.Length).Select(i => _past != null ? _past.All.ElementAtOrDefault(i) : i == _sideOf ? _chosen : _fight.Packages[i]).ToArray(), _past != null ? _past.Plan : _fight.Plan);
        if (_marks != null && _past != null) f.Give(_marks, _past.Orders); return f.Snapshot();
    }
    void ChooseOther() => PackagePicker.Open(this, "Compare with", "Only the squad you're editing changes. Everything else stays the same.", OtherPackage(), p => { _other = Other.Chosen; _chosen = p?.Clone(); Compare(true); }, Here(), ("The version before my last change", _before == null ? "There is none yet. Change a rule first." : "Shows what your last change did.", _before == null ? null : () => { _other = Other.Before; Compare(true); }));
    void Compare(bool on)
    {
        if (on && _other == Other.Before && _before == null) { ChooseOther(); return; } EndFork(); _side = on; (_past, _sideOf) = (_other == Other.Before ? _before : null, _sel); _wrapB.Visible = on; _testB = null; _runningB?.B.Cancel(); _runningB = null; _dirty = true; Rerun(_seed);
    }
    /// <summary>Closes the picture on the right. The one on the left goes on.</summary>
    void EndSide() { if (!_side) return; _side = false; _past = null; _wrapB.Visible = false; _b = null; _time.B = null; _testB = null; _runningB?.B.Cancel(); _runningB = null; _scoreKey = ""; Titles(); }
    /// <summary>Names the pictures after what they show, and after the squad whose rules are being read.</summary>
    void Titles()
    {
        if (_a == null) return; string name = _a.Fight.Packages.ElementAtOrDefault(_sel)?.Name ?? "No package", right = Versus(_pastShown); _labelB.Text = char.ToUpperInvariant(right[0]) + right[1..];
        if (_a.Fork >= 0) { int s = (int)(_a.Fork * World.Dt); (_labelA.Text, _labelB.Text) = ($"With your changes from {s / 60}:{s % 60:00} on", "What really happened"); }
        else if (_bare) _labelA.Text = _a.Seed > 0 ? $"Start {_a.Seed} of 100" : "The usual start";
        else _labelA.Text = (!_side ? name : _sel == _sideOf ? $"Now: {name}" : "Now") + (_a.Seed > 0 ? $"   Run {_a.Seed} of 100" : Real ? "   The real start" : "");
    }

    // ------------------------------------------------------------------ running

    /// <summary>Holds the run at this moment. From here on, changes to the rules play out next to what really happened.</summary>
    void WhatIf()
    {
        if (_fork >= 0) { EndFork(); Rerun(_seed); return; } if (_a == null || _job != null) return;
        if (_at >= _a.Last - 1) Seek(_a.Turn); _base = _a; _fork = Math.Clamp(_at, 1, Math.Max(1, _a.Last - 1)); _play = false; _side = false; _testB = null; _runningB?.B.Cancel(); _runningB = null; _wrapB.Visible = true; _otherBtn.Visible = _readBtn.Visible = false; _forkBtn.Text = "Back to the whole fight"; _sideBtn.Visible = false; _vb.Picked = 0; _forkDirty = true; _forkPlay = false; _scoreKey = "";
    }
    void EndFork() { if (_fork < 0) return; _fork = -1; _base = null; _forkDirty = false; _wrapB.Visible = _side; _otherBtn.Visible = _readBtn.Visible = true; _forkBtn.Text = "What if, from here"; _sideBtn.Visible = true; _scoreKey = ""; }
    void RunFork()
    {
        _forkDirty = false; var f = _fight.Snapshot(); var from = _base!; int at = _fork; _job = Task.Run(() => (new Take(f, from.Tuning, from.Seed, from.Fight, at), (Take?)from));
    }

    void Rerun(ulong seed, bool toTurn = false)
    {
        if (_fork >= 0 && seed == _seed && !toTurn) { _forkDirty = _forkPlay = true; return; } EndFork();
        _seed = seed; _toTurn = toTurn; var f = _fight.Snapshot(); _pastShown = _past; var g = _side ? OtherFight() : null; var t = Profile.Tuning.Clone(); var before = _job;
        _job = Task.Run(() => { var b = g == null ? null : Task.Run(() => new Take(g, t, seed)); return (new Take(f, t, seed), b?.Result); });
    }
    void Open(ulong seed) { if (_seed == seed && _a != null && _a.Result.Seed == seed) { Turn(); return; } Rerun(seed, true); }
    void Turn() { if (_a == null) return; Seek(Math.Max(0, _a.Turn)); _play = false; }
    void Seek(int at) { _at = Math.Clamp(at, 0, Math.Max(_a?.Last ?? 0, _b?.Last ?? 0)); _acc = 0; _va.Seek(_at); if (_b != null) _vb.Seek(_at); }
    void Nudge(int by) { _play = false; Seek(_at + by); }
    void TogglePlay() { if (!_play && _at >= Math.Max(_a?.Last ?? 0, _b?.Last ?? 0)) Seek(0); _play = !_play; _playBtn.QueueRedraw(); }
    void PickUnit(int id) { _va.Picked = id; if (id == 0 || _va.Now is not { } f) return; var u = f.Units.First(x => x.Id == id); int at = _a!.SeatOf(u); if (at < 0) at = _a.SquadOf.GetValueOrDefault(id, -1); _play = false; if (at >= 0 && (u.Team == 0 || At(at).Kind.IsSoldier()) && at != _sel && (u.Team == 0 || Known)) Pick(at); }

    void Retest(bool force = false)
    {
        string print = Print(); if (!force && _test?.Print == print && _running == null && (!_side || _testB != null))
        {
            if (_cur is { T: null } && _cur.Print == print) _cur.T = _test; return; // It was played while a mark or a number was still in the hand.
        }
        Test New(LabFight f) { var s = f.Snapshot(); var t = Profile.Tuning.Clone(); return new() { B = new Batch(f, t), Fixed = Task.Run(() => s.Run(t)), Print = print }; }
        _running?.B.Cancel(); _running = New(_fight); if (_cur?.Print == print) _cur.T = _running; _runningB?.B.Cancel(); _runningB = null; if (_side) _runningB = New(OtherFight());
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, .1); Collect(); Ask();
        // Tests start again as soon as the last ones finish, so the score keeps up with a slider being dragged.
        if (_dirty && _running == null && _runningB == null) { _dirty = false; Retest(); }
        Starts(); if (_running is { } going && Time.GetTicksMsec() - going.Since > 350) { if (_bare) { _bigSub.Text = $"Running: {going.B.Done} of 100..."; _bigSub.AddThemeColorOverride("font_color", Ui.Dim); } _change.Text = ""; }
        if (_drawnPlay != _play) { _drawnPlay = _play; _playBtn.QueueRedraw(); }
        Weigh();
        if (_forkDirty && _fork >= 0 && _job == null) RunFork(); if (_replay && _job == null && _fork < 0 && Modal.Top == null) { _replay = false; if (_shownPrint != _fight.Fingerprint()) { _va.Sound = true; Rerun(_bare ? 0 : _seed); } }
        if (_bare && _a != null && _at >= _a.Last && Modal.Top == null && !(_a.Result.Passed && _drill!.Counts(_a.Fight.Packages))) { if ((_rest += dt) > 4) { _rest = 0; _va.Sound = false; Seek(0); _play = true; } } else _rest = 0;
        if (_a == null) return; bool run = _play && Modal.Top == null; float dts = 0; if (run) { dts = dt * _speed; _acc += dts; }
        int last = Math.Max(_a.Last, _b?.Last ?? 0); while (_acc >= World.Dt) { _acc -= World.Dt; if (_at >= last) { _play = false; _acc = 0; _playBtn.QueueRedraw(); break; } _at++; if (_at <= _a.Last) _va.Step(); if (_b != null && _at <= _b.Last) _vb.Step(); }
        if (_bare && _drill!.Knob is var (part, no) && _fight.Packages[_sel] is { } lone && lone[part].Count > no) _va.Far = lone[part][no].Value; _va.Edits = _vb.Edits = _fight.Seats[_sel].Squad; _va.Near = _vb.Near = _near ? _va.Edits : -1; float k = Math.Clamp((float)(_acc / World.Dt), 0, 1); _va.Render(_at < _a.Last ? k : 1, dts, dt); if (_b != null && Two) _vb.Render(_at < _b.Last ? k : 1, dts, dt); _time.At = _at; _time.QueueRedraw(); int sec = (int)(_at * World.Dt); _clock.Text = $"{sec / 60}:{sec % 60:00}"; Tell(); Wonder(); Marks();
    }

    /// <summary>Plays the hundred starts again without each rule in turn, so every rule can say what it is worth.</summary>
    void Weigh()
    {
        if (Time.GetTicksMsec() < _weighAt) return; _weighAt = Time.GetTicksMsec() + 100; string print = Print(), key = $"{print}/{_sel}"; bool still = _test is { Ready: true } && _test.Print == print && !_dirty && _running == null && _fork < 0;
        if (_worthKey != "" && (_worthKey != key || !still)) { _worth?.Cancel(); _worth = null; _worthKey = ""; }
        if (still && _worthKey == "" && _fight.Packages[_sel] is { } p && Time.GetTicksMsec() - _test!.At > 500)
        {
            _worthKey = key; int rules = Enum.GetValues<Part>().Sum(x => p[x].Count); if (rules > 0 && rules * _test.Took < WorthLimit) _worth = new(_test.B.Fight, _test.B.Tuning, Enumerable.Range(0, _fight.Packages.Length).Where(i => ReferenceEquals(_fight.Packages[i], p)).ToArray(), _test.B.Results);
        }
        if (_worth?.Error is { } e) { GD.PushError(e.ToString()); _worth = null; } _edit.Show(_worth, _drill != null);
    }

    /// <summary>Keeps the explanation of the picked unit up to date with the moment on screen and the rules as they are now.</summary>
    void Wonder()
    {
        if (_thinkJob is { IsCompleted: true } j) { _thinkJob = null; if (j.IsFaulted) { GD.PushError(j.Exception!.ToString()); _thoughts = null; } else _thoughts = j.Result; _thinkKey = _thinkAsked; }
        var u = _va.Picked == 0 || _play || _va.Now == null ? default : _va.Now.Units.FirstOrDefault(x => x.Id == _va.Picked); if (u.Id == 0 || _a == null) { if (_whyBox.Visible) { _whyBox.Visible = false; _whyKey = ""; _edit.Explain(null); _lightKey = ""; } return; }
        string key = $"{_a.GetHashCode()}/{_at}/{_fight.Fingerprint()}"; if (key != _thinkKey && _thinkJob == null) { _thinkAsked = key; var a = _a; int at = _at; var now = _fight.Snapshot().Packages; _thinkJob = Task.Run(() => a.Think(at, now)); }
        if (_thoughts == null) return; bool known = u.Team == 0 || Known; var th = known ? _thoughts.GetValueOrDefault(u.Id) : null; if (th != null && _fight.Packages[_sel] != null && _a.SeatOf(u) == _sel) _edit.Explain(th); else _edit.Explain(null);
        string show = $"{_thinkKey}/{u.Id}"; if (show == _whyKey) return; _whyKey = show; _why.Clear(); _whyBox.Visible = true; bool changed = _shownPrint != _fight.Fingerprint() || (_a.Fork >= 0 && _at <= _a.Fork && _a.Before!.Fingerprint() != _shownPrint);
        _why.AddChild(new HBoxContainer().With(Ui.Label($"This {u.Kind.ToString().ToLowerInvariant()}, {Math.Max(1, u.Hp):0} of {u.MaxHp:0} health", 18, (u.Team == 0 ? Ui.Mine : Ui.Theirs).Lightened(.4f)).Fill(), new IconBtn(Glyph.Close, "Stop looking at this unit", () => _va.Picked = 0, 26)));
        _why.AddChild(Ui.Label(!known ? "You can read its package once you've finished this fight, won or lost." : th == null ? "It wasn't here yet." : (changed ? "With your change: " : "") + th.Doing, 17, Ui.Accent, true)); if (th is { TargetIs: not "", Follow: >= 0 }) _why.AddChild(Ui.Label($"Aiming at the {th.TargetIs}.", 16, Ui.Dim, true)); if (FlagWords.Note(_va.Now!, u, _a.Tuning) is { } note) _why.AddChild(Ui.Label(note, 16, Ui.Dim, true));
    }

    void Collect()
    {
        if (_job is { IsCompleted: true } j)
        {
            _job = null; Seal(); if (j.IsFaulted) GD.PushError(j.Exception!.ToString()); else
            {
                (_a, _b) = j.Result; _va.EnemyLabels = _vb.EnemyLabels = Known; bool fork = _a.Fork >= 0; int keep = fork && _va.Picked != 0 ? _va.Picked : 0; _va.Picked = keep; _vb.Picked = 0; _whyKey = ""; _va.Load(_a); if (_b != null) _vb.Load(_b); _time.A = _a; _time.B = _b; _shownPrint = _a.Fight.Fingerprint(); _lightKey = ""; if (fork) { Seek(_a.Fork); _play = _forkPlay; _forkPlay = false; } else if (_toTurn) { Turn(); _toTurn = false; } else { Seek(_lookFrom); _play = true; } if (_shownPrint == _fight.Fingerprint()) _lookFrom = 0; _playBtn.QueueRedraw(); _grid.Open = _seed; _grid.QueueRedraw(); Titles();
            }
        }
        if (_running is { Ready: true } t)
        {
            _test = t; t.At = Time.GetTicksMsec(); _running = null; _pile = null; _grid.Show(t.B.Results);
            Drilled(t); _scoreKey = _historyKey = "";
        }
        if (_runningB is { Ready: true } u) { _testB = u; _runningB = null; _scoreKey = ""; }
        foreach (var x in new[] { _running, _runningB }) if (x?.B.Error is { } e) { GD.PushError(e.ToString()); _running = _runningB = null; }
    }

    /// <summary>What solving the drill just now has added to the player's packages.</summary>
    string _gift = "";
    void Drilled(Test t)
    {
        if (_drill == null || !_drill.Solved(t.Pass, t.B.Fight.Packages)) return;
        var news = _drill.Prizes.Where(p => !Profile.Shelf.Has(p)).ToList(); bool first = Profile.I.DrillsDone.Add(_drill.Id); if (t.Pass > Profile.I.DrillBest.GetValueOrDefault(_drill.Id)) Profile.I.DrillBest[_drill.Id] = t.Pass; if (t.Pass >= Drills.Sturdy * 100 && _drill.Used(t.B.Fight.Packages) is var n && (!Profile.I.DrillRules.TryGetValue(_drill.Id, out int was) || n < was)) Profile.I.DrillRules[_drill.Id] = n; if (first) { Sfx.Play("win", .7f); if (news.Count > 0) _gift = $"\nNew in your packages: {string.Join(" and ", news.Select(p => p.Name))}."; } Profile.Save(); Seal();
    }

    static string RulesOf(Package? p) { if (p == null) return ""; var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }

    // ------------------------------------------------------------------ words

    void Tell()
    {
        // The end of the run, or the moment it turned, with one reason if anything stands out.
        var r = _a!.Result; bool end = _at >= _a.Last, turn = !_play && _at == _a.Turn && !end, wait = _fork >= 0 && !_play && _a.Fork >= 0 && _shownPrint == _a.Before!.Fingerprint(), solved = end && r.Passed && _drill != null; _bannerBox.Visible = end || turn || wait;
        void Say(string big, Color c, string why, int size = 26) { if (_banner.Text != big) { _banner.Text = big; _banner.AddThemeColorOverride("font_color", c); _banner.AddThemeFontSizeOverride("font_size", size); } if (_because.Text != why) _because.Text = why; _because.Visible = why != ""; _solvedBtn.Visible = solved && HasNext && !_bare && Profile.I.DrillsDone.Contains(_drill!.Id); }
        if (wait) Say("Change a rule. The rest plays out from here.", Ui.Text, ""); else if (solved) Say("Goal met", Ui.Good, Dependable(), 44); else if (end && r.Passed) Say("Won", Ui.Good, _a.Reason, 34);
        else if (end) Say(r.Won ? "Won, but missed the goal" : TimeUp(r) ? "Time ran out" : r.GateLost ? "Lost the gate" : "Lost", r.Won ? Ui.Accent : Ui.Bad, r.Won ? Missed(r) : _a.Reason, 34); else if (turn) Say(r.Won ? "This is where you pulled ahead" : "This is where it slipped away", Ui.Text, (_a.AtTurn == "" ? "" : _a.AtTurn + " ") + "Click a unit to see why it does what it does.");
        // Stands on the bottom edge of the picture, however tall its words make it.
        if (_bannerBox.Visible) { _bannerBox.ResetSize(); _bannerBox.Position = new((_va.Size.X - _bannerBox.Size.X) / 2, _va.Size.Y - _bannerBox.Size.Y - 14); }
        Light(); Score(); Piles(); History();
    }

    /// <summary>What the goal asked for and the run did not give.</summary>
    string Missed(LabResult r) { var g = _drill!.Goal; var l = new List<string>(); if (r.Left < g.KeepAlive) l.Add($"You had {r.Left} left and need {g.KeepAlive}."); if (g.Within > 0 && r.Seconds > g.Within) l.Add($"It took {r.Seconds:0.0} seconds and has to be under {g.Within:0}."); return string.Join(" ", l); }
    /// <summary>One lucky run solves nothing, so the goal says what does and how far it is.</summary>
    string ToSolve() => $" Solved when {Drills.Enough} of 100 starts meet it{(_test is { } t && t.Print == Print() ? $", now {t.Pass}" : "")}.";
    /// <summary>Whether the win was luck, from the varied runs.</summary>
    string Dependable() => (_test is not { } t || t.Print != Print() ? "" : t.Pass >= Drills.Sturdy * 100 ? $"{t.Pass} of 100 varied starts make it too.{(_drill!.Knob == null && _drill.Counts(t.B.Fight.Packages) ? " " + _drill.Leaner(_drill.Used(t.B.Fight.Packages)) : "")}" : $"Only {t.Pass} of 100 varied starts make it, and it takes {Drills.Enough} to solve the drill.") + (_bare ? "" : _gift);
    bool HasNext => After != null;
    /// <summary>The next drill that isn't solved yet. After the last one it looks from the front again.</summary>
    Drill? After => _drill == null ? null : Drills.After(_drill, Profile.I.DrillsDone);
    void NextDrill() { if (After is { } d) Main.I.Show(new LabScreen(d)); }
    bool TimeUp(LabResult r) => !r.Won && r.Left > 0 && r.Seconds >= Sc.TimeLimit - .1f;

    void Light()
    {
        bool same = _shownPrint == _fight.Fingerprint(); string key = $"{_at}/{same}/{_va.Picked}/{_sel}/{_a!.GetHashCode()}"; if (key == _lightKey) return; _lightKey = key; if (!same || _va.Now is not { } f || _a.Fight.Packages[_sel] is not { } p) { _edit.Light(null, null); return; }
        var n = new Dictionary<(Part, int), int>(); foreach (var u in f.Units) if (ReferenceEquals(u.Package, p) && u.Rule >= 0 && (_va.Picked == 0 || _va.Picked == u.Id)) { n[(u.Part, u.Rule)] = n.GetValueOrDefault((u.Part, u.Rule)) + 1; if (u.Aim >= 0) n[(u.Part, u.Aim)] = n.GetValueOrDefault((u.Part, u.Aim)) + 1; } _edit.Light(n, _a.Use[_sel]);
    }

    /// <summary>The failed runs in piles, by what went wrong, under the squares. Pointing at a line lights up its squares, and a click steps through only those runs.</summary>
    readonly VBoxContainer _piles = new(); Pile? _pile; string _pileKey = "";
    void Piles()
    {
        if (_bare) return; var was = _before?.T is { Ready: true } b ? b.B : null; string key = $"{_test?.GetHashCode()}/{was?.GetHashCode()}/{_pile?.What}{_pile?.By}"; if (key == _pileKey) return; _pileKey = key; _piles.Clear(); _grid.Light(_pile?.Runs); if (_test is not { } t) return; var near = t.B.Hopeless ? t.B.Closest : null; var all = Pile.Of(t.B, was, near == null ? 4 : 3);
        if (all.Count == 0) { _piles.AddChild(Ui.Label("Each square is a run from a slightly different start. Click one to watch it.", 16, Ui.Dim, true)); return; }
        Button Line(string words, bool off, bool on, Color c, string tip)
        {
            var l = new Button { Text = words, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, ClipText = true, Disabled = off, TooltipText = tip }; foreach (string look in new[] { "normal", "hover", "pressed", "disabled" }) l.AddThemeStyleboxOverride(look, Ui.Box(look is "hover" or "pressed" || on ? Ui.Lit : Colors.Transparent, 4, 3));
            l.AddThemeFontSizeOverride("font_size", 16); l.CustomMinimumSize = new(0, 24); foreach (string look in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" }) l.AddThemeColorOverride(look, c); _piles.AddChild(l); return l;
        }
        if (near != null) { var l = Line("Closest: " + Closely(near), false, false, Ui.Text, "The run that came nearest to winning. Click to watch it from where it turned."); l.MouseEntered += () => _grid.Light([near.Seed]); l.MouseExited += () => _grid.Light(_pile?.Runs); l.Pressed += () => { Sfx.Play("click"); Open(near.Seed); }; }
        foreach (var p in all)
        {
            bool on = _pile != null && (_pile.What, _pile.By) == (p.What, p.By); var l = Line(p.Words, p.Now == 0, on, p.Now == 0 ? Ui.Good : on ? Ui.Accent : p.Was is { } w && w != p.Now ? p.Now < w ? Ui.Good : Ui.Bad : Ui.Text, p.Now == 0 ? "None of the runs end this way any more." : p.Now == 1 ? "Click to watch this run, paused where it turned." : "Click to step through these runs, each paused where it turned (L).");
            l.MouseEntered += () => _grid.Light(p.Runs); l.MouseExited += () => _grid.Light(_pile?.Runs); l.Pressed += () => { Sfx.Play("click"); _pile = p; NextLoss(); };
        }
    }

    void Score()
    {
        bool stale = _a != null && _shownPrint != _fight.Fingerprint(); string key = $"{stale}{_a!.GetHashCode()}{_side}{_fork}{_b?.GetHashCode()}{_test?.GetHashCode()}{_testB?.GetHashCode()}"; if (key == _scoreKey) return; _scoreKey = key; _score.Clear();
        _score.AddChild(Skin.Cap(_seed > 0 ? $"Varied run {_seed}" : Real ? "The real start" : "The run on screen")); var g = new GridContainer { Columns = Two ? 3 : 2 }; g.AddThemeConstantOverride("h_separation", 18); g.AddThemeConstantOverride("v_separation", 3); _score.AddChild(g);
        void Line(string what, Func<LabResult, string> f, Func<LabResult, Color?>? c = null) { g.AddChild(Ui.Label(what, 18, Ui.Dim).Fill()); g.AddChild(Ui.Label(f(_a.Result), 18, c?.Invoke(_a.Result))); if (Two) g.AddChild(Ui.Label(_b == null ? "" : f(_b.Result), 18, _b == null ? null : c?.Invoke(_b.Result))); }
        if (Two) { g.AddChild(new Control()); g.AddChild(Ui.Label(_fork >= 0 ? "Changed" : "Now", 17, Ui.Mine.Lightened(.4f))); var o = Ui.Label(_fork >= 0 ? "As it was" : _past != null ? "Before" : "Other", 17, Ui.Accent); o.ClipText = true; o.CustomMinimumSize = new(92, 0); g.AddChild(o); }
        Line("Result", x => x.Passed ? _drill != null ? "Goal met" : "Won" : x.Won ? "Won only" : TimeUp(x) ? "Time ran out" : x.GateLost ? "Lost the gate" : "Lost", x => x.Passed ? Ui.Good : x.Won ? Ui.Accent : Ui.Bad); Line("Yours left", x => $"{x.Left} of {x.Started}"); Line("Health left", x => $"{x.Health * 100:0}%"); Line("Theirs left", x => $"{x.EnemyLeft} of {x.EnemyStarted}"); Line("Time", x => $"{x.Seconds:0.0} s");
        if (stale) _score.AddChild(Ui.Label("Changed. Press R to watch.", 17, Ui.Accent, true)); else if (_seed > 0) _score.AddChild(new HBoxContainer().With(Ui.Btn(Real ? "Back to the real start" : "Back to the usual start", () => Rerun(0), 16)));
        if (_drill != null) { bool met = _test is { } x && x.Print == Print() && _drill.Solved(x.Pass, x.B.Fight.Packages); _goal.Text = _bare ? $"{char.ToUpperInvariant(GoalText(_drill)[0])}{GoalText(_drill)[1..].TrimEnd('.')}, from {Drills.Enough} of 100 starts." : $"{(met ? "Solved" : "Goal")}: {GoalText(_drill)}{(met ? "" : ToSolve())}"; _goal.AddThemeColorOverride("font_color", met ? Ui.Good : Ui.Accent); _nextBtn.Visible = HasNext && Profile.I.DrillsDone.Contains(_drill.Id); if (_less != null) _less.Visible = OnlyNumber(Ourselves); /* The small page has no room for more than the one number. */ if (_given != null) { _given.Visible = _gift != ""; _given.Text = _gift.Trim(); } }
        if (_test is not { } t) { _big.Text = _luck.Text = ""; return; } _luck.Text = t.B.GiveOrTake is > 0 and var give ? $"give or take {give}" : ""; _big.Text = $"{t.Pass}%"; _big.AddThemeColorOverride("font_color", t.Pass >= Drills.Sturdy * 100 ? Ui.Good : t.Pass >= 40 ? Ui.Accent : Ui.Bad);
        var prev = _side && _testB != null ? _testB : _before?.T is { Ready: true } bt ? bt : null; string vs = _side && _testB != null ? Versus(_past) : _bare ? "before" : $"version {_before?.No}"; int d = prev == null ? 0 : t.Pass - prev.Pass; bool sure = prev != null && t.B.Differs(prev.B);
        // Where hardly any start is won, before and now, how near they came tells a good change from a bad one.
        bool few = !_bare && t.B.Hopeless && prev?.B.Hopeless != false; int nearer = few && prev != null ? t.B.Nearer(prev.B) : 0; if (_bare) { _bigSub.Text = "of them meet the goal"; _bigSub.AddThemeColorOverride("font_color", Ui.Text); }
        _change.Text = prev == null ? "" : few ? nearer == 0 ? $"About as near as {vs}" : $"{(nearer > 0 ? "Nearer" : "Less near")} than {vs}" : d == 0 ? $"The same as {vs}" : $"{Math.Abs(d)} {(d > 0 ? "more" : "fewer")} than {vs}{(sure ? "" : ", could be luck")}"; int way = few ? nearer : sure ? d : 0; _change.AddThemeColorOverride("font_color", way == 0 ? Ui.Dim : way > 0 ? Ui.Good : Ui.Bad);
        bool other = _side && _other != Other.Before; string Was(string now, string? then) => then == null || then == now && !other ? now : other ? $"{now} vs {then}" : $"{now}, was {then}"; var (what, much) = few ? t.B.Near.Line : ("Yours left", $"{t.B.Left:0.0}"); _bigMore.Text = $"{what}: {Was(much, prev == null ? null : few ? prev.B.Near.Line.Much : $"{prev.B.Left:0.0}")}\nSeconds: {Was($"{t.B.Seconds:0.0}", prev == null ? null : $"{prev.B.Seconds:0.0}")}";
    }

    /// <summary>Whether the fight has a start of its own that somebody will really play, or has played. A drill counts only its hundred, and a matchup nobody has fought yet begins a little differently every time.</summary>
    bool Real => _drill == null && (Sc.Id != Matchup.Id || _fight.Played != null);
    readonly Label _wins = Ui.Label("", 18), _really = Ui.Label("", 18); string _startsKey = "";
    /// <summary>The two things there are to know about this setup, in one line: how many of the hundred starts it wins, and how the real one goes. The real one is known at once.</summary>
    void Starts()
    {
        if (_bare || (_running ?? _test) is not { } t) return; var real = Real && t.Fixed.IsCompletedSuccessfully ? t.Fixed.Result : null; string key = $"{t.GetHashCode()}/{(t.Ready ? 100 : t.B.Done)}/{real != null}"; if (key == _startsKey) return; _startsKey = key; _grid.Real = real;
        _wins.Text = !t.Ready ? $"Playing 100 starts: {t.B.Done}." : _drill != null ? $"Meets the goal from {t.Pass} of 100 starts." : $"Wins {t.Pass} of 100 starts."; _wins.AddThemeColorOverride("font_color", t.Ready ? Ui.Text : Ui.Dim);
        _really.Text = !Real ? "" : real == null ? "The real one: ..." : $"The real one: {(real.Won ? "won" : "lost")} at {Hud.Clock(real.Seconds)}."; _really.AddThemeColorOverride("font_color", real == null ? Ui.Dim : real.Won ? Ui.Good : Ui.Bad);
    }

    void History()
    {
        string key = $"{_versions.Count}/{_cur?.No}/{string.Join(",", _versions.Select(v => v.T is { Ready: true } r ? r.Pass : v.T == null ? -2 : -1))}"; if (key == _historyKey) return; _historyKey = key; _history.Clear(); _history.AddChild(Skin.Cap("Versions")); if (_versions.Count < 2) { _history.AddChild(Ui.Label("Each change you make is kept here with its score, so you can always go back.", 17, Ui.Dim, true)); return; }
        var show = _versions.AsEnumerable().Reverse().Take(4).ToList(); var done = _versions.Where(v => v.T is { Ready: true }).ToList(); var top = done.MaxBy(v => v.T!.B.Merit); bool best = top != null && top.T!.B.Merit > done.Min(v => v.T!.B.Merit) + .001f;
        foreach (var must in new[] { _cur, top }) if (must != null && !show.Contains(must)) show[show[^1] == _cur ? ^2 : ^1] = must; // The current and the best versions never scroll away.
        foreach (var v in show.OrderByDescending(v => v.No))
        {
            bool now = v == _cur; string score = v.T is { Ready: true } r ? $"{r.Pass}%{(r.B.Hopeless ? ", " + r.B.Near.Short : "")}" : v.T != null || now ? "..." : "not tried"; var b = Ui.Btn($"{v.No}:  {score}{(v == top && best ? "  best" : "")}", () => { if (!now) GoBack(v); }, 17, (now ? "The version on show" : "Go back to this version") + (v.T is { Ready: true, B.Hopeless: true, B.Closest: { } c } ? $"\nClosest: {Closely(c)}" : "") + (now ? "" : Elsewhere(v)));
            if (now) Skin.On(b); b.SetMeta("says", $"Version {v.No}{(now ? ", now" : "")}:  {score}"); b.Alignment = HorizontalAlignment.Left; _history.AddChild(b);
        }
    }
    /// <summary>What the run that came nearest came to.</summary>
    static string Closely(LabResult r) => r.Won ? $"won with {r.Left} left at {Hud.Clock(r.Seconds)}." : r.Near.At(r.Seconds) + ".";

    /// <summary>The next failed run after the one on screen, going round.</summary>
    void NextLoss() { if (_test?.B.Results.Where(r => !r.Passed && _pile?.Runs.Contains(r.Seed) != false).OrderBy(r => r.Seed).ToList() is not { Count: > 0 } bad) return; Open((bad.Find(r => r.Seed > _seed) ?? bad[0]).Seed); }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || e is not InputEventKey { Pressed: true } k || k.CtrlPressed || _bare && k.Keycode is not (Key.Enter or Key.R or Key.Space or Key.Escape)) return;
        switch (k.Keycode)
        {
            case Key.Enter when _bare ? _nextBtn.Visible : _bannerBox.Visible && _solvedBtn.Visible: if (!k.Echo) NextDrill(); break; case Key.R or Key.Enter: if (!k.Echo) Rerun(_seed); break; case Key.Space: if (!k.Echo) TogglePlay(); break; case Key.T: Turn(); break; case Key.F: if (!k.Echo) WhatIf(); break; case Key.L: if (!k.Echo) NextLoss(); break; case Key.C: if (!k.Echo) Compare(!_side); break; case Key.Left: Nudge(-3); break; case Key.Right: Nudge(3); break; case Key.Escape: if (_fork >= 0) WhatIf(); else Leave(); break; default: return;
        }
        GetViewport()?.SetInputAsHandled();
    }
    public override void _Notification(int what) { if (what == NotificationExitTree) { Keep(); _running?.B.Cancel(); _runningB?.B.Cancel(); _worth?.Cancel(); } }
    /// <summary>For scripted runs: where a unit is on screen.</summary>
    public Vector2 UnitAt(string s) { var a = s.Split(','); var u = _va.Now!.Units.Where(x => x.Team == int.Parse(a[0]) && x.Kind.IsSoldier()).ElementAt(int.Parse(a[1]) - 1); return _va.GlobalPosition + _va.OnScreen(u.Pos); }
    /// <summary>The numbers changed in the tuning panel, so everything is run again.</summary>
    public void Retuned() { EndFork(); NewLine(); Retest(true); Rerun(_seed); }
    public string Report() => $"lab {Sc.Id} shown={_a?.Result} at={_at}/{_a?.Last} turn={_a?.Turn} pass={_test?.Pass} real={(_test?.Fixed is { IsCompletedSuccessfully: true } fx ? $"{(fx.Result.Won ? "won" : "lost")} {Hud.Clock(fx.Result.Seconds)}" : "")} near={_test?.B.Near.Short} other={_testB?.Pass} versions={_versions.Count} now={_cur?.No} before={_before?.No} squad={_sel} package={_fight.Packages[_sel]?.Name}{Told()}";
}
