using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// All packages in one place, over whatever is on screen: the list, the rules of the one chosen, and that package at work with its score against everyone or in every fight.
/// Along the top, what is on the player's four keys.
/// </summary>
public partial class PackagesScreen : CanvasLayer
{
    const float Edge = MenuScreen.Edge, Gap = MenuScreen.Gap, Cell = MenuScreen.Cell, Bar = MenuScreen.Bar, Floor = 1052, High = 300; static float X(int col) => Edge + col * (Cell + Gap); static float Across(int cols) => cols * (Cell + Gap) - Gap;
    static PackagesScreen? _open; readonly PackageEditor _edit = new(); readonly VBoxContainer _list = new(); HBoxContainer _keys = null!; Label _note = null!; bool _was, _changed; BattleScreen? _battle; Package? _now;
    // The package at work: a recorded fight, played over and over, and played again after every change.
    readonly LabView _view = new(); readonly Label _caption = Ui.Label("", 17), _force = Ui.Label("", 17, Ui.Dim); readonly VBoxContainer _side = new(); AllRoundCard? _all; Button _go = null!; Task<Take>? _job; Take? _take; double _acc; float _hold, _ask = -1; int _from; bool _score;
    // The other things the right side can show: the fight the player came from, which stands first, and the package in every fight they have finished.
    EveryFightCard _every = null!; ThisFightCard? _this; bool _here; readonly HBoxContainer _tabs = new(); bool Every => EveryFightCard.On && !_here;
    /// <summary>Puts it away if it is open.</summary>
    public static new void Hide() { if (_open != null) _open.Shut(); }
    public static void Toggle() { if (_open != null) _open.Shut(); else { PageTurn.Keep(); Main.I.AddChild(_open = new PackagesScreen()); } }
    /// <summary>Opens it at one of the player's own packages.</summary>
    public static void Open(string name) { if (_open == null) Toggle(); if (Profile.Mine.Find(p => p.Name == name) is { } p) _open!.Choose(p); }

    /// <summary>The lab, if this page is open over it. It goes on with whatever happens to its packages here.</summary>
    static LabScreen? Lab => Main.I.Current as LabScreen;

    public override void _Ready()
    {
        Layer = 40; ProcessMode = ProcessModeEnum.Always; _was = GetTree().Paused; GetTree().Paused = true; _battle = Main.I.Current as BattleScreen; var back = new ColorRect { Color = Ui.Ink, Theme = Ui.Theme }; AddChild(new Page(back));
        var about = new VBoxContainer(); about.AddThemeConstantOverride("separation", 0); about.With(Ui.Label("What your units do without being told.", 19, Colors.White), Ui.Label("Rules for when you say attack, for when they are left alone, and reflexes that always work.", 18, new("c3ccd3"))); back.AddChild(new PageBar(Bar, "Packages", Edge, Edge, [about], MenuParts.Tool("Tuning", "F10", TuningPanel.Toggle, "", () => false), MenuParts.Tool(_battle != null ? "Back to the fight" : "Close", "Esc", Shut, "", () => false)));
        var page = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; back.AddChild(page); page.SetAnchorsPreset(Control.LayoutPreset.Center); page.OffsetLeft = -MenuScreen.Wide / 2; page.OffsetRight = MenuScreen.Wide / 2; page.OffsetTop = -MenuScreen.Tall / 2; page.OffsetBottom = MenuScreen.Tall / 2; float top = MenuScreen.Top;
        var row = new PanelContainer(); row.AddThemeStyleboxOverride("panel", Skin.Plate(9)); page.AddChild(row.At(X(0), top, Across(12), 60)); row.AddChild(_keys = new HBoxContainer()); _keys.AddThemeConstantOverride("separation", 12); top += 72;
        var room = new MarginContainer().Fill(); room.AddThemeConstantOverride("margin_right", 12); _list.AddThemeConstantOverride("separation", 6); page.AddChild(new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(room.With(_list.Fill())).At(X(0), top, Across(3), Floor - top));
        var mid = new PanelContainer(); mid.AddThemeStyleboxOverride("panel", Skin.Plate(18)); page.AddChild(mid.With(_edit).At(X(3), top, Across(5), Floor - top)); _edit.Empty = "Choose a package on the left to read or change it."; if (_battle is { } fight) { var ours = fight.Sc.Squads.Where(s => s.Team == 0 && s.Kind.IsSoldier()).Select(s => s.Kind).Distinct().ToList(); _edit.For = ours.Count == 1 && !fight.Sc.Economy ? ours[0] : null; _edit.Against = fight.Sc.Economy ? null : fight.Sc.Squads.Where(s => s.Team == 1).Select(s => s.Kind).ToHashSet(); }
        float high = _battle == null ? High - 60 : High; // From a menu there is a sentence under the numbers, and it needs the room.
        page.With(_view.At(X(8), top, Across(4), high), new SteelFrame().At(X(8), top, Across(4), high), _caption.At(X(8) + 16, top + high - 34, Across(4) - 32, 26)); _caption.ClipText = true;
        var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Skin.Plate(14)); page.AddChild(card.At(X(8), top + high + 12, Across(4), Floor - top - high - 12)); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 8); card.AddChild(v); _side.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _go = MenuParts.Go(Forward, 0, 56, () => (Says, _battle != null && !Fresh ? "F4" : "Enter", true, 0), 26); _go.SetMeta("says", Says); _every = new EveryFightCard(_view, _caption, _battle != null) { Choose = p => Choose(p), Counted = List }; v.With(new HBoxContainer().With(_tabs.Fill(), _force), _side, _every, _go);
        if (ThisFightCard.Fits(_battle)) { _this = new ThisFightCard(_battle!) { Back = p => _edit.Restore(p), Playable = Picture }; v.AddChild(_this); v.MoveChild(_this, _every.GetIndex()); } if (_this != null) Turn(EveryFightCard.On, true); else Turn(EveryFightCard.On);
        _edit.Sweeps = q => { if ((_here ? _this!.Set() : Every ? _every.Set() : _all?.Fight().Build()) is not { } f) return; SweepCard.Open(this, q with { Title = _here ? $"Every value, in {_battle!.Sc.Title}" : q.Title }, f, Enumerable.Range(0, f.Packages.Length).Where(i => ReferenceEquals(f.Packages[i], _now)).ToArray(), false); };
        _edit.Changed += () => { _changed = true; Names(); Note(); Again(); Calls.Show(_now, true); }; _edit.Copied += (old, now) => { _this?.Took(old, now); _now = now; List(); Keys(); Lab?.Took(old, now); }; _edit.Moving += () => { if (_here) Again(false); }; _edit.Duplicated += p => { Choose(p); }; _edit.Deleted += p => { _changed = true; Lab?.Gone(p); Choose(Profile.Mine.FirstOrDefault()); };
        Choose(_battle != null ? Profile.Keyed(_battle.Sc).InOrder.FirstOrDefault() : Lab?.Editing ?? Profile.Mine.FirstOrDefault() ?? Profile.Shelf.Game().Select(x => x.P).FirstOrDefault());
        // After a loss, the one the card is about, and in it the line that they were following.
        if (_battle is { Story.Line: { } line } gone && Became(gone.Sc, line.Package) is { } its) { Choose(its); _edit.Mark(line); } else if (_battle is { Story.Cause: { } told } lost && Profile.Keyed(lost.Sc).InOrder.FirstOrDefault(p => p.Name == told.Package) is { } it) Choose(it);
    }

    /// <summary>What a package from a fight is now: the player may have changed it since, or have a copy of it on the same key.</summary>
    public static Package? Became(Scenario s, Package was)
    {
        if (Profile.Now(was) is { } own) return own; var keyed = Profile.Keyed(s).InOrder; return keyed.Find(p => p.Name == was.Name) ?? keyed.Find(p => HomeKeys.MadeFrom(p) == was.Name) ?? Profile.Available(s).Find(p => p.Name == was.Name);
    }

    // ------------------------------------------------------------------ the way forward

    /// <summary>Whether something was changed that the fight in progress does not know yet, and starting over is how it gets to know. A round that counts can't be started over.</summary>
    bool Fresh => _changed && _battle is { Started: true, Sc.CanEdit: true, AgainSays: null };
    string Says => _battle == null ? "Open this fight in the lab" : Fresh ? "Start the fight over" : "Back to the fight";
    void Forward() { if (_battle == null) { if (Every) _every.InLab(); else if (_all != null) AllRoundCard.InLab(_all.Fight()); } else if (Fresh) { var b = _battle; Shut(); b.Retry(); } else Shut(); }

    // ------------------------------------------------------------------ the package at work

    /// <summary>Shows the package in the fight that waits behind the page, against everyone, or in every fight. The last two are remembered; the fight comes first whenever there is one.</summary>
    void Turn(bool every, bool here = false)
    {
        _here = here; if (!here) EveryFightCard.On = every; every &= !here; if (_this != null) { _this.Visible = here; _this.Stop(); } _every.Visible = every; _side.Visible = _force.Visible = !every && !here; _tabs.Clear(); (string, bool, Action)[] all = [("Against everyone", !every && !here, () => Turn(false)), ("Every fight", every, () => Turn(true))]; _tabs.AddChild(MatchupCard.Pair(null, _this == null ? all : [("This fight", here, () => Turn(EveryFightCard.On, true)), .. all]));
        _all?.Stop(); _side.ProcessMode = ProcessModeEnum.Disabled; _every.Stop(); _every.Reset(); _job = null; _take = null; _view.Near = -1; List(); if (_now != null) Again();
    }
    /// <summary>Plays the fight on show and the whole table again, a moment after the last change.</summary>
    void Again(bool score = true) { _ask = .2f; _score |= score; }
    /// <summary>The numbers of the game have changed.</summary>
    public static void Retuned() => _open?.Again();
    void Work()
    {
        _ask = -1; _go.Visible = _battle != null || !Every || EveryFightCard.Any; if (_here) { _side.Visible = false; if (_this!.Visible = _now is { } mine && !ReferenceEquals(mine, Nothing)) _this.Take(_now!); return; } if (Every) { if (_every.Visible = _now != null) _every.Take(_now!); return; } if (_now is not { } p) { _side.Visible = false; return; } _side.Visible = true;
        if (_all == null) { _side.AddChild(_all = new AllRoundCard(p, _edit.For) { Talks = _battle == null }); _all.Picked = () => Again(false); } else if (_score) _all.Take(p, _edit.For); _score = false; _side.ProcessMode = ProcessModeEnum.Inherit;
        var x = _all.Fight(); Show(x.Build()); _force.Text = string.Join(" and ", x.Ours.Select(e => $"{e.Count} {(e.Count == 1 ? RuleText.TypeNoun(e.Kind) : RuleText.TypeNames(e.Kind))}"));
    }
    /// <summary>Plays a fight for the picture. The one the player came from begins where somebody was first hurt, and it goes the way it did.</summary>
    void Show(LabFight fight) { var f = fight.Snapshot(); var t = Profile.Tuning.Clone(); BattleView.Ready(); _job = Task.Run(() => { BattleView.Ready(f.Scenario); return new Take(f, t, 0); }); }
    void Picture() { if (_here && _this!.Set() is { } f) Show(f); }
    public override void _Process(double dt)
    {
        if (_ask >= 0 && (_ask -= (float)dt) < 0) Work(); if (Every) return; // That card plays its own fight.
        if (_job is { IsCompleted: true } j) { _job = null; if (j.IsFaulted) { GD.PushError(j.Exception!.ToString()); return; } _take = j.Result; _view.Load(_take); int hit = _take.Rec.Frames.FindIndex(f => f.Units.Any(u => u.Hp < u.MaxHp)); _view.Seek(_from = Math.Max(0, hit - 75)); _acc = _hold = 0; }
        if (_take == null || Modal.Top != null || TuningPanel.Showing) return; _acc += Math.Min(dt, .1); bool on = true; while (_acc >= World.Dt) { _acc -= World.Dt; if (on = _view.Step()) continue; if ((_hold += World.Dt) > 2) { _hold = 0; _view.Seek(_from); } }
        _view.Render(on ? (float)(_acc / World.Dt) : 1, on ? (float)dt : 0, (float)dt); var r = _take.Result; string s = on ? _here ? _this!.Caption : $"{_now?.Name} against {Foes()}" : _here ? EveryFightCard.End(_take) : r.Won ? $"Won, with {r.Left} of {r.Started} left." : r.Left > 0 ? "Ran out of time." : $"Lost. {r.EnemyLeft} of theirs left."; if (_caption.Text != s) { _caption.Text = s; _caption.AddThemeColorOverride("font_color", on ? Colors.White : r.Won ? Ui.Good : Ui.Bad); }
    }
    string Foes() => AllRound.Foes.FirstOrDefault(f => f.Id == _all?.Shown)?.Name ?? "";

    /// <summary>What the page shows at work while no package is chosen: units that only do the obvious. That is also what a new player finds here.</summary>
    static readonly Package Nothing = new() { Name = "No package" };
    void Choose(Package? p) { _now = p ?? Nothing; if (p == null) _edit.Empty = Profile.Mine.Count == 0 && Profile.Shelf.Game().Count == 0 ? "You have no packages yet. The first fights of the campaign hand you some, and so does every drill you solve in the lab.\n\nOn the right you see what units do without one: they walk up and fight, and nothing more." : "Choose a package on the left to read or change it."; Calls.Look(p); _edit.Show(p); List(); Keys(); Again(); }
    /// <summary>The player clicked on it, so its call is blown as well.</summary>
    void Pick(Package p) { Choose(p); Calls.Show(p); }
    void Names() { List(); Keys(); }

    void List()
    {
        _list.Clear(); void Group(string s) => _list.AddChild(Skin.Cap(s)); void One(Package p, string help) => _list.AddChild(PackageFlag.Choice(p, p.Name, EveryFightCard.Told(p) + help, () => Pick(p), ReferenceEquals(p, _now) || p.Name == _now?.Name));
        // What this fight uses comes first, so the package the player came to change is never out of sight.
        var here = _battle == null ? new List<Package>() : Profile.Keyed(_battle.Sc).InOrder.Concat(_battle.Sc.Given).DistinctBy(p => p.Name).ToList(); bool Rest(Package p) => here.All(h => h.Name != p.Name); if (here.Count > 0) { Group("In this fight"); foreach (var p in here) One(p, p.Note); }
        Group("Yours"); _list.AddChild(Modal.Choice("+ New package", "", () => { var p = new Package { Name = PackageEditor.FreeName("New package"), Attack = { new(Act.AimNearest), new(Act.Shoot) }, AloneWithin = Package.UsualAlone }; Profile.Mine.Add(p); Profile.Save(); Pick(p); }, false, Ui.Good)); _list.AddChild(Modal.Choice("+ Paste a package", "", () => ShareCard.Paste(this, Pick), false, Ui.Good)); foreach (var p in Profile.Mine.Where(Rest)) One(p, p.Note);
        void Shelved(string s, List<Shelf.Item> all, string none) { Group(s); foreach (var x in all.Where(x => Rest(x.P))) { var b = PackageFlag.Choice(x.P, x.P.Name, EveryFightCard.Told(x.P) + x.Says, () => { Profile.Seen(x.P); Pick(x.P); }, x.P.Name == _now?.Name, fresh: x.New && x.P.Name != _now?.Name); b.MouseEntered += () => Profile.Seen(x.P); _list.AddChild(b); } if (none != "") _list.AddChild(Ui.Label(none, 17, Ui.Dim, true)); }
        var shelf = Profile.Shelf; Shelved("From the game", shelf.Game(), shelf.MoreToFind()); var foes = shelf.Foes(); Shelved("Learned from enemies", foes, foes.Count > 0 ? "" : "Win a fight, and the packages its enemies used are yours too.");
    }

    void Keys()
    {
        _keys.Clear(); var sc = _battle?.Sc ?? Profile.Anywhere; if (!sc.CanEdit) { _keys.AddChild(Ui.Label($"{sc.Title} hands you its packages. From fight 5 on you can bring your own.", 19, Ui.Accent)); return; }
        _keys.AddChild(Ui.Label(sc.Id == Matchup.Id ? $"Keys in {sc.Title.ToLowerInvariant()}" : "Your keys", 19)); var slots = Profile.SlotsFor(sc); for (int i = 0; i < 4; i++) { int k = i; var b = Ui.Btn($"{Game.Keys.Map.Cap("package" + (i + 1))}   {slots[i]?.Name ?? "empty"}", () => PackagePicker.Open(this, $"Package on {Game.Keys.Map.Cap("package" + (k + 1))}", Profile.Stays(sc, k), slots[k], p => { Profile.SetSlot(sc, k, p); _changed = true; Choose(p ?? _now); Note(); }, _battle?.Sc.Given), 18); if (slots[i] is { } on) { b.Icon = PackageFlag.Icon(on, 24, BattleScreen.SlotTint(i)); b.Alignment = HorizontalAlignment.Left; } b.CustomMinimumSize = new(236, 0); b.TooltipText = $"This key is for {HomeKeys.For[k]}. {Profile.Stays(sc, k)}"; _keys.AddChild(b.Fitted()); }
        _keys.AddChild(_note = Ui.Label("", 18, Ui.Accent, true).Fill()); Note();
    }
    void Note() { _go.SetMeta("says", Says); _go.QueueRedraw(); if (_battle is not { Sc.CanEdit: true }) return; _note.Text = !_changed ? "" : !_battle.Started ? "Ready when you close this." : _battle.AgainSays == null ? "Takes effect when you start the fight over." : "Takes effect from the next round."; }

    /// <summary>The run being made for the picture ends before the page, or the game, is gone.</summary>
    public override void _ExitTree() { try { _job?.Wait(2000); } catch (AggregateException) { } }
    void Shut() { PageTurn.Keep(); _all?.Stop(); _every.Stop(); _this?.Stop(); _open = null; GetTree().Paused = _was; Profile.Save(); if (_battle is { Started: false } b && _changed && IsInstanceValid(b)) b.Afresh(); Lab?.Reread(); (Main.I.Current as RivalScreen)?.Reread(); QueueFree(); }
    public override void _Input(InputEvent e)
    {
        if (Modal.Top != null || TuningPanel.Showing || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        // As in the field guide: that and the controls take its place instead of opening behind it, and tuning opens on top.
        if (k.Keycode is Key.F1 or Key.F9) { Shut(); return; } if (k.Keycode is not (Key.F10 or Key.F4 or Key.Escape)) return; GetViewport().SetInputAsHandled(); if (k.Keycode == Key.F10) TuningPanel.Toggle(); else Shut();
    }
}
