using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A match against a rival: choosing one, and what happens between rounds.</summary>
public partial class RivalScreen : Control
{
    // The match outlives this screen, because fights and the lab come in between.
    static RivalMatch? _m; static Task<RivalThought>? _work; static CancellationTokenSource? _stop; static volatile string _doing = ""; static LabFight? _practice; static string _line = "";
    public static bool Thinking => _work != null; public static bool Going => _m is { Over: false }; Label? _busy; Button? _go; bool _wasThinking; int _dots; double _since; Portrait? _face; readonly bool _choose;

    public RivalScreen(bool choose = false) { _choose = choose; _m ??= RivalMatch.FromJson(Profile.I.Rival); }
    /// <summary>For scripted runs: a new match, or one with some rounds already shared out between the two sides.</summary>
    public static RivalScreen Begin(string who, int played = 0) { New(who); for (int i = 0; i < played; i++) _m!.Finish(i % 2, new()); if (played > 0) _m!.Pondering = false; Defaults(); Save(); return new(); }
    static void New(string who) { Rest(); _practice = null; _m = RivalMatch.Start(who, Random.Shared.Next(1, 1000000), Profile.Tuning); _line = ""; Defaults(); Save(); }
    static void Save() { Profile.I.Rival = _m == null || _m.Over ? "" : _m.ToJson(); Profile.Save(); }
    /// <summary>Drops everything that is not in the save file, as closing the game would.</summary>
    public static void Forget() { Rest(); _practice = null; _m = null; _line = ""; }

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
        var t = w.Result; if (t.Warm) { } else if (t.Changes.Count == 0) { if (!t.Bored && !t.Content) _line = _m.Person.Stuck[0]; } else if (t.Bored) _line = _m.Person.Dull[0]; _m.Take(t); Save();
    }

    // ------------------------------------------------------------------ the fight

    /// <summary>The round to play now. A round that is already on the score sheet leads back to the match instead.</summary>
    public static Node Battle(Scenario s) => _m == null || _m.Over || Thinking || s.Title != _m.Scenario().Title ? new RivalScreen() : new RivalBattle(_m.Scenario());

    /// <summary>The package a kind of unit starts the round with.</summary>
    public static Package? Chosen(UnitKind k) => _m!.Yours.TryGetValue(k, out var n) && n != "" ? Profile.Available(_m.Scenario()).Find(p => p.Name == n) : null;
    static void Defaults()
    {
        foreach (var (k, _) in _m!.StageAt(_m.Played).Army) if (!_m.Yours.ContainsKey(k)) Choose(k, RivalMatch.First(k));
    }
    /// <summary>Remembers the choice and makes sure it is on a key, in place of one nobody uses.</summary>
    static void Choose(UnitKind k, Package? p)
    {
        _m!.Yours[k] = p?.Name ?? ""; if (p == null) return; var s = _m.Scenario(); var keys = Profile.SlotsFor(s); if (keys.Any(x => x?.Name == p.Name)) return;
        int at = Array.FindIndex(keys, x => x == null); if (at < 0) at = Array.FindLastIndex(keys, x => !_m.Yours.ContainsValue(x!.Name)); Profile.SetSlot(s, at < 0 ? 3 : at, p);
    }

    public static void Finished(RivalBattle b, int winner)
    {
        // Each squad starts the next round with what it used most in this one.
        var used = new Dictionary<UnitKind, Package?>();
        foreach (var g in b.World.StartGroups.Values) { var kind = b.World.GetAny(g[0])!.Kind; var ids = g.ToHashSet(); var n = new Dictionary<string, (int N, Package? P)>(); foreach (var f in b.Rec.Frames) foreach (var u in f.Units) if (ids.Contains(u.Id)) { string name = u.Package?.Name ?? ""; n[name] = (n.GetValueOrDefault(name).N + 1, u.Package); } if (n.Count > 0) { var most = n.MaxBy(x => x.Value.N); _m!.Yours[kind] = most.Key; used[kind] = most.Value.P; } }
        _m!.Finish(winner, RivalEyes.Habits(b.Rec, 0, b.World.T), used); Profile.I.LostTo.Add(b.Sc.Id); var who = _m.Person; string Pick(string[] l) => l.Length == 0 ? "" : l[(_m.Seed + _m.Played) % l.Length];
        if (_m.Over) { bool won = _m.You > _m.Them; var tally = won ? Profile.I.RivalWins : Profile.I.RivalLosses; tally[who.Id] = tally.GetValueOrDefault(who.Id) + 1; _line = won ? who.LostMatch : who.WonMatch; Save(); return; }
        _line = winner < 0 ? Pick(who.OnLevel) : winner == 1 ? _m.Them == _m.Goal - 1 ? who.OneMore : Pick(who.OnWin) : _m.You == _m.Goal - 1 ? who.OneLeft : Pick(who.OnLoss); Defaults(); Save(); Ponder();
    }
    public static string Report() => _m == null ? "no match" : $"rival {_m.Who} {_m.You}-{_m.Them} rounds={_m.Played} says='{_m.Thought?.Says}' yours={string.Join(",", _m.Yours)} thinking={Thinking} owed={_m.Pondering}";

    // ------------------------------------------------------------------ building the page

    static PanelContainer Pane(Control c, Color? edge = null) { var p = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; p.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 18, 6, edge ?? Ui.Line)); return p.With(c); }
    static VBoxContainer Col(int gap = 10) { var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", gap); return v; }
    /// <summary>A part of the page that scrolls when it is long, with room for the bar beside it.</summary>
    static ScrollContainer Scroll(Control c) { var m = new MarginContainer().Fill(); m.AddThemeConstantOverride("margin_right", 16); return new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(m.With(c)); }
    static HBoxContainer Row(int gap = 12) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", gap); return h; }

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; Collect(); TakeFromLab(); Ponder(); Build();
    }
    /// <summary>Whatever the squads ended up with in the lab comes back to the match.</summary>
    static void TakeFromLab()
    {
        if (_practice is not { } f || _m == null) return; _practice = null; for (int i = 0; i < f.Packages.Length; i++) if (f.Scenario.Squads[i] is { Team: 0 } q && (f.Packages[i] == null || Profile.Available(_m.Scenario()).Any(p => p.Name == f.Packages[i]!.Name))) Choose(q.Kind, f.Packages[i]); Save();
    }

    void Build()
    {
        this.Clear(); _go = null; _face = null; _busy = null; AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 48); pad.AddThemeConstantOverride("margin_top", 26); pad.AddThemeConstantOverride("margin_bottom", 26); AddChild(pad.Full());
        var page = Col(16); pad.AddChild(page); if (_choose || _m == null) Cast(page); else if (_m.Over) Verdict(page); else Between(page); _wasThinking = Thinking;
    }

    void Cast(VBoxContainer page)
    {
        var words = Col(0); page.AddChild(Row().With(words.With(Ui.Label("Rival", 46), Ui.Label($"The same army on both sides. They watch how you fight, then rewrite their packages to beat you. Read what they changed, and answer it. First to {Profile.Tuning.RivalGoal:0} rounds.", 20, Ui.Dim, true)), Top("Main menu", Main.I.ShowMenu)));
        if (_m is { Over: false } m) page.AddChild(Pane(Row().With(Middle(Ui.Label($"Your match against {m.Person.Name} is still going: {Score(m)}.", 21)).Fill(), Ui.Btn("Carry on", () => Main.I.Show(new RivalScreen()), 20)), Ui.Accent).Also(p => p.SizeFlagsVertical = SizeFlags.Fill));
        var row = Row(22); row.SizeFlagsVertical = SizeFlags.ExpandFill; page.AddChild(row);
        foreach (var who in Rivals.All)
        {
            int won = Profile.I.RivalWins.GetValueOrDefault(who.Id), lost = Profile.I.RivalLosses.GetValueOrDefault(who.Id); var v = Col(12); var face = new Portrait(who.Id) { CustomMinimumSize = new(0, 210) };
            var play = Ui.Btn($"Play {who.Name}", () => Ask(who), 23); play.CustomMinimumSize = new(0, 54);
            v.With(face, Ui.Label(who.Name, 36), Ui.Label(who.Title, 20, Portrait.Tint(who.Id)), Ui.Label(who.About, 19, null, true), Ui.Label(who.Tell, 19, Ui.Dim, true), Coming(who), new Control { SizeFlagsVertical = SizeFlags.ExpandFill }, Ui.Label(won + lost == 0 ? "You haven't played them yet." : $"Matches: you won {won}, they won {lost}.", 17, Ui.Dim), play); row.AddChild(Pane(v).Fill());
        }
    }
    static Control Coming(RivalPerson who)
    {
        var v = Col(2); v.AddChild(Ui.Label("Both sides bring", 17, Ui.Accent)); var faces = Row(8); foreach (var k in who.Stages.SelectMany(s => s.Army).Select(a => a.Kind).Distinct()) faces.AddChild(Ui.Portrait(k, 0, 56).Also(p => p.TooltipText = RivalWords.Cap(RuleText.TypeNames(k)))); v.With(faces, Gap(4)); for (int i = 0; i < who.Stages.Length; i++) v.AddChild(Ui.Label(i == 0 ? $"{RivalWords.Army(who.Stages[0])}." : $"From round {i * (int)Profile.Tuning.RivalStage + 1}{(who.Stages[i].News.Contains("in place of") ? ":" : " also")} {who.Stages[i].News}.", 17, Ui.Dim, true)); return v;
    }
    static void Start(RivalPerson who) { New(who.Id); Main.I.Show(new RivalScreen()); }
    void Ask(RivalPerson who)
    {
        if (_m is not { Over: false, Played: > 0 } m) { Start(who); return; }
        var ask = new Modal("Start a new match?", $"The match against {m.Person.Name} ({Score(m)}) will be dropped.", 520); ask.Body.AddChild(Row().With(Ui.Btn($"Play {who.Name}", () => { ask.Close(); Start(who); }, 20), Ui.Btn("Keep the old one", ask.Close, 20))); ask.On(this);
    }
    static string Score(RivalMatch m) => m.You == m.Them ? $"{m.You} rounds each" : $"{Math.Max(m.You, m.Them)} to {Math.Min(m.You, m.Them)} {(m.You > m.Them ? "to you" : "to them")}";
    static Button Top(string s, Action a) { var b = Ui.Btn(s, a, 18); b.SizeFlagsVertical = SizeFlags.ShrinkCenter; return b; }
    static Label Middle(Label l) { l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.ExpandFill; return l; }

    Control Header(string title)
    {
        var m = _m!; return Row(20).With(Middle(Ui.Label(title, 34)).Fill(), Middle(Ui.Label("You", 20, Ui.Mine.Lightened(.35f))), new Pips(m.You, m.Goal, Ui.Mine, false), Middle(Ui.Label($"{m.You} : {m.Them}", 30)), new Pips(m.Them, m.Goal, Ui.Theirs, true), Middle(Ui.Label(m.Person.Name, 20, Ui.Theirs.Lightened(.3f))), new Control { CustomMinimumSize = new(14, 0) }, Top("Rivals", () => Main.I.Show(new RivalScreen(true))), Top("Main menu", Main.I.ShowMenu));
    }

    void Between(VBoxContainer page)
    {
        var m = _m!; var who = m.Person; page.AddChild(Header(m.Scenario().Title)); var row = Row(20); row.SizeFlagsVertical = SizeFlags.ExpandFill; page.AddChild(row);
        // Theirs: who they are, what they changed and why.
        var left = Col(12); var talk = Row(18); left.AddChild(talk); talk.AddChild(_face = new Portrait(who.Id) { CustomMinimumSize = new(130, 130), Busy = Thinking }); string say = m.Played == 0 ? who.Hello[0] : Thinking ? "" : _line; talk.AddChild(Middle(Ui.Label(say == "" ? "" : $"\"{say}\"", 22, null, true)).Fill());
        left.AddChild(new HSeparator()); var body = Col(10); left.AddChild(Scroll(body)); Theirs(body, m, who);
        row.AddChild(Pane(left, Ui.Theirs with { A = .55f }).Fill().Also(p => p.SizeFlagsStretchRatio = 1.25f));

        // Yours: what each squad starts with, and the ways to change it.
        var right = Col(12); right.AddChild(Ui.Label(m.Played == 0 ? "Get ready" : Last(m) == 1 ? "Your move" : "This round", 27, Ui.Mine.Lightened(.35f)));
        string hint = m.Played == 0 ? "You have your hands and your packages. They only have packages, and nobody clicks for them." : Last(m) == 1 ? "You lost that one, so it's your turn to change something. Read their packages on the left, try an answer in the lab, or play it differently by hand." : Thinking ? "They didn't win that one, so the next move is theirs." : m.Thought is { Changes.Count: > 0 } ? "They changed something because you didn't let them win. See if what you did still works." : m.Thought is { Content: true } ? "They kept their packages as they are, because the armies change now." : "They found nothing better, so what worked once may well work again."; right.AddChild(Ui.Label(hint, 18, Ui.Dim, true));
        var stage = m.StageAt(m.Played); foreach (var (k, n) in stage.Army)
        {
            var r = Row(10); var name = Middle(Ui.Label($"{n} {RivalWords.Name(k, n == 1)}", 19)); name.CustomMinimumSize = new(150, 0); var b = Ui.Btn(Chosen(k)?.Name ?? "No package", () => PackagePicker.Open(this, $"Package for your {RivalWords.Name(k, n == 1)}", "They start the round with it. You can still swap with Q, W, E and R.", Chosen(k), p => { Choose(k, p); Save(); Build(); }), 18, "Choose another package").Fill(); b.ClipText = true; right.AddChild(r.With(Ui.Portrait(k, 0, 44), name, b));
        }
        right.AddChild(Row(10).With(Ui.Btn("Edit packages (F4)", PackagesScreen.Toggle, 18).Fill(), Ui.Btn("Practise in the lab", Practise, 18, m.Played == 0 ? "You can practise once you've seen their packages." : "Your packages against theirs, a hundred times over.").Fill().Also(b => b.Disabled = m.Played == 0 || Thinking)));
        right.AddChild(new HSeparator()); right.AddChild(Sheet(m)); right.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); if (m.Coming is { } next) right.AddChild(Ui.Label($"After this round both sides get {next.News}.", 18, Ui.Accent, true));
        _go = Ui.Btn(m.Played == 0 && Thinking ? $"{who.Name} is getting ready" : $"Fight round {m.Played + 1}", () => Main.I.Fight(_m!.Scenario()), 25); _go.CustomMinimumSize = new(0, 60); _go.Disabled = Thinking; right.AddChild(_go); row.AddChild(Pane(right, Ui.Mine with { A = .55f }).Fill());
    }
    static int Last(RivalMatch m) => m.Rounds.Count == 0 ? -1 : m.Rounds[^1].Winner;

    void Theirs(VBoxContainer v, RivalMatch m, RivalPerson who)
    {
        if (Thinking && m.Played > 0) { v.AddChild(Ui.Label($"{who.Name} is thinking", 25, Ui.Accent)); v.AddChild(_busy = Ui.Label("", 20, Ui.Dim, true)); return; }
        if (m.Played == 0) { v.AddChild(Ui.Label(who.Title, 25, Portrait.Tint(who.Id))); v.AddChild(Ui.Label(who.About, 20, null, true)); v.AddChild(Ui.Label("How this works", 21, Ui.Accent)); foreach (var s in new[] { "Whoever loses a round changes something. A round counts once it has started, so leaving it hands it to them.", "They learn only from what your units did where they could be seen. They never read your packages.", "You are told what they changed before you have to fight it.", "They can be wrong about you. Making them wrong is a fine way to win." }) v.AddChild(Ui.Label(s, 19, Ui.Dim, true)); return; }
        var t = m.Thought;
        if (t == null) { v.AddChild(Ui.Label("Nothing has changed", 25, Ui.Accent)); v.AddChild(Ui.Label($"{who.Name} won that round, so their packages are exactly what you just fought.", 21, null, true)); }
        else if (t.Changes.Count == 0) { v.AddChild(Ui.Label("Nothing has changed", 25, Ui.Accent)); v.AddChild(Ui.Label(t.Bored ? $"{who.Name} is happy with what they have." : t.Content ? $"{who.Name} thinks what they have is right for the new armies." : $"{who.Name} tried {t.Ideas} ideas against what they've seen of you. None of them helped.", 21, null, true)); }
        else
        {
            v.AddChild(Ui.Label("What they changed", 25, Ui.Accent)); v.AddChild(Ui.Label(t.Says, 22, null, true));
            v.AddChild(Ui.Label(t.Bored ? $"It's a gamble. In practice they won {Count(t.With)} of {t.Of} rounds with it, and {Count(t.Without)} without it." : $"They practised it against how they think you play: {Count(t.With)} of {t.Of} rounds won with it, {Count(t.Without)} without it.{(t.Because == "" && !t.Sobered && !t.Stolen ? " No single habit of yours explains it." : "")}", 18, Ui.Dim, true));
        }
        // Every package they will bring, the changed ones first. What a new kind of unit does is found out by meeting it.
        v.AddChild(Gap(2)); v.AddChild(new HSeparator()); foreach (var (k, n) in m.StageAt(m.Played).Army.OrderBy(a => t?.Changes.Any(c => c.Kind == a.Kind) != true))
            if (m.StageAt(m.Played - 1).Army.Any(a => a.Kind == k)) v.AddChild(Rules(k, n == 1, t?.Changes.Find(c => c.Kind == k)?.Package)); else v.AddChild(Row(10).With(Ui.Portrait(k, 1, 38), Middle(Ui.Label($"Their {RivalWords.Name(k, n == 1)} {(n == 1 ? "is" : "are")} new. You can read what they do once you've met them.", 17, Ui.Dim, true)).Fill()));
        if (t is { Beliefs.Count: > 0 }) { v.AddChild(new HSeparator()); v.AddChild(Ui.Label("What they think you do", 21, Ui.Accent)); foreach (var b in t.Beliefs) v.AddChild(Ui.Label(b, 18, Ui.Dim, true)); }
    }
    static string Count(float n) => n.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    static Control Gap(int h) => new Control { CustomMinimumSize = new(0, h) };
    /// <summary>One of their packages in full, with the edit where it sits: rules are tried from the top.</summary>
    static Control Rules(UnitKind k, bool one, List<RivalLine>? edit)
    {
        var p = _m!.Theirs[k]; var v = Col(2); var keep = Ui.Btn("Keep a copy", () => { }, 15, "Puts this package among yours, to use or change."); keep.Pressed += () => { Keep(p); keep.Text = "Kept"; keep.Disabled = true; };
        v.AddChild(Row(10).With(Ui.Portrait(k, 1, 38), Middle(Ui.Label($"Their {RivalWords.Name(k, one)}", 19)).Fill(), keep)); int n = 0; var lines = edit ?? RivalWords.Merge(p, p).Select(x => new RivalLine(0, RuleText.Describe(x.Rule), p.Reflexes.Contains(x.Rule))).ToList();
        foreach (var l in lines)
        {
            var tint = l.Mark > 0 ? Ui.Good : Ui.Bad; var box = new PanelContainer(); var look = Ui.Box(l.Mark == 0 ? Colors.Transparent : tint.Darkened(.78f), 3, 0, tint, 0); if (l.Mark != 0) look.BorderWidthLeft = 4; box.AddThemeStyleboxOverride("panel", look);
            var no = Ui.Label(l.Mark < 0 || l.Reflex ? "" : $"{++n}.", 17, Ui.Dim); no.CustomMinimumSize = new(24, 0); no.HorizontalAlignment = HorizontalAlignment.Right; var text = l.Text; if (l.Reflex) text = "Reflex: " + char.ToLowerInvariant(text[0]) + text[1..]; else if (n == 1 && text.StartsWith("Otherwise, ")) text = "Always " + text[11..];
            var r = Row(8).With(no, Ui.Label(text, 17, l.Mark == 0 ? Ui.Text.Darkened(.08f) : tint.Lightened(.3f), true).Fill()); if (l.Mark != 0) r.AddChild(Ui.Label(l.Mark > 0 ? "new " : "gone ", 16, tint)); v.AddChild(box.With(r));
        }
        return v;
    }
    static void Keep(Package p) { var c = p.Clone(); c.Name = PackageEditor.FreeName(p.Name); c.Note = $"Copied from {_m!.Person.Name}."; Profile.Mine.Add(c); Profile.Save(); }

    /// <summary>One line per round: who took it, and what changed afterwards. Whole sentences on the last page, the latest few beside the match.</summary>
    static Control Sheet(RivalMatch m, bool whole = false)
    {
        var v = Col(whole ? 10 : 4); int size = whole ? 18 : 16; foreach (var (r, i) in m.Rounds.Select((r, i) => (r, i)).TakeLast(whole ? 99 : 5))
        {
            var a = Ui.Label($"Round {i + 1}", size, Ui.Dim); a.CustomMinimumSize = new(82, 0); var b = Ui.Label(r.Winner == 0 ? "You" : r.Winner == 1 ? m.Person.Name : "Level", size, r.Winner == 0 ? Ui.Mine.Lightened(.35f) : r.Winner == 1 ? Ui.Theirs.Lightened(.3f) : Ui.Dim); b.CustomMinimumSize = new(58, 0);
            // What came of it: their change, yours, or both.
            var said = new List<(string S, Color? C)>(); if (r.Change != "") said.Add((r.Change, whole ? null : Ui.Dim)); if (r.Yours != "") said.Add((r.Yours, Ui.Mine.Lightened(whole ? .45f : .25f))); if (said.Count == 0) said.Add((whole && i + 1 < m.Rounds.Count ? "Nobody changed anything." : "", Ui.Quiet));
            var c = Col(2); foreach (var (text, tint) in whole ? said : said.Take(1)) { var l = Ui.Label(text, whole ? 17 : 15, tint, whole).Fill(); if (!whole) { l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.TooltipText = string.Join("\n", said.Select(x => x.S)); l.MouseFilter = MouseFilterEnum.Pass; } c.AddChild(l); }
            foreach (var l in new[] { a, b }) l.SizeFlagsVertical = SizeFlags.ShrinkBegin; v.AddChild(Row(8).With(a, b, c));
        }
        return v;
    }

    void Practise() { _practice = _m!.ForLab(Chosen).Build(); Main.I.Show(new LabScreen(_practice) { Home = () => Main.I.Show(new RivalScreen()) }); }

    static string Often(int n, string what) => n == 0 ? $"never changed {what}" : $"changed {what} {(n == 1 ? "once" : n == 2 ? "twice" : $"{n} times")}";
    void Verdict(VBoxContainer page)
    {
        var m = _m!; bool won = m.You > m.Them; page.AddChild(Header($"The match against {m.Person.Name}")); var row = Row(20); row.SizeFlagsVertical = SizeFlags.ExpandFill; page.AddChild(row); var v = Col(14); v.Alignment = BoxContainer.AlignmentMode.Center; row.AddChild(Pane(v, won ? Ui.Good : Ui.Bad).Fill());
        int changes = m.Rounds.Count(r => r.Change != ""); foreach (var c in new Control[] { new Portrait(m.Who) { CustomMinimumSize = new(0, 200) }, Ui.Label(won ? "You won the match" : $"{m.Person.Name} won the match", 42, won ? Ui.Good : Ui.Bad, true), Ui.Label($"\"{_line}\"", 22, null, true), Ui.Label($"{m.You} to {m.Them} over {m.Played} rounds. They {Often(changes, "their packages")}. You {Often(m.Rounds.Count(r => r.Yours != ""), "yours")}.", 18, Ui.Dim, true), Gap(4) }) { if (c is Label l) l.HorizontalAlignment = HorizontalAlignment.Center; v.AddChild(c); }
        foreach (var (text, go) in new (string, Action)[] { ("Play them again", () => Start(m.Person)), ("Choose a rival", () => Main.I.Show(new RivalScreen(true))) }) { var b = Ui.Btn(text, go, 21); b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; b.CustomMinimumSize = new(280, 48); v.AddChild(b); }
        var how = Col(12); how.With(Ui.Label("How the race went", 27, Ui.Accent), Scroll(Sheet(m, true))); row.AddChild(Pane(how).Fill().Also(p => p.SizeFlagsStretchRatio = 1.5f));
    }

    public override void _Process(double dt)
    {
        Collect(); if (_wasThinking && !Thinking) { Build(); if (_m is { Played: > 0 }) Sfx.Play("package"); return; } if (!Thinking) return;
        if ((_since += dt) > .35) { _since = 0; _dots = (_dots + 1) % 4; } if (_busy != null) _busy.Text = (_doing == "" ? "Watching the round again" : RivalWords.Cap(_doing)) + new string('.', _dots);
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || e is not InputEventKey { Pressed: true, Echo: false } k) return; if (k.Keycode == Key.Escape) Main.I.ShowMenu(); else if (k.Keycode is Key.Enter or Key.Space && _go is { Disabled: false }) Main.I.Fight(_m!.Scenario()); else return; GetViewport()?.SetInputAsHandled();
    }
}

/// <summary>A round of a match: their side is led by its packages alone, and the result goes on the score sheet.</summary>
public partial class RivalBattle : BattleScreen
{
    RivalLeader _lead = null!; Label _left = null!; Control? _end; CanvasLayer _layer = null!; string Them => Rivals.All.First(r => Sc.Title.EndsWith(r.Name)).Name;
    public RivalBattle(Scenario s) : base(s) { }
    public override void _Ready()
    {
        base._Ready(); _lead = new(1, Sc); _layer = new CanvasLayer { Layer = 5 }; AddChild(_layer); var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme }; _layer.AddChild(root.Full());
        _left = Ui.Label("", 20, Ui.Accent); _left.HorizontalAlignment = HorizontalAlignment.Center; root.AddChild(_left); _left.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop); _left.OffsetLeft = -200; _left.OffsetRight = 200; _left.OffsetTop = 54; _left.OffsetBottom = 82;
        // Given as orders, so that a replay, a take-over and "why?" all start from the same thing.
        foreach (var g in World.StartGroups.Values) if (RivalScreen.Chosen(World.GetAny(g[0])!.Kind) is { } want && Slots.FirstOrDefault(p => p?.Name == want.Name) is { } p) Give(new(0, OrderKind.Idle, g.ToArray(), SetsPackage: true, Package: p));
    }
    protected override void BeforeStep() => _lead.Act(World);
    public override bool Remembers => false; // the army and its packages are picked for each round
    public override void _Process(double dt)
    {
        base._Process(dt); RivalScreen.Collect(); float left = Sc.TimeLimit - World.Time; _left.Text = Over || Replaying || left > 20 ? "" : $"{left:0} seconds left"; if (_end != null) _end.Visible = !Replaying && Over;
    }

    // ---- a round that has started counts: trying it again until it is won would be no match

    bool Free => Over || !Started || TookOverAt != null;
    public override string? AgainSays => Over || TookOverAt != null ? "Back to the match" : Started ? "Give up this round" : null;
    public override Action Home => () => Main.I.Show(new RivalScreen());
    public override void Retry() { if (Free) base.Retry(); else GiveUp("Give up this round?", "Give it up", Home); }
    public override void Depart(Action go) { if (Free) go(); else GiveUp("Leave this round?", "Leave", go); }
    void GiveUp(string ask, string yes, Action go)
    {
        bool was = Paused, gone = false; Paused = true; var box = new Modal(ask, $"{Them} takes it, and the next move is yours.", 520); box.Closed += () => { if (!gone) Paused = was; };
        box.Body.AddChild(new HBoxContainer().With(Ui.Btn(yes, () => { gone = true; box.Close(); RivalScreen.Finished(this, 1); go(); }, 20), Ui.Btn("Keep fighting", box.Close, 20))); box.On(this);
    }

    protected override void End()
    {
        int who = RivalFight.Judge(World); bool real = TookOverAt == null; Story = Story.Of(Rec, World.T, who == 0 ? 0 : 1); if (real) RivalScreen.Finished(this, who); Sfx.Play(who == 0 ? "win" : "lose"); Settle(); _end?.QueueFree();
        int mine = World.Units.Count(u => u.Team == 0), theirs = World.Units.Count(u => u.Team == 1); var v = new VBoxContainer { CustomMinimumSize = new(900, 0) }; v.AddThemeConstantOverride("separation", 12);
        var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", 18); head.AddChild(Ui.Label(who == 0 ? "Your round" : who == 1 ? $"{Them}'s round" : "Level", 44, who == 0 ? Ui.Good : who == 1 ? Ui.Bad : Ui.Accent));
        var facts = Ui.Label($"{Sc.Title}   {Hud.Clock(World.Time)}   {(mine == 0 ? "nobody left" : $"{mine} of yours left")}, {(theirs == 0 ? "none of theirs" : $"{theirs} of theirs")}", 17, Ui.Dim).Fill(); facts.HorizontalAlignment = HorizontalAlignment.Right; facts.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; v.AddChild(head.With(facts));
        if (mine > 0 && theirs > 0) v.AddChild(Ui.Label("Time ran out, so whoever had more left takes it." + (who < 0 ? " It was too close to call, and nobody scores." : ""), 21, null, true)); if (who >= 0) foreach (var line in Story.Lines) v.AddChild(Ui.Label(line, 21, null, true));
        if (Story.Squads.Count > 0) v.AddChild(new EndPanel.Squads(Story) { CustomMinimumSize = new(0, 30 + Story.Squads.Count * 30) });
        v.With(new HSeparator(), Ui.Label(!real ? "You took over partway, so this one was practice and changes nothing." : who == 1 ? "What they did worked, so they stay as they are. The next move is yours." : $"{Them} is already working on an answer.", 18, Ui.Dim, true));
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10); v.AddChild(row.With(Ui.Btn("Carry on (Enter)", Retry, 20), Ui.Btn(who == 0 ? "Watch replay" : "See where it turned", () => { StartReplay(0); if (who != 0) GoToTurn(); }, 20)));
        var m = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme }; m.AddThemeConstantOverride("margin_bottom", (int)Grid.Edge); _layer.AddChild(m.Full()); var box = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; box.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 24, 0, Ui.Line)); m.AddChild(box.With(v)); _end = m;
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

/// <summary>A rival's face, cut from flat shapes like a playing card. The eyes wander while they think.</summary>
public partial class Portrait : Control
{
    readonly string _who; public bool Busy; double _t;
    public Portrait(string who) { _who = who; MouseFilter = MouseFilterEnum.Ignore; }
    public static Color Tint(string who) => who switch { "rusk" => new("e8774a"), "fen" => new("7fb38a"), _ => new("b08be0") };
    public override void _Process(double dt) { _t += dt; QueueRedraw(); }
    public override void _Draw()
    {
        float r = Math.Min(Size.X, Size.Y) / 2 - 3; var o = Size / 2; var tint = Tint(_who); Vector2 P(float x, float y) => o + new Vector2(x, y) * r; void F(Color c, params Vector2[] p) => DrawColoredPolygon(p, c); void L(Color c, float w, params Vector2[] p) => DrawPolyline(p, c, w * r, true); void Dot(float x, float y, float s, Color c) => DrawCircle(P(x, y), s * r, c, true, -1, true);
        DrawCircle(o, r, tint.Darkened(.72f), true, -1, true); DrawArc(o, r, 0, MathF.Tau, 72, tint, r * .04f, true); var skin = new Color("d9a67c"); var dark = new Color("12161a"); float look = Busy ? MathF.Sin((float)_t * 1.7f) * .05f : 0, up = Busy ? -.03f : 0; bool blink = _t % 4.1 < .12;
        void Eyes(float y, float gap, float s, Color c) { foreach (int k in new[] { -1, 1 }) if (blink) L(c, .03f, P(k * gap - s, y), P(k * gap + s, y)); else Dot(k * gap + look, y + up, s, c); }
        switch (_who)
        {
            case "rusk": // a dented horned helmet, chin out
                F(new("5b3a2a"), P(-.62f, .78f), P(-.42f, .5f), P(.42f, .5f), P(.62f, .78f), P(.3f, .93f), P(-.3f, .93f));
                F(skin, P(-.4f, -.1f), P(.4f, -.1f), P(.4f, .38f), P(.22f, .62f), P(-.22f, .62f), P(-.4f, .38f)); F(new("e9dcc0"), P(-.42f, -.38f), P(-.66f, -.5f), P(-.72f, -.8f), P(-.54f, -.62f), P(-.36f, -.56f)); F(new("e9dcc0"), P(.42f, -.38f), P(.66f, -.5f), P(.72f, -.8f), P(.54f, -.62f), P(.36f, -.56f));
                F(tint.Darkened(.15f), P(-.46f, .02f), P(-.46f, -.32f), P(-.28f, -.6f), P(0, -.68f), P(.28f, -.6f), P(.46f, -.32f), P(.46f, .02f), P(.12f, -.04f), P(0, .24f), P(-.12f, -.04f)); L(tint.Darkened(.5f), .035f, P(-.2f, -.5f), P(-.06f, -.36f), P(-.14f, -.22f));
                Eyes(.08f, .22f, .055f, dark); L(dark, .05f, P(-.34f, -.02f), P(-.12f, .04f)); L(dark, .05f, P(.34f, -.02f), P(.12f, .04f)); L(dark, .04f, P(-.18f, .42f), P(.02f, .4f), P(.18f, .36f)); break;
            case "fen": // a deep hood and half-closed eyes
                F(tint.Darkened(.45f), P(-.68f, .72f), P(-.6f, -.1f), P(-.34f, -.6f), P(0, -.8f), P(.34f, -.6f), P(.6f, -.1f), P(.68f, .72f), P(.3f, .92f), P(-.3f, .92f)); F(dark, P(-.42f, .4f), P(-.4f, -.12f), P(-.2f, -.44f), P(0, -.52f), P(.2f, -.44f), P(.4f, -.12f), P(.42f, .4f), P(0, .66f));
                F(new("b88863"), P(-.32f, -.02f), P(-.16f, -.24f), P(.16f, -.24f), P(.32f, -.02f), P(.28f, .34f), P(0, .56f), P(-.28f, .34f)); Eyes(.07f, .14f, .045f, new("f2ead8")); L(dark, .05f, P(-.24f, .02f), P(-.05f, .03f)); L(dark, .05f, P(.24f, .02f), P(.05f, .03f)); F(new("e6e2d6"), P(-.18f, .3f), P(0, .26f), P(.18f, .3f), P(.1f, .56f), P(0, .74f), P(-.1f, .56f)); L(tint, .04f, P(-.6f, -.1f), P(-.34f, -.6f), P(0, -.8f), P(.34f, -.6f), P(.6f, -.1f)); break;
            default: // half a mask, a wide hat and a feather
                F(new("4a3a63"), P(-.55f, .82f), P(-.3f, .5f), P(.3f, .5f), P(.55f, .82f), P(.28f, .94f), P(-.28f, .94f)); F(new("e3b893"), P(-.34f, -.2f), P(.34f, -.2f), P(.32f, .3f), P(0, .62f), P(-.32f, .3f)); F(new("f4efe4"), P(-.36f, -.16f), P(0, -.16f), P(.04f, .12f), P(-.06f, .3f), P(-.3f, .26f));
                F(tint.Darkened(.3f), P(-.8f, -.2f), P(-.4f, -.32f), P(-.3f, -.66f), P(.26f, -.7f), P(.36f, -.34f), P(.8f, -.28f), P(.4f, -.12f), P(-.4f, -.08f)); F(new("f2c14e"), P(.3f, -.42f), P(.44f, -.74f), P(.72f, -.86f), P(.62f, -.6f), P(.4f, -.38f)); L(new("8a6a1e"), .02f, P(.32f, -.4f), P(.66f, -.8f));
                Eyes(.04f, .17f, .05f, dark); L(dark, .035f, P(-.12f, .38f), P(.04f, .42f), P(.2f, .32f)); break;
        }
    }
}
