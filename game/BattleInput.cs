using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// Mouse and keyboard in a fight. Selection and orders follow StarCraft 2 wherever it has an answer.
public partial class BattleScreen
{
    public enum Cursor { None, Attack, Move, Patrol }

    public readonly HashSet<int> Sel = new(); public readonly ControlGroups Groups;
    /// <summary>In a mixed selection, the kind that package keys go to. Null means everyone.</summary>
    public UnitKind? Kind;
    public Cursor Aim; public readonly HashSet<int> Preview = new(); public int Hovered;
    Vector2? _dragFrom; readonly EdgePush _edge = new(); Vector2 _mouse => new(_edge.At.X, _edge.At.Y); V2? _grab; ulong _groupAt, _clickAt; Vector2 _clickPos; UnitKind _clickKind; int _lastGroup = -1; public Vector2? DragFrom => _dragFrom; public Vector2 Mouse => _mouse;
    readonly HeldPackages _borrow = new(); readonly HeldSquads _visit = new(); void Acted() { _visit.Ordered(); _hints.Ordered(); } readonly KeyHints _hints = new(Profile.I.KeysKnown); readonly (V2 At, float Zoom)?[] _spots = new (V2, float)?[5];
    static double Clock => Time.GetTicksMsec() / 1000.0;
    /// <summary>This package key has been held long enough that letting go undoes it, and this is what it lends.</summary>
    public bool Lent(string key, Package? p) => _borrow.Held(key, Clock, p);
    /// <summary>This soldier runs a package only for as long as a key is held.</summary>
    public bool Borrowing(int unit) => _borrow.Borrowed(unit, Runs(unit), Clock);
    /// <summary>What a unit runs, orders that wait for the next step included.</summary>
    Package? Runs(int unit) => World.Get(unit) is { } u ? World.PackageToBe(u) : null;
    /// <summary>The squad number being held after an order, so letting go brings the old selection back. Zero counts as a number, so none is -1.</summary>
    public int Visiting => _visit.Visiting(Clock)?.Squad ?? -1;

    /// <summary>Counts every key and button, so the panels know to draw themselves again at once.</summary>
    public int Inputs { get; private set; }
    public override void _Input(InputEvent ev)
    {
        if (ev is not InputEventMouseMotion) Inputs++; if (Covered) return; Hurry(ev);
        // Motion and releases are followed everywhere, so a drag that ends over a panel still ends.
        if (ev is InputEventMouseMotion m)
        {
            _edge.Moved(new(m.Position.X, m.Position.Y)); if (_grab is { } g) { Moved(); var now = View.Ground(_mouse); View.Focus += new Vector2(g.X - now.X, g.Y - now.Y); View.PlaceCamera(0); }
            if (_dragFrom is { } a) Box(a, _mouse);
        }
        else if (ev is InputEventMouseButton { Pressed: false } b)
        {
            _edge.Found(new(b.Position.X, b.Position.Y)); if (b.ButtonIndex == MouseButton.Middle) _grab = null;
            if (b.ButtonIndex == MouseButton.Left && _dragFrom is { } from) { _dragFrom = null; Preview.Clear(); Select(from, b.Position, b.ShiftPressed, b.CtrlPressed); }
        }
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (Covered) return;
        if (ev is InputEventMouseButton { Pressed: true } b) OnTheGround(b);
        else if (ev is InputEventKey { Echo: false } k) { if (k.Pressed) Press(k); else Release(k); }
    }
    /// <summary>A mouse button on the battlefield, or on something small that lies over it and has no use for this button.</summary>
    public void OnTheGround(InputEventMouseButton b) { if (_clash != null && !StillFighting) Moved(); _edge.Found(new(b.Position.X, b.Position.Y)); if (_base?.Click(b) != true) Button(b); }
    /// <summary>The next click is for a place on the ground: after A, M or D, or with a building in the hand.</summary>
    public bool Aims => Aim != Cursor.None || _base?.Placing != null;
    public override void _Notification(int what)
    {
        // Behind a panel, or in another window, the release of a held key or button is never seen. So let go of everything now, as a hand would.
        if (World != null && what == NotificationWMMouseExit && IsInsideTree()) { var v = GetViewport().GetVisibleRect().Size; _edge.Left(new(v.X, v.Y), Clock); }
        if (World != null && what is (int)NotificationPaused or (int)NotificationApplicationFocusOut) LetGo();
        if (World != null && what is (int)NotificationReady or (int)NotificationUnpaused or (int)NotificationApplicationFocusIn && IsInsideTree()) FindMouse();
        if (World != null && what == NotificationApplicationFocusOut && Profile.I.Set.PauseAway && (Main.Auto == null || Main.Auto.Leaving)) LookedAway();
    }
    /// <summary>Asks where the mouse is, after a time in which this fight was not told: before it began, or under a panel.</summary>
    void FindMouse() { var at = Main.Auto == null || AutoPlay.Real ? GetViewport().GetMousePosition() : AutoPlay.Mouse; _edge.Found(new(at.X, at.Y)); }
    void LetGo()
    {
        Calls.LetGo(); GiveBack(_borrow.UpAll(Clock, Runs)); GoBack(_visit.UpAll(Clock));
        if (_chain) Aim = Cursor.None; _chain = false; _grab = null; _dragFrom = null; Preview.Clear();
    }
    /// <summary>The player went to another window. A fight never goes on without them, and the click that brings them back is not an order.</summary>
    void LookedAway() => Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree() && Running && !Over && !Replaying && !GetTree().Paused) _hud.OpenMenu(); }).CallDeferred(); // Later, because a node takes no children while it is being told something.
    /// <summary>A card is open over the fight. It holds everything, as the panels that stop the whole game do.</summary>
    bool Covered => Modal.Top != null; bool _covered;

    void Button(InputEventMouseButton b)
    {
        switch (b.ButtonIndex)
        {
            case MouseButton.Middle: _grab = View.Ground(b.Position); break;
            case MouseButton.WheelUp: View.ZoomTo = Math.Max(11, View.ZoomTo * .88f); break;
            case MouseButton.WheelDown: View.ZoomTo = Math.Min(46, View.ZoomTo * 1.13f); break;
            case MouseButton.Right: if (Aim != Cursor.None) { Aim = Cursor.None; break; } if (Under(b.Position, 1) is { } foe) Order(OrderKind.AttackUnit, World.Get(foe)?.Pos ?? default, foe, b.ShiftPressed); else Order(OrderKind.Move, View.Ground(b.Position), 0, b.ShiftPressed); break;
            case MouseButton.Left: if (Aim != Cursor.None) Fire(View.Ground(b.Position), Under(b.Position, 1) ?? 0, b.ShiftPressed); else _dragFrom = b.Position; break;
        }
    }

    /// <summary>Orders are being queued with Shift held. Letting go of it puts the cursor away: a plain click after that would wipe out everything just queued.</summary>
    bool _chain;
    /// <summary>The click after A, M or D, on the table or on the small map. Shift keeps the cursor for the next one.</summary>
    public void Fire(V2 at, int foe, bool queue)
    {
        var aim = Aim; if (queue) _chain = true; else Aim = Cursor.None;
        if (aim == Cursor.Move) Order(OrderKind.Move, at, 0, queue); else if (aim == Cursor.Patrol) Order(OrderKind.Attack, at, 0, queue, true); else if (foe != 0) Order(OrderKind.AttackUnit, World.Get(foe)?.Pos ?? at, foe, queue); else Order(OrderKind.Attack, at, 0, queue);
    }

    int? Under(Vector2 p, int team)
    {
        int? best = null; float bd = 14, px = View.PixelsPerUnit;
        for (int i = 0; i < Now.Units.Length; i++)
        {
            var u = Now.Units[i]; if ((team >= 0 && u.Team != team) || (!Now.Seen[i] && !View.ShowsAll)) continue;
            // Anywhere on the miniature counts, from its base to its head, with a little slack around it.
            var foot = View.At(u.Id) is { } at ? View.Cam.UnprojectPosition(at) : View.Screen(u.Pos); var head = foot - new Vector2(0, (u.Kind.IsBuilding() ? 2.2f : 1.1f) * px * .55f);
            float d = Geometry2D.GetClosestPointToSegment(p, foot, head).DistanceTo(p) - u.Radius * px; if (d < bd) { bd = d; best = u.Id; }
        }
        return best;
    }
    void Hover() { Hovered = _dragFrom != null || Main.Auto == null && GetViewport().GuiGetHoveredControl() != null ? 0 : Under(_mouse, Aim == Cursor.Attack ? 1 : -1) ?? 0; View.Hovered = Hovered; View.HoverHostile = Aim == Cursor.Attack; }

    List<int> InBox(Vector2 a, Vector2 b)
    {
        var r = new Rect2(a, Vector2.Zero).Expand(b); var got = Now.Units.Where(u => u.Team == 0 && r.HasPoint(View.Screen(u.Pos, .4f))).ToList();
        // Dragging a box over an army should not also pick up workers and buildings, nor workers their depot.
        foreach (Func<UnitFrame, bool> want in new Func<UnitFrame, bool>[] { u => u.Kind.IsSoldier(), u => !u.Kind.IsBuilding() }) if (got.Any(want)) { got = got.Where(want).ToList(); break; }
        return got.Select(u => u.Id).ToList();
    }
    void Box(Vector2 a, Vector2 b) { Preview.Clear(); if (a.DistanceTo(b) >= 8) Preview.UnionWith(InBox(a, b)); }
    IEnumerable<int> Alike(UnitKind kind) { var view = GetViewport().GetVisibleRect(); return Now.Units.Where(u => u.Team == 0 && u.Kind == kind && view.HasPoint(View.Screen(u.Pos))).Select(u => u.Id); }

    void Select(Vector2 a, Vector2 b, bool shift, bool ctrl)
    {
        ulong now = Time.GetTicksMsec(); List<int> got;
        if (a.DistanceTo(b) >= 8) got = InBox(a, b);
        else if (Under(b, Replaying ? -1 : 0) is { } id)
        {
            var kind = Now.Units.First(u => u.Id == id).Kind; bool twice = now - _clickAt < 350 && kind == _clickKind && _clickPos.DistanceTo(b) < 24; _clickAt = now; _clickPos = b; _clickKind = kind;
            if (Replaying) { Sel.Clear(); Sel.Add(id); Follow = id; Watching = true; LookAtAction(false); return; }
            if (ctrl || twice)
            {
                got = Alike(kind).ToList(); if (shift && ctrl && got.All(Sel.Contains)) { Sel.ExceptWith(got); Kind = null; return; }
            }
            else if (shift) { if (!Sel.Remove(id)) { Sel.RemoveWhere(x => World.Get(x) is not { Team: 0 }); Sel.Add(id); } Kind = null; return; }
            else got = [id];
        }
        else if (Under(b, 1) is { } foe) { Sel.Clear(); Sel.Add(foe); Kind = null; return; }
        else { if (Replaying) { Sel.Clear(); Follow = 0; } return; }
        if (got.Count == 0) return;
        Kind = null; if (!shift) Sel.Clear(); else Sel.RemoveWhere(x => World.Get(x) is not { Team: 0 }); Sel.UnionWith(got); Answer(false);
    }
    /// <summary>Whoever is selected answers with what he carries. Of several kinds the one there are most of speaks.</summary>
    /// <param name="told">They have been given an order, and not only been picked.</param>
    void Answer(bool told)
    {
        if (Replaying || Now.Units.Where(u => u.Team == 0 && Sel.Contains(u.Id) && (Kind == null || u.Kind == Kind)).GroupBy(u => u.Kind).MaxBy(g => g.Count()) is not { } most) return; Sfx.Answer(most.Key, told, most.Count());
    }

    /// <summary>For the cards in the selection panel.</summary>
    public void PickUnit(int id, bool shift, bool ctrl)
    {
        var kind = Now.Units.FirstOrDefault(u => u.Id == id).Kind; var same = Now.Units.Where(u => u.Kind == kind && Sel.Contains(u.Id)).Select(u => u.Id).ToList();
        if (shift) Sel.ExceptWith(ctrl ? same : [id]); else { Sel.Clear(); Sel.UnionWith(ctrl ? same : [id]); } Kind = null; if (!shift) Answer(false);
        if (Replaying) { Follow = id; Watching = true; }
    }
    public void PickSquad(int g, bool look, bool add = false)
    {
        Muster(); IReadOnlySet<int> ids = g < 0 ? Loose().ToHashSet() : Groups[g]; if (ids.Count == 0) return; if (!add) Sel.Clear(); Sel.UnionWith(ids); Kind = null; Aim = Cursor.None; if (look) CenterOn(ids); else Answer(false); if (Replaying && !look) { Watching = false; CenterOn(ids); }
    }
    /// <summary>Leaves only those in the squads who are alive, in a replay at the moment being watched.</summary>
    void Muster() { if (Replaying) Groups.Revive(id => Now.Units.Any(u => u.Id == id)); else Groups.Prune(id => World.Get(id) != null); }
    /// <summary>Soldiers without a squad number: reinforcements, usually.</summary>
    public IEnumerable<int> Loose() => Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && !Groups.Any(u.Id)).Select(u => u.Id);

    /// <summary>For scripted runs: every squad attacks along its own row, and again whenever it runs out of orders.</summary>
    public void OrderAtEnemies() => _hunt = true;
    bool _hunt;
    void Hunt()
    {
        foreach (var g in World.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag))
        {
            var mid = g.Aggregate(V2.Zero, (a, u) => a + u.Pos) / g.Count(); var foe = World.Units.Where(u => u.Team == 1).MinBy(u => V2.Distance(u.Pos, mid));
            if (Sc.Rally is { } rally) World.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), rally)); else if (foe != null) World.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), foe.Pos));
        }
    }

    int[] Own() => Sel.Where(id => World.Get(id) is { Team: 0 }).ToArray();
    /// <summary>Who a package key goes to.</summary>
    int[] OwnKind() => Sel.Where(id => World.Get(id) is { Team: 0 } u && (Kind == null || u.Kind == Kind) && BasePanel.TakesPackage(u)).ToArray();

    void Order(OrderKind k, V2 at, int target, bool queue, bool loop = false)
    {
        if (Replaying || Over || Waits()) return; var ids = Own(); if (ids.Length == 0) { Nobody(); return; } if (!Started) Begin(); Acted();
        Give(new(0, k, ids, at, target, queue, Loop: loop)); Stamp(); if (k is OrderKind.Move or OrderKind.Attack or OrderKind.AttackUnit) View.Ping(at, loop ? Overlay.Patrol : k == OrderKind.Move ? Ui.Good : Ui.Bad); Answer(true);
    }
    void Nobody() => No("Nobody is selected.");
    void No(string why, float secs = 2.2f) => _hud.No(why, secs);
    /// <summary>An order that needs no place: stop or hold.</summary>
    public void OrderNow(OrderKind k) => Order(k, default, 0, false);
    /// <summary>Pressing the key again changes nothing, as many hands press A twice. Clicking the lit tile puts the cursor away.</summary>
    public void StartAim(Cursor c, bool tile = false) { if (Replaying || Over || Waits()) return; if (Own().Length == 0) { Nobody(); return; } _chain = false; Aim = tile && Aim == c ? Cursor.None : c; _base?.Close(); }

    public void OrderFromMap(V2 at, bool queue) => Order(OrderKind.Move, at, 0, queue);

    /// <summary>Queued, the change waits until the orders already given are done: fall back there, then switch.</summary>
    /// <param name="key">The key a finger is on: its call then sounds for as long as it is held.</param>
    /// <param name="other">The other package on that key, if it is the one meant.</param>
    public void UsePackage(int slot, bool queue = false, string? key = null, Package? other = null)
    {
        if (Replaying || Over || Waits()) return; var p = slot < 0 ? null : other ?? Slots[slot]; if (slot >= 0 && p == null) { ChooseFor(slot); return; } var ids = OwnKind(); if (ids.Length == 0) { if (Own().Length == 0) Nobody(); else No("Packages are for soldiers. Give one to a barracks and its new soldiers start with it.", 3); return; }
        Acted(); bool waits = queue && ids.Any(id => World.MustWait(World.Get(id)!)); if (!waits && Started) { var on = ids.Select(id => World.Get(id)!.Package?.Name ?? "Manual").Distinct().Take(2).ToList(); _hud.Hint(_hints.Switched(Clock, Keys.Map.Cap(slot < 0 ? "manual" : "package" + (slot + 1)), on.Count == 1 ? on[0] : null, p?.Name ?? "Manual")); }
        Give(new(0, OrderKind.Idle, ids, Queue: queue, SetsPackage: true, Package: p)); if (waits) Sfx.Play("order", .6f); else { Stamp(); Call(p, ids, key); }
    }
    /// <summary>Letting go of a held package key gives back what each unit had before.</summary>
    void GiveBack(Dictionary<int, Package?> back)
    {
        var ids = back.Keys.Where(id => World.Get(id) != null).ToList(); if (Replaying || Over || ids.Count == 0) return;
        foreach (var g in ids.GroupBy(id => back[id], ReferenceEqualityComparer.Instance)) Give(new(0, OrderKind.Idle, g.ToArray(), SetsPackage: true, Package: (Package?)g.Key, Loop: true /* how sim/WonBy.cs knows that a key came up */));
        _hints.Learned(KeyHints.Borrow); Stamp(); Calls.Back(SideOf(ids));
    }

    /// <summary>What is listening for keys. Fight and base are asked together, because a key with Ctrl, Shift or Alt goes before the same one without, whoever has it.</summary>
    KeyWhen Listening => Replaying ? KeyWhen.Replay : Sc.Economy ? KeyWhen.Fight | KeyWhen.Base : KeyWhen.Fight;
    /// <summary>What this key does here, as the player has set it, or null.</summary>
    public string? Means(InputEventKey k) => Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, Listening).Id;
    void Press(InputEventKey k)
    {
        var key = k.Keycode;
        if (key == Key.Escape) { if (Aim != Cursor.None) Aim = Cursor.None; else if (Replaying || _base?.PutAway() != true) _hud.OpenMenu(); return; }
        if (key is Key.Enter or Key.KpEnter && !Replaying) { if (Over) GoOn(); else if (!Started) Begin(); return; }
        if (key == Key.Space && !Started) { Begin(); return; }
        if (Means(k) is not { } id || !Replaying && _base?.Press(id, k.ShiftPressed) == true) return; if (!Frozen || !id.StartsWith("squad") || !(k.CtrlPressed || k.AltPressed || k.ShiftPressed)) Touch(id); // a pause makes no squads either
        if (id.StartsWith("squad")) { Squad(id[^1] - '0', k); return; }
        if (id == "manual" || id.StartsWith("package")) { int slot = id == "manual" ? -1 : id[^1] - '1'; var other = OtherOn(slot, k.ShiftPressed); if (other != null) TouchSpare(id); if (k.ShiftPressed) UsePackage(slot, true, null, other); else Lend(id, slot, other); return; }
        if (id.StartsWith("spot")) { Spot(id[^1] - '0', k.CtrlPressed); return; }
        switch (id)
        {
            case "attack": StartAim(Cursor.Attack); break; case "move": StartAim(Cursor.Move); break; case "patrol": StartAim(Cursor.Patrol); break;
            case "stop": Aim = Cursor.None; OrderNow(OrderKind.Idle); break; case "hold": Aim = Cursor.None; OrderNow(OrderKind.Hold); break;
            case "ability": UseAbility(); break;
            case "rules": ShowRules = !ShowRules; break;
            case "army": Sel.Clear(); Kind = null; Aim = Cursor.None; foreach (var u in Now.Units) if (u.Team == 0 && u.Kind.IsSoldier()) Sel.Add(u.Id); Answer(false); break;
            case "kind": Kind = KindCycle.Next(Now.Units.Where(u => u.Team == 0 && Sel.Contains(u.Id)).Select(u => u.Kind), Kind, k.ShiftPressed); Answer(false); break;
            case "centre": if (Sel.Count > 0) CenterOn(Sel); else if (Replaying) { Watching = true; Follow = 0; LookAtAction(false); } break;
            case "alert": GoToTrouble(); break;
            case "pause": if (Replaying) PlayPause(); else if (Started && !Over) { Paused = !Paused; if (Paused) { Aim = Cursor.None; _chain = false; _base?.Close(); } _hud.Refresh(); } break;
            case "restart": if (Started) Retry(); else No("Press Space to start."); break; case "menu2": _hud.OpenMenu(); break;
            case "play": PlayPause(); break; case "back": Step(k.ShiftPressed ? -30 : -3); break; case "on": Step(k.ShiftPressed ? 30 : 3); break;
            case "slower": ChangeSpeed(-1); break; case "faster": ChangeSpeed(1); break; case "turned": GoToTurn(); break; case "takeover": TakeOver(); break;
        }
    }
    void Release(InputEventKey k)
    {
        if (k.Keycode == Key.Shift) { if (_chain) Aim = Cursor.None; _chain = false; return; }
        string? id = Keys.Map.Find(Keys.Name(k), false, false, false, Replaying ? KeyWhen.Replay : KeyWhen.Fight).Id; if (id == null) return;
        if (id == "manual" || id.StartsWith("package")) { Calls.LetGo(id); GiveBack(_borrow.Up(id, Clock, Runs)); }
        else if (id.StartsWith("squad")) GoBack(_visit.Up(id[^1] - '0', Clock));
    }
    /// <summary>After a squad's number was held for an order, back to whoever was selected before.</summary>
    void GoBack(HashSet<int>? before)
    {
        if (before == null) return; _hints.Learned(KeyHints.Visit); before.RemoveWhere(x => World.Get(x) == null); if (before.Count == 0) return; bool same = Sel.SetEquals(before);
        Sel.Clear(); Sel.UnionWith(before); Kind = null; if (same || Over || Replaying) return; if (NumberOf(before) is { } g) Touch("squad" + g); _note.Say("Back to " + Named(before), true);
    }

    /// <summary>A tap switches package for good. A hold lends it until the key comes up. While the clock stands still nobody could have used it meanwhile, so there a slow press is a tap as well.</summary>
    void Lend(string id, int slot, Package? other)
    {
        if (Replaying || Over || Waits()) return; var ids = OwnKind(); var p = slot < 0 ? null : other ?? Slots[slot]; if (Running && ids.Length > 0 && (slot < 0 || p != null)) _borrow.Down(id, Clock, p, ids.ToDictionary(x => x, Runs)); UsePackage(slot, key: id, other: other);
    }

    void Squad(int g, InputEventKey k)
    {
        if (k.CtrlPressed || k.AltPressed || k.ShiftPressed)
        {
            if (Replaying || Waits()) return; var own = Own(); if (own.Length == 0) { Nobody(); return; } var was = Groups.Last; if (k.ShiftPressed) Groups.Add(g, own, k.AltPressed); else Groups.Set(g, own, k.AltPressed);
            _echo?.Numbered(); foreach (var (n, ids) in Groups.Since(was)) World.Issue(SquadNumbers.Order(n, ids)); // rules can ask about "another of my squads", and squads are what the player says they are
            Watches.Remove(g); foreach (int gone in Watches.Keys.Where(x => !Groups.Keys.Contains(x)).ToList()) Watches.Remove(gone); Look(); Sfx.Play("click", .5f); return;
        }
        Muster(); if (Groups[g].Count == 0) { if (!Replaying) No(Groups.Ever(g).Count > 0 ? $"Nobody is left in squad {Keys.Map.Cap("squad" + g)}." : $"There is no squad {Keys.Map.Cap("squad" + g)}."); return; }
        // The number of whoever is selected already brings the view to them, however slowly it was pressed again. If they stand in the middle of the picture as it is, only a quick second press moves it.
        ulong now = Time.GetTicksMsec(); bool twice = Picked(g), quick = _lastGroup == g && now - _groupAt < 400; _lastGroup = g; _groupAt = now;
        if (!twice) { if (Profile.I.Set.Visits) { if (Started && !Over && !Replaying) _hud.Hint(_hints.Picked(Clock, Keys.Map.Cap("squad" + g), g, NumberOf(Sel))); _visit.Down(g, Clock, Sel); } } else if (!Replaying) WentTo(Groups[g]); PickSquad(g, twice && (quick || !InTheMiddle(Groups[g])));
    }

    void Spot(int i, bool save)
    {
        if (save) { _spots[i] = (new(View.Focus.X, View.Focus.Y), View.ZoomTo); _hud.Say($"View saved. {Keys.Map.Cap("spot" + i)} comes back here."); }
        else if (_spots[i] is { } s) { LookAt(s.At); View.ZoomTo = s.Zoom; } else No($"Nothing saved there yet. Ctrl+{Keys.Map.Cap("spot" + i)} saves this view.");
    }

    void GoToTrouble()
    {
        // The squad doing worst comes first, then any that is being hit, then the last place anyone was, then a squad out of sight that is about to be.
        var all = Groups.Keys.Where(Watches.ContainsKey).Select(g => Watches[g]).Where(w => w.State.Alive > 0).ToList();
        if (all.Where(w => Away(w) != null).OrderByDescending(w => w.State.Losing).ThenBy(w => w.State.Health).FirstOrDefault() is { } bad) { LookOver(Away(bad)!.Value); Alert = null; return; }
        if (Alert is { } a && !OnScreen(a)) { LookOver(a); Alert = null; return; }
        float Near(V2 p) => World.SeenBy(0).Where(e => e.Alive && !e.S.Building).Select(e => V2.Distance(e.Pos, p)).DefaultIfEmpty(99).Min();
        if (all.Select(w => (w.State.Where, Far: Near(w.State.Where))).Where(x => x.Far < 12 && !OnScreen(x.Where)).OrderBy(x => x.Far).FirstOrDefault() is { Far: > 0 } next) { LookOver(next.Where); return; }
        // Nothing to see anywhere: at least the way back to the selection.
        if (Sel.Count > 0 && !Now.Units.Any(u => Sel.Contains(u.Id) && OnScreen(u.Pos))) CenterOn(Sel);
        _hud.Say(all.Any(w => w.State.Hit || w.State.Losing) ? "Everyone being hit is in view." : "Nobody is being hit.");
    }
    /// <summary>Where this squad is hit, or losing, and the player isn't looking. When it is split, one half can be in view and the other not.</summary>
    public V2? Away(SquadWatch w) { foreach (var p in w.Fires) if (!OnScreen(p)) return p; return null; }
}

/// <summary>The player's keys, and how Godot names them.</summary>
/// <summary>Does something again once the player has changed a key. For whatever writes the names of keys down only once.</summary>
public partial class OnKeys : Node
{
    readonly Action _again; string _was = Keys.Map.Print; public OnKeys(Action again) { _again = again; ProcessMode = ProcessModeEnum.Always; }
    public override void _Process(double d) { if (_was == Keys.Map.Print) return; _was = Keys.Map.Print; _again(); }
}

public static class Keys
{
    public static readonly KeyMap Map = new(); static readonly Dictionary<string, Key> Codes = new();
    public static string Name(InputEventKey k)
    {
        // Shift can turn a number key into the sign above it, so numbers are read from where the key is.
        if (k.PhysicalKeycode is >= Key.Key0 and <= Key.Key9 && k.Keycode is < Key.A or > Key.Z) return ((char)('0' + (int)(k.PhysicalKeycode - Key.Key0))).ToString();
        return k.Keycode == Key.Backtab ? "Tab" : OS.GetKeycodeString(k.Keycode);
    }
    public static bool Down(string id) { string s = Map[id]; s = s[(s.LastIndexOf('+') + 1)..]; if (!Codes.TryGetValue(s, out var c)) Codes[s] = c = OS.FindKeycodeFromString(s); return Input.IsKeyPressed(c); }
}
