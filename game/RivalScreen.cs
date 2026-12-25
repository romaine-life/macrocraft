using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A match against a rival: choosing one, and what happens between rounds.</summary>
public partial class RivalScreen : Control
{
    // The match outlives this screen, because fights and the lab come in between.
    static RivalMatch? _m; static Task<RivalThought>? _work; static CancellationTokenSource? _stop; static volatile string _doing = ""; static LabFight? _practice; static string _line = "", _note = ""; static bool _told;
    public static bool Thinking => _work != null; public static bool Going => _m is { Over: false }; Button? _go; bool _wasThinking; int _dots; double _since; Control? _face; readonly bool _choose;
    /// <summary>How they saw the player when they last looked, and which round they were about to play.</summary>
    static RivalThought? _look; static (RivalMatch? Match, int Round) _lookAt;

    public RivalScreen(bool choose = false) { _choose = choose; Load(); }
    /// <summary>Picks up the match from the save file. A round that was running when the game was closed is over, and it went to them.</summary>
    static void Load()
    {
        if (_m != null) return; _m = RivalMatch.FromJson(Profile.I.Rival); if (_m is not { Over: false } m) return;
        if (!m.Running) { if (m.Played > 0) _line = m.Thought is { YourWay: true } ? m.Person.YourWay : m.Thought is { Bored: true } ? m.Person.Dull[0] : About(m.Rounds[^1].Winner, false); return; }
        string note = $"The game was closed during round {m.Played + 1}, so {m.Person.Name} takes that one."; m.Finish(1, new()); After(1, false); _note = note;
    }
    /// <summary>Called as a round starts.</summary>
    public static void Running() { if (_m is not { Over: false } m) return; m.Running = true; Save(); }
    /// <summary>For scripted runs: a new match, or one with some rounds already shared out between the two sides.</summary>
    public static RivalScreen Begin(string who, int played = 0) { New(who); for (int i = 0; i < played; i++) _m!.Finish(i % 2, new()); if (played > 0) _m!.Pondering = false; Defaults(); Save(); return new(); }
    static void New(string who) { Rest(); _practice = null; _told = false; _m = RivalMatch.Start(who, Random.Shared.Next(1, 1000000), Profile.Tuning); _line = _note = ""; Defaults(); Save(); }
    static void Save() { Profile.I.Rival = _m == null || _m.Over ? "" : _m.ToJson(); Profile.Save(); }
    /// <summary>Drops everything that is not in the save file, as closing the game would.</summary>
    public static void Forget() { Rest(); _practice = null; _m = null; _line = _note = ""; }

    // ------------------------------------------------------------------ their thinking

    /// <summary>Sets them thinking about the last round, if they still have to.</summary>
    static void Ponder()
    {
        if (_work != null || _m is not { Pondering: true } m) return; var mind = new RivalMind(m, Profile.Tuning.Clone()); _doing = ""; var stop = (_stop = new()).Token;
        _work = Task.Factory.StartNew(() => mind.Think(x => _doing = x, stop), stop, TaskCreationOptions.LongRunning, TaskScheduler.Default); Main.I.AddChild(new Keeper());
    }
    /// <summary>Calls the thinking off and waits until it has stopped. The match still knows that a thought is owed, so coming back starts it again.</summary>
    static void Rest() { if (_work is { } w) { _stop!.Cancel(); try { w.Wait(2000); } catch (AggregateException) { } } _work = null; }

    /// <summary>Watches over the thinking: it goes on only while the match is on screen, and never outlives the game.</summary>
    sealed partial class Keeper : Node
    {
        readonly Task? _mine = _work; public override void _ExitTree() { if (_mine == _work) Rest(); }
        public override void _Process(double dt) { if (_mine != _work) QueueFree(); else if (Main.I.Current is not (RivalScreen or RivalBattle)) { Rest(); QueueFree(); } }
    }

    /// <summary>Takes in a finished thought. Called from whichever screen is showing.</summary>
    public static void Collect()
    {
        if (_work is not { IsCompleted: true } w) return; _work = null; if (_m == null || w.IsCanceled) return;
        if (w.IsFaulted) { GD.PushError(w.Exception!.ToString()); _m.Pondering = false; Save(); return; }
        var t = w.Result; _look = t; _lookAt = (_m, _m.Played); if (t.Warm) { } else if (t.Changes.Count == 0) { if (!t.Bored && !t.Content) _line = _m.Person.Stuck[0]; } else if (t.Bored) _line = _m.Person.Dull[0]; else if (t.YourWay) _line = _m.Person.YourWay; _m.Take(t); Save();
    }

    // ------------------------------------------------------------------ the fight

    /// <summary>The round to play now. A round that is already on the score sheet leads back to the match instead.</summary>
    public static Node Battle(Scenario s) { if (Thinking || Next is not { } next || next.Varied != s.Varied) return new RivalScreen(); Defaults(); return new RivalBattle(next); }
    /// <summary>One more round for them and the match is lost.</summary>
    public static bool MatchPoint => _m is { Over: false } m && m.Them == m.Goal - 1;
    /// <summary>The round that comes next in the match that is going on.</summary>
    public static Scenario? Next => _m is { Over: false } m ? m.Scenario() : null;

    /// <summary>Who stands across the table in the next round, and what they say there.</summary>
    public static string Who => _m!.Who; public static string Greeting => TableTalk.Before(_m!, _line); public static string Round => $"{_m!.Seed} {_m.Played}";

    /// <summary>The package a kind of unit starts the round with.</summary>
    public static Package? Chosen(UnitKind k) => _m!.Yours.TryGetValue(k, out var n) && n != "" ? Profile.Available(_m.Scenario()).Find(p => p.Name == n) : null;
    /// <summary>Everybody's package has to be there still, and on a key. A squad whose package has been thrown away gets the one everybody starts with.</summary>
    static void Defaults()
    {
        foreach (var (k, _) in _m!.StageAt(_m.Played).Army) if (!_m.Yours.TryGetValue(k, out var n) || n != "") Choose(k, Chosen(k) ?? Profile.Yours(RivalMatch.First(k), _m.Scenario()));
    }
    /// <summary>What the squads go on with: the packages they had in a round, or whatever has taken their places on the keys since, which is usually the player's own edited copy.</summary>
    static void Keep(RivalBattle b, IEnumerable<(UnitKind Kind, Package? P)> had)
    {
        var d = Profile.Keyed(b.Sc); Package?[] keys = [.. d.Keys, .. d.Spare]; foreach (var (k, p) in had.ToList()) _m!.Yours[k] = p == null ? "" : LastTry.Find(new(b.PlaceOf(p), p.Name), keys)?.Name ?? p.Name;
    }
    /// <summary>A round was left before it began. The squads keep what they were given there.</summary>
    public static void Briefed(RivalBattle b)
    {
        if (Next?.Varied != b.Sc.Varied) return; Keep(b, b.World.StartGroups.Values.Select(g => g.Select(id => b.World.GetAny(id)!).ToList()).Select(us => (us[0].Kind, us.GroupBy(u => u.Package).MaxBy(x => x.Count())!.Key))); Defaults(); Save();
    }
    static void Choose(UnitKind k, Package? p) => _m!.Yours[k] = p?.Name ?? "";
    /// <summary>What these rounds are called wherever something is kept for a fight.</summary>
    public const string Place = "rival";
    /// <summary>What the squads start the round with, so that all of it can be on a key or a click away. It changes the player's keys for these rounds only.</summary>
    public static IEnumerable<Package> Starting() => _m == null ? [] : _m.StageAt(_m.Played).Army.Select(a => Chosen(a.Kind)).OfType<Package>().ToList();
    /// <summary>The player changed one of the game's packages and their own copy takes its place, or a package goes by another name now. Whoever was to start with it still does, also in a match that has not been opened yet.</summary>
    public static void Replaced(string old, string now)
    {
        if ((_m ?? RivalMatch.FromJson(Profile.I.Rival)) is not { Over: false } m || !m.Renamed(old, now)) return; Profile.I.Rival = m.ToJson(); Profile.Save();
    }

    public static void Finished(RivalBattle b, int winner)
    {
        // Each squad starts the next round with what it used most in this one.
        var used = new Dictionary<UnitKind, Package?>();
        foreach (var g in b.World.StartGroups.Values) { var kind = b.World.GetAny(g[0])!.Kind; var ids = g.ToHashSet(); var n = new Dictionary<string, (int N, Package? P)>(); foreach (var f in b.Rec.Frames) foreach (var u in f.Units) if (ids.Contains(u.Id)) { string name = u.Package?.Name ?? ""; n[name] = (n.GetValueOrDefault(name).N + 1, u.Package); } if (n.Count > 0) used[kind] = n.MaxBy(x => x.Value.N).Value.P; }
        Keep(b, used.Select(x => (x.Key, x.Value))); bool yours = _m!.Thought?.YourWay == true; _m.Finish(winner, RivalEyes.Habits(b.Rec, 0, b.World.T), used); Profile.I.LostTo.Add(b.Sc.Id); After(winner, yours); Ponder();
    }
    /// <summary>Writes down a match that has just ended, or what they say about the round.</summary>
    static void After(int winner, bool yours)
    {
        _note = ""; var who = _m!.Person;
        if (_m.Over) { bool won = _m.You > _m.Them; var tally = won ? Profile.I.RivalWins : Profile.I.RivalLosses; tally[who.Id] = tally.GetValueOrDefault(who.Id) + 1; Profile.I.RivalPast[who.Id] = new RivalPast(_m.You, _m.Them, _m.Best).ToJson(); _line = won ? who.LostMatch : who.WonMatch; Save(); return; }
        _line = About(winner, yours); Defaults(); Save();
    }
    /// <summary>What they say about a round.</summary>
    static string About(int winner, bool yours)
    {
        var who = _m!.Person; string Pick(string[] l) => l.Length == 0 ? "" : l[(_m.Seed + _m.Played) % l.Length];
        return winner < 0 ? Pick(who.OnLevel) : winner == 1 ? _m.Them == _m.Goal - 1 ? who.OneMore : yours ? who.WonYourWay : Pick(who.OnWin) : _m.You == _m.Goal - 1 ? who.OneLeft : Pick(who.OnLoss);
    }
    public static string Report() => _m == null ? "no match" : $"rival {_m.Who} {_m.You}-{_m.Them} rounds={_m.Played} says='{_m.Thought?.Says}' yours={string.Join(",", _m.Yours)} thinking={Thinking} owed={_m.Pondering}";

    // ------------------------------------------------------------------ building the page

    static VBoxContainer Col(int gap = 10) { var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", gap); return v; }
    /// <summary>A part of the page that scrolls when it is long, with room for the bar beside it.</summary>
    static ScrollContainer Scroll(Control c) { var m = new MarginContainer().Fill(); m.AddThemeConstantOverride("margin_right", 16); return new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(m.With(c)); }
    static HBoxContainer Row(int gap = 12) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", gap); return h; }

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; Collect(); TakeFromLab(); if (Going) { Defaults(); Save(); } Ponder(); Build();
    }
    /// <summary>The packages page was open over this one, and may have changed what the squads start with.</summary>
    public void Reread() { if (_stage == null) return; Defaults(); Save(); Yours(); }
    /// <summary>Whatever the squads ended up with in the lab comes back to the match. One of the rival's own packages comes back as a copy that is yours.</summary>
    static void TakeFromLab()
    {
        if (_practice is not { } f || _m == null) return; _practice = null; for (int i = 0; i < f.Packages.Length; i++) if (f.Scenario.Squads[i] is { Team: 0 } q)
        {
            var p = f.Packages[i]; if (p != null) { var have = Profile.Available(_m.Scenario()); p = have.Find(x => x.Name == p.Name) ?? have.Find(x => All(x) == All(p)) ?? Copy(p, q.Kind); } Choose(q.Kind, p);
        }
        Save();
    }
    static string All(Package p) => string.Join("|", new[] { p.Attack, p.LeftAlone, p.Reflexes }.Select(l => string.Join(";", l.Select(RuleText.Describe)))) + p.AloneWithin;

    // The pages stand on the main menu's twelve columns, with its bar along the top and its console along the bottom.
    static float X(int col) => MenuScreen.Edge + col * (MenuScreen.Cell + MenuScreen.Gap); static float Across(int cols) => cols * (MenuScreen.Cell + MenuScreen.Gap) - MenuScreen.Gap;
    static readonly Rect2 Picture = new(X(4), MenuScreen.Top, Across(5), 512); static readonly Color Soft = new("b4bfc7");
    static Control Plain() => new() { MouseFilter = MouseFilterEnum.Ignore };
    Control Page() { var page = Plain(); AddChild(page); page.SetAnchorsPreset(LayoutPreset.Center); page.OffsetLeft = -MenuScreen.Wide / 2; page.OffsetRight = MenuScreen.Wide / 2; page.OffsetTop = -MenuScreen.Tall / 2; page.OffsetBottom = MenuScreen.Tall / 2; return page; }

    void Build()
    {
        this.Clear(); _go = null; _face = null; _stage = null; _wasThinking = Thinking; if (!_choose && _m is { Over: false }) { Between(); return; }
        if (_choose || _m == null || _told) Cast(); else { _told = true; Verdict(); }
    }

    void Cast()
    {
        // The frame's window is behind the middle card: here it only paints the bar and the room.
        const float low = MenuScreen.Tall - 40; float top = MenuScreen.Top; var page = Page(); page.With(new MenuFrame(new(900, 500, 100, 100), MenuScreen.Bar, MenuScreen.Tall + 40).Full(), MenuParts.Title("Rival").At(MenuScreen.Edge, 0, Across(2), MenuScreen.Bar - 2), Ui.Label("The same army on both sides. They watch how you fight, then rewrite their packages to beat you.", 19, Colors.White).At(X(3), 10), Ui.Label($"Read what they changed, and answer it. First to {Profile.Tuning.RivalGoal:0} rounds.", 18, new("c3ccd3")).At(X(3), 37));
        var tools = Row(2); tools.Alignment = BoxContainer.AlignmentMode.End; page.AddChild(tools.With(MenuParts.Tool("Main menu", "Esc", Main.I.ShowMenu, "", () => false)).At(X(9), 0, Across(3) + 12, MenuScreen.Bar - 2));
        if (_m is { Over: false } m) { page.AddChild(new PanelContainer().With(Row(20).With(new Control { CustomMinimumSize = new(8, 0) }, RivalPicture.Framed(m.Who, new(64, 64), true), Middle(Ui.Label($"Your match against {m.Person.Name} is still going: {Score(m)}.", 23)).Fill(), _go = MenuParts.Go(() => Main.I.Show(new RivalScreen()), 330, 66, () => ("Carry on", "Enter", true, 0)), _plain = Ui.Btn("Carry on", () => Main.I.Show(new RivalScreen()), 23))).At(X(0), top, Across(12), 94)); _plain.CustomMinimumSize = new(330, 66); top += 110; }
        _cards.Clear(); _texts.Clear(); _carry = _go; for (int i = 0; i < Rivals.All.Length; i++) page.AddChild(Card(Rivals.All[i]).At(X(i * 4), top, Across(4), low - top)); Mark(_carry == null ? 0 : -1);
        var keys = Ui.Label("Left and Right pick a rival   ·   Enter plays   ·   Esc goes back to the main menu", 17, MenuParts.Shut); keys.HorizontalAlignment = HorizontalAlignment.Center; page.AddChild(keys.At(X(0), low + 6, Across(12), 26));
    }
    readonly List<(PanelContainer Box, Button Go, Button Play)> _cards = new(); readonly List<Control> _texts = new(); Button? _carry, _plain; int _mark;
    /// <summary>Moves the mark that the Enter key follows: onto one of the rivals, or with -1 onto the match that is still going.</summary>
    void Mark(int i)
    {
        if (_cards.Count == 0) return; _mark = Math.Clamp(i, _carry == null ? 0 : -1, _cards.Count - 1); _go = _mark < 0 ? _carry : _cards[_mark].Go; if (_carry != null) { _carry.Visible = _mark < 0; _plain!.Visible = _mark >= 0; }
        for (int j = 0; j < _cards.Count; j++) { bool on = j == _mark; _cards[j].Box.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 1, 6, on ? Ui.Accent : Ui.Line, on ? 2 : 1)); _cards[j].Go.Visible = on; _cards[j].Play.Visible = !on; }
    }
    /// <summary>Their picture with the name on it, how they fight, what both sides bring, and the package they trust most. The picture takes whatever height is left.</summary>
    Control Card(RivalPerson who)
    {
        var card = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; card.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 1, 6, Ui.Line)); var all = Col(0); card.AddChild(all);
        var photo = Captioned(who.Id, Col(-4).With(Ui.Label(who.Name, 44), Ui.Label(who.Title, 20, RivalPicture.Tint(who.Id).Lightened(.2f)))); photo.SizeFlagsVertical = SizeFlags.ExpandFill; all.AddChild(photo);
        var pad = new MarginContainer(); foreach (var side in new[] { "left", "right", "bottom" }) pad.AddThemeConstantOverride("margin_" + side, 18); pad.AddThemeConstantOverride("margin_top", 14); all.AddChild(pad); var v = Col(10); pad.AddChild(v);
        int won = Profile.I.RivalWins.GetValueOrDefault(who.Id), lost = Profile.I.RivalLosses.GetValueOrDefault(who.Id); var past = RivalPast.FromJson(Profile.I.RivalPast.GetValueOrDefault(who.Id, "")); var play = Ui.Btn($"Play {who.Name}", () => Ask(who), 23); play.CustomMinimumSize = new(0, 54);
        // The marked one has the amber button. The two are never seen together.
        var go = MenuParts.Go(() => Ask(who), 0, 54, () => ($"Play {who.Name}", "Enter", true, 0), 26); go.SetMeta("says", $"Play {who.Name}"); go.Visible = false; _cards.Add((card, go, play)); _texts.Add(pad);
        v.With(Ui.Label(who.About, 19, null, true), Ui.Label(who.Tell, 19, Ui.Dim, true), Coming(who), Trusted(who, past));
        v.With(Ui.Label(won + lost == 0 ? "You haven't played them yet." : $"Matches: you won {won}, they won {lost}.{(past == null ? "" : $" The last one ended {past.You} to {past.Them}.")}", 17, Ui.Dim), go, play); return card;
    }
    /// <summary>Their picture with words over its darkened lower edge.</summary>
    static Control Captioned(string who, VBoxContainer words)
    {
        var photo = RivalPicture.Framed(who, new(0, 220), false, .6f); words.Alignment = BoxContainer.AlignmentMode.End; words.MouseFilter = MouseFilterEnum.Ignore; var over = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; foreach (var side in new[] { "left", "right" }) over.AddThemeConstantOverride("margin_" + side, 18); over.AddThemeConstantOverride("margin_bottom", 14); over.AddChild(words); photo.AddChild(over); return photo;
    }
    static Control Coming(RivalPerson who)
    {
        var v = Col(2); v.CustomMinimumSize = new(0, 196); v.AddChild(Skin.Cap("Both sides bring")); var faces = Row(8); foreach (var k in who.Stages.SelectMany(s => s.Army).Select(a => a.Kind).Distinct()) faces.AddChild(Ui.Portrait(k, 0, 56).Also(p => p.TooltipText = RivalWords.Cap(RuleText.TypeNames(k)))); v.With(faces, Gap(4)); for (int i = 0; i < who.Stages.Length; i++) v.AddChild(Ui.Label(i == 0 ? $"{RivalWords.Army(who.Stages[0])}." : $"From round {i * (int)Profile.Tuning.RivalStage + 1}{(who.Stages[i].News.Contains("in place of") ? ":" : " also")} {who.Stages[i].News}.", 17, Ui.Dim, true)); return v;
    }
    /// <summary>What they start from until you have played them, and after that whatever beat you most often last time.</summary>
    static Control Trusted(RivalPerson who, RivalPast? past)
    {
        const int most = 4; var p = past?.Best?.Package ?? who.Opening(who.Main); var v = Col(2); v.CustomMinimumSize = new(0, 164); v.AddChild(Skin.Cap("The package they trust most")); v.AddChild(Ui.Label(past?.Best is { } b ? $"{p.Name}. They took {b.Won} {(b.Won == 1 ? "round" : "rounds")} off you last time." : $"{p.Name}, or close to it. They warm up first.", 17, Ui.Dim, true));
        var rules = p.Attack.Concat(p.Reflexes).ToList(); int show = rules.Count > most ? most - 1 : rules.Count; for (int i = 0; i < show; i++) v.AddChild(Ui.Label(Line(RuleText.Describe(rules[i]), i + 1, p.Attack.Count, p.Reflexes.Contains(rules[i])), 17, Ui.Text.Darkened(.08f), true)); if (show < rules.Count) v.AddChild(Ui.Label($"and {rules.Count - show} more rules", 17, Ui.Quiet)); return v;
    }
    /// <summary>A rule as the pages show it: numbered in the order they are tried, with reflexes set apart.</summary>
    static string Line(string text, int n, int of, bool reflex) => reflex ? Reflex(text) : $"{n}.  {(n == 1 ? First(text, of) : text)}";
    static string Reflex(string text) => "Reflex: " + char.ToLowerInvariant(text[0]) + text[1..];
    /// <summary>The first rule has nothing before it to be otherwise to.</summary>
    static string First(string text, int of) => !text.StartsWith("Otherwise, ") ? text : of == 1 ? "Always " + text[11..] : RivalWords.Cap(text[11..]);
    static void Start(RivalPerson who) { New(who.Id); Main.I.Show(new RivalScreen()); }
    void Ask(RivalPerson who)
    {
        if (_m is not { Over: false, Played: > 0 } m) { Start(who); return; }
        Modal.Ask(this, "Start a new match?", $"The match against {m.Person.Name} ({Score(m)}) will be dropped.", $"Play {who.Name}", "Keep the old one", () => Start(who));
    }
    /// <summary>Straight into a match against one of them. A match with them that is still going is carried on, and dropping one with somebody else is asked about first.</summary>
    public static void Meet(string who)
    {
        Load(); if (_m is { Over: false } m && m.Who == who) { Main.I.Show(new RivalScreen()); return; }
        if (_m is not { Over: false, Played: > 0 }) { Start(Rivals.Get(who)); return; } var ask = new RivalScreen(true); Main.I.Show(ask); ask.Ask(Rivals.Get(who));
    }
    static string Score(RivalMatch m) => m.You == m.Them ? $"{m.You} {(m.You == 1 ? "round" : "rounds")} each" : $"{Math.Max(m.You, m.Them)} to {Math.Min(m.You, m.Them)} {(m.You > m.Them ? "to you" : "to them")}";
    static Label Middle(Label l) { l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.ExpandFill; return l; }

    // ------------------------------------------------------------------ between two rounds

    RivalStage? _stage; Control _strip = null!; PanelContainer _left = null!, _right = null!; Label _caption = null!, _more = null!; MenuScore _score = null!; RivalThought? _shown; string _keys = ""; Task<RivalThought>? _study; CancellationTokenSource? _enough;

    void Between()
    {
        var m = _m!; TableGuest.Expect(m.Who); var p = Picture; _shown = null; _stage = new() { Middle = p.GetCenter() - new Vector2(0, 16) - new Vector2(MenuScreen.Wide, MenuScreen.Tall) / 2 }; AddChild(_stage); var page = Page(); float below = p.End.Y + 14; Control Edge(Color c) => new ColorRect { Color = c, MouseFilter = MouseFilterEnum.Ignore };
        page.With(new MenuCover(_stage) { Fight = m.Scenario() }.At(p.Position.X, p.Position.Y, p.Size.X, p.Size.Y), new MenuFrame(p, MenuScreen.Bar, MenuScreen.Base).Full()); Bar(page, m.Scenario().Title, m);
        page.With((_left = new()).At(X(0), MenuScreen.Top, Across(4), MenuScreen.BodyTall), (_right = new()).At(X(9), MenuScreen.Top, Across(3), MenuScreen.BodyTall), Edge(Ui.Theirs).At(X(0), MenuScreen.Top, Across(4), 3), Edge(Ui.Mine).At(X(9), MenuScreen.Top, Across(3), 3), new LineUp(m.Scenario()).At(p.Position.X, below, p.Size.X, MenuScreen.Base - 16 - below), _strip = Plain());
        page.With((_caption = Ui.Label("", 18)).At(p.Position.X + 24, p.End.Y - 70, p.Size.X - 48, 26), (_more = Ui.Label("", 17, Soft)).At(p.Position.X + 24, p.End.Y - 43, p.Size.X - 48, 26), (_score = new(_stage)).At(p.Position.X, p.Position.Y + 8, p.Size.X, 36)); Fill();
    }
    /// <summary>Everything that changes when they have made up their mind.</summary>
    void Fill() { Theirs(); Yours(); Race(); Show(); }

    /// <summary>The bar along the top: which round it is, the score, and the ways out.</summary>
    static void Bar(Control page, string title, RivalMatch m)
    {
        page.AddChild(Middle(Ui.Label(title, 32)).At(MenuScreen.Edge, 0, Across(4), MenuScreen.Bar - 2)); var row = Row(16); row.Alignment = BoxContainer.AlignmentMode.Center;
        page.AddChild(row.With(Middle(Ui.Label("You", 20, Ui.Mine.Lightened(.35f))), new Pips(m.You, m.Goal, Ui.Mine, false), Middle(Ui.Label($"{m.You} : {m.Them}", 32)), new Pips(m.Them, m.Goal, Ui.Theirs, true), Middle(Ui.Label(m.Person.Name, 20, Ui.Theirs.Lightened(.3f)))).At(Picture.Position.X, 0, Picture.Size.X, MenuScreen.Bar - 2));
        var tools = Row(2); tools.Alignment = BoxContainer.AlignmentMode.End; foreach (var (name, key, go) in new (string, string, Action)[] { ("Rivals", "", () => Main.I.Show(new RivalScreen(true))), ("Packages", "F4", PackagesScreen.Toggle), ("Main menu", "Esc", Main.I.ShowMenu) }) tools.AddChild(MenuParts.Tool(name, key, go, "", () => false)); page.AddChild(tools.At(X(9), 0, Across(3) + 12, MenuScreen.Bar - 2));
    }
    static VBoxContainer Inside(PanelContainer p, int gap = 10) { p.Clear(); var pad = new MarginContainer(); foreach (var m in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + m, 14); pad.AddThemeConstantOverride("margin_top", 10); pad.AddThemeConstantOverride("margin_bottom", 12); p.AddChild(pad); var v = Col(gap); pad.AddChild(v); return v; }
    static int Last(RivalMatch m) => m.Rounds.Count == 0 ? -1 : m.Rounds[^1].Winner;
    /// <summary>The way they see the player now, if they have looked since the last round.</summary>
    static RivalThought? Look => _m!.Thought is { Copy.Count: > 0 } t ? t : _lookAt == (_m, _m.Played) ? _look : null;

    /// <summary>Starts the picture: their packages against the player as they see them. After a round they won there was nothing to think about, so they take that look now.</summary>
    void Show()
    {
        if (_stage == null || Thinking) return; var m = _m!; if (Look is { } t) { if (_shown != t) { _shown = t; _stage.Practise(m, t); } return; }
        if (_study != null) return; var mind = new RivalMind(m, Profile.Tuning.Clone()); var stop = (_enough = new()).Token; _study = Task.Factory.StartNew(() => mind.Study(stop), stop, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
    public override void _ExitTree() { if (_study is not { } w) return; _enough!.Cancel(); try { w.Wait(2000); } catch (AggregateException) { } _study = null; }

    /// <summary>Their side: who they are, what they changed and why, and every package they will bring.</summary>
    void Theirs()
    {
        var m = _m!; var who = m.Person; var v = Inside(_left);
        if (m.Played == 0)
        {
            _face = Captioned(who.Id, Col(0).With(Ui.Label($"\"{CastBadge.Hello(who)}\"", 24, null, true))); _face.SizeFlagsVertical = SizeFlags.ExpandFill; v.With(_face, Ui.Label(who.Title, 28, RivalPicture.Tint(who.Id).Lightened(.2f)), Ui.Label(who.About, 19, null, true), new Hairline(Ui.Line), MenuParts.Small("How this works", Ui.Accent));
            foreach (var s in new[] { "Whoever loses a round changes something. Leaving a round, or closing the game during one, hands it to them.", "They learn only from what your units did where they could be seen. They never read your packages.", "You are told what they changed before you have to fight it.", "They can be wrong about you. Making them wrong is a fine way to win." }) v.AddChild(Ui.Label(s, 18, Soft, true)); return;
        }
        v.AddChild(Row(16).With(_face = RivalPicture.Framed(who.Id, new(128, 128), true), Middle(Ui.Label(_line == "" ? "" : $"\"{_line}\"", 23, null, true)).Fill())); var t = m.Thought; string head = "Nothing has changed", says, more = "";
        if (Thinking) (head, says) = ($"{who.Name} is thinking", Last(m) != 1 ? "They didn't win that one, so they are looking for something better. Until they find it, these are the packages you just fought." : m.NewAt(m.Played).Length > 0 ? "They won that round. Now they are trying out the units that come next." : "They won that round, but they are up to something.");
        else if (t == null) says = Last(m) == 1 ? $"{who.Name} won that round, so their packages are exactly what you just fought." : $"{who.Name} kept everything as it was.";
        else if (t.Changes.Count == 0) says = t.Bored ? $"{who.Name} is happy with what they have." : t.Content ? $"{who.Name} thinks what they have is right for the new armies." : $"{who.Name} tried {t.Ideas} ideas against what they've seen of you. None of them helped.";
        else { head = "What they changed"; says = t.Says; more = $"In practice they won {Count(t.With)} rounds of {t.Of} with it, and {Count(t.Without)} without it."; if (t.YourWay) { var whose = t.Changes.Select(c => (c.Kind, One: m.StageAt(m.Played).Army.Any(a => a.Kind == c.Kind && a.Count == 1))).ToList(); says = $"Nothing of their own helped, so their {RivalWords.List(whose.Select(x => RivalWords.Name(x.Kind, x.One)).ToList())} now {(whose.Count == 1 && whose[0].One ? "copies" : "copy")} yours."; more = $"They tried {t.Ideas} ideas first. This is how they think you fight, and it won {Count(t.With)} practice rounds of {t.Of}, against {Count(t.Without)} for what they had."; } else if (t.Bored) more = "It's a gamble. " + more; else if (t.Gamble) more = $"Nothing they tried made a real difference, so this is a gamble. {more}"; }
        v.With(MenuParts.Small(head, Thinking || t is { Changes.Count: > 0 } ? Ui.Accent : MenuParts.Steel, 17), Ui.Label(says, t is { Changes.Count: > 0 } ? 23 : 20, null, true)); if (more != "") v.AddChild(Ui.Label(more, 18, Soft, true)); if (!Thinking && t is { Changes.Count: > 0 } && Tested(t) is { Length: > 0 } tested) v.AddChild(Ui.Label(tested, 19, null, true)); v.AddChild(new Hairline(Ui.Line));
        // What they think of you comes first, then every package they will bring, the changed ones in front. Once they fight your way, the package says best what they think, so it goes first.
        // What a new kind of unit does is found out by meeting it.
        var list = Col(12); v.AddChild(Scroll(list)); bool edited = !Thinking && t is { Changes.Count: > 0 }, yours = edited && t!.YourWay; var think = Col(2);
        if (!Thinking && Look is { Beliefs.Count: > 0 } look) { think.AddChild(MenuParts.Small("What they think you do", MenuParts.Steel, 17)); if (look.Same > 0) think.AddChild(Ui.Label(look.Same == 1 ? "You fought just like the round before. The longer you do, the surer they are of you." : $"You have fought the same way for {look.Same + 1} rounds now, so they are quite sure of you.", 18, null, true)); foreach (var b in look.Beliefs) think.AddChild(Ui.Label(b, 18, Soft, true)); }
        if (Hoped(m) is { Length: > 0 } hoped) think.AddChild(Ui.Label(hoped, 18, Soft, true)); bool any = think.GetChildCount() > 0; if (!any) think.Free(); else if (!yours) list.With(think, new Hairline(Ui.Line)); foreach (var (k, n) in m.StageAt(m.Played).Army.OrderBy(a => t?.Changes.Any(c => c.Kind == a.Kind) != true))
            if (m.StageAt(m.Played - 1).Army.Any(a => a.Kind == k)) { var edit = t?.Changes.Find(c => c.Kind == k)?.Package; list.AddChild(Rules(k, n == 1, edit, null, edited && edit == null, t?.Changes.Find(c => c.Kind == k)?.Was)); } else list.AddChild(Row(10).With(Ui.Portrait(k, 1, 40), Middle(Ui.Label($"Their {RivalWords.Name(k, n == 1)} {(n == 1 ? "is" : "are")} new. You can read what they do once you've met them. Until then the lab only has a guess.", 18, Soft, true)).Fill()));
        if (any && yours) list.With(new Hairline(Ui.Line), think);
    }
    /// <summary>What came of trying their change against you with one habit turned round. It says in plain numbers what would answer it.</summary>
    static string Tested(RivalThought t) => t.If != "" ? $"If {t.If}, it would win {Count(t.IfWon)} rounds of {t.Of}, not {Count(t.With)}." : t.IfWon >= t.Of * .5f ? $"Dropping one habit won't beat it. Whichever they left out, it still won at least {Count(t.IfWon)} rounds of {t.Of}." : "";
    /// <summary>What they had counted on in the last round, and whether it came true.</summary>
    static string Hoped(RivalMatch m)
    {
        if (m.Played == 0 || m.Rounds[^1] is not { Hoped: >= 0 } r) return "";
        return $"Last round they counted on {Count(r.Hoped * RivalMind.Checks / 100)} wins of {RivalMind.Checks}, and {(r.Winner == 1 ? "won" : r.Winner == 0 ? "lost" : "it ended level")}.{(r.Winner == 0 && r.Hoped >= 75 ? " Something they believe about you may be wrong." : "")}";
    }

    /// <summary>Your side: what each squad starts with, the ways to change it, and the way in.</summary>
    void Yours()
    {
        var m = _m!; var who = m.Person; int last = Last(m); var v = Inside(_right); var t = m.Thought; _keys = Named();
        var (state, tint) = m.Played == 0 ? ("First round", Ui.Accent) : last == 1 ? ("You lost that one", Ui.Bad) : last == 0 ? ("You won that one", Ui.Good) : ("That one was level", Ui.Dim); string title = m.Played == 0 ? "Get ready" : last == 1 ? "Your move" : Thinking ? "Their move" : t is { Changes.Count: > 0 } ? "They answered" : t is { Content: true } ? "No change" : "No answer";
        string hint = m.Played == 0 ? "You have your hands and your packages. They only have packages, and nobody clicks for them." : _note != "" ? _note + " It's your turn to change something." : last == 1 ? "It's your turn to change something. Read their packages, try an answer in the lab, or play it differently by hand." : Thinking ? "You didn't let them win, so they have to come up with something." : t is { YourWay: true } ? "It's your idea against your idea now. Find what beats it in the lab, or win it with your hands." : t is { Changes.Count: > 0 } ? "Read what they changed, and see if what you did still works." : t is { Content: true } ? "They kept their packages as they are, because the armies change now." : "They found nothing better, so what worked once may well work again.";
        v.With(Row().With(MenuParts.Small(state, tint).Fill(), Ui.Label($"First to {m.Goal}", 17, Ui.Dim)), Ui.Label(title, 42), Ui.Label(hint, 19, null, true), new Hairline(Ui.Line), MenuParts.Small("Your squads start with", MenuParts.Steel));
        static string Who((UnitKind Kind, int Count) a) => $"{a.Count} {RivalWords.Name(a.Kind, a.Count == 1)}"; var army = m.StageAt(m.Played).Army; float wide = army.Max(a => MenuParts.Width(ThemeDB.FallbackFont, Who(a), 18)) + 2;
        var squads = Col(12); foreach (var (k, n) in army)
        {
            var name = Middle(Ui.Label(Who((k, n)), 18)); name.CustomMinimumSize = new(wide, 0); var b = Ui.Btn(Chosen(k)?.Name ?? "No package", () => PackagePicker.Open(this, $"Package for your {RivalWords.Name(k, n == 1)}", $"They start the round with it. You can still swap with {MenuText.List(Enumerable.Range(1, 4).Select(i => Game.Keys.Map.Cap("package" + i)).ToList())}.", Chosen(k), p => { Choose(k, p); Save(); Yours(); }, _m!.Scenario().Given), 18, "Choose another package").Fitted().Fill(); b.Icon = PackageFlag.Icon(Chosen(k), 24); b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new(0, 44); var one = Col(3).With(Row(10).With(Ui.Portrait(k, 0, 44), name, b)); squads.AddChild(one);
            // Your rules stand here to be read against theirs.
            if (Chosen(k) is { } p) foreach (var (rule, i) in p.Attack.Concat(p.Reflexes).Select((r, i) => (r, i))) one.AddChild(Ui.Label(Line(RuleText.Describe(rule), i + 1, p.Attack.Count, i >= p.Attack.Count), 17, Soft, true)); else one.AddChild(Ui.Label("They only do what you tell them.", 17, Soft, true));
        }
        v.AddChild(Scroll(squads));
        var ways = Row(10).With(Ui.Btn("Packages (F4)", PackagesScreen.Toggle, 18, "Every rule of your own packages.").Fill()); if (m.Played > 0) ways.AddChild(Ui.Btn("Practise in the lab", Practise, 18, Thinking ? "As soon as they have made up their mind." : "Your packages against theirs, a hundred times over.").Fill().Also(b => b.Disabled = Thinking)); v.AddChild(ways);
        if (m.Coming is { } next) v.AddChild(Ui.Label($"After this round both sides get {next.News}.", 18, Ui.Accent, true));
        _go = MenuParts.Go(() => { if (!Thinking) Main.I.Fight(_m!.Scenario()); }, 0, 86, () => Thinking ? ($"{who.Name} is {(_m!.Played == 0 ? "getting ready" : "thinking")}", Doing, false, 0) : ($"Fight round {_m!.Played + 1}", "Enter", true, 0)); _go.Disabled = Thinking; v.AddChild(_go);
    }
    static string Doing => _doing == "" ? "Watching the round again" : RivalWords.Cap(_doing);
    /// <summary>The names on the package buttons, to notice when one has been renamed or thrown away.</summary>
    static string Named() => string.Join("|", _m!.StageAt(_m.Played).Army.Select(a => Chosen(a.Kind)?.Name));

    /// <summary>The match along the bottom: who took each round and what came of it, this round, and what is still to come.</summary>
    void Race()
    {
        const int show = 6; var m = _m!; _strip.Clear(); int first = Math.Max(0, m.Played + 2 - show); var head = Ui.Label("The match so far", 17, Soft); _strip.AddChild(head.At(X(0), MenuScreen.Base + 14)); float left = head.GetCombinedMinimumSize().X + 14; _strip.AddChild(new Hairline(Ui.Line).At(X(0) + left, MenuScreen.Base + 27, Across(12) - left, 2));
        for (int i = 0; i < show; i++) _strip.AddChild(Tile(m, first + i).At(X(i * 2), MenuScreen.Base + 48, Across(2), 154));
        var keys = Ui.Label("Enter starts the round   ·   F4 edits your packages   ·   Esc goes back to the main menu, and the match is kept", 17, MenuParts.Shut); keys.HorizontalAlignment = HorizontalAlignment.Center; _strip.AddChild(keys.At(X(0), MenuScreen.Tall - 38, Across(12), 26));
    }
    static Control Tile(RivalMatch m, int i)
    {
        bool past = i < m.Played, now = i == m.Played; int won = past ? m.Rounds[i].Winner : -2; var tint = won == 0 ? Ui.Mine : won == 1 ? Ui.Theirs : now ? Ui.Accent : Ui.Line; var box = new PanelContainer { ClipContents = true, MouseFilter = MouseFilterEnum.Pass }; var look = Ui.Box(now ? Ui.Lit : past ? Ui.Panel : new Color(Ui.Panel, .5f), 0, 2, now ? Ui.Accent : Ui.Line); look.ContentMarginLeft = look.ContentMarginRight = 12; look.ContentMarginTop = 9; look.BorderWidthTop = past || now ? 4 : 1; look.BorderColor = past || now ? tint : Ui.Line; box.AddThemeStyleboxOverride("panel", look);
        var v = Col(3); box.AddChild(v); v.AddChild(Row().With(Ui.Label($"Round {i + 1}", 17, past || now ? Ui.Text : Ui.Quiet).Fill(), Ui.Label(won == 0 ? "You" : won == 1 ? m.Person.Name : past ? "Level" : now ? "Now" : "", 17, won == 0 ? Ui.Mine.Lightened(.35f) : won == 1 ? Ui.Theirs.Lightened(.3f) : now ? Ui.Accent : Ui.Dim)));
        var said = new List<(string S, Color C)>(); if (past) { var r = m.Rounds[i]; if (r.Change != "") said.Add((r.Change, Ui.Theirs.Lightened(.55f))); if (r.Yours != "") said.Add((r.Yours, Ui.Mine.Lightened(.5f))); if (said.Count == 0 && (i + 1 < m.Played || won == 1)) said.Add((i + 1 < m.Played ? "Nobody changed anything." : "Your move.", Ui.Dim)); }
        else if (now) said.Add(($"{RivalWords.Cap(RivalWords.Army(m.StageAt(i)))} on both sides.", Ui.Text)); else if (m.StageAt(i) != m.StageAt(i - 1)) said.Add(($"Both sides also get {m.StageAt(i).News}.", Ui.Dim));
        foreach (var (s, c) in said) { var l = Ui.Label(s, 16, c, true); l.AddThemeConstantOverride("line_spacing", -1); l.MaxLinesVisible = said.Count > 1 ? 2 : 5; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis; l.SizeFlagsVertical = SizeFlags.ExpandFill; v.AddChild(l); } box.TooltipText = string.Join("\n", said.Select(x => x.S)); return box;
    }

    /// <summary>Practice rounds, in whole numbers: a level one counts as half.</summary>
    static string Count(float n) => $"{MathF.Floor(n + .5f):0}";
    static Control Gap(int h) => new Control { CustomMinimumSize = new(0, h) };
    /// <summary>Unchanged packages the player has unfolded.</summary>
    static readonly HashSet<UnitKind> _open = new();
    /// <summary>One of their packages in full, with the edit where it sits: rules are tried from the top.</summary>
    /// <param name="fold">Only the heading, with a button that shows the rules.</param>
    static Control Rules(UnitKind k, bool one, List<RivalLine>? edit, Package? other = null, bool fold = false, Package? was = null)
    {
        var p = other ?? _m!.Theirs[k]; var v = Col(2); var keep = Ui.Btn("Keep a copy", () => { }, 16, "Puts this package among yours, to use or change."); keep.Pressed += () => { Copy(p, k); keep.Text = "Kept"; keep.Disabled = true; };
        var head = Row(10).With(Ui.Portrait(k, 1, 40), Middle(Ui.Label($"Their {RivalWords.Name(k, one)}{(fold ? ", as before" : "")}", 20, null, true)).Fill(), Flags(was, p)); v.AddChild(head); var body = Col(2); v.AddChild(body);
        if (fold) { body.Visible = _open.Contains(k); var show = Ui.Btn(body.Visible ? "Hide rules" : "Show rules", () => { }, 16); show.Pressed += () => { body.Visible = !body.Visible; show.Text = body.Visible ? "Hide rules" : "Show rules"; if (body.Visible) _open.Add(k); else _open.Remove(k); }; head.AddChild(show); } else head.AddChild(keep); int n = 0; var lines = edit ?? RivalWords.Merge(p, p).Select(x => new RivalLine(0, RuleText.Describe(x.Rule), p.Reflexes.Contains(x.Rule))).ToList();
        foreach (var l in lines)
        {
            var tint = l.Mark > 0 ? Ui.Good : Ui.Bad; var box = new PanelContainer(); var look = Ui.Box(l.Mark == 0 ? Colors.Transparent : tint.Darkened(.78f), 3, 0, tint, 0); if (l.Mark != 0) look.BorderWidthLeft = 4; box.AddThemeStyleboxOverride("panel", look);
            var no = Ui.Label(l.Mark < 0 || l.Reflex ? "" : $"{++n}.", 18, Ui.Dim); no.CustomMinimumSize = new(24, 0); no.HorizontalAlignment = HorizontalAlignment.Right; no.SizeFlagsVertical = SizeFlags.ShrinkBegin; var text = l.Text; if (l.Reflex) text = Reflex(text); else if (n <= 1) text = First(text, lines.Count(x => !x.Reflex && x.Mark >= 0));
            var r = Row(8).With(no, Ui.Label(text, 18, l.Mark == 0 ? Ui.Text.Darkened(.08f) : tint.Lightened(.3f), true).Fill()); if (l.Mark != 0) r.AddChild(Ui.Label(l.Mark > 0 ? "new " : "gone ", 16, tint)); body.AddChild(box.With(r));
        }
        if (fold) body.AddChild(Row(0).With(new Control().Fill(), keep)); return v; // Beside the name there is no room for both buttons.
    }
    /// <summary>The flag of one of their packages, in their colour, and before it the one it replaced.</summary>
    static Control Flags(Package? was, Package now)
    {
        var row = Row(8); row.SizeFlagsVertical = SizeFlags.ShrinkCenter; if (was != null && PackageFlag.Sign(was, FlagLook.Theirs) != PackageFlag.Sign(now, FlagLook.Theirs)) row.With(new FlagView(() => was, 32, null, FlagLook.Theirs, true) { Modulate = new(1, 1, 1, .6f) }, Middle(Ui.Label("now", 16, Ui.Dim)));
        return row.With(new FlagView(() => now, 32, null, FlagLook.Theirs, true));
    }
    /// <summary>A copy among the player's own packages. "Fen rifle style" reads well wherever a package is named: "Squad 2's Fen rifle style kept its distance".</summary>
    static Package Copy(Package p, UnitKind k)
    {
        var who = _m!.Person.Name; bool theirs = p.Name.StartsWith(who); var c = p.Clone(); c.Name = PackageEditor.FreeName(theirs ? $"{who} {RuleText.TypeNoun(k)} style" : p.Name); if (theirs) c.Note = $"Copied from {who}."; Profile.Mine.Add(c); Profile.Save(); return c;
    }

    /// <summary>The whole match: who took each round, and what both sides changed afterwards.</summary>
    static Control Told(RivalMatch m)
    {
        var v = Col(14); foreach (var (r, i) in m.Rounds.Select((r, i) => (r, i)))
        {
            var a = Ui.Label($"Round {i + 1}", 18, Ui.Dim); a.CustomMinimumSize = new(84, 0); var b = Ui.Label(r.Winner == 0 ? "You" : r.Winner == 1 ? m.Person.Name : "Level", 18, r.Winner == 0 ? Ui.Mine.Lightened(.35f) : r.Winner == 1 ? Ui.Theirs.Lightened(.3f) : Ui.Dim); b.CustomMinimumSize = new(58, 0);
            var said = new List<(string S, Color? C)>(); if (r.Change != "") said.Add((r.Change, null)); if (r.Yours != "") said.Add((r.Yours, Ui.Mine.Lightened(.45f))); if (said.Count == 0) said.Add((i + 1 < m.Rounds.Count ? "Nobody changed anything." : "That settled it.", Ui.Quiet));
            var c = Col(2); foreach (var (text, tint) in said) c.AddChild(Ui.Label(text, 18, tint, true).Fill()); foreach (var l in new[] { a, b }) l.SizeFlagsVertical = SizeFlags.ShrinkBegin; v.AddChild(Row(8).With(a, b, c));
        }
        return v;
    }

    void Practise() => Main.I.Show(InLab());
    /// <summary>The next round in the lab. That goes for one that is about to begin as well: what new units do can't be read anywhere before they have been met.</summary>
    public static LabScreen InLab(RivalBattle? next = null) { if (next != null) Briefed(next); _practice = _m!.ForLab(Chosen).Build(); _practice.Scenario.Table = _m.Person.Table; return new(_practice) { Home = () => Main.I.Show(new RivalScreen()) }; }

    static string Often(int n, string what) => n == 0 ? $"never changed {what}" : $"changed {what} {(n == 1 ? "once" : n == 2 ? "twice" : $"{n} times")}";
    void Verdict()
    {
        const float low = MenuScreen.Tall - 40; var m = _m!; bool won = m.You > m.Them; var who = m.Person; var p = new Rect2(X(4), MenuScreen.Top, Across(5), 760); var page = Page(); PanelContainer left = new(), right = new(); _line = _line == "" ? won ? who.LostMatch : who.WonMatch : _line;
        page.With(RivalPicture.Framed(who.Id, p.Size).At(p.Position.X, p.Position.Y, p.Size.X, p.Size.Y), new MenuFrame(p, MenuScreen.Bar, MenuScreen.Tall + 40).Full(), left.At(X(0), MenuScreen.Top, Across(4), low - MenuScreen.Top), right.At(X(9), MenuScreen.Top, Across(3), low - MenuScreen.Top)); Bar(page, $"The match against {who.Name}", m);
        var said = Ui.Label($"\"{_line}\"", 26, null, true); said.HorizontalAlignment = HorizontalAlignment.Center; page.AddChild(said.At(p.Position.X + 30, p.End.Y + 26, p.Size.X - 60, 120));
        Inside(left, 14).With(MenuParts.Small("How the race went", Ui.Accent, 17), Scroll(Told(m))); int changes = m.Rounds.Count(r => r.Change != ""); var v = Inside(right);
        v.With(MenuParts.Small("The match is over", won ? Ui.Good : Ui.Bad), Ui.Label(won ? "You won" : $"{who.Name} won", 46), Ui.Label($"{m.You} to {m.Them} over {m.Played} rounds. They {Often(changes, "their packages")}. You {Often(m.Rounds.Count(r => r.Yours != ""), "yours")}.", 19, null, true), new Hairline(Ui.Line));
        if (m.Best is { } best) v.With(MenuParts.Small("What beat you most", Ui.Accent), Ui.Label($"This won them {best.Won} {(best.Won == 1 ? "round" : "rounds")}.", 18, Soft, true), Scroll(Rules(who.Main, false, null, best.Package))); else v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var other = Ui.Btn("Choose another rival", () => Main.I.Show(new RivalScreen(true)), 20); other.CustomMinimumSize = new(0, 52); _go = MenuParts.Go(() => Start(who), 0, 86, () => ("Play again", "Enter", true, 0)); v.With(other, _go);
    }

    public override void _Process(double dt)
    {
        Collect(); if (_wasThinking && !Thinking) { _wasThinking = false; if (_stage == null) Build(); else { Fill(); if (_m is { Played: > 0 }) Sfx.Play("package"); } }
        if (_study is { IsCompleted: true } done) { _study = null; if (done.IsFaulted) GD.PushError(done.Exception!.ToString()); else if (!done.IsCanceled) { _look = done.Result; _lookAt = (_m, _m!.Played); Theirs(); Show(); } }
        _go?.QueueRedraw(); if (_cards.Count > 0) { float most = _texts.Max(t => t.Size.Y); foreach (var t in _texts) if (t.Size.Y < most) t.CustomMinimumSize = new(0, most); } if (_stage == null) return; if ((_since += dt) > .35) { _since = 0; _dots = (_dots + 1) % 4; if (_keys != Named()) Yours(); }
        // Until there is a practice round to watch, the plan of the next fight stands in the frame with what they are doing under it.
        bool busy = Thinking || _study != null; if (_face != null) { float k = Thinking ? .78f + .16f * MathF.Sin(Time.GetTicksMsec() * .0022f) : 1; _face.Modulate = new(k, k, k); }
        float seen = Math.Clamp(1 - _stage.Cover * 2, 0, 1); _score.Modulate = new(1, 1, 1, seen); if (busy) (_caption.Text, _more.Text) = ($"{_m!.Person.Name} is {(_m.Played == 0 ? "getting ready" : Thinking ? "thinking" : "looking at that round again")}.", Thinking ? Doing + new string('.', _dots) : ""); else (_caption.Text, _more.Text) = _stage.Caption; _caption.Modulate = _more.Modulate = new(1, 1, 1, busy ? 1 : seen);
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || e is not InputEventKey { Pressed: true, Echo: false } k) return; var view = GetViewport(); // Going somewhere else takes this page off the viewport.
        if (k.Keycode == Key.Escape) Main.I.ShowMenu(); else if (_cards.Count > 0 && k.Keycode is Key.Left or Key.Right or Key.Up or Key.Down) { Mark(k.Keycode switch { Key.Left => Math.Max(_mark - 1, 0), Key.Right => _mark + 1, Key.Up => -1, _ => Math.Max(_mark, 0) }); Sfx.Play("hover"); } else if (k.Keycode is Key.Enter or Key.KpEnter or Key.Space && _go is { Disabled: false }) { Sfx.Play("click"); _go.EmitSignal(Godot.BaseButton.SignalName.Pressed); } else return; view.SetInputAsHandled();
    }
}

/// <summary>A round of a match: their side is led by its packages alone, and the result goes on the score sheet.</summary>
public partial class RivalBattle : BattleScreen
{
    TableGuest? _guest; RivalLeader _lead = null!; readonly RivalNerve _nerve = new(); bool _gaveUp, _counts; Label _left = null!; Control? _end; CanvasLayer _layer = null!; string Them => Rivals.All.First(r => Sc.Title.EndsWith(r.Name)).Name;
    public RivalBattle(Scenario s) : base(s) { }
    public override void _Ready()
    {
        base._Ready(); _lead = new(1, Sc); _layer = new CanvasLayer { Layer = 5 }; AddChild(_layer); var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme }; _layer.AddChild(root.Full());
        _left = Ui.Label("", 20, Ui.Accent); _left.HorizontalAlignment = HorizontalAlignment.Center; root.AddChild(_left); _left.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop); _left.OffsetLeft = -420; _left.OffsetRight = 420; _left.OffsetTop = 54; _left.OffsetBottom = 82;
        // Given as orders, so that a replay, a take-over and "why?" all start from the same thing.
        foreach (var g in World.StartGroups.Values) if (RivalScreen.Chosen(World.GetAny(g[0])!.Kind) is { } want && Slots.Concat(Spare).FirstOrDefault(p => p?.Name == want.Name) is { } p) Give(new(0, OrderKind.Idle, g.ToArray(), SetsPackage: true, Package: p));
        _guest = TableGuest.Meet(this, RivalScreen.Who, RivalScreen.Greeting, RivalScreen.Round);
    }
    protected override void BeforeStep()
    {
        if (!_counts && TookOverAt == null) { _counts = true; RivalScreen.Running(); } // from here on closing the game costs the round
        _lead.Act(World); if (!_gaveUp && TookOverAt == null && _nerve.Gone(World)) { _gaveUp = true; World.TimeLimit = World.Time; } // the clock stops here, and whoever has more left takes the round
    }
    public override bool Remembers => false; // the army and its packages are picked for each round
    public override void _ExitTree() { if (!Started) RivalScreen.Briefed(this); base._ExitTree(); }
    public override void _Process(double dt)
    {
        base._Process(dt); RivalScreen.Collect(); float left = Sc.TimeLimit - World.Time; _left.Text = Over || Replaying || left > 20 ? "" : $"{left:0} seconds left. {RivalFight.Judge(World, out _, true) switch { 0 => "As it stands, the round is yours.", 1 => $"As it stands, {Them} takes the round.", _ => "As it stands, nobody takes the round." }}"; if (_end != null) _end.Visible = !Replaying && Over;
    }

    // ---- a round that has started counts: trying it again until it is won would be no match

    bool Free => Over || !Started || TookOverAt != null;
    public override string? AgainSays => Over || TookOverAt != null ? "Back to the match" : Started ? "Give up this round" : null;
    public override Action Home => () => Main.I.Show(new RivalScreen());
    public override void Retry() { if (Free) base.Retry(); else GiveUp("Give up this round?", "Give it up", Home); }
    public override void Depart(Action go) { if (Free) go(); else GiveUp("Leave this round?", "Leave", go); }
    void GiveUp(string ask, string yes, Action go)
    {
        bool was = Paused; Paused = true; Modal.Ask(this, ask, $"{Them} takes it{(RivalScreen.MatchPoint ? ", and the match with it" : "")}.", yes, "Keep fighting", () => { RivalScreen.Finished(this, 1); go(); }).Closed += () => Paused = was;
    }

    /// <summary>Squads that were wiped out without hurting anybody: the plainest reason there is for losing a round.</summary>
    string Wasted() => RivalWords.List(Story!.Squads.Where(q => q.Left == 0 && q.Dealt < 1 && q.Size > 0 && q.Kind is not (UnitKind.Decoy or UnitKind.Medic or UnitKind.Jammer)).Select(q => $"your {(q.Size == 1 ? RuleText.TypeNoun(q.Kind) : $"{q.Size} {RuleText.TypeNames(q.Kind)}")}").ToList()) is { Length: > 0 } s ? RivalWords.Cap(s) + " died without hurting anybody." : "";

    protected override void End()
    {
        int who = RivalFight.Judge(World); bool real = TookOverAt == null; Story = Story.Of(Rec, World.T, who == 0 ? 0 : 1); if (real) RivalScreen.Finished(this, who); bool over = real && !RivalScreen.Going; Sfx.Play(who == 0 ? "win" : "lose"); Settle(who == 0); if (real) _guest?.After(who < 0 ? null : who == 0); _end?.QueueFree();
        int mine = World.Units.Count(u => u.Team == 0), theirs = World.Units.Count(u => u.Team == 1); if (mine == 0 || theirs == 0) Ask(); var v = EndCard.Column();
        v.AddChild(EndCard.Head(who == 0 ? "Your round" : who == 1 ? $"{Them}'s round" : "Level", who == 0 ? Ui.Good : who == 1 ? Ui.Bad : Ui.Accent, $"{Sc.Title}   {Hud.Clock(World.Time)}   {(mine == 0 ? "nobody left" : $"{mine} of yours left")}, {(theirs == 0 ? "none of theirs" : $"{theirs} of theirs")}"));
        if (_gaveUp && real) v.AddChild(Ui.Label($"{Them} gave up. {RivalWords.Cap(RivalWords.List(World.Units.Where(u => u.Team == 1).GroupBy(u => u.Kind).Select(g => g.Count() == 1 ? $"one {RuleText.TypeNoun(g.Key)}" : $"{g.Count()} {RuleText.TypeNames(g.Key)}").ToList()))} couldn't have turned it round.", 19, null, true));
        else if (RivalFight.BothStand(World)) v.AddChild(Ui.Label("Time ran out, so whoever had more left takes it." + (who < 0 ? " It was too close to call, and nobody scores." : ""), 19, null, true));
        else if (who < 0) v.AddChild(Ui.Label("The last of both sides fell at the same moment, so nobody scores.", 19, null, true)); else if (who == 0 && theirs > 0) v.AddChild(Ui.Label("Nobody they had left can win a fight, so the round is yours.", 19, null, true));
        if (who >= 0) v.AddChild(new WhyLines(this)); if (who == 1 && Wasted() is { Length: > 0 } wasted) v.AddChild(Ui.Label(wasted, 19, null, true));
        if (real && who != 0 && World.Log.All(x => x.Cmd.Team != 0 || x.Cmd.Kind is OrderKind.Idle or OrderKind.Swap)) v.AddChild(Ui.Label("You gave no orders, so your squads only followed the Left alone part of their packages. Send them in with an attack order and they follow the Attack part.", 19, null, true));
        if (Story.Squads.Count > 0) v.AddChild(new EndPanel.Squads(Story)); if (who == 0) AwayCard.Into(v, this);
        v.With(new HSeparator(), Ui.Label(!real ? "You took over partway, so this one was practice and changes nothing." : over ? who == 0 ? "That settles it. The match is yours." : $"That settles it. The match goes to {Them}." : who == 1 ? RivalScreen.Thinking ? "The next move is yours." : "What they did worked, so they stay as they are. The next move is yours." : $"{Them} is already working on an answer.", 18, Ui.Dim, true));
        v.AddChild(ResultCard.Buttons(over ? "How the match went" : "Carry on", Retry, Ui.Btn(who == 0 ? "Watch replay" : "See where it turned", () => { StartReplay(0); if (who != 0) GoToTurn(); }, 18)));
        _end = EndCard.Put(_layer, v);
    }
}

/// <summary>Rounds won, out of the number it takes.</summary>
public partial class Pips : Control
{
    readonly int _n, _of; readonly Color _c; readonly bool _right;
    public Pips(int n, int of, Color c, bool right) { _n = n; _of = of; _c = c; _right = right; CustomMinimumSize = new(of * 24, 24); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() { for (int i = 0; i < _of; i++) { bool on = _right ? i < _n : i >= _of - _n; var at = new Vector2(12 + i * 24, Size.Y / 2); DrawCircle(at, 9, on ? _c : Ui.Inset, true, -1, true); DrawArc(at, 9, 0, MathF.Tau, 24, on ? _c.Lightened(.35f) : Ui.Line, 1.6f, true); } }
}

public static class RivalUi { public static T Also<T>(this T x, Action<T> f) { f(x); return x; } }
