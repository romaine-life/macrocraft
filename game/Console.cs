using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>The bottom of the screen in a fight: small map, squads over the selection, and the command card. All of it sits on one grid.</summary>
public static class Grid
{
    public const float Edge = 14, Foot = 8, Gap = 8, Rail = 24, Tall = 176, MapWide = 300, Cell = 112, CardWide = Cell * 5 + 4 * 4 + 16, TabTall = 58;
    /// <summary>How high the rail over the panels stands. The squads, the rules and the tips stand on it.</summary>
    public const float Shelf = Foot + Tall + Rail;
    /// <summary>The smallest letters in a fight, and the colour they are set in. Anything smaller or dimmer is lost in a 1280 by 720 window.</summary>
    public const int Small = 16; public static readonly Color Soft = new("b4c0c9");
    public static float MidLeft => Edge + MapWide + Gap; public static float MidWide(float screen) => screen - MidLeft - Edge - CardWide - Gap;
}

/// <summary>What a tile says when the mouse rests on it. Rules are written out under it, if it is a package.</summary>
public sealed record Tip(string Title, string Body = "", string Key = "", Package? Rules = null);

/// <summary>Something drawn by hand, on a panel, with places that can be clicked.</summary>
public abstract partial class Drawn : Control
{
    protected readonly BattleScreen B; protected readonly List<(Rect2 R, Action<InputEventMouseButton> Go, Tip? Tip)> Spots = new(); protected Vector2 At = new(-1, -1);
    protected Drawn(BattleScreen b) { B = b; MouseExited += () => At = new(-1, -1); }
    protected static Font Font => Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; protected static Font Face(int size) => size >= 22 ? Ui.Heading : Font;
    protected static float Wide(string s, int size) => Face(size).GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
    double _since; int _inputs; Vector2 _was;
    /// <summary>For what must keep up with the camera rather than with the fight.</summary>
    protected virtual bool EveryFrame => false;
    public override void _Process(double d)
    {
        // The fight moves 30 times a second, so drawing more often shows nothing new, except right after a key, a click or a move of the mouse here.
        _since += d; if (!IsVisibleInTree() || !EveryFrame && _since < .033 && _inputs == B.Inputs && _was == At) return; (_since, _inputs, _was) = (0, B.Inputs, At); QueueRedraw();
    }
    /// <summary>Behind a menu nothing is drawn again, so whatever was let go when it opened is shown now.</summary>
    public override void _Notification(int what) { if (what == NotificationPaused) QueueRedraw(); }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) At = m.Position;
        if (e is InputEventMouseButton { Pressed: true } b) { if (b.ButtonIndex is MouseButton.Left or MouseButton.Right) { for (int i = Spots.Count - 1; i >= 0; i--) if (Spots[i].R.HasPoint(b.Position)) { Spots[i].Go(b); break; } AcceptEvent(); } }
    }
    /// <summary>The packages these units run, by name, the most common first. Counted by hand into a kept list: a unit's record is big, and grouping them would copy every one of them for every drawing.</summary>
    protected static void Tally(List<UnitFrame> us, List<(Package? P, int N)> into)
    {
        into.Clear(); foreach (var u in us) { int i = 0; while (i < into.Count && into[i].P?.Name != u.Package?.Name) i++; if (i == into.Count) into.Add((u.Package, 1)); else into[i] = (into[i].P, into[i].N + 1); }
        for (int i = 1; i < into.Count; i++) for (int j = i; j > 0 && into[j].N > into[j - 1].N; j--) (into[j], into[j - 1]) = (into[j - 1], into[j]);
    }
    /// <summary>The tip of the tile under the mouse, and where that tile is on screen.</summary>
    public (Tip T, Rect2 R)? Resting { get { if (At.X >= 0 && IsVisibleInTree()) for (int i = Spots.Count - 1; i >= 0; i--) if (Spots[i].R.HasPoint(At)) return Spots[i].Tip is { } t ? (t, new Rect2(GlobalPosition + Spots[i].R.Position, Spots[i].R.Size)) : null; return null; } }
    /// <summary>A key or tile that was just pressed lights up for a moment, whether or not anything came of it.</summary>
    protected void Glow(Rect2 r, string id) { if (B.Glow(id) is var g and > 0) DrawRect(r.Grow(-1), Colors.White with { A = .3f * g }); }
    protected bool Over(Rect2 r) => r.HasPoint(At);
    /// <summary>In a pause nothing that gives an order can be pressed, so all of it goes dark. What everybody is on can still be read.</summary>
    protected void Asleep() { if (B.Frozen) DrawRect(new(1, 1, Size.X - 2, Size.Y - 2), Ui.Panel with { A = .66f }); }
    /// <summary>The same steel plate every other panel in the game is made of.</summary>
    protected void Back(Rect2 r) => DrawStyleBox(Ui.Theme.GetStylebox("panel", "PanelContainer"), r);
    /// <summary>A key set into the plate: lit when it is on, lighter under the mouse.</summary>
    protected void Cell(Rect2 r, bool on, bool dead = false) { DrawRect(r, on ? Ui.Lit : dead ? Ui.Inset : Over(r) ? Ui.Hover : Ui.Raised with { A = .55f }); DrawRect(r, on ? Ui.Accent : dead ? Ui.Line with { A = .4f } : Ui.Line, false, 1); }
    /// <summary>Text on a baseline, cut with dots if it does not fit.</summary>
    protected float Text(Vector2 at, string s, int size, Color c, float wide = -1, HorizontalAlignment side = HorizontalAlignment.Left)
    {
        float w = Wide(s, size); if (wide > 0 && w > wide) { while (s.Length > 1 && Wide(s + "…", size) > wide) s = s[..^1]; s = s.TrimEnd() + "…"; w = wide; }
        if (side == HorizontalAlignment.Right) at.X -= w; else if (side == HorizontalAlignment.Center) at.X -= w / 2; DrawString(Face(size), at, s, HorizontalAlignment.Left, -1, size, c); return w;
    }
    /// <summary>Words broken over as many lines as they need.</summary>
    protected static List<string> Lines(string s, int size, float wide)
    {
        var all = new List<string>(); string line = "";
        foreach (string word in s.Split(' ')) { string next = line == "" ? word : line + " " + word; if (line != "" && Wide(next, size) > wide) { all.Add(line); line = word; } else line = next; }
        all.Add(line); return all;
    }
    protected void Bar(Rect2 r, float share, Color c) { DrawRect(r, new(0, 0, 0, .55f)); DrawRect(new(r.Position, new(r.Size.X * Math.Clamp(share, 0, 1), r.Size.Y)), c); }
    protected static Color HealthTint(float s) => s < .35f ? Ui.Bad : s < .65f ? Ui.Fair : Ui.Good;
}

/// <summary>One tab per numbered squad: how many are left, how healthy they are, what they are running, and whether they are in trouble.</summary>
public partial class SquadTabs : Drawn
{
    public SquadTabs(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); OffsetLeft = Grid.MidLeft; OffsetRight = -Grid.Edge - Grid.CardWide - Grid.Gap; OffsetBottom = -Grid.Shelf; OffsetTop = OffsetBottom - Grid.TabTall; MouseFilter = MouseFilterEnum.Pass; }
    // Only the tabs themselves are solid; the gaps between them are still the battlefield.
    public override bool _HasPoint(Vector2 p) => Spots.Any(s => s.R.HasPoint(p));
    /// <summary>The tabs lie over ground that armies cross, mostly while backing off. Only a plain left click is for them. A right-click, the click after A, M or D, a place for a building, the wheel and the middle button all mean the ground underneath.</summary>
    public override void _GuiInput(InputEvent e)
    {
        if (B.Replaying || e is not InputEventMouseButton { Pressed: true } b || b.ButtonIndex == MouseButton.Left && !B.Aims) { base._GuiInput(e); return; }
        var on = (InputEventMouseButton)b.Duplicate(); on.Position = on.GlobalPosition = GetGlobalTransformWithCanvas() * b.Position; B.OnTheGround(on); AcceptEvent();
    }

    public override void _Draw()
    {
        Spots.Clear(); var f = B.Now; var keys = B.Groups.Keys.Where(k => B.Groups.Ever(k).Count > 0).OrderBy(k => k == 0 ? 10 : k).ToList(); var loose = _loose; loose.Clear();
        if (!B.Replaying) foreach (var u in f.Units) if (u.Team == 0 && u.Kind.IsSoldier() && !B.Groups.Any(u.Id)) loose.Add(u); int n = keys.Count + (loose.Count > 0 ? 1 : 0); if (n == 0) return; float w = Math.Min(216, (Size.X - (n - 1) * 6) / n), x = 0, blink = Options.Beat(.011f);
        foreach (int g in keys)
        {
            var ids = B.Groups.Ever(g); var us = _us; us.Clear(); foreach (var u in f.Units) if (ids.Contains(u.Id)) us.Add(u); var s = B.Watches.TryGetValue(g, out var watch) ? watch.State : default;
            Tab(new(x, 0, w, Size.Y), Keys.Map.Cap("squad" + g), us, s, us.Count > 0 && us.All(u => B.Sel.Contains(u.Id)), g, blink); x += w + 6;
        }
        if (loose.Count > 0) Tab(new(x, 0, w, Size.Y), "+", loose, new() { Alive = loose.Count, Size = loose.Count, Health = loose.Sum(u => u.Hp) / loose.Sum(u => u.MaxHp) }, loose.All(u => B.Sel.Contains(u.Id)), -1, blink);
    }

    // A unit's record is big and these are filled again for every drawing, so they are kept.
    readonly List<UnitFrame> _us = new(), _loose = new(); readonly List<(Package? P, int N)> _by = new(); static readonly int Orders = Enum.GetValues<OrderKind>().Length;
    /// <summary>What most of a squad is doing. Counted by hand, because grouping units copies all of them.</summary>
    static string Doing(List<UnitFrame> us)
    {
        Span<int> n = stackalloc int[Orders]; int top = 0, loops = 0, mines = 0, builds = 0; foreach (var u in us) { int k = (int)(u.Order == OrderKind.AttackUnit ? OrderKind.Attack : u.Order); if (++n[k] > n[top]) top = k; if (u.Patrols) loops++; if (u.Job is 1 or 2 or 3) mines++; else if (u.Job > 3) builds++; }
        // Workers have no orders while they do what workers do.
        if ((OrderKind)top == OrderKind.Idle && (mines + builds) * 2 >= n[top] && mines + builds > 0) return builds > mines ? "building" : "mining";
        return (OrderKind)top switch { OrderKind.Move => "moving", OrderKind.Attack => loops * 2 > n[top] ? "patrolling" : "attacking", OrderKind.Hold => "holding", OrderKind.Ability => us[0].Kind == UnitKind.Keg ? "sent ahead" : "with a friend", _ => "no orders" };
    }
    /// <summary>The package this squad will change to once it gets where it is going.</summary>
    string? Then(List<UnitFrame> us)
    {
        if (!B.Replaying) foreach (var u in us) if (B.World.Get(u.Id) is { } w) foreach (var o in w.Queue) if (o.Kind == OrderKind.Swap) return $"then {o.Package?.Name ?? "Manual"}"; return null;
    }
    /// <summary>In a narrow tab the name of the package says more than how many there once were, and the bar below tells that too.</summary>
    bool Tight(List<UnitFrame> us, float room) { if (us.Count == 0) return false; Tally(us, _by); return Wide(_by[0].P?.Name ?? "Manual", 14) > room; }
    void Tab(Rect2 r, string key, List<UnitFrame> us, SquadState s, bool on, int g, float blink)
    {
        bool gone = us.Count == 0, small = r.Size.X < 130; Back(r); if (on || Over(r)) DrawRect(r.Grow(-1), on ? Ui.Hover : Ui.Raised);
        if (s.Losing) DrawRect(r.Grow(-1), Ui.Bad with { A = .12f + .14f * blink }); if (!gone && (s.Losing || s.Hit || on)) DrawRect(r, s.Losing ? Ui.Bad.Lerp(Colors.White, blink * .4f) : s.Hit ? Ui.Accent : Ui.Text, false, s.Losing || on ? 2 : 1);
        var p = r.Position; var dim = gone ? new Color(Ui.Dim, .45f) : Ui.Dim; float nw = Text(p + new Vector2(10, 35), key, 24, gone ? dim : on ? Colors.White : Ui.Text);
        float tx = 18 + nw, right = r.Size.X - 10; bool building = us.Count > 0 && us.All(u => u.Kind.IsBuilding());
        string count = $"{us.Count}/{s.Size}"; if (building || !small && Tight(us, right - tx - Wide(count, 17) - 8)) count = $"{us.Count}"; float cw = Text(p + new Vector2(right, 22), gone ? "gone" : count, 17, gone ? dim : Ui.Text, -1, HorizontalAlignment.Right); if (g >= 0) Glow(r, "squad" + g);
        if (!gone)
        {
            bool jam = AbilityBar.Off(us);
            // Name the package most of the squad is running. A dot of another colour says some are on something else.
            var by = _by; Tally(us, by); var pk = by[0].P; var tint = B.Tint(pk); string name = building ? BasePanel.GroupName(us) : pk?.Name ?? "Manual";
            if (!small) { float room = right - cw - 8 - tx; int size = 17; while (size > 14 && Wide(name, size) > room) size--; Text(p + new Vector2(tx, 22), name, size, tint, room); float wide = right - tx - (building ? 0 : FlagWide + 5); string word = jam ? Wide("package jammed", Grid.Small) > wide ? "jammed" : "package jammed" : s.Losing ? "losing" : s.Hit ? "under fire" : by.Count > 1 && !building ? $"{by[1].N} on {by[1].P?.Name ?? "Manual"}" : building ? BasePanel.Doing(B, us) : Then(us) ?? Doing(us); Text(p + new Vector2(tx, 43), word, Grid.Small, jam ? Models.Violet : s.Losing ? Ui.Bad : s.Hit ? Ui.Accent : by.Count > 1 && !building ? B.Tint(by[1].P) : building && BasePanel.CouldTrain(B, us) ? Ui.Accent : Grid.Soft, wide); }
            if (!building) Flag(r, g, pk, tint, jam);
            DrawRect(new(p + new Vector2(0, 0), new(3, r.Size.Y)), tint);
        }
        Bar(new(p + new Vector2(3, r.Size.Y - 6), new(r.Size.X - 4, 5)), s.Health, HealthTint(s.Health));
        string cap = g < 0 ? "" : Keys.Map.Cap("squad" + g); Spots.Add((r, b => { if (b.ButtonIndex == MouseButton.Right /* only in a replay */ || b.DoubleClick) { B.PickSquad(g, true); Sfx.Play("click", .5f); } else B.PickSquad(g, false, b.ShiftPressed); if (g >= 0) B.Touch("squad" + g); },
            !Over(r) ? null : g < 0 ? new("No squad number yet", "Click to select them, then press Ctrl and a number to make them that squad.") : new($"Squad {g}", $"Click or press {cap} to select it. Do it twice to look at it." + (Profile.I.Set.Visits ? $"\nHold {cap}, press a package key and let go: the squad changes package and you get your old selection back." : ""), cap)));
    }
}

/// <summary>Who is selected, as a grid of portraits with their health. One unit on its own shows its numbers.</summary>
public partial class SelectionPanel : Drawn
{
    readonly Portraits _faces; readonly List<UnitFrame> _us = new(); readonly List<(UnitKind Kind, int N)> _kinds = new();
    static readonly Comparison<UnitFrame> ByKind = (a, b) => a.Kind != b.Kind ? (int)a.Kind - (int)b.Kind : a.Id - b.Id;
    public SelectionPanel(BattleScreen b, Portraits faces) : base(b) { _faces = faces; TextureFilter = TextureFilterEnum.LinearWithMipmaps; SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); OffsetLeft = Grid.MidLeft; OffsetRight = -Grid.Edge - Grid.CardWide - Grid.Gap; OffsetBottom = -Grid.Foot; OffsetTop = -Grid.Foot - Grid.Tall; }

    public override void _Draw()
    {
        Spots.Clear(); Back(new(Vector2.Zero, Size)); var us = _us; us.Clear(); foreach (var u in B.Now.Units) if (B.Sel.Contains(u.Id)) us.Add(u); us.Sort(ByKind);
        if (us.Count == 0) { Text(new(18, 34), "Nobody selected", 19, Ui.Text); Text(new(18, 60), "Drag a box around units, or press a squad's number.", Grid.Small, Grid.Soft); return; }
        if (us.Count == 1) { One(us[0]); return; }
        var kinds = _kinds; kinds.Clear(); foreach (var u in us) if (kinds.Count > 0 && kinds[^1].Kind == u.Kind) kinds[^1] = (u.Kind, kinds[^1].N + 1); else kinds.Add((u.Kind, 1)); float x = 16, gap = kinds.Count > 7 ? 14 : 26; int letters = kinds.Count > 7 ? 16 : 19;
        // The heading doubles as the choice of kind that package keys go to.
        foreach (var (kind, many) in kinds)
        {
            string s = $"{many} {(many == 1 ? RuleText.TypeNoun(kind) : RuleText.TypeNames(kind))}"; bool on = B.Kind == kind, off = B.Kind != null && !on; float w = Wide(s, letters); Text(new(x, 27), s, letters, on ? Ui.Accent : off ? Ui.Dim with { A = .7f } : Ui.Text); if (on) DrawLine(new(x, 33), new(x + w, 33), Ui.Accent, 2);
            var head = new Rect2(x - 6, 6, w + 12, 30); if (kinds.Count > 1) Spots.Add((head, _ => B.Kind = B.Kind == kind ? null : kind, !Over(head) ? null : new(char.ToUpperInvariant(RuleText.TypeNames(kind)[0]) + RuleText.TypeNames(kind)[1..] + " only", "Package keys go to this kind and leave the rest of the selection as it is. Click again for everyone.", Keys.Map.Cap("kind")))); x += w + gap;
        }
        if (B.Visiting is var back and >= 0) Text(new(Size.X - 16, 27), $"Let go of {Keys.Map.Cap("squad" + back)} to go back to your last selection", Grid.Small, Ui.Accent, -1, HorizontalAlignment.Right);
        else if (kinds.Count > 1 && x < Size.X - 260) Text(new(Size.X - 16, 27), B.Kind == null ? $"{Keys.Map.Cap("kind")}: one kind at a time" : "Package keys go to these only", Grid.Small, Grid.Soft, -1, HorizontalAlignment.Right);
        var can = AbilityBar.Lines(us, B.Kind); float foot = Ability(can), top = 42; Lay(us, Size.X - 32, Size.Y - top - 10 - foot); var (per, size, tall) = _laid;
        for (int i = 0; i < us.Count; i++)
        {
            var u = us[i]; var r = new Rect2(16 + i % per * (size + 5), top + i / per * (tall + 5), size, tall); if (r.End.Y > Size.Y - 6 - foot) break; float share = u.Hp / u.MaxHp; bool off = B.Kind is { } only && u.Kind != only;
            DrawRect(r, new(0, 0, 0, .35f)); var face = _faces.Of(u.Kind, u.Team); float side = face.GetWidth(), cut = side * size / tall; DrawTextureRectRegion(face, r, new((side - cut) / 2, 0, cut, side), new Color(1, 1, 1, off ? .35f : 1)); if (share < .35f) DrawRect(r, Ui.Bad with { A = .22f }); Bar(new(r.Position + new Vector2(0, tall - 4), new(size, 4)), share, u.Team == 1 ? Ui.Theirs : HealthTint(share)); DrawRect(new(r.Position, new(size, 2)), u.Team == 0 && !u.Kind.IsBuilding() ? B.Tint(u.Package) : Ui.Line);
            DrawRect(r, Over(r) ? Ui.Text : new(0, 0, 0, .8f), false, 1); int id = u.Id; Spots.Add((r, b => B.PickUnit(id, b.ShiftPressed, b.CtrlPressed), !Over(r) ? null : new($"{B.World.T[u.Kind].Name}, {MathF.Ceiling(u.Hp):0} of {u.MaxHp:0} health", (u.Kind.IsBuilding() || u.Team == 1 ? "" : u.Package == null ? "On Manual. " : $"Running {u.Package.Name}. ") + "Click to select only this one. Shift and click to leave it out. Ctrl and click for its kind.")));
        }
    }

    (int Per, float Wide, float Tall) _laid; readonly HashSet<int> _of = new(); Vector2 _in;
    /// <summary>The pictures are as big as they fit, and a few of them stand taller than wide. While a squad only loses soldiers everybody keeps his size, until half of it is gone, so that nothing jumps about in a fight.</summary>
    void Lay(List<UnitFrame> us, float wide, float high)
    {
        bool same = _in == new Vector2(wide, high) && us.Count * 2 > _of.Count; if (same) foreach (var u in us) if (!_of.Contains(u.Id)) { same = false; break; } if (same) return;
        _of.Clear(); foreach (var u in us) _of.Add(u.Id); _in = new(wide, high); _laid = default;
        for (int rows = 1; rows <= 6; rows++) { int per = (us.Count + rows - 1) / rows; float h = MathF.Floor((high + 5) / rows - 5), w = MathF.Floor(MathF.Min(h, (wide + 5) / per - 5)); h = MathF.Min(h, MathF.Floor(w * 1.35f)); if (w > 0 && w * h > _laid.Wide * _laid.Tall) _laid = (per, w, h); }
    }

    /// <summary>Along the bottom: what the ability key would do right now.</summary>
    float Ability(List<string> can)
    {
        if (can.Count == 0 || B.Replaying || B.Over) return 0; var r = new Rect2(1, Size.Y - 33, Size.X - 2, 32); DrawRect(r, new(1, 1, 1, .04f)); DrawLine(r.Position, r.Position + new Vector2(r.Size.X, 0), Ui.Line, 1); float x = 16;
        foreach (string s in can) { x += Text(new(x, Size.Y - 11), Keys.Map.Cap("ability"), 18, Ui.Accent) + 10; x += Text(new(x, Size.Y - 11), s, 16, Ui.Text) + 34; } if (B.Frozen) DrawRect(r, Ui.Panel with { A = .66f }); return 26;
    }

    void One(UnitFrame u)
    {
        float foot = Ability(AbilityBar.Lines([u]));
        float share = u.Hp / u.MaxHp; var r = new Rect2(16, 14, Size.Y - 32 - foot, Size.Y - 32 - foot); DrawRect(r, new(0, 0, 0, .35f)); DrawTextureRect(_faces.Of(u.Kind, u.Team), r, false); DrawRect(r, Ui.Line, false, 1); float x = r.End.X + 20; var st = B.World.T[u.Kind];
        Text(new(x, 38), st.Name, 24, u.Team == 0 ? Ui.Text : Ui.TheirsPale); Text(new(x, 62), $"{MathF.Ceiling(u.Hp):0} / {u.MaxHp:0} health", 17, Grid.Soft); Bar(new(x, 72, 260, 6), share, u.Team == 1 ? Ui.Theirs : HealthTint(share));
        if (u.Kind == UnitKind.Medic) Text(new(x, 104), $"Bandages for {u.Bandages * B.World.T.MendSupply:0} more health   Reach {st.Reach:0.#}   Speed {st.Speed:0.#}", 17, Grid.Soft);
        if (st.Damage > 0) Text(new(x, 104), $"Damage {st.Damage:0.#}   Reach {st.Range:0.#}   Speed {st.Speed:0.#}", 17, Grid.Soft);
        if (u.Team == 0 && !u.Kind.IsBuilding()) Text(new(x, 130), u.Package == null ? "Manual: does only what you say" : $"Running {u.Package.Name}", 17, B.Tint(u.Package)); else if (u.Team == 1 && u.Package != null && (B.Replaying || Profile.Knows(B.Sc))) Text(new(x, 130), $"Running {u.Package.Name}: {u.Package.Note}", 17, Grid.Soft, Size.X - x - 16);
        if (u.Flag != Flag.None) Text(new(x, 156), FlagWords.Of(u), 17, Ui.Accent, Size.X - x - 16);
        if (B.Paused && u.Kind.IsSoldier()) { if (Over(r)) DrawRect(r, Ui.Text, false, 1); Spots.Add((r, _ => GuideScreen.Open(u.Kind), !Over(r) ? null : new($"{st.Name} in the field guide", "What it is for, how to use it, and what it beats.", "F9"))); }
    }
}

/// <summary>Package keys over order keys, laid out as they are on the keyboard.</summary>
public partial class CommandCard : Drawn
{
    readonly List<UnitFrame> _sel = new(), _army = new();
    public CommandCard(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); OffsetLeft = -Grid.Edge - Grid.CardWide; OffsetRight = -Grid.Edge; OffsetBottom = -Grid.Foot; OffsetTop = -Grid.Foot - Grid.Tall; }

    public override void _Draw()
    {
        Spots.Clear(); Back(new(Vector2.Zero, Size)); const float top = 104; var sel = _sel; var army = _army; sel.Clear(); army.Clear();
        foreach (var u in B.Now.Units) if (u.Team == 0) { if (u.Kind.IsSoldier()) army.Add(u); if (B.Sel.Contains(u.Id) && (B.Kind == null || u.Kind == B.Kind)) sel.Add(u); }
        for (int i = 0; i < 5; i++)
        {
            int slot = i < 4 ? i : -1; var p = i < 4 ? B.Slots[i] : null; bool pair = i == HomeKeys.Lent && B.Spare.Count > 0; var r = new Rect2(8 + i * (Grid.Cell + 4), 8, Grid.Cell, pair ? Half : top); string id = i < 4 ? "package" + (i + 1) : "manual"; if (pair) SpareTile(new(r.Position.X, 8 + top - Half, Grid.Cell, Half), sel, id); bool some = B.Slots.Any(x => x != null) || army.Exists(u => u.Package != null);
            if (i < 4 && p == null || i == 4 && !some)
            {
                Cell(r, false, true); if (i == 4) { Text(r.Position + new Vector2(10, 29), Keys.Map.Cap(id), 24, Ui.Quiet with { A = .7f }); continue; }
                bool open = B.Sc.CanEdit && !B.Started; if (open) Cell(r, false); Text(r.Position + new Vector2(10, 29), Keys.Map.Cap(id), 24, open ? Ui.Text : Ui.Quiet with { A = .7f }); if (open) Text(r.Position + new Vector2(10, r.Size.Y - 16), "Choose", 17, Over(r) ? Colors.White : Grid.Soft); Glow(r, id);
                Spots.Add((r, _ => { B.Touch(id); B.ChooseFor(slot); }, open ? new("Choose a package", "Click or press the key, then pick what should be on it.", Keys.Map.Cap(id)) : new("Nothing on this key", $"It's for {HomeKeys.For[slot]}. {(B.Sc.CanEdit ? "You can fill it before a fight starts." : "This fight doesn't hand you one.")}", Keys.Map.Cap(id)))); continue;
            }
            var tint = BattleScreen.SlotTint(slot); bool Runs(UnitFrame u) => slot < 0 ? u.Package == null : B.SlotOf(u.Package) == slot; int using_ = sel.Count(Runs), all = army.Count(Runs); bool on = using_ > 0 && using_ == sel.Count;
            Cell(r, on); if (on) DrawRect(r.Grow(-1), Ui.Accent, false, 1);
            Text(r.Position + (pair ? new Vector2(10, 21) : new(10, 29)), Keys.Map.Cap(id), pair ? 20 : 24, tint); Flag(r, p, tint, all, B.Lent(id, p));
            if (pair) Named(r, p!.Name, on ? Colors.White : Ui.Text); else Wrapped(r, p?.Name ?? "Manual", on ? Colors.White : Ui.Text); if (sel.Count > 0 && using_ > 0) DrawRect(new(r.Position + new Vector2(0, r.Size.Y - 4), new(Grid.Cell * using_ / sel.Count, 4)), tint); Glow(r, id);
            Asked(r, p, on);
            if (B.PressThis == slot && !B.Frozen) { float beat = Options.Beat(.006f); DrawRect(r, Ui.Accent with { A = .08f + .22f * beat }); DrawRect(r, Ui.Accent, false, 2 + 2 * beat); }
            Spots.Add((r, b => { B.Touch(id); if (b.ButtonIndex == MouseButton.Right && p != null && B.Sc.CanEdit && !B.Started) B.ChooseFor(slot); else B.UsePackage(slot, b.ShiftPressed); }, !Over(r) ? null : new(p?.Name ?? "Manual", (p == null ? "Your units do only what you tell them." : p.Note) + "\nTap to switch. Hold to borrow it until you let go. With Shift, the switch waits until the orders you gave are done." + (p != null && B.Sc.CanEdit && !B.Started ? " Right-click to put another package here." : ""), Keys.Map.Cap(id), p)));
        }
        (string Id, string Name, bool On, Action Go, string Tip)[] orders = [("attack", "Attack", B.Aim == BattleScreen.Cursor.Attack, () => B.StartAim(BattleScreen.Cursor.Attack, true), "Then click. Units go there and do whatever their package says."), ("move", "Move", B.Aim == BattleScreen.Cursor.Move, () => B.StartAim(BattleScreen.Cursor.Move, true), "Then click. Right-clicking does the same."), ("patrol", "Patrol", B.Aim == BattleScreen.Cursor.Patrol, () => B.StartAim(BattleScreen.Cursor.Patrol, true), "Then click. Back and forth between here and there, attacking on the way."), ("stop", "Stop", false, () => B.OrderNow(OrderKind.Idle), "Forget every order."), ("hold", "Hold", sel.Count > 0 && sel.All(u => u.Order == OrderKind.Hold), () => B.OrderNow(OrderKind.Hold), "Stand here and shoot what comes in range.")];
        for (int i = 0; i < 5; i++)
        {
            var (id, name, on, go, tip) = orders[i]; var r = new Rect2(8 + i * (Grid.Cell + 4), 8 + top + 6, Grid.Cell, Size.Y - top - 22); bool can = sel.Count > 0 && !B.Over; Cell(r, on, !can);
            float w = Text(r.Position + new Vector2(10, 32), Keys.Map.Cap(id), 19, can ? Ui.Text : Ui.Quiet with { A = .8f }); Text(r.Position + new Vector2(17 + w, 32), name, 17, can ? Grid.Soft : Ui.Quiet with { A = .8f }, Grid.Cell - 20 - w); Glow(r, id); Spots.Add((r, _ => { B.Touch(id); go(); }, !Over(r) ? null : new(name, tip, Keys.Map.Cap(id))));
        }
        Asleep();
    }
    void Wrapped(Rect2 r, string s, Color c)
    {
        // Two short lines read better than one cut off, and a long word is set smaller before it is cut.
        const float wide = Grid.Cell - 18; int size = 17, most = r.Size.Y < 90 ? 1 : 2; var lines = Lines(s, size, wide); while (size > 14 && (lines.Count > most || lines.Any(l => Wide(l, size) > wide))) lines = Lines(s, --size, wide);
        if (lines.Count > most) lines = [.. lines.Take(most - 1), string.Join(" ", lines.Skip(most - 1))]; for (int i = 0; i < lines.Count; i++) Text(r.Position + new Vector2(10, r.Size.Y - 16 - 21 * (lines.Count - 1 - i)), lines[i], size, c, wide);
    }
}

public partial class Minimap : Drawn
{
    readonly float _k; readonly Vector2 _off; bool _held; protected override bool EveryFrame => true;
    public Minimap(BattleScreen b) : base(b)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); float high = Grid.Tall + Grid.Gap + Grid.TabTall; OffsetLeft = Grid.Edge; OffsetRight = Grid.Edge + Grid.MapWide; OffsetBottom = -Grid.Foot; _k = Math.Min((Grid.MapWide - 12) / b.Sc.Width, (high - 12) / b.Sc.Height);
        // Never lower than the panels beside it, taller only if the map is, and then by enough to look meant.
        if (b.Sc.Height * _k + 12 - Grid.Tall is > 0 and < 16) _k = (Grid.Tall - 12) / b.Sc.Height; float h = Math.Max(Grid.Tall, b.Sc.Height * _k + 12); OffsetTop = -Grid.Foot - h; _off = new((Grid.MapWide - b.Sc.Width * _k) / 2, (h - b.Sc.Height * _k) / 2);
    }
    V2 Ground(Vector2 p) => new(Math.Clamp((p.X - _off.X) / _k, 0, B.Sc.Width), Math.Clamp((p.Y - _off.Y) / _k, 0, B.Sc.Height)); public Vector2 Spot(V2 g) => P(g); Vector2 P(V2 g) => new(_off.X + g.X * _k, _off.Y + g.Y * _k);
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed && B.Aim != BattleScreen.Cursor.None) B.Fire(Ground(b.Position), 0, b.ShiftPressed); else { _held = b.Pressed; if (_held) Look(b.Position); } AcceptEvent();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } r) { if (B.Aim != BattleScreen.Cursor.None) B.Aim = BattleScreen.Cursor.None; else B.OrderFromMap(Ground(r.Position), r.ShiftPressed); AcceptEvent(); }
        else if (e is InputEventMouseMotion m && _held) Look(m.Position);
    }
    void Look(Vector2 p) { var g = Ground(p); B.LookAt(new(g.X, g.Y + B.View.Zoom * .06f)); }
    public override void _Draw()
    {
        Back(new(Vector2.Zero, Size)); DrawRect(new(_off, new Vector2(B.Sc.Width, B.Sc.Height) * _k), B.View.Look.Map); foreach (var w in B.Sc.Walls) DrawRect(new(P(new(w.X, w.Y)), new Vector2(w.W, w.H) * _k), new("6d6a60"));
        if (B.View.Fog.On) DrawTextureRect(B.View.Fog.Map, new(_off, new Vector2(B.Sc.Width, B.Sc.Height) * _k), false, Colors.Black);
        foreach (var m in B.Sc.Minerals) DrawRect(new(P(m) - new Vector2(2, 2), new(4, 4)), new("58d6dc"));
        var f = B.Now; for (int i = 0; i < f.Units.Length; i++) if (f.Seen[i] || B.View.ShowsAll) { var u = f.Units[i]; float s = Math.Max(4.5f, u.Radius * _k * 2); bool on = B.Sel.Contains(u.Id); DrawRect(new(P(u.Pos) - new Vector2(s, s) / 2, new(s, s)), on ? Colors.White : u.Team == 0 ? Ui.MineMap : Ui.TheirsMap); }
        GoalMarks.OnMap(this, B, P, _k); FlagArt.OnMap(this, B, P);
        var v = GetViewport().GetVisibleRect().Size; var lo = P(default); var hi = P(new(B.Sc.Width, B.Sc.Height)); var pts = new[] { Vector2.Zero, new(v.X, 0), v, new(0, v.Y), Vector2.Zero }.Select(p => P(B.View.Ground(p)).Clamp(lo, hi)).ToArray(); DrawPolyline(pts, new(1, 1, 1, .8f), 1.2f, true);
        float beat = Profile.I.Set.Calm ? .45f : Time.GetTicksMsec() % 900 / 900f; foreach (int g in B.Groups.Keys) if (B.Watches.TryGetValue(g, out var w) && B.Away(w) is { } where) DrawArc(P(where), 5 + 13 * beat, 0, MathF.Tau, 28, (w.State.Losing ? Ui.Bad : Ui.Accent) with { A = 1 - beat }, 2.5f, true);
        if (B.Alert is { } a && !B.OnScreen(a)) DrawArc(P(a), 5 + 8 * beat, 0, MathF.Tau, 24, Ui.Bad with { A = 1 - beat }, 2, true);
    }
}

/// <summary>Small pictures of the miniatures themselves, each rendered once.</summary>
public partial class Portraits : Node
{
    public Texture2D Of(UnitKind k, int team) => UnitPicture.Of(k, team);
}
