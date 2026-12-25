using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>How the player's packages did in every fight, and the best of them.</summary>
    public DareBook Dares { get; set; } = new();
}

/// <summary>
/// One package in every fight the player has finished: how many of a hundred starts each is won with nobody steering, and what the latest change did to that.
/// It stands on the packages page beside "Against everyone". Pointing at a fight plays it in the page's picture, a click opens it in the lab.
/// </summary>
public partial class EveryFightCard : VBoxContainer
{
    const float High = 27, Step = 29.4f, Head = 24;
    /// <summary>Whether the page last showed this, so that it still does on the way back from the lab.</summary>
    public static bool On; static string _last = "";
    /// <summary>The player wants to work on this package, or a list has just been finished.</summary>
    public Action<Package>? Choose; public Action? Counted;

    sealed class Line { public Scenario S = null!; public int No; public Button B = null!; public Control Face = null!; public float To; public EveryFight.Row? R; public UInt128? Was; public bool Up;
        /// <summary>Whether it goes differently since the last change, as far as that is certain by now.</summary>
        public bool Turned => R is { Yours: false } r && Was is { } was && (r.Done ? EveryFight.Changed(was, r.Wins) : EveryFight.Plainly(was, r.Wins, r.Tried));
        public int Gain => R!.Rate - EveryFight.Count(Was ?? 0); }
    readonly LabView _view; readonly Label _caption; readonly bool _fighting; readonly List<Line> _lines = new(); readonly List<Control> _heads = new(); readonly Control _field = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly Label _big = Ui.Label("", 34), _how = Ui.Label("", 16, Ui.Dim, true); Button _best = null!; Control _bestFace = null!; readonly Control _bar = new() { CustomMinimumSize = new(0, 3), MouseFilter = MouseFilterEnum.Ignore };
    readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill }; Package? _p; EveryFight? _t, _check; int _drawn = -1; float _wide; bool _counted, _record, _sliding; string _from = "";
    static DareBook Book => Profile.I.Dares; bool Mine => _p != null && Book.Winner is { } b && DareBook.Mark(b) == DareBook.Mark(_p);

    /// <param name="view">The page's picture and the line under it.</param>
    /// <param name="fighting">There is a fight waiting behind the page, so a click must not lead away from it.</param>
    public EveryFightCard(LabView view, Label caption, bool fighting) { (_view, _caption, _fighting) = (view, caption, fighting); SizeFlagsVertical = SizeFlags.ExpandFill; AddThemeConstantOverride("separation", 8); }

    public override void _Ready()
    {
        var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 0); _how.CustomMinimumSize = new(360, 44); _how.AddThemeConstantOverride("line_spacing", 0); (_best, _bestFace) = MenuParts.Plate("Your best", ReadBest, 178, 64, "Read the package that won the most, or take it back"); _best.SizeFlagsVertical = SizeFlags.ShrinkCenter; _best.Visible = false; _bestFace.Draw += PaintBest;
        var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 12); var room = new MarginContainer().Fill(); room.AddThemeConstantOverride("margin_right", 10); _field.Fill(); _bar.Draw += PaintBar; this.With(top.With(words.With(_big, _how), _best), _bar, _scroll.With(room.With(_field))); _field.Resized += () => { if (_wide != _field.Size.X) { _wide = _field.Size.X; Place(true); } };
    }

    /// <summary>Every fight the player has seen to its end, won or lost.</summary>
    static List<Scenario> Fights() => Campaign.All.Concat(Challenges.All).Where(s => Profile.I.UnlockAll || Profile.Knows(s)).ToList();
    public static bool Any => Fights().Count > 0; static bool Hard(Scenario s) => ChallengesScreen.Has(s);

    /// <summary>Plays the whole list with this package. What is already known about its rules is only looked up.</summary>
    public void Take(Package p)
    {
        Stop(); if (_p?.Name != p.Name) _big.Text = "Playing them all..."; _p = p; Book.Open(EveryFight.Game(Profile.Tuning)); var fights = Fights(); if (!fights.SequenceEqual(_lines.Select(l => l.S))) Build(fights); var before = Book.Before(p); _from = before?.Name ?? ""; _t = new EveryFight(p, fights, Profile.Tuning, Book.Known(p)); (_drawn, _counted, _record) = (-1, false, false);
        foreach (var l in _lines) { l.Up = false; l.R = _t.Rows.First(r => r.Fight == l.S); l.Was = before is { } b && b.Wins.TryGetValue(l.S.Id, out var was) ? was : null; }
        Place(false); if (_t.Total == 0) Finish(); else _big.Modulate = _best.Modulate = new(1, 1, 1, .5f); Say(); Show(_lines.FirstOrDefault(l => l.S.Id == _last) ?? _lines.FirstOrDefault() ?? new Line { S = Campaign.All[0] });
    }
    /// <summary>Stops all work at once. Lists that were finished are kept.</summary>
    public void Stop() { _t?.Cancel(); _check?.Cancel(); _check = null; _ask = -1; }
    public override void _ExitTree() => Stop();
    /// <summary>Something else was in the picture meanwhile.</summary>
    public void Reset() { _take = null; _job = null; _round = 0; }
    /// <summary>How many fights a package wins, for the list of packages: only if exactly these rules have been tried.</summary>
    public static string Told(Package p) => !On || Book.Known(p) is not { Count: > 0 } known ? "" : $"Wins {known.Values.Count(EveryFight.Good)} of {known.Count}. ";

    // ------------------------------------------------------------------ the list

    void Build(List<Scenario> fights)
    {
        foreach (var l in _lines) l.B.QueueFree(); _lines.Clear(); Heads();
        foreach (var s in fights)
        {
            var l = new Line { S = s, No = (Hard(s) ? Challenges.All : Campaign.All).ToList().IndexOf(s) + 1 }; var (b, face) = MenuParts.Plate(s.Title, () => { _hover = null; Show(l); if (!_fighting) InLab(); }, 100, High); (l.B, l.Face) = (b, face); face.Draw += () => Paint(l); _field.AddChild(b); _lines.Add(l);
            b.MouseEntered += () => { _hover = l; _wait = .12f; }; b.MouseExited += () => { if (_hover == l) _hover = null; };
        }
        Place(true);
    }
    void Heads() { foreach (var h in _heads) h.QueueFree(); _heads.Clear(); }

    /// <summary>Says where every line belongs: what changed first, by how much, then the campaign, then the harder fights, and those that need the player's orders at the end.</summary>
    /// <param name="now">Puts them there at once instead of letting them slide.</param>
    void Place(bool now)
    {
        Heads(); if (_field.Size.X < 10) return; float y = 0, w = _field.Size.X; bool known = _lines.Any(l => l.Was != null && l.R is { Yours: false }) && (_counted || _lines.Any(l => l.Up)); var turned = !known ? [] : _lines.Where(l => l.Up).OrderByDescending(l => Math.Abs(l.Gain)).ToList(); var rest = _lines.Except(turned).ToList();
        Label Title(string s, Color c) { var h = MenuParts.Small(s, c, 14); _field.AddChild(h.At(2, y + 1)); _heads.Add(h); y += Head; return h; } void Put(IEnumerable<Line> all) { foreach (var l in all) { l.To = y; l.B.Size = new(w, High); l.B.CustomMinimumSize = new(w, High); if (now) l.B.Position = new(0, y); y += Step; } }
        bool other = _from != "" && _from != _p?.Name; _count = null; if (_lines.Count > 0) { var h = Title(!known ? "Can one package win them all?" : other ? turned.Count == 0 ? $"No clear difference from {_from}" : $"Different from {_from}" : turned.Count == 0 ? "No clear change since last time" : "Changed since last time", turned.Count == 0 && known ? Ui.Dim : Ui.Accent); if (turned.Count == 0) { _count = h; _plain = h.Text; Tell(); } } if (turned.Count > 0) { Put(turned); y += 4; _scroll.ScrollVertical = 0; }
        Put(rest.Where(l => !Hard(l.S))); var hard = rest.Where(l => Hard(l.S)).OrderBy(l => EveryFight.NeedsOrders(l.S)).ToList(); if (hard.Count > 0) { y += 3; Title("Harder fights", Ui.Dim); Put(hard); }
        string more = _lines.Count == 0 ? "Fight a fight to its end, won or lost, and it joins this list." : Campaign.All.Count - _lines.Count(l => !Hard(l.S)) is var left and > 0 ? $"{(left == 1 ? "One more joins" : $"{left} more join")} this list once you've fought {(left == 1 ? "it" : "them")} to the end." : ""; if (more != "") { var l = Ui.Label(more, 16, Ui.Dim, true); _field.AddChild(l.At(2, y + 2, w - 4, 44)); _heads.Add(l); y += 48; }
        _field.CustomMinimumSize = new(0, y - (Step - High)); _sliding = !now;
    }

    /// <summary>The line over the list says how far it is, until there is something to say about the result.</summary>
    void Tell() { if (_count != null && IsInstanceValid(_count)) _count.Text = _t is { Total: > 0 } t && !_counted ? $"PLAYING {t.Done:N0} OF {t.Total:N0}" : _plain; }
    Label? _count; string _plain = "";

    void Paint(Line l)
    {
        var c = l.Face; var f = ThemeDB.FallbackFont; float w = c.Size.X, mid = c.Size.Y / 2, y = mid + 6; if (l.R is not { } r) return; bool won = r.Done && EveryFight.Good(r.Wins), turned = l.Up; int was = EveryFight.Count(l.Was ?? 0); if (won) IconBtn.Paint(c, Glyph.Tick, new(15, mid), 5.5f, Ui.Good);
        c.DrawString(f, new(24, y), l.No.ToString(), HorizontalAlignment.Right, 24, 16, Ui.Dim); c.DrawString(f, new(58, y), l.S.Title, HorizontalAlignment.Left, 222, 17, r.Yours ? Ui.Dim : Ui.Text); void Right(string s, Color k, int size) => c.DrawString(f, new(0, y), s, HorizontalAlignment.Right, w - 12, size, k); if (r.Yours) { Right("Needs your orders", Ui.Quiet, 16); return; }
        // A notch at the half marks what it takes for the fight to count as won.
        const float len = 150, thick = 10; float x = w - 100 - len; var at = new Rect2(x, mid - thick / 2, len, thick); c.DrawRect(at, Ui.Inset); void Fill(float a, float b, Color k) => c.DrawRect(new(x + len * a / 100, at.Position.Y, len * (b - a) / 100, thick), k); var tint = won ? Ui.Good.Darkened(.25f) : MenuParts.Steel.Darkened(.3f); int n = r.Rate;
        if (turned) { Fill(0, Math.Min(n, was), r.Done ? tint : tint.Darkened(.35f)); if (n > was) Fill(was, n, Ui.Good); else Fill(n, was, Ui.Bad with { A = .4f }); } else { Fill(0, n, r.Done ? tint : tint.Darkened(.35f)); if (!r.Done && l.Was != null) c.DrawRect(new(x + len * was / 100 - 1, mid - 8, 2, 16), Ui.Accent with { A = .7f }); } c.DrawLine(new(x + len / 2, mid - 8), new(x + len / 2, mid + 8), new(1, 1, 1, .5f), 1.5f);
        if (r.Played == 0) Right("...", Ui.Dim, 17); else if (turned) Right($"{was} to {n}", (n > was ? Ui.Good : Ui.Bad) with { A = r.Done ? 1 : .7f }, 18); else Right($"{n}", !r.Done ? Ui.Dim : won ? Ui.Text : Ui.Dim.Lightened(.15f), 18); if (l == _shown) c.DrawRect(new(0, 0, 3, c.Size.Y), Ui.Accent);
    }

    // ------------------------------------------------------------------ the dare

    void Say()
    {
        _big.Visible = _how.Visible = _bar.Visible = _lines.Count > 0; if (_t is not { } t) return; if (_counted) { _big.Text = $"Wins {t.Won} of {t.Of}"; _big.Modulate = _best.Modulate = Colors.White; } bool all = _counted && t.Won == t.Of && t.Of >= Campaign.All.Count; _big.AddThemeColorOverride("font_color", _record || all ? Ui.Good : Ui.Text);
        int gain = _counted ? More() ?? 0 : 0; string than = _from != "" && _from != _p?.Name ? _from : "before your last change"; string[] few = ["", "One", "Two", "Three", "Four", "Five", "Six"]; string N(int n) => n < few.Length ? few[n] : n.ToString();
        _how.Text = all ? "Every one of them, with nobody steering. We didn't think a package could." : _record ? "That's a new best. Nothing you've tried has won that many before." : gain != 0 ? $"{N(Math.Abs(gain))} {(gain > 0 ? "more" : "fewer")} than {than}. {EveryFight.Enough} of {EveryFight.Starts} starts win a fight." : $"Wins in {EveryFight.Starts} slightly different starts, nobody steering. {EveryFight.Enough} is enough."; _how.AddThemeColorOverride("font_color", _record || all ? Ui.Text : Ui.Dim); _best.Visible = Book.Best is { Won: > 0 } && _lines.Count > 0; _bestFace.QueueRedraw();
    }
    void PaintBest()
    {
        if (Book.Best is not { } b) return; var f = ThemeDB.FallbackFont; float w = _bestFace.Size.X; bool old = _check != null || _t != null && _counted && Book.Stale(_t); _bestFace.DrawString(Ui.Heading, new(0, 28), $"Your best: {(old ? "..." : b.Won)}", HorizontalAlignment.Center, w, 21, Mine ? Ui.Good : Ui.Text);
        string name = b.Name; while (name.Length > 4 && MenuParts.Width(f, name, 15) > w - 20) name = name[..^4] + "..."; _bestFace.DrawString(f, new(0, 50), name, HorizontalAlignment.Center, w, 15, Ui.Dim);
    }
    void PaintBar() { _bar.DrawRect(new(0, 1, _bar.Size.X, 1), Ui.Line); if (_t is { } t && !_counted && t.Total > 0) _bar.DrawRect(new(0, 0, _bar.Size.X * t.Share, 3), Ui.Accent); }

    /// <summary>The package that set the record, to read or to go on from.</summary>
    void ReadBest()
    {
        if (Book.Winner is not { } p) return; string mark = DareBook.Mark(p); var have = Profile.Mine.Concat(Profile.Shelf.Game().Concat(Profile.Shelf.Foes()).Select(x => x.P)).FirstOrDefault(x => DareBook.Mark(x) == mark);
        PackagePicker.Read(this, p, Mine ? "Go on with it" : "Work on this one", () => { if (have == null) { have = p.Clone(); have.Name = PackageEditor.FreeName(p.Name); Profile.Mine.Add(have); Profile.Save(); } Choose?.Invoke(have); });
    }

    /// <summary>Moves a fight to the top as soon as it is certain that the last change did something to it.</summary>
    void Watch() { bool any = false; foreach (var l in _lines) if (!l.Up && l.Turned) any = l.Up = true; if (any) Place(false); }
    /// <summary>How many more fights are won than before the last change. Nothing if they were not all played then.</summary>
    int? More() => _lines.Any(l => l.R is { Yours: false } && l.Was == null) ? null : _t!.Won - _lines.Count(l => l.R is { Yours: false } && EveryFight.Good(l.Was!.Value));

    /// <summary>The list is complete: it is written down, compared with the best, and put in order.</summary>
    void Finish()
    {
        _counted = true; var t = _t!; foreach (var l in _lines) l.Up = l.Turned; Book.Note(t); if (!Book.Stale(t)) Judge(); else if (Book.Winner is { } b) _check = new EveryFight(b, _lines.Select(l => l.S), Profile.Tuning, Book.Known(b)); else { Book.Best = null; Judge(); }
        if (Main.Auto != null) GD.Print($"auto: every fight with {t.Package.Name}: wins {t.Won} of {t.Of} in {t.Took:0.0} s. {string.Join(", ", t.Rows.Where(r => !r.Yours).Select(r => $"{r.Fight.Id} {r.Won}"))}"); Place(false); Say(); Counted?.Invoke();
    }
    void Judge() { if (_t is not { Of: > 0 } t) return; if (Book.Beats(t)) { _record = true; Sfx.Play("win", .7f); } Profile.Save(); }

    // ------------------------------------------------------------------ the picture

    Line? _shown, _hover; float _wait, _ask = -1, _hold; Task<Take>? _job; Take? _take; double _acc; int _start, _round;
    void Show(Line? l) { if (_shown == l && l != null && _take != null && _ask < 0 && _job == null && _take.Fight.Fingerprint() == Set()?.Fingerprint()) return; _shown = l; if (l != null) { _last = l.S.Id; _ask = .05f; } foreach (var x in _lines) x.Face.QueueRedraw(); }
    /// <summary>The fight on show, with the very package that is being worked on.</summary>
    public LabFight? Set() => _shown != null && _p != null ? EveryFight.Setup(_shown.S, _p) : null;
    /// <summary>Opens it in the lab. A fight that needs the player's orders opens the way the player fought it.</summary>
    public void InLab() { if (_shown is not { } l || Set() is not { } f) return; Profile.Save(); PackagesScreen.Hide(); Main.I.Show(EveryFight.NeedsOrders(l.S) ? LabScreen.ForCampaign(l.S) : new LabScreen(f)); }

    static List<int> Squads(Scenario s) => Enumerable.Range(0, s.Squads.Count).Where(i => s.Squads[i] is { Team: 0, At: <= 0 } q && q.Kind.IsSoldier()).ToList();
    /// <summary>Begins the fight on show again. Where squads stand on roads of their own, each round follows the next one.</summary>
    void Begin()
    {
        if (_take is not { } t) return; _acc = _hold = 0; var s = t.Fight.Scenario; var us = Squads(s); bool apart = us.Count > 1 && us.Max(i => s.Squads[i].Y) - us.Min(i => s.Squads[i].Y) > 16; int near = apart ? us[_round++ % us.Count] : -1; _view.Near = near < 0 ? [] : [near];
        // It starts shortly before the squad in the picture meets somebody.
        int meet = t.Rec.Frames.FindIndex(f => f.Units.Any(u => u.Team == 0 && (near < 0 || t.SquadOf.GetValueOrDefault(u.Id, -1) == near) && f.Units.Any(e => e.Team == 1 && System.Numerics.Vector2.Distance(e.Pos, u.Pos) < 11))); _view.Seek(Math.Max(0, meet - 30));
    }
    /// <summary>How a fight in the picture ended, in one line.</summary>
    public static string End(Take t)
    {
        var r = t.Result; var s = t.Fight.Scenario; if (!r.Won && EveryFight.NeedsOrders(s) && !t.Fight.FollowsPlayer) return "Lost. This one needs your orders."; if (r.Won) return $"Won, with {r.Left} of {r.Started} left."; int past = t.Rec.Frames[^1].GotPast; if (past > s.LetPast && s.Gates.Length > 0) return past == 1 ? "Lost. One got through the gate." : $"Lost. {past} got through the gate.";
        return r.Left > 0 ? s.Squads.Any(q => q.Protect) ? "Lost. Your depot fell." : "Ran out of time." : $"Lost. {r.EnemyLeft} of theirs left.";
    }

    public override void _Process(double dt)
    {
        if (!Visible) return; if (_t is { } t)
        {
            if (t.Error is { } e) { GD.PushError(e.ToString()); _t = null; return; } if (t.Done != _drawn) { _drawn = t.Done; if (!_counted) Watch(); Tell(); foreach (var l in _lines) l.Face.QueueRedraw(); _bar.QueueRedraw(); } if (!_counted && t.Finished) Finish();
            if (_check is { } c) { if (c.Error is { } bad) { GD.PushError(bad.ToString()); _check = null; } else if (c.Finished) { _check = null; Book.Renew(c); Judge(); Say(); Counted?.Invoke(); } }
        }
        if (_sliding) { _sliding = false; float k = 1 - MathF.Exp(-(float)dt * 9); foreach (var l in _lines) { float y = l.B.Position.Y, to = MathF.Abs(l.To - y) < .6f ? l.To : Mathf.Lerp(y, l.To, k); l.B.Position = new(0, to); _sliding |= to != l.To; } }
        if (_hover != null && (_wait -= (float)dt) <= 0) { var h = _hover; _hover = null; Show(h); }
        if (_ask >= 0 && (_ask -= (float)dt) < 0 && Set()?.Snapshot() is { } f) { var tune = Profile.Tuning.Clone(); ulong seed = Typical(); BattleView.Ready(); _job = Task.Run(() => { BattleView.Ready(f.Scenario); return new Take(f, tune, seed); }); }
        if (_job is { IsCompleted: true } j) { _job = null; if (j.IsFaulted) GD.PushError(j.Exception!.ToString()); else { bool same = _take?.Fight.Scenario == j.Result.Fight.Scenario; _take = j.Result; if (!same) _round = 0; else if (_round > 0) _round--; _view.Load(_take); Begin(); } }
        if (_take == null || Modal.Top != null || TuningPanel.Showing) return; _acc += Math.Min(dt, .1); bool on = true; while (_acc >= World.Dt) { _acc -= World.Dt; if (on = _view.Step()) continue; if ((_hold += World.Dt) > 2) Begin(); }
        _view.Render(on ? (float)(_acc / World.Dt) : 1, on ? (float)dt : 0, (float)dt); var r = _take.Result; string say = on ? $"{_p?.Name} in {_take.Fight.Scenario.Title}" : End(_take); if (_caption.Text != say) { _caption.Text = say; _caption.AddThemeColorOverride("font_color", on ? Colors.White : r.Won ? Ui.Good : Ui.Bad); }
    }
    /// <summary>A start that goes the way most of them do, once that is known.</summary>
    ulong Typical() { if (_shown?.R is not { Done: true } r) return 1; bool won = r.Won >= EveryFight.Enough; var wins = r.Wins; for (int i = 0; i < EveryFight.Starts; i++) if ((wins >> i & 1) != 0 == won) return (ulong)i + 1; return 1; }
}
