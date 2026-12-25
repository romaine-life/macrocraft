using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>The fights the player has made, each as its line of text, and which of them was open last.</summary>
    public List<string> Fights { get; set; } = new(); public int FightOpen { get; set; }
}

public enum What { Nothing, Squad, Several, Wall, Gate, Ring }
/// <summary>One thing on the table, by its place in the fight's own list.</summary>
public readonly record struct Thing(What What, int At = 0);

/// <summary>One of the player's fights with everything that belongs to working on it. It is kept while the game runs, so a try leaves it just as it was.</summary>
public sealed class Desk(Scenario s)
{
    public Scenario Now = s; readonly List<(Scenario S, Thing On)> _back = new(), _ahead = new(); public Thing On; public Vector2? Focus; public float Zoom; public Ruling? Said; string? _key; ulong _at;
    public bool CanUndo => _back.Count > 0; public bool CanRedo => _ahead.Count > 0;
    /// <summary>Which squads are picked, when it is several.</summary>
    public List<int> Many = new();
    /// <summary>Every squad that is picked, one or several.</summary>
    public IEnumerable<int> All => On.What switch { What.Squad => [On.At], What.Several => Many, _ => [] };
    public bool Chosen(int squad) => On.What == What.Squad ? On.At == squad : On.What == What.Several && Many.Contains(squad);
    /// <summary>Call before every change. Changes of the same thing right after each other count as one, so a dragged number is undone in one step.</summary>
    public void Mark(string? key = null)
    {
        ulong t = Time.GetTicksMsec(); bool same = key != null && key == _key && t - _at < 1500; (_key, _at) = (key, t); if (same) return; _back.Add((FightMaker.Copy(Now), On)); if (_back.Count > 200) _back.RemoveAt(0); _ahead.Clear();
    }
    /// <summary>Takes back the mark of a change that turned out to change nothing.</summary>
    public void Unmark() { if (_back.Count > 0) _back.RemoveAt(_back.Count - 1); _key = null; }
    bool Go(List<(Scenario S, Thing On)> from, List<(Scenario S, Thing On)> to) { if (from.Count == 0) return false; to.Add((Now, On)); (Now, On) = from[^1]; from.RemoveAt(from.Count - 1); if (On.What == What.Several) On = default; _key = null; Said = null; return true; }
    public bool Undo() => Go(_back, _ahead); public bool Redo() => Go(_ahead, _back);
    /// <summary>A package of the player's has changed. The copies in the fight follow, and those in every step that can be taken back do too: undo is about the drawing, and must not bring back old rules.</summary>
    public bool Follow(string was, Package now)
    {
        foreach (var steps in new[] { _back, _ahead }) for (int i = 0; i < steps.Count; i++) if (FightMaker.Follow(steps[i].S, was, now) is { } old) steps[i] = (old, steps[i].On);
        if (FightMaker.Follow(Now, was, now) is not { } s) return false; Now = s; Said = null; return true;
    }
}

/// <summary>
/// Where the player makes fights of their own: the real table in the middle, everything that can stand on it in a tray on the left, and one card on the right about whatever is picked.
/// What the mouse does to the table is in MakerHands.cs, the card in MakerCard.cs, the marks in MakerMarks.cs.
/// </summary>
public partial class MakerScreen : Control
{
    public const float Bar = 60, Tray = 164, Card = 384, Edge = 14; static Desk? _desk; static Func<Node>? _from;
    public static Desk D => _desk ??= Load(); BattleView _view = null!; public BattleView View => _view; Frame _frame = null!; int[] _squadOf = []; string _room = ""; bool _dirty = true, _stale = true; double _save = -1;
    readonly Dictionary<(int, UnitKind, Flag, int), List<int>> _ids = new(); int _lastId; readonly HashSet<int> _picked = new(), _over = new();
    readonly List<Control> _plates = new(); MakerMarks _marks = null!; LineEdit _name = null!; Label _saved = null!; Button _undo = null!, _redo = null!; MakerClock _clock = null!;

    // ------------------------------------------------------------------ coming and going

    /// <summary>Opens the player's own fights, and remembers where they came from.</summary>
    public static void Open(Func<Node> back) { _from = back; Main.I.Show(new MakerScreen()); }
    static Desk Load()
    {
        var all = Profile.I.Fights; if (all.Count == 0) { all.Add(FightText.Write(FightMaker.Fresh())); Profile.I.FightOpen = 0; } Profile.I.FightOpen = Math.Clamp(Profile.I.FightOpen, 0, all.Count - 1);
        if (FightText.Read(all[Profile.I.FightOpen]).Fight is { } f) return new(f);
        // One that can't be read stays in the save as it is, and is never written over.
        int other = all.FindIndex(x => FightText.Read(x).Fight != null); if (other < 0) { all.Add(FightText.Write(FightMaker.Fresh())); other = all.Count - 1; } Profile.I.FightOpen = other; return new(FightText.Read(all[other]).Fight!);
    }
    /// <summary>Every change is kept, so there is no way to lose a fight by forgetting to save it.</summary>
    public static void Keep() { var all = Profile.I.Fights; int i = Profile.I.FightOpen; if (_desk == null) return; string s = FightText.Write(D.Now); if (i >= 0 && i < all.Count) all[i] = s; else { all.Add(s); Profile.I.FightOpen = all.Count - 1; } Profile.Save(); }
    /// <summary>Adds a fight to the player's own and puts it on the table.</summary>
    public static void Add(Scenario s) { Keep(); s.Title = System.Text.RegularExpressions.Regex.Replace(s.Title, @"(?<=\S) \d+$", ""); string name = s.Title; for (int n = 2; Profile.I.Fights.Any(t => NameOf(t) == name); n++) name = $"{(s.Title.Length > FightMaker.NameLength - 3 ? s.Title[..(FightMaker.NameLength - 3)].TrimEnd() : s.Title)} {n}"; s.Title = name; Profile.I.Fights.Add(FightText.Write(s)); Turn(Profile.I.Fights.Count - 1); }
    /// <summary>The save was read again, so nothing that was on the desk before counts any more.</summary>
    public static void Forget() { _desk = null; Out = null; }
    /// <summary>The fight as it left the desk last, for a try or for the lab. Copies in it follow their packages too, so starting over starts with the package as it is by then.</summary>
    public static Scenario? Out;
    /// <summary>The player has changed one of their packages, on whatever page. See <see cref="FightMaker.Follow"/>.</summary>
    /// <param name="was">The package before, as shared text.</param>
    public static void Follow(string was, Package now)
    {
        var all = Profile.I.Fights; int open = _desk == null ? -1 : Profile.I.FightOpen; for (int i = 0; i < all.Count; i++) if (i != open && FightText.Read(all[i]).Fight is { } f && FightMaker.Follow(f, was, now) is { } next) all[i] = FightText.Write(next);
        if (Out != null) Out = FightMaker.Follow(Out, was, now) ?? Out; if (_desk?.Follow(was, now) != true) return; if (open >= 0 && open < all.Count) all[open] = FightText.Write(_desk.Now); (Main.I.Current as MakerScreen)?.Changed();
    }
    public static void Turn(int i) { Profile.I.FightOpen = i; _desk = null; _ = D; Keep(); }
    public static string NameOf(string line) => line.LastIndexOf('[') is var i and > 0 ? line[..i].Trim() : line;
    void Leave() { Keep(); Main.I.Show((_from ?? (() => new LabHome()))()); }

    /// <summary>Everything as it is on the table, played at once.</summary>
    void Play()
    {
        if (Modal.Top != null) return; if (FightMaker.Missing(D.Now) is { } no) { Tell(no); Sfx.Play("error"); return; } Remember(); Keep(); Out = FightMaker.Copy(D.Now); MakerBattle.Begin(Out);
    }
    /// <summary>The same fight in the lab, with this page as the way back.</summary>
    void Lab() { if (FightMaker.Missing(D.Now) is { } no) { Tell(no); Sfx.Play("error"); return; } Remember(); Keep(); Out = FightMaker.Copy(D.Now); MakerBattle.Deal(Out); Main.I.Show(LabScreen.ForCampaign(Out)); }
    void Remember() { D.Focus = _view.Focus; D.Zoom = _view.ZoomTo; }

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; MouseFilter = MouseFilterEnum.Stop; AddChild(_marks = new MakerMarks(this)); BuildBar(); BuildTray(); BuildRight(); BuildClock(); Table(); Show_(); Resized += Refit; CustomMinimumSize = new(1480, 960); // What the panels need at their fullest.
    }
    public override void _ExitTree() { if (IsInstanceValid(_view)) Remember(); StopJudging(true); if (_save >= 0) Keep(); }
    /// <summary>Closing the window keeps what was changed in the last second.</summary>
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest && _save >= 0) { _save = -1; Keep(); } }

    // ------------------------------------------------------------------ the table

    // With large words the page is shown smaller, so that everything fits. The table behind it is not, so its places are turned into places on the page here.
    public Vector2 Screen(V2 p, float h = 0) => GetGlobalTransform().AffineInverse() * _view.Screen(p, h); V2 Ground(Vector2 p) => _view.Ground(GetGlobalTransform() * p); bool Over(Control c, Vector2 p) => c.GetGlobalRect().HasPoint(GetGlobalTransform() * p);
    /// <summary>How big the table on show is. While its size is being dragged the fight is already ahead of it.</summary>
    public V2 Shown { get; private set; }
    /// <summary>Whatever the floor, the light or the walls are made of has changed: the table is set again, just as the battle does it.</summary>
    void Table()
    {
        var s = D.Now; string room = $"{s.Table} {s.Width} {s.Height} {string.Join(' ', s.Walls)} {string.Join(' ', s.Gates)} {string.Join(' ', s.Minerals)}"; if (room == _room) return; _room = room; var old = _view;
        AddChild(_view = new BattleView()); MoveChild(_view, 0); _view.SetUp(s); _view.Selected = _picked; _view.Preview = _over; _view.PackageTint = p => p == null ? BattleScreen.NoPackage : BattleScreen.SlotTint(Profile.KeyOf(D.Now, p));
        if (old != null) { bool all = MathF.Abs(old.ZoomTo - _whole) < .5f; _view.Focus = old.Focus; _view.Zoom = old.Zoom; RemoveChild(old); old.QueueFree(); Measure(); _view.ZoomTo = all ? _whole : Math.Min(old.ZoomTo, Farthest); } Shown = new(s.Width, s.Height);
    }
    /// <summary>The part of the screen no panel covers.</summary>
    public Rect2 Between => new(Tray + Edge * 2, Bar + 6, Size.X - Tray - Card - Edge * 4, Size.Y - Bar - MakerClock.Tall - Edge * 2 - 10);
    /// <summary>How far back the camera has to be for the whole table to fit there, and how far down the picture has to move to have it in the middle.</summary>
    float _whole = 40, _down = 0; float Farthest => _whole * 1.06f;
    /// <summary>Tries distances until the table fits between the panels, frame and all.</summary>
    void Measure()
    {
        var s = D.Now; var (focus, zoom) = (_view.Focus, _view.Zoom); var room = Between; const float rim = 1.3f; V2[] corners = [new(-rim, -rim), new(s.Width + rim, -rim), new(s.Width + rim, s.Height + rim), new(-rim, s.Height + rim)]; _view.Cam.Far = 320; if (room.Size.X < 50 || room.Size.Y < 50) return;
        Rect2 Seen(float from) { _view.Focus = new(s.Width / 2, s.Height / 2); _view.Zoom = from; _view.PlaceCamera(0); Shift(); var r = new Rect2(Screen(corners[0]), Vector2.Zero); foreach (var c in corners) r = r.Expand(Screen(c)); return r; }
        _down = 0; float lo = 11, hi = 190; for (int i = 0; i < 14; i++) { float mid = (lo + hi) / 2; var r = Seen(mid); if (r.Size.X <= room.Size.X && r.Size.Y <= room.Size.Y) hi = mid; else lo = mid; }
        _whole = hi; _down = room.GetCenter().Y - Seen(hi).GetCenter().Y; (_view.Focus, _view.Zoom) = (focus, zoom); _view.PlaceCamera(0); Shift();
    }
    /// <summary>The first look at it: as it was left, or all of it. Only now is it known how large the page is.</summary>
    void Place() { if (_placed) return; _placed = true; FitTable(); if (D.Focus is { } f) { _view.Focus = f; _view.Zoom = _view.ZoomTo = MathF.Min(D.Zoom, Farthest); } }
    bool _placed; void FitTable() { Measure(); _view.Focus = new(D.Now.Width / 2, D.Now.Height / 2); _view.Zoom = _view.ZoomTo = _whole; }
    void Shift() { float unit = 2 * MathF.Tan(Mathf.DegToRad(_view.Cam.Fov / 2)) * _view.Zoom * 1.026f / Size.Y; var off = Between.GetCenter() - Size / 2; _view.Cam.HOffset = -off.X * unit; _view.Cam.VOffset = (off.Y + _down) * unit; }
    /// <summary>The window has another size, so the table has to fit again.</summary>
    void Refit() { if (!IsInstanceValid(_view) || !_placed) return; bool all = MathF.Abs(_view.ZoomTo - _whole) < .5f; if (all) FitTable(); else { Measure(); _view.ZoomTo = MathF.Min(_view.ZoomTo, Farthest); } }

    /// <summary>Stands everybody up where they would start. Late squads are shown too, and each miniature keeps to one kind of unit for as long as this screen is open.</summary>
    void Stand()
    {
        var s = FightMaker.Copy(D.Now); s.Walls = []; if (Ghost is { } g) s.Squads.Add(g); s.Squads = s.Squads.Select(q => q with { At = 0, Delay = 0, Attack = null, March = null }).ToList(); _frame = Frame.Of(s.Build(Profile.Tuning)); _squadOf = new int[_frame.Units.Length]; Array.Fill(_squadOf, -1);
        var used = new Dictionary<(int, UnitKind, Flag, int), int>(); int u = 0; for (int i = 0; i < s.Squads.Count; i++) for (int n = 0; n < s.Squads[i].Count && u < _frame.Units.Length; n++, u++)
        {
            ref var f = ref _frame.Units[u]; var key = (f.Team, f.Kind, f.Captain ? f.Flag : Flag.None, (int)(f.Radius * 100)); int k = used.GetValueOrDefault(key); used[key] = k + 1; if (!_ids.TryGetValue(key, out var ids)) _ids[key] = ids = new(); while (ids.Count <= k) ids.Add(++_lastId); f.Id = ids[k]; _squadOf[u] = i;
        }
        Light();
    }
    /// <summary>Rings under whoever is picked and whoever the mouse is on.</summary>
    void Light()
    {
        _picked.Clear(); _over.Clear(); var box = Boxed(); for (int i = 0; i < _squadOf.Length; i++) { int n = _squadOf[i]; if (D.Chosen(n) || box.Contains(n)) _picked.Add(_frame.Units[i].Id); else if (_hover.What == What.Squad && n == _hover.At) _over.Add(_frame.Units[i].Id); }
    }

    /// <summary>Something about the fight changed. Everything on screen follows, and the fight is kept a moment later.</summary>
    /// <summary>The numbers of the game have changed. What the judge said was about the old ones.</summary>
    public void Retuned() { D.Said = null; StopJudging(); _stale = true; }
    void Changed(bool card = true) { _dirty = true; _stale |= card; D.Said = null; StopJudging(); _save = 1.2; }
    void Show_()
    {
        Table(); if (D.On.What == What.Several) { D.Many.RemoveAll(i => i >= D.Now.Squads.Count); if (D.Many.Count < 2) D.On = default; } if (D.On.What switch { What.Squad => D.On.At >= D.Now.Squads.Count, What.Wall => D.On.At >= D.Now.Walls.Length, What.Gate => D.On.At >= D.Now.Gates.Length, What.Ring => D.On.At >= D.Now.Spots.Length, _ => false }) D.On = default;
        Stand(); BuildCard(); if (!_name.IsEditing()) _name.Text = D.Now.Title; _undo.Disabled = !D.CanUndo; _redo.Disabled = !D.CanRedo; _dirty = _stale = false;
    }

    public override void _Process(double d)
    {
        float dt = MathF.Min((float)d, .1f); Place(); if (_hold == Hold.None && _hand == null) { if (_stale) Show_(); } if (_dirty) { Stand(); _dirty = false; _undo.Disabled = !D.CanUndo; _redo.Disabled = !D.CanRedo; }
        if (_save >= 0 && (_save -= d) < 0) { Keep(); _saved.Text = "Saved"; } else if (_save >= 0) _saved.Text = "";
        Glide(dt); Shift(); _marks.Ground(_view); _view.Draw(_frame, _frame, 1, dt, true); _marks.QueueRedraw(); _clock.QueueRedraw(); Judging();
    }
    void Glide(float dt)
    {
        if (!Typing && D.On.What == What.Nothing && Modal.Top == null && KeyWalk.At == null) { var way = Vector2.Zero; foreach (var (k, v) in new[] { (Key.Left, Vector2.Left), (Key.Right, Vector2.Right), (Key.Up, Vector2.Up), (Key.Down, Vector2.Down) }) if (Input.IsKeyPressed(k)) way += v; _view.Focus += way * dt * _view.Zoom * .9f; }
        if (MathF.Abs(_view.Zoom - _view.ZoomTo) < .02f) return; Shift(); _view.PlaceCamera(0); var on = Ground(_mouse); _view.Zoom = Mathf.Lerp(_view.Zoom, _view.ZoomTo, 1 - MathF.Exp(-dt * 20)); Shift(); _view.PlaceCamera(0); var now = Ground(_mouse); _view.Focus += new Vector2(on.X - now.X, on.Y - now.Y); _view.PlaceCamera(0);
    }
    bool Typing => GetViewport().GuiGetFocusOwner() is LineEdit;

    // ------------------------------------------------------------------ the bar along the top

    PanelContainer Plate(float pad) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Skin.Plate(pad)); AddChild(p); _plates.Add(p); return p; }
    void BuildBar()
    {
        var bar = new Panel { MouseFilter = MouseFilterEnum.Stop }; bar.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new("12171c"), BorderColor = Ui.Line, BorderWidthBottom = 1 }); AddChild(bar); bar.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); bar.OffsetBottom = Bar; _plates.Add(bar);
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 6); bar.AddChild(row.Full()); row.OffsetLeft = Edge; row.OffsetRight = -Edge;
        _name = new LineEdit { Text = D.Now.Title, MaxLength = FightMaker.NameLength, CustomMinimumSize = new(380, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = "Click to give it another name", SelectAllOnFocus = true, ContextMenuEnabled = false }; _name.AddThemeFontOverride("font", Ui.Heading); _name.AddThemeFontSizeOverride("font_size", 27); _name.AddThemeStyleboxOverride("normal", Ui.Box(Colors.Transparent, 8)); _name.AddThemeStyleboxOverride("focus", Ui.Box(Ui.Ink, 8, 2, Ui.Accent));
        _name.TextChanged += t => { if (t.Trim() == "") return; D.Mark("name"); D.Now.Title = FightMaker.Name(t); _save = 1.2; }; _name.TextSubmitted += _ => _name.ReleaseFocus(); _name.FocusExited += () => _name.Text = D.Now.Title; _saved = Ui.Label("Saved", 17, Ui.Quiet); _saved.SizeFlagsVertical = SizeFlags.ShrinkCenter; _saved.CustomMinimumSize = new(60, 0);
        Button T(string name, string key, Action go, string tip) => MenuParts.Tool(name, key, go, tip, () => false); Control Gap(float w) => new() { CustomMinimumSize = new(w, 0), MouseFilter = MouseFilterEnum.Ignore };
        row.With(T("Back", "Esc", Leave, "Your fight is kept."), Gap(10), _name, _saved, new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill(), _undo = new IconBtn(Glyph.Undo, "Undo (Ctrl+Z)", () => Step(false), 40), _redo = new IconBtn(Glyph.Redo, "Redo (Ctrl+Y)", () => Step(true), 40), Gap(16),
            T("Your fights", "O", () => MakerList.Open(this), "Open another fight, start a new one, or start from one of the game's."), T("Lab", "L", Lab, "Packages play it a hundred times, and you see what each unit did and why."), T("Copy", "", () => { Remember(); Add(FightMaker.Copy(D.Now)); Again(); Tell("This is the copy. The first one is under Your fights."); }, "Makes a second one, to change without losing this one."), T("Share", "", Share, "Copies this fight as one line of text."), T("Paste", "", () => MakerList.Paste(this), "Opens a fight from a line of text."));
    }
    void Step(bool ahead) { if (ahead ? D.Redo() : D.Undo()) { Sfx.Play("click", .5f); StopJudging(); _save = 1.2; Show_(); } }
    void Share() { Keep(); MakerList.Clip = FightText.Write(D.Now); Tell("Copied as one line of text. Whoever pastes it has your fight, packages and all."); }
    /// <summary>Another fight has been put on the desk.</summary>
    public void Again() { _hand = null; _hold = Hold.None; _name.ReleaseFocus(); StopJudging(); _save = -1; Show_(); FitTable(); }

    // ------------------------------------------------------------------ the tray on the left

    void BuildTray()
    {
        var p = Plate(10); p.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft); p.OffsetLeft = Edge; p.OffsetTop = Bar + Edge; p.OffsetRight = Edge + Tray; var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 6); p.AddChild(v); _tray = p;
        var grid = new GridContainer { Columns = 2 }; grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 5); v.AddChild(grid);
        foreach (int team in new[] { 0, 1 }) { var l = MenuParts.Small(team == 0 ? "Yours" : "Theirs", (team == 0 ? Ui.Mine : Ui.Theirs).Lightened(.35f), 15); l.HorizontalAlignment = HorizontalAlignment.Center; grid.AddChild(l.Fill()); }
        foreach (var k in FightMaker.Kinds) foreach (int team in new[] { 0, 1 })
        {
            var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new(69, 62) }; b.SetMeta("says", $"{(team == 0 ? "Your" : "Their")} {RuleText.TypeNames(k)}"); Explain(b, $"{char.ToUpperInvariant(RuleText.TypeNoun(k)[0])}{RuleText.TypeNoun(k)[1..]}. {(k == UnitKind.Decoy ? "To most rules it looks like the best target there is. It can't hurt anybody." : BasePanel.About(k))}"); foreach (var s in new[] { "normal", "pressed" }) b.AddThemeStyleboxOverride(s, Ui.Box(Ui.Inset, 0, 2, Ui.Line)); b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Hover, 0, 2, MenuParts.Steel));
            var face = new TextureRect { Texture = UnitPicture.Of(k, team), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore }; b.AddChild(face.Full()); face.OffsetTop = 2; face.OffsetBottom = -4; var line = new ColorRect { Color = team == 0 ? Ui.Mine : Ui.Theirs, MouseFilter = MouseFilterEnum.Ignore }; b.AddChild(line); line.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); line.OffsetTop = -3; b.ButtonDown += () => Take(new(What.Squad, k, team)); grid.AddChild(b);
        }
        v.With(new Hairline(Ui.Line, 9)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 6); v.AddChild(row);
        foreach (var (w, name, tip) in new[] { (What.Wall, "Wall", "Wall. Nobody walks or shoots through it. Click here, then draw it, or just drag it over."), (What.Gate, "Gate", "Gate. The enemy wants to get through, and you have to keep it shut."), (What.Ring, "Ring", "Ring. You win by standing in it long enough. With several, it moves from one to the next.") })
        {
            var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new(44, 66) }; b.SetMeta("says", name); Explain(b, tip); b.ButtonDown += () => Take(new(w)); b.Draw += () => Sign(b, w, name); row.AddChild(b.Fill());
        }
    }
    void BuildClock() { AddChild(_clock = new MakerClock(this)); _clock.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); _clock.OffsetLeft = Tray + Edge * 2; _clock.OffsetRight = -Card - Edge * 2; _clock.OffsetTop = -MakerClock.Tall - Edge; _clock.OffsetBottom = -Edge; _plates.Add(_clock); }
    /// <summary>Something was moved without going over the table.</summary>
    public void Moved() => Changed();
    void Explain(Button b, string s) { b.MouseEntered += () => { _about = s; _toldAt = 0; Sfx.Play("hover"); }; b.MouseExited += () => { if (_about == s) _about = ""; }; }
    string _about = ""; PanelContainer _tray = null!;
    static void Sign(Button b, What w, string name)
    {
        var c = b.IsHovered() ? Colors.White : new Color("c3ccd3"); var o = new Vector2(b.Size.X / 2, 25);
        if (w == What.Wall) for (int y = 0; y < 3; y++) for (int x = 0; x < 2; x++) b.DrawRect(new(o.X - 13 + x * 13 + (y % 2 == 1 ? 3 : 0), o.Y - 11 + y * 8, y % 2 == 1 && x == 1 ? 9 : 11, 6), c);
        else if (w == What.Gate) { for (int i = -2; i <= 2; i++) b.DrawColoredPolygon([o + new Vector2(i * 6 - 2, 12), o + new Vector2(i * 6 - 2, -7), o + new Vector2(i * 6, -11), o + new Vector2(i * 6 + 2, -7), o + new Vector2(i * 6 + 2, 12)], c); b.DrawLine(o + new Vector2(-15, 4), o + new Vector2(15, 4), c, 2.5f); }
        else { b.DrawArc(o, 12, 0, MathF.Tau, 32, c, 2.4f, true); b.DrawCircle(o, 2.6f, c, true, -1, true); }
        b.DrawString(ThemeDB.FallbackFont, new(0, b.Size.Y - 9), name, HorizontalAlignment.Center, b.Size.X, 17, c);
    }

    // ------------------------------------------------------------------ keys

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || _hold is not (Hold.None or Hold.Pan) || _clock.Busy || e is not InputEventKey { Pressed: true } k) return; bool ctrl = k.CtrlPressed, done = true; var window = GetViewport();
        switch (k.Keycode)
        {
            case Key.Space or Key.Enter or Key.KpEnter when !k.Echo: Play(); break;
            case Key.Escape when !k.Echo: if (_hand != null) Take(null); else if (D.On.What != What.Nothing) Pick(default); else Leave(); break;
            case Key.Delete or Key.Backspace: Remove(); break;
            case Key.Z when ctrl && !k.ShiftPressed: Step(false); break; case Key.Y when ctrl: case Key.Z when ctrl: Step(true); break; case Key.D when ctrl: Double(); break; case Key.C when ctrl: Copy(); break; case Key.V when ctrl: Paste(); break; case Key.A when ctrl: PickAll(Enumerable.Range(0, D.Now.Squads.Count).ToList()); break;
            case Key.O when !ctrl: MakerList.Open(this); break; case Key.L when !ctrl: Lab(); break; case Key.F when !ctrl: Judge(); break;
            case Key.Equal or Key.Plus or Key.KpAdd: Count(1); break; case Key.Minus or Key.KpSubtract: Count(-1); break;
            case Key.Left or Key.Right or Key.Up or Key.Down when D.On.What != What.Nothing: Nudge(k.Keycode switch { Key.Left => new(-.5f, 0), Key.Right => new(.5f, 0), Key.Up => new(0, -.5f), _ => new(0, .5f) }); break;
            case Key.Left or Key.Right or Key.Up or Key.Down when !ctrl: break; // With nothing picked they move the view, which Glide does.
            case >= Key.Key1 and <= Key.Key9: NumberKey((int)(k.Keycode - Key.Key0), ctrl); break;
            default: done = false; break;
        }
        if (done) window.SetInputAsHandled();
    }
    void Count(int by) { bool any = false; foreach (int i in D.All.ToList()) { var q = D.Now.Squads[i]; int n = Math.Clamp(q.Count + by, 1, Room(q.Count)); if (n == q.Count) continue; if (!any) D.Mark("count" + i); any = true; D.Now.Squads[i] = q with { Count = n }; } if (any) Changed(); }

    /// <summary>For scripted games: where a point of the table is on screen.</summary>
    public Vector2 On(V2 p) => _view.Screen(p);
    public string Report() { var s = D.Now; return $"own fight \"{s.Title}\" {s.Width:0}x{s.Height:0} {s.Table}, {s.Squads.Count} squads ({string.Join(", ", s.Squads.Select(q => $"{(q.Team == 0 ? "our" : "their")} {q.Count} {q.Kind} at {q.X:0.#},{q.Y:0.#}{(q.At > 0 ? $" after {q.At:0}s" : "")}{(q.Captain != Flag.None ? " " + q.Captain : "")}{(q.Package != null ? $" [{q.Package.Name}]" : "")}{(q.Attack is { } to ? $" to {to.X:0.#},{to.Y:0.#}" : q.March is { } way ? $" away to {way[^1].X:0.#},{way[^1].Y:0.#}" : "")}"))}), walls {string.Join(" ", s.Walls.Select(w => $"{w.X:0.#},{w.Y:0.#},{w.W:0.#}x{w.H:0.#}"))}, {s.Gates.Length} gates, {s.Spots.Length} rings of {s.SpotSize:0.#}, picked {D.On.What} {D.On.At}, {FightText.Write(s).Length} letters{(D.Said is { } r ? $", judged: {r.Says}" : "")}"; }
}
