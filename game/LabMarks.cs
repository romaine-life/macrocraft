using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// The orders the player gave in the fight they came from, as marks under the timeline. Moving one, or leaving it out, is a change like any other: the run and the hundred starts play again.
public partial class LabScreen
{
    OrderMarks? _marks; Task<OrderMarks>? _reading; readonly MarkRows _rows = new(); readonly ScrollContainer _shelf = new() { Visible = false, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; readonly Label _share = Ui.Label("Strength  ", 15, Ui.Quiet); int _lookFrom;
    readonly Label _hands = Ui.Label("", 18, null, true); bool _read; Batch? _alone; Test? _aloneFor, _aloneSeen; LabFight? _aloneNext; string _aloneKey = "", _aloneWant = ""; bool _aloneTold;

    /// <summary>The timeline with a row for each squad under it. All of them start at the same place, so a mark stands right under its moment.</summary>
    Control Marked(Timeline time)
    {
        _share.CustomMinimumSize = new(MarkRows.Left, 0); _share.HorizontalAlignment = HorizontalAlignment.Right; _share.SizeFlagsVertical = SizeFlags.ShrinkCenter; _share.Visible = false; var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 0); _under.AddThemeConstantOverride("separation", 4);
        _rows.Sought += i => { Seek(i); _play = false; }; _rows.Moved += Put; _rows.Asked += EveryMoment; _rows.Closer += time.Closer; _hands.MouseFilter = MouseFilterEnum.Stop; _hands.Visible = false; TreeExiting += () => _alone?.Cancel(); _shelf.AddChild(_rows.Fill()); _under.AddChild(_shelf); return top.With(_share, time);
    }

    /// <summary>Keeps the rows and the score without orders up to date. Called for every picture.</summary>
    void Marks()
    {
        if (_fight.Played == null) return; if (_marks == null && _reading == null) { var f = _fight.Snapshot(); var t = Profile.Tuning.Clone(); _reading = Task.Run(() => OrderMarks.Of(f, t)); }
        if (_reading is { IsCompleted: true } j && !_read)
        {
            _read = true; if (j.Exception != null) { GD.PushError(j.Exception.ToString()); return; } _marks = _rows.Marks = j.Result; _rows.Squads = Marked(); _rows.CustomMinimumSize = new(0, _rows.Squads.Length * MarkRows.Tall); _shelf.CustomMinimumSize = new(0, Math.Min(5, _rows.Squads.Length) * MarkRows.Tall); var keys = Profile.SlotsFor(Sc);
            foreach (var m in _marks.All) _rows.Caps[m.No] = m.Kind switch { MarkKind.Ability => Keys.Map.Cap("ability"), MarkKind.Package when m.Package == null => Keys.Map.Cap("manual"), MarkKind.Package when Array.FindIndex(keys, p => p?.Name == m.Package!.Name) is var at and >= 0 => Keys.Map.Cap("package" + (at + 1)), _ => "" }; Mark(); /* The first version is the fight as it was played. */ var spot = new OrderSpot(_va, _rows).Full(); _va.AddChild(spot); _va.MoveChild(spot, 1); // Over the ground, under the words of the units.
        }
        bool on = _marks is { All.Count: > 0 } && _fight.FollowsPlayer; if (_shelf.Visible != on) _shelf.Visible = _share.Visible = on; if (on) NameMarks(); if (on) _rows.Show(_fight.Played.Moves, _at, Math.Max(1, _time.Last), _time.First, _time.Span); Alone();
    }
    /// <summary>Our squads, each with a name for its row. Where there are many, only those that were given an order.</summary>
    (int, string)[] Marked()
    {
        var with = _marks!.All.Select(m => m.Squad).ToHashSet(); var all = Ours(Sc).Where(i => !Sc.Squads[i].Porter).Union(with).Order().ToList(); if (all.Count > 4) all = all.Where(with.Contains).ToList();
        return all.Select(i => { var s = Sc.Squads[i]; string who = s.Kind.IsSoldier() ? RuleText.TypeNames(s.Kind) : "new units"; return (i, all.Count > 1 && s.Group > 0 && s.Kind.IsSoldier() ? $"{s.Group}. {who}" : char.ToUpperInvariant(who[0]) + who[1..]); }).ToArray();
    }

    /// <summary>A mark was moved, left out (a tick below zero) or put back.</summary>
    /// <param name="from">Where it stood when the hand took it.</param>
    void Put(int no, int tick, int from, bool done)
    {
        if (_marks == null) return; EndFork(); _fight.Give(_marks, new Dictionary<int, int>(_fight.Played!.Moves) { [no] = tick }); if (!done) { _dirty = true; _play = false; Seek(tick); return; } // The picture shows the moment under the hand.
        Settled(tick, from); if (tick != from) _edit.Did(() => Back(no, from, tick), () => Back(no, tick, from));
    }
    /// <summary>A step back or on again: the order stands there, as if the hand had put it there.</summary>
    void Back(int no, int tick, int from) { if (_marks == null) return; EndFork(); _fight.Give(_marks, new Dictionary<int, int>(_fight.Played!.Moves) { [no] = tick }); Settled(tick, from); }
    void Settled(int tick, int from)
    {
        if (_fight.Never(_sel) && _sel != _fight.Seats[_sel].Squad) Pick(_fight.Seats[_sel].Squad);
        // Nothing is different before the earlier of the two moments, so that is where to start watching.
        int first = Math.Min(from < 0 ? int.MaxValue : from, tick < 0 ? int.MaxValue : tick); _lookFrom = first == int.MaxValue ? 0 : Math.Max(0, first - 2 * World.Rate); Sfx.Play("click"); Dirty(); if (_fork < 0) _replay = true;
    }
    /// <summary>All orders at once, for an earlier version. That is a step of its own.</summary>
    void Reorder(IReadOnlyDictionary<int, int>? to)
    {
        var was = _fight.Played!.Moves; _fight.Give(_marks!, to); var now = _fight.Played.Moves; if (was.Count == now.Count && was.All(x => now.TryGetValue(x.Key, out int at) && at == x.Value)) return;
        void Go(IReadOnlyDictionary<int, int> x) { EndFork(); _fight.Give(_marks!, x); Settled(0, 0); } _edit.Did(() => Go(was), () => Go(now));
    }
    /// <summary>The moments that were found here stand beside the next try.</summary>
    void Noted() { if (_marks != null) NameMarks(true); LabNote.Keep(Sc, _marks is not { } all || !_fight.FollowsPlayer ? [] : _fight.Played!.Moves.Where(x => x.Value >= 0 && x.Value != all.All[x.Key].Given).Select(x => new LabNote.Line(x.Value * World.Dt, _rows.Squads.First(s => s.Squad == all.All[x.Key].Squad).Name, Words(all.All[x.Key])))); }
    /// <summary>Which orders stood elsewhere in a version of this fight, a line for each.</summary>
    string Elsewhere(Version v) => _marks is not { } all || v.Orders is not { } to ? "" : string.Concat(to.Where(x => x.Value != all.All[x.Key].Given).OrderBy(x => x.Key).Take(8).Select(x => $"\n{_rows.Squads.First(s => s.Squad == all.All[x.Key].Squad).Name}: {Words(all.All[x.Key])} {(x.Value < 0 ? "left out" : $"at {OrderMarks.Clock(x.Value * World.Dt)}, not {OrderMarks.Clock(all.All[x.Key].Given * World.Dt)}")}"));

    /// <summary>The chart that numbers have, with seconds along the bottom.</summary>
    void EveryMoment(int no)
    {
        if (_marks is not { } all) return; var m = all.All[no]; int at = all.At(no, _fight.Played!.Moves), was = at; if (at < 0) at = m.Given; float now = was < 0 ? -1 : at * World.Dt; var seconds = OrderMarks.Moments(at, Math.Max(_fight.Played.End, _a?.Last ?? 0)); string who = _rows.Squads.First(s => s.Squad == m.Squad).Name;
        SweepCard.Open(this, new(default, $"{who}: {Words(m)}, {(was < 0 ? "left out for now" : $"at {OrderMarks.Clock(now)}")}. Everything else you did stays as it is.", seconds[0], seconds[^1], 1, "", now, v => Put(no, v < 0 ? -1 : OrderMarks.Tick(v), was, true)) { Never = "left out", Title = "Try every moment", Each = "moment", Count = "every moment plays the same 100 starts, and stops after 25 if it is clearly no good", Say = OrderMarks.Clock, Verdict = s => all.Verdict(s, no, now) }, all.Try(_fight, Profile.Tuning, no, [-1, .. seconds]), false);
    }
    /// <summary>For scripted runs: every mark with its number, where it was and where it is now.</summary>
    string Told() => _marks is not { } all ? "" : $" hands='{_hands.Text}' marks: {string.Join("; ", all.All.Select(m => $"{m.No}: {_rows.Squads.First(q => q.Squad == m.Squad).Name}, {Words(m)}, {m.Given * World.Dt:0.0} s{(all.At(m.No, _fight.Played!.Moves) is var at && at != m.Given ? at < 0 ? " (left out)" : $" (now {at * World.Dt:0.0})" : "")}"))}";
    string Words(OrderMark m) => _rows.Caps[m.No] is { Length: > 0 } k ? $"{k} {_rows.Said(m)}" : _rows.Said(m);
    /// <summary>What a package key hands over by now. Changing one of the game's packages makes a copy with a name of its own, so a mark goes by the name its package has now, and by the key that one is on.</summary>
    /// <param name="next">For the next try: with the keys as they are now that the packages from here are on them. A fight that hands out its own packages does not take ours.</param>
    void NameMarks(bool next = false)
    {
        Package?[]? keys = null; foreach (var m in _marks!.All)
        {
            if (m.Package is not { } was || _fight.SeatOf(m.Squad, was) is not (>= 0 and var at)) continue; var now = next && !Sc.CanEdit ? was : _fight.Packages[at]; string says = m.Words[..^was.Name.Length] + (now?.Name ?? "Manual"); if (!next && _rows.Said(m) == says) continue;
            keys ??= Profile.SlotsFor(Sc); int k = now == null ? -1 : Array.FindIndex(keys, p => p?.Name == now.Name); if (k >= 0 || next) _rows.Caps[m.No] = k < 0 ? "" : Keys.Map.Cap("package" + (k + 1)); _rows.Names[m.No] = says; _rows.Reworded();
        }
    }

    /// <summary>The same hundred starts with the same packages and no hands. It runs once the score has settled, and again only when a package has changed: where the orders stand makes no difference to it.</summary>
    void Alone()
    {
        if (_hands.Visible != _fight.FollowsPlayer) _hands.Visible = _fight.FollowsPlayer; if (!_fight.FollowsPlayer || _test is not { Ready: true } t) return;
        if (!ReferenceEquals(_aloneFor, t))
        {
            if (!ReferenceEquals(_aloneSeen, t)) { _aloneSeen = t; _aloneNext = t.B.Fight.WithoutOrders(); _aloneWant = _aloneNext.Fingerprint() + t.B.Tuning.ToJson(); if (_aloneWant != _aloneKey) Wait(); }
            // Other packages are played once the hand rests. For moved orders the answer is still the same one.
            if (_aloneWant != _aloneKey) { if (_running != null || _dirty || Time.GetTicksMsec() - t.At <= 300) return; _alone?.Cancel(); _aloneKey = _aloneWant; _alone = new(_aloneNext!, t.B.Tuning); } _aloneFor = t; _aloneTold = false;
        }
        void Wait() { _hands.Text = "Without your orders: ..."; _hands.AddThemeColorOverride("font_color", Ui.Dim); }
        if (_aloneTold || !ReferenceEquals(_aloneFor, t) || _alone is not { } b) return; if (b.Error is { } e) { GD.PushError(e.ToString()); _aloneTold = true; return; } if (!b.Finished) { Wait(); return; }
        _aloneTold = true; int pass = (int)MathF.Round(b.PassRate * 100); bool sure = b.Differs(t.B), worse = pass > t.Pass; _hands.Text = $"{(sure && worse ? "Better without" : "Without")} your orders: {pass}%{(sure ? "" : ", about the same")}"; _hands.AddThemeColorOverride("font_color", !sure ? Ui.Dim : worse ? Ui.Bad : Ui.Good);
        _hands.TooltipText = $"The same 100 starts without your hands. Each squad keeps the first package you gave it and {(Sc.SurviveFor > 0 ? "stays where it starts" : Sc.Gates.Length > 0 ? "guards its gate, or attacks whoever is nearest" : "attacks whoever is nearest, again and again")}.";
    }
}

/// <summary>
/// A line for each squad with a mark for every order the player gave it, right under the moment it was given. Dragging a mark moves the order, its cross or the Delete key leaves it out,
/// a click shows the moment, and a right click tries every moment. Where an order used to stand, a thin outline stays, and it can be put back there.
/// </summary>
public partial class MarkRows : Control
{
    public const float Left = 122, Tall = 26; const float High = 21, Icon = 20, Push = 44; const int Type = 16;
    public OrderMarks? Marks; public (int Squad, string Name)[] Squads = []; /* The key a package or an ability is on, or nothing. */ public readonly Dictionary<int, string> Caps = new(); /* What a mark says, where that is no longer what it said when it was given. */ public readonly Dictionary<int, string> Names = new(); public string Said(OrderMark m) => Names.GetValueOrDefault(m.No, m.Words); public void Reworded() { _drawn = null; QueueRedraw(); } IReadOnlyDictionary<int, int> _moves = new Dictionary<int, int>(); int _at, _last = 1; float _first, _span = 1;
    /// <summary>The mark, the tick it was moved to (below zero: left out), the one it came from, and whether the hand has let go.</summary>
    public event Action<int, int, int, bool>? Moved; public event Action<int>? Asked, Sought; /* The wheel: a place on the timeline, and how much shorter or longer the part of it that shows. */ public event Action<float, float>? Closer;
    int _over = -1, _held = -1, _from, _to; float _grab, _pressed; bool _dragged, _seeking, _cross; ulong _cut;
    /// <summary>The mark under the mouse or in the hand.</summary>
    public OrderMark? Lit => Marks == null ? null : _held >= 0 ? Marks.All[_held] : _over >= 0 ? Marks.All[_over] : null;
    public MarkRows() { MouseExited += () => { if (_held < 0) { _over = -1; QueueRedraw(); } }; }

    public void Show(IReadOnlyDictionary<int, int> moves, int at, int last, float first, float span) { if (_at == at && _last == last && _first == first && _span == span && ReferenceEquals(_moves, moves)) return; (_moves, _at, _last, _first, _span) = (moves, at, last, first, span); QueueRedraw(); }
    static Font F => ThemeDB.FallbackFont; readonly Dictionary<string, float> _wide = new(); float Wide(string s) => _wide.TryGetValue(s, out float w) ? w : _wide[s] = F.GetStringSize(s, HorizontalAlignment.Left, -1, Type).X;
    float Room => Size.X - Left; float X(int tick) => Left + Room * (Math.Min(tick, _last) - _first) / _span; bool Seen(float x) => x >= Left - .5f && x <= Size.X + .5f; int Tick(float x) => (int)MathF.Round(_first + Math.Clamp((x - Left) / Math.Max(1, Room), 0, 1) * _span);
    int Now(int no) => _held == no && _dragged ? _to : Marks!.At(no, _moves); int Row(int no) => Array.FindIndex(Squads, s => s.Squad == Marks!.All[no].Squad);
    // The colours an order's ring has on the ground in a fight.
    public static Color Tint(MarkKind k) => k switch { MarkKind.Package => Ui.Mine.Lightened(.25f), MarkKind.Move => Ui.Good, MarkKind.Stop or MarkKind.Hold => Ui.Dim, _ => Ui.Bad };
    float Need(OrderMark m, bool lit = false) => 12 + (Caps[m.No] is { Length: > 0 } k ? Wide(k) + 13 : 0) + Wide(Said(m)) + (lit ? Wide("left out") + 30 : 0);

    // ---------------------------------------------------------------- who stands where

    /// <summary>A mark as it is drawn: the exact moment, its box, and how much of it there is room for: 2 for the words, 1 for a sign, 0 for a line.</summary>
    sealed class Chip { public OrderMark M = null!; public int At, Form; public float X, From, W; public Rect2 Box(float y) => new(From, y + (Tall - High) / 2, W, High); }
    List<Chip>[] _rows = []; object? _drawn;
    void Arrange()
    {
        var key = (_moves, _held, _to, _last, _first, _span, Size.X, Squads.Length); if (key.Equals(_drawn)) return; _drawn = key;
        _rows = Squads.Select(s =>
        {
            var all = Marks!.All.Where(m => m.Squad == s.Squad).Select(m => new Chip { M = m, At = Now(m.No), Form = 2 }).ToList(); foreach (var c in all) c.X = X(c.At < 0 ? c.M.Given : c.At); all = all.Where(c => Seen(c.X)).OrderBy(c => c.X).ThenBy(c => c.M.No).ToList();
            // Everybody gets words at first. Where that pushes a mark too far from its moment, those before it make room: clicks before packages, the longest first.
            while (true)
            {
                int bad = -1, first = 0; float end = Left; for (int i = 0; i < all.Count && bad < 0; i++)
                {
                    var c = all[i]; c.W = c.Form == 2 ? Need(c.M) : c.Form == 1 ? Icon : 3; c.From = MathF.Max(c.X, end); if (c.From + c.W > Size.X) c.From = MathF.Max(end, Size.X - c.W); if (c.X >= end) first = i; if (c.From - c.X > Push || c.From + c.W > Size.X + 1) bad = i; end = c.From + c.W + (c.Form == 0 ? 0 : 2);
                }
                if (bad < 0) return all; var give = all.Skip(first).Take(bad - first + 1).Where(c => c.Form > 0).OrderByDescending(c => c.Form).ThenBy(c => c.M.Kind == MarkKind.Package).ThenByDescending(c => c.W).FirstOrDefault(); if (give == null) return all; give.Form--;
            }
        }).ToArray();
    }
    /// <summary>The place a mark takes when all of it is written out, with its time and its cross.</summary>
    Rect2 Open(int no) { int at = Now(no); float x = X(at < 0 ? Marks!.All[no].Given : at), w = Need(Marks!.All[no], true); return new(MathF.Max(Left, x + w > Size.X ? x - w : x), Row(no) * Tall + (Tall - High) / 2, w, High); }

    // ---------------------------------------------------------------- hands

    /// <summary>The mark at a point: whoever's moment is right there, then the one written out under the mouse, then whoever's words are there.</summary>
    int Hit(Vector2 p)
    {
        int r = (int)(p.Y / Tall); if (Marks == null || r < 0 || r >= Squads.Length) return -1; Arrange(); var row = _rows[r]; bool on = _over >= 0 && Row(_over) == r && Open(_over).HasPoint(p); if (on && p.X > Open(_over).End.X - 24) return _over;
        if (row.Where(c => MathF.Abs(c.X - p.X) <= 4).MinBy(c => MathF.Abs(c.X - p.X)) is { } near) return near.M.No; return on ? _over : row.FindLast(c => c.Box(r * Tall).HasPoint(p))?.M.No ?? -1;
    }
    public override void _GuiInput(InputEvent e)
    {
        if (Marks == null) return;
        if (e is InputEventMouseMotion m)
        {
            if (_seeking) { Sought?.Invoke(Tick(m.Position.X)); return; }
            if (_held >= 0)
            {
                if (!_dragged && MathF.Abs(m.Position.X - _pressed) < 4) return; _dragged = true; int given = Marks.All[_held].Given, to = Tick(m.Position.X - _grab); if (MathF.Abs(X(to) - X(given)) < 6) to = given; // Its old place holds on to it a little.
                if (to != _to) { _to = to; Moved?.Invoke(_held, to, _from, false); } QueueRedraw(); return;
            }
            _over = Hit(m.Position); bool gone = _over >= 0 && Now(_over) < 0; _cross = _over >= 0 && !gone && m.Position.X > Open(_over).End.X - 24; MouseDefaultCursorShape = _over < 0 ? CursorShape.Arrow : _cross || gone ? CursorShape.PointingHand : CursorShape.Hsize; QueueRedraw();
        }
        else if (e is InputEventMouseButton b)
        {
            // With many squads the wheel moves the rows up and down, unless Ctrl is held.
            if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { if (Squads.Length > 5 && !b.CtrlPressed) return; AcceptEvent(); if (b.Pressed && _held < 0) Closer?.Invoke(b.Position.X - Left, b.ButtonIndex == MouseButton.WheelUp ? .8f : 1.25f); return; }
            if (b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return; AcceptEvent(); if (b is { Pressed: true, ButtonIndex: MouseButton.Right } && Hit(b.Position) is var ask and >= 0) { Sfx.Play("click"); Asked?.Invoke(ask); return; } if (b.ButtonIndex != MouseButton.Left) return;
            if (!b.Pressed) { _seeking = false; if (_held < 0) return; int no = _held; bool far = _dragged; (_held, _dragged) = (-1, false); if (far) Moved?.Invoke(no, _to, _from, true); else Sought?.Invoke(_from); QueueRedraw(); return; }
            int hit = Hit(b.Position); if (hit < 0) { _seeking = b.Position.X >= Left; if (_seeking) Sought?.Invoke(Tick(b.Position.X)); return; } _over = hit; int at = Now(hit); if (at < 0) { if (Time.GetTicksMsec() - _cut > 400) Moved?.Invoke(hit, Marks.All[hit].Given, -1, true); return; }
            if (b.Position.X > Open(hit).End.X - 24 && _cross) { Cut(hit, at); return; } (_held, _from, _to, _dragged, _pressed, _grab) = (hit, at, at, false, b.Position.X, b.Position.X - X(at));
        }
    }
    public override string _GetTooltip(Vector2 at)
    {
        int no = Marks == null || _held >= 0 ? -1 : Hit(at); if (no < 0) return at.X < Left ? "" : Squads.Length > 5 ? "Hold Ctrl and turn the wheel to look closer." : "Turn the wheel to look closer."; string was = OrderMarks.Clock(Marks!.All[no].Given * World.Dt); if (Now(no) < 0) return $"You gave this order at {was}. It is left out here. Click to put it back.";
        return (_cross ? "Leave this order out" : "Drag it to another moment.\nRight-click to try every moment.\nThe cross, or Delete, leaves it out.") + (Now(no) == Marks.All[no].Given ? "" : $"\nYou gave it at {was}. Drag it back there to undo.");
    }
    // A second click that comes right after the first is not a wish to have it back.
    void Cut(int no, int at) { _cut = Time.GetTicksMsec(); _cross = false; Moved?.Invoke(no, -1, at, true); QueueRedraw(); }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Delete or Key.Backspace } && Modal.Top == null && IsVisibleInTree() && _over >= 0 && _held < 0 && Now(_over) is var at and >= 0) { GetViewport().SetInputAsHandled(); Cut(_over, at); }
    }
    /// <summary>For scripted runs: where a mark stands on screen, and where it would stand at another moment.</summary>
    public Vector2 Spot(int no, float? seconds = null) => GetGlobalTransform() * new Vector2(X(seconds is { } s ? OrderMarks.Tick(s) : Math.Max(0, Now(no))) + 1, (Row(no) + .5f) * Tall);

    // ---------------------------------------------------------------- the picture

    public override void _Draw()
    {
        if (Marks == null || Room < 100) return; Arrange(); int top = _held >= 0 ? _held : _over;
        for (int r = 0; r < Squads.Length; r++)
        {
            float y = r * Tall, mid = y + Tall / 2; DrawRect(new(Left, y + 1, Room, Tall - 2), Ui.Inset); DrawRect(new(Left, y + 1, Room, Tall - 2), Ui.Line with { A = .45f }, false); string name = Squads[r].Name; DrawString(F, new(Left - 10 - Wide(name), y + 19), name, HorizontalAlignment.Left, -1, Type, Ui.Mine.Lightened(.45f));
            // Where an order stood before it was moved.
            foreach (var c in _rows[r]) if (c.At >= 0 && c.At != c.M.Given) { float was = X(c.M.Given); DrawDashedLine(new(Math.Clamp(was, Left, Size.X), mid), new(c.X, mid), Tint(c.M.Kind) with { A = .6f }, 1.5f, 5); if (Seen(was)) DrawRect(new(was - 2.5f, y + 4, 5, Tall - 8), Tint(c.M.Kind) with { A = .8f }, false, 1); }
            foreach (var c in _rows[r]) if (c.M.No != top) Paint(c.M, c.X, c.Box(y), c.At, c.Form, false);
        }
        if (Seen(X(_at))) DrawRect(new(X(_at) - 1.5f, 0, 3, Size.Y), Ui.Accent with { A = .7f }); if (top >= 0 && Row(top) >= 0 && Seen(X(Now(top) < 0 ? Marks.All[top].Given : Now(top)))) Paint(Marks.All[top], X(Now(top) < 0 ? Marks.All[top].Given : Now(top)), Open(top), Now(top), 2, true);
    }
    void Paint(OrderMark m, float x, Rect2 box, int at, int form, bool lit)
    {
        // An order that comes after the end of this run, or not at all, stands back.
        bool gone = at < 0; float a = gone ? .55f : at > _last ? .5f : 1; var c = Tint(m.Kind); if (a < 1) c = c.Lerp(Ui.Quiet, .6f); bool aside = !lit && form > 0 && box.Position.X > x + 1; if (aside) { DrawRect(new(x - 1, box.End.Y - 3, 2, 5), c with { A = a }); DrawRect(new(x, box.End.Y, box.Position.X - x, 1.5f), c with { A = .8f * a }); } else DrawRect(new(x - 1, box.Position.Y - 1, 2, box.Size.Y + 2), c with { A = a }); if (form == 0) return;
        DrawRect(box, lit ? Ui.Raised : gone ? Ui.Ink : c.Darkened(.74f)); DrawRect(box, lit ? Ui.Accent : c with { A = .8f * a }, false); float left = box.Position.X + 6, line = box.Position.Y + 16; string key = Caps[m.No]; void Put(string s, Color k) => DrawString(F, new(left, line), s, HorizontalAlignment.Left, -1, Type, k);
        if (form == 1) { if (key == "") key = m.Kind switch { MarkKind.Attack => Keys.Map.Cap("attack"), MarkKind.Patrol => Keys.Map.Cap("patrol"), MarkKind.Stop => Keys.Map.Cap("stop"), MarkKind.Hold => Keys.Map.Cap("hold"), _ => "" }; if (key != "") { left = box.GetCenter().X - Wide(key) / 2; Put(key, c.Lightened(.45f) with { A = a }); } else Sign(m.Kind, box.GetCenter(), c.Lightened(.25f) with { A = a }); return; }
        if (lit) { Put(gone ? "left out" : OrderMarks.Clock(at * World.Dt), Ui.Accent); left += Wide("left out") - (gone ? 0 : Wide("left out") - Wide("00:00")) + 8; }
        if (key != "") { DrawRect(new(left - 2, box.Position.Y + 3, Wide(key) + 6, High - 6), c with { A = .3f * a }); left += 1; Put(key, c.Lightened(.55f) with { A = a }); left += Wide(key) + 8; }
        Put(Said(m), Colors.White with { A = a < 1 ? .65f : 1 }); if (gone) DrawLine(new(left - 1, box.GetCenter().Y + .5f), new(left + Wide(Said(m)) + 1, box.GetCenter().Y + .5f), Colors.White with { A = .6f }, 1.3f);
        else if (lit) { var o = new Vector2(box.End.X - 12, box.GetCenter().Y); var k = _cross && _held < 0 ? Ui.Bad.Lightened(.25f) : Ui.Dim; DrawLine(o - new Vector2(4, 4), o + new Vector2(4, 4), k, 1.8f, true); DrawLine(o - new Vector2(4, -4), o + new Vector2(4, -4), k, 1.8f, true); }
    }
    /// <summary>What an order without a key looks like where there is no room for words: an arrow for going somewhere, a ring for a click on somebody.</summary>
    void Sign(MarkKind k, Vector2 o, Color c)
    {
        if (k == MarkKind.Click) { DrawArc(o, 4.5f, 0, Mathf.Tau, 20, c, 1.6f, true); DrawCircle(o, 1.6f, c); } else DrawPolyline([o + new Vector2(-2.5f, -4), o + new Vector2(2.5f, 0), o + new Vector2(-2.5f, 4)], c, 1.8f, true);
    }
}

/// <summary>Over the run: where the order under the mouse sends its squad, from where they stand at this moment.</summary>
public partial class OrderSpot : Control
{
    readonly LabView _v; readonly MarkRows _rows; bool _drawn;
    public OrderSpot(LabView v, MarkRows rows) { (_v, _rows) = (v, rows); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) { bool on = _rows.IsVisibleInTree() && _rows.Lit != null; if (on || _drawn) QueueRedraw(); _drawn = on; }
    public override void _Draw()
    {
        if (!_rows.IsVisibleInTree() || _rows.Lit is not { } m || _v.Now is not { } f || _v.Take is not { } t) return; var c = MarkRows.Tint(m.Kind).Lightened(.15f); V2 sum = default; int n = 0; V2? to = m.Where;
        foreach (var u in f.Units) { if (m.Target != 0 && u.Id == m.Target) to = u.Pos; if (t.SquadOf.TryGetValue(u.Id, out int q) && q == m.Squad) { sum += u.Pos; n++; } }
        void Ring(V2 at, float r, float wide) { var p = new Vector2[41]; for (int i = 0; i < p.Length; i++) { float a = i * Mathf.Tau / 40; p[i] = _v.OnScreen(at + new V2(MathF.Cos(a), MathF.Sin(a)) * r, .03f); } DrawPolyline(p, c, wide, true); }
        if (n > 0) Ring(sum / n, 2.6f, 1.5f); if (to is not { } goal) return; Ring(goal, 1.1f, 2.5f); Ring(goal, .35f, 2.5f); if (n == 0) return; Vector2 a = _v.OnScreen(sum / n, .03f), b = _v.OnScreen(goal, .03f); float gap = a.DistanceTo(b); if (gap > 90) DrawDashedLine(a.Lerp(b, 48 / gap), a.Lerp(b, 1 - 22 / gap), c with { A = .85f }, 2, 9);
    }
}
