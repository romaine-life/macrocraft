using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the player thinks of the sounds: one line for each he has marked, in a text file next to the save.</summary>
public static class SoundMarks
{
    /// <summary>A scripted game has a save of its own, and so it has marks of its own.</summary>
    public static string File { get { string save = System.IO.Path.GetFileNameWithoutExtension(Profile.File); return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Profile.File)!, (save == "save" ? "" : save + "-") + "sound-marks.txt"); } }
    static Dictionary<string, bool>? _all; /// <summary>Why the marks could not be written, or null.</summary>
    public static string? Trouble;
    static Dictionary<string, bool> All
    {
        get
        {
            if (_all != null) return _all; _all = new(); try { if (System.IO.File.Exists(File)) foreach (var line in System.IO.File.ReadLines(File)) { var w = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries); if (w.Length > 1 && w[0] is "good" or "bad") _all[w[1]] = w[0] == "good"; } } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Trouble = e.Message; } return _all;
        }
    }
    public static bool? Of(string id) => All.TryGetValue(id, out bool good) ? good : null;
    public static int Count(bool good) => All.Values.Count(v => v == good);
    /// <summary>The same mark again takes it away.</summary>
    public static void Set(string id, bool good, Func<string, string> says)
    {
        if (Of(id) == good) All.Remove(id); else All[id] = good; Trouble = null;
        try { System.IO.File.WriteAllLines(File, All.OrderBy(m => m.Value).ThenBy(m => m.Key, StringComparer.Ordinal).Select(m => $"{(m.Value ? "good" : "bad"),-5}{m.Key,-20} {says(m.Key)}").Prepend($"# Sounds marked on the Listen page of Macrocraft, last on {DateTime.Now:yyyy-MM-dd HH:mm}. The second word is the name of the sound in the code.")); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Trouble = e.Message; }
    }
    /// <summary>For a scripted game that is over.</summary>
    public static void Forget() { if (System.IO.Path.GetFileName(File) != "sound-marks.txt") System.IO.File.Delete(File); }
}

/// <summary>Every sound of the game on one page. A click plays it as loud as it is in a fight, and one key says whether it is good. Reached from the sound part of the settings.</summary>
public partial class ListenSheet : VBoxContainer
{
    sealed record Item(string Id, string Group, string Says, Action Play, Button B);
    readonly List<Item> _all = new(); readonly Label _now = Ui.Label("", 18), _where = Ui.Label("", 17, Ui.Dim), _count = Ui.Label("", 18, Ui.Dim); int _on = -1; string _note = "";
    /// <summary>The ten seconds of battle: what the fight sounds like, worked out on the side, and what the player would hear on top of it.</summary>
    System.Threading.Tasks.Task<List<BattleMix.Moment>>? _making; double _t = -1; int _next; readonly Queue<(float At, Action Do)> _extra = new();
    const float Wide = 292, Tall = 30, Who = 112;
    public static Sheet Open() => new("Listen", new ListenSheet());

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 12); AddChild(MenuParts.WithKeys("Click a sound to hear it. Then press ‹G› if it is good or ‹B› if it is bad. The same key again takes the mark away.", 18, Ui.Dim)); var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 18); AddChild(cols);
        VBoxContainer Col(float more = 0) { var v = new VBoxContainer { CustomMinimumSize = new(Wide + more, 0) }; v.AddThemeConstantOverride("separation", 1); cols.AddChild(v); return v; }
        void Head(VBoxContainer v, string name) { if (v.GetChildCount() > 0) v.AddChild(new Control { CustomMinimumSize = new(0, 12) }); v.AddChild(Skin.Cap(name)); }
        void Group(VBoxContainer v, SoundGroup g, string name) { Head(v, name); foreach (var s in Synth.List.Where(s => s.On == g && Speaker(s.Name) == null)) Add(v, s.Name, name, s.Says, () => One(s)); }
        var a = Col(); Group(a, SoundGroup.Weapons, "Weapons"); Group(a, SoundGroup.Interface, "Interface");
        var b = Col(); Group(b, SoundGroup.Hits, "Hits and deaths"); Head(b, "Music"); foreach (var (id, says) in Music.Pieces) Add(b, "music-" + id, "Music", says, () => { if (!Music.Listen(id)) Later("It is still being written, and starts by itself."); });
        var c = Col(); Group(c, SoundGroup.Alarms, "Alarms"); Head(c, "All together"); Add(c, "battle-mix", "All together", "Ten seconds of battle", Battle, big: true); var about = Ui.Label("Eighty against eighty, with music, a horn, a warning, two orders and a package call.", 17, Ui.Dim, true); about.CustomMinimumSize = new(Wide, 0); c.AddChild(about);
        var d = Col(44); Head(d, "Squads answer");
        foreach (var g in Synth.List.Where(s => Speaker(s.Name) != null).GroupBy(s => Speaker(s.Name)!.Value))
        {
            string name = GuideWords.Name(g.Key); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 2); var who = Ui.Label(name, 17); who.CustomMinimumSize = new(Who, 0); d.AddChild(row.With(who)); foreach (var s in g) { bool told = s.Name.StartsWith("go"); Add(row, s.Name, "Squads answer", $"{name}, {(told ? "sent off" : "picked")}", () => One(s), told ? "Sent off" : "Picked"); }
        }
        Head(d, "Orders"); foreach (var s in Synth.List.Where(s => s.On == SoundGroup.Orders && Speaker(s.Name) == null)) Add(d, s.Name, "Orders", s.Says, () => One(s));
        void Call(VBoxContainer v, string name, Package? p) => Add(v, "call-" + name.ToLowerInvariant().Replace(' ', '-'), "Package calls", name, () => Calls.Show(p));
        var known = Packages.Starter().Append(Packages.Guard()).Append(Packages.LongLeash()).Append(Packages.TimidKite()).ToList(); Head(d, "More package calls"); foreach (var p in Shelf.Shipped().Where(p => known.All(k => k.Name != p.Name))) Call(d, p.Name, p);
        var e = Col(); Head(e, "Package calls"); foreach (var p in known) Call(e, p.Name, p); Call(e, "Manual", null);
        _where.Text = $"Your marks are kept in {SoundMarks.File}. When you are done, just say \"read my marks\"."; AddChild(new Hairline(Ui.Line)); AddChild(new HBoxContainer { CustomMinimumSize = new(0, 28) }.With(_now.Fill(), _count)); AddChild(_where);
        Sfx.Listen(true); Music.Quiet = true; TreeExiting += () => { Sfx.Listen(false); Music.Listen(null); Music.Quiet = false; }; _making = System.Threading.Tasks.Task.Run(BattleMix.Make); Show_();
    }
    /// <summary>Whose answer this is, or null.</summary>
    static UnitKind? Speaker(string sound) { foreach (var k in Enum.GetValues<UnitKind>()) if (sound == Synth.AnswerOf(k, false) && sound != "click" || sound == Synth.AnswerOf(k, true) && sound != "click") return k; return null; }

    void Add(Container to, string id, string group, string says, Action play, string? shown = null, bool big = false)
    {
        int i = _all.Count; var b = new Button { Text = shown ?? says, Alignment = big ? HorizontalAlignment.Center : HorizontalAlignment.Left, FocusMode = FocusModeEnum.None, ClipText = true, CustomMinimumSize = new(0, big ? 48 : Tall) }.Fill(); b.AddThemeFontSizeOverride("font_size", big ? 19 : 17);
        if (!big) foreach (var (state, fill) in new[] { ("normal", Colors.Transparent), ("hover", Ui.Hover), ("pressed", Ui.Ink) }) { var box = Ui.Box(fill, 2); box.ContentMarginLeft = 8; box.ContentMarginRight = 24; box.ContentMarginTop = box.ContentMarginBottom = 0; b.AddThemeStyleboxOverride(state, box); }
        b.Pressed += () => Hear(i); b.Draw += () => { if (i == _on) b.DrawRect(new(0, 3, 3, b.Size.Y - 6), Ui.Accent); if (SoundMarks.Of(id) is { } good) IconBtn.Paint(b, good ? Glyph.Tick : Glyph.Cross, new(b.Size.X - 13, b.Size.Y / 2), 6, good ? Ui.Good : Ui.Bad); }; b.SetMeta("says", says); to.AddChild(b); _all.Add(new(id, group, says, play, b));
    }
    void Hear(int i) { Stop(); _on = i; _note = ""; _soon = -1; _all[i].Play(); Show_(); }
    /// <summary>What was asked for before it was ready, or -1. It is tried again until it plays, or until something else is asked for.</summary>
    int _soon = -1; double _again;
    void Later(string why) { _note = why; _soon = _on; _again = .3; }
    void Stop() { _t = -1; _extra.Clear(); Music.Listen(null); Sfx.Quiet(); }
    /// <summary>On the same way as in a fight, so that the ground answers a shot here as it does there.</summary>
    static void One(Synth.Listed s) { if (s.Name is "stroke" or "loose") Calls.Stroke(s.Name == "loose"); else if (s.Battle && !Sfx.IsSignal(s.Name)) { Sfx.Among(s.Name, s.Gain, 1, 0, true); Sfx.Volley(); } else Sfx.Play(s.Name, s.Name is "win" or "lose" ? .99f : s.Gain); }
    string Says(string id) => _all.FirstOrDefault(x => x.Id == id) is { } x ? $"{x.Group}: {x.Says}" : "";

    void Show_()
    {
        foreach (var x in _all) x.B.QueueRedraw(); int good = SoundMarks.Count(true), bad = SoundMarks.Count(false); _count.Text = good + bad == 0 ? "Nothing is marked yet." : $"{good} good, {bad} bad"; string? off = _on < 0 ? null : Off(_all[_on]);
        _now.Text = SoundMarks.Trouble is { } why ? $"The marks could not be saved: {why}" : off != null ? $"{Says(_all[_on].Id)}. You can't hear it: \"{off}\" stands at 0% in the settings." : _on < 0 ? _note != "" ? _note : "The arrow keys go from sound to sound. Space plays one again." : $"{Says(_all[_on].Id)}. {(SoundMarks.Of(_all[_on].Id) is { } m ? m ? "You marked it as good." : "You marked it as bad." : "No mark yet.")} {(_note != "" ? _note : "Space plays it again.")}";
    }

    /// <summary>The slider in the settings that keeps this one silent, or null.</summary>
    static string? Off(Item x)
    {
        if (Profile.I.Set.Loud <= 0) return "All sound"; if (x.Group == "Music") return x.Id == "music-room" ? Sfx.Volume <= 0 ? "Battle" : null : Music.Volume <= 0 ? "Music" : null; if (x.Group == "Package calls") return Calls.On ? null : "Package calls";
        return x.Id == "battle-mix" ? Sfx.Volume <= 0 ? "Battle" : null : Synth.OfBattle(x.Id) ? Sfx.Volume <= 0 ? "Battle" : null : Sfx.Buttons <= 0 ? "Buttons and warnings" : null;
    }
    /// <summary>The nearest sound in the columns to the right (1) or to the left (-1).</summary>
    int Beside(int step)
    {
        if (_on < 0) return 0; var at = _all[_on].B.GetGlobalRect(); int best = _on; float least = float.MaxValue;
        for (int i = 0; i < _all.Count; i++) { var r = _all[i].B.GetGlobalRect(); float over = (r.Position.X - at.Position.X) * step, far = over + 3 * MathF.Abs(r.GetCenter().Y - at.GetCenter().Y); if (over > 20 && far < least) { least = far; best = i; } } return best;
    }

    /// <summary>The fight itself comes from the rules; what the player would hear on top of it is set here.</summary>
    void Battle()
    {
        if (_making is { IsFaulted: true }) { _note = "It could not be set up."; return; } if (_making is not { IsCompletedSuccessfully: true } || !Music.Listen("mix")) { Later("It is still being set up, and starts by itself."); return; } _t = 0; _next = 0;
        foreach (var x in new (float, Action)[] { (.8f, () => Sfx.Answer(UnitKind.Rifle, false, 8)), (1.5f, () => Sfx.Answer(UnitKind.Rifle, true, 8)), (3f, () => { Music.StepBack(1.1f); Sfx.Play("horn", .95f, 1, .5f); }), (3.7f, () => Calls.Blow(Packages.Kite(), () => -.3f)), (4.4f, () => { Sfx.Play("hound", .52f, 1, .5f); Sfx.Play("roar", .5f, 1, .5f); }), (6.2f, () => Sfx.Play("trouble", .8f)), (7.4f, () => Sfx.Answer(UnitKind.Brawler, false, 8)), (8.1f, () => Sfx.Answer(UnitKind.Brawler, true, 8)) }) _extra.Enqueue(x);
    }
    public override void _Process(double dt)
    {
        if (_soon >= 0 && (_again -= dt) <= 0) Hear(_soon);
        if (_t < 0 || _making is not { IsCompletedSuccessfully: true }) return; var mix = _making.Result; _t += dt; bool any = false; while (_next < mix.Count && mix[_next].At <= _t) { var m = mix[_next++]; Sfx.Among(m.Cue.Name, m.Cue.Gain, m.Cue.Pitch, m.Side, m.Near, m.Cue.Late); any = true; } if (any) Sfx.Volley(); while (_extra.Count > 0 && _extra.Peek().At <= _t) _extra.Dequeue().Do();
        if (_t > BattleMix.Secs + .4f) { _t = -1; Music.LetGo(); }
    }
    public override void _Input(InputEvent e)
    {
        if (Main.I.GetChildren().OfType<Sheet>().LastOrDefault() is { } top && !top.IsAncestorOf(this) || Modal.Top != null || e is not InputEventKey { Pressed: true } k || k.CtrlPressed || k.AltPressed) return; int step = k.Keycode switch { Key.Down => 1, Key.Up => -1, _ => 0 };
        if (step != 0) Hear(((_on < 0 ? step > 0 ? -1 : 0 : _on) + step + _all.Count) % _all.Count); else if (k.Keycode is Key.Left or Key.Right) { int to = Beside(k.Keycode == Key.Right ? 1 : -1); if (to != _on) Hear(to); } else if (k.Echo) return; else if (k.Keycode == Key.Space) Hear(_on >= 0 ? _on : _all.FindIndex(x => x.Id == "battle-mix"));
        else if (k.Keycode is Key.G or Key.B) { if (_on < 0) _note = "Click a sound first."; else SoundMarks.Set(_all[_on].Id, k.Keycode == Key.G, Says); Show_(); } else return; GetViewport().SetInputAsHandled();
    }
}
