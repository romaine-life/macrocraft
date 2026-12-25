using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The search for what won one fight. It runs beside the game, and nobody waits for it.</summary>
public sealed class WonFight(WonBy search, CancellationToken stop)
{
    public readonly WonBy Search = search; readonly Task<WonWith?> _looking = Start(search, stop); static readonly System.Diagnostics.Stopwatch Since = new();
    // The game may be closed at any moment, and nothing of ours may still be running while the engine is taken apart. By then the search has been told to stop.
    static Task? _last; static WonFight() => ((SceneTree)Engine.GetMainLoop()).Root.TreeExiting += () => { if (_last is { } t) Task.WaitAny([t], 1000); };
    /// <summary>Milliseconds until the answer was there.</summary>
    public static long Took { get; private set; }
    static Task<WonWith?> Start(WonBy search, CancellationToken stop)
    {
        // Scripted games run many at a time and slowly, so there it may take as long as it needs.
        float patience = Main.Auto == null ? WonBy.Patience : 30; Since.Restart(); var t = Task.Run(() => { try { return search.Look(stop, patience); } finally { Took = Since.ElapsedMilliseconds; } }, stop); _last = t; return t;
    }
    public bool Looking => !_looking.IsCompleted; public void Wait() { try { _looking.Wait(40000); } catch (AggregateException) { } }
    public WonWith? Found => _looking.IsCompletedSuccessfully ? _looking.Result : null; public Exception? Wrong => _looking.Exception?.GetBaseException();
}

// After a win the game plays the fight again without each change of package, to say which one won it. See sim/WonBy.cs.
public partial class BattleScreen
{
    /// <summary>What won this fight, or null where nothing is claimed.</summary>
    public WonFight? Winning { get; private set; }

    /// <summary>
    /// Called when a fight ends. Only for fights that the player won from the start. Where there is a base, what was built decides as much as any key.
    /// What the player wrote is looked for wherever packages can be changed. What else won it is only said about fights that are always the same.
    /// </summary>
    void LookWhatWon()
    {
        Winning = null; if (World.Winner != 0 || TookOverAt != null || Sc.Economy || Sc.FullBase) return; bool known = GetType() == typeof(BattleScreen) && Campaign.All.Concat(Challenges.All).Any(x => x.Id == Sc.Id); if (!known && !Sc.CanEdit) return;
        var book = new OrderBook(Sc, World.T, World.Log, Slots, _endAt, Groups.Past); var from = Sc.Given.Concat(PackagePicker.Shipped()).Concat(PackagePicker.Enemies().Select(e => e.P)).Concat(Profile.Mine.Select(p => p.Clone())).ToList(); Package? Made(string name) => from.Find(p => p.Name == name);
        if (known || WonBy.Own(book, Made).Count > 0) Winning = new(new(book, Made) { OnlyLines = !known }, (_stopLooking = new()).Token);
    }
    /// <summary>The sentence itself. The result and the replay say it in the same words.</summary>
    public string? WonWords => Winning?.Found?.Text;
    /// <summary>The replay from three seconds before the moment that won it.</summary>
    public void WatchWhatWon(WonWith w) => StartReplay(Math.Max(0, w.At - 3 * World.Rate));

    /// <summary>For scripted runs, which do not wait for the result card.</summary>
    public string WonReport() { if (Winning is not { } x) return ""; x.Wait(); return $" won by: {x.Wrong?.Message ?? x.Found?.Text ?? (x.Search.GaveUp ? "gave up" : x.Search.Differs ? "did not come out the same" : "nothing proven")}{string.Concat(x.Found?.Lines.Select(l => $" | {l.Words} (was: {l.WordsThen ?? "new"})") ?? [])} [{x.Search.Fights} fights, {WonFight.Took} ms, changes: {string.Join(", ", x.Search.Changes.Select(c => (c.Late ? "" : "went in ") + c.InWords))}]"; }
}

/// <summary>
/// The first words on the result of a win: what won it, proven by playing the fight again without it. A click watches it. There is room for them from the start, and they fade in when they are known.
/// If nothing could be proven, one line that only counts stands here instead.
/// </summary>
public partial class WonByLine : VBoxContainer
{
    readonly BattleScreen _b; bool _told, _asking; WonByLine(BattleScreen b) { _b = b; AddThemeConstantOverride("separation", 4); }

    /// <summary>Puts it where the counting lines are. They stay where nothing is being looked for.</summary>
    public static void InPlaceOf(WhyLines counts, BattleScreen b)
    {
        if (b.Winning == null) return; counts.Visible = false; var into = counts.GetParent(); var line = new WonByLine(b) { CustomMinimumSize = counts.CustomMinimumSize }; into.AddChild(line); into.MoveChild(line, counts.GetIndex());
    }
    public override void _Ready() => _Process(0);
    public override void _Process(double d)
    {
        if (_b.Winning is not { Looking: false } x || _b.Story is not { } s || _told && _asking == _b.Asking) return; bool first = !_told; _told = true; _asking = _b.Asking; this.Clear();
        if (x.Wrong is { } e and not System.OperationCanceledException) GD.PushError(e.ToString()); if (first && Main.Auto != null) GD.Print($"auto:{_b.WonReport()}");
        // What nearly lost a close win has been proven too, so it stays, in second place.
        if (x.Found is { } w) { AddChild(w.Lines.Count > 0 ? new OwnLinePlate(_b, w, !first) : new Sentence(_b, w)); if (s.Cause != null) AddChild(Ui.Label(s.Lines[0], 18, Ui.Dim, true)); } else for (int i = 0; i < (s.Cause != null || x.Search.OnlyLines ? s.Lines.Count : Math.Min(1, s.Lines.Count)); i++) AddChild(Ui.Label(s.Lines[i], i == 0 ? 22 : 19, null, true));
        if (first && d > 0) { Modulate = Colors.Transparent; CreateTween().TweenProperty(this, "modulate:a", 1f, .25f); }
    }

    /// <summary>What it was in colour, and how that is known after it.</summary>
    sealed partial class Sentence : RichTextLabel
    {
        readonly BattleScreen _b; readonly WonWith _w; bool _over;
        public Sentence(BattleScreen b, WonWith w)
        {
            _b = b; _w = w; BbcodeEnabled = FitContent = true; ScrollActive = false; SizeFlagsHorizontal = SizeFlags.ExpandFill; bool large = w.Text.Length <= 84; AddThemeFontSizeOverride("normal_font_size", large ? 22 : 19); if (large) AddThemeFontOverride("normal_font", Ui.Heading); Say();
            if (w.At < 0) { MouseFilter = MouseFilterEnum.Ignore; return; } MouseDefaultCursorShape = CursorShape.PointingHand; TooltipText = "Watch it in the replay"; MouseEntered += () => { _over = true; Say(); }; MouseExited += () => { _over = false; Say(); };
        }
        // A package can be called anything, square brackets included.
        void Say() => Text = $"[color=#{(_over ? Ui.Accent.Lightened(.35f) : Ui.Accent).ToHtml(false)}]{_w.What.Replace("[", "[lb]")}[/color] {(_over ? $"[color=#ffffff]{_w.Proof}[/color]" : _w.Proof)}";
        public override void _GuiInput(InputEvent e) { if (_w.At >= 0 && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { AcceptEvent(); Sfx.Play("click"); _b.WatchWhatWon(_w); } }
    }

    /// <summary>The longest way to say it that still fits.</summary>
    public static string Fits(string[] ways, float wide, Func<string, float> measure) { foreach (string s in ways) if (measure(s) <= wide) return s; return ways.Length > 0 ? ways[^1] : ""; }
}
