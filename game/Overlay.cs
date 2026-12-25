using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Everything drawn flat over the table: health, orders, rule labels, and pointers to squads in trouble off screen.</summary>
public partial class Overlay : Control
{
    readonly BattleScreen _b; readonly List<Rect2> _taken = new(); readonly List<(string Text, int Team, Vector2 Sum, float Top, int N)> _says = new(); readonly Dictionary<int, (Vector2 From, int Froms, Vector2 To, int N, OrderKind Kind, bool Loop, int Leg, bool More)> _legs = new(); readonly Dictionary<int, (Vector2 At, int N, Package? P)> _swaps = new();
    public Overlay(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    static Font Font => Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont;
    /// <summary>The colour of a patrol: neither the green of a move nor the red of an attack.</summary>
    public static readonly Color Patrol = new("e8e2cf");

    public override void _Draw()
    {
        var f = _b.Now; bool all = _b.Replaying || _b.Over, rules = _b.ShowRules || _b.Replaying, any = _b.Sel.Count > 0; float blink = Options.Beat(.012f); _taken.Clear(); _says.Clear();
        if (!all) Orders();
        for (int i = 0; i < f.Units.Length; i++)
        {
            var u = f.Units[i]; if (!_b.View.ShowsAll && !f.Seen[i] || _b.View.Parading && u.Team == 0 && u.Kind.IsSoldier()) continue; if (_b.View.At(u.Id) is not { } at) continue;
            var p = _b.View.Cam.UnprojectPosition(at + new Vector3(0, u.Kind.IsBuilding() ? 2.6f : Models.Above, 0)); float w = 20 + u.Radius * 26, share = u.Hp / u.MaxHp; bool sel = _b.Sel.Contains(u.Id), low = u.Team == 0 && share < .35f;
            if (sel || share < .999f || u.Captain || _b.Hovered == u.Id || _b.Preview.Contains(u.Id)) Health(p, w, share, u.Team, low ? blink : 0); if (u.Kind == UnitKind.Medic && (sel || u.Bandages < .999f)) Bandages(p, w, u.Bandages, blink); if (u.Captain) FlagArt.Small(this, p + new Vector2(w / 2 + 5, 6), u.Flag, 24, u.Team); if (u.Watches && u.Team == 1) DrawEye(p, u, NearestOfUs(u.Pos));
            if (u.ShellComing && u.Team == 0) { var q = p + new Vector2(0, -9); DrawColoredPolygon([q + new Vector2(-6, -11), q + new Vector2(6, -11), q], Ui.Bad); }
            // Whoever is selected shows what it is doing, or everyone if nobody is.
            if (rules && (!any || sel) && Words.Doing(u, _b.World.T) is { Length: > 0 } does) Says(p, does, u.Team);
        }
        foreach (var (text, team, sum, top, n) in _says) Label(new(sum.X / n, top), n > 1 ? $"{text}  ×{n}" : text, (team == 0 ? Ui.MinePale : Ui.TheirsPale).Lightened(.5f));
        Rings(); SpotRings(); if (!_b.Over || _b.Replaying) { Trouble(blink); FlagArt.HornsOutOfView(this, _b); }
        if (_b.DragFrom is { } d && d.DistanceTo(_b.Mouse) > 6) { var r = new Rect2(d, Vector2.Zero).Expand(_b.Mouse); DrawRect(r, Ui.Good with { A = .09f }); DrawRect(r, Ui.Good with { A = .9f }, false, 1.5f); }
        if (_b.Aim != BattleScreen.Cursor.None) Crosshair(_b.Mouse, _b.Aim == BattleScreen.Cursor.Attack ? Ui.Bad : _b.Aim == BattleScreen.Cursor.Patrol ? Patrol : Ui.Good);
    }

    void Health(Vector2 p, float w, float share, int team, float blink)
    {
        var box = new Rect2(p.X - w / 2, p.Y, w, 4); DrawRect(box.Grow(1), new(0, 0, 0, .8f));
        DrawRect(new(box.Position, new(w * share, 4)), team == 1 ? Ui.Theirs : share < .35f ? Ui.Bad.Lerp(new("ffd9c9"), blink * .6f) : share < .65f ? Ui.Fair : Ui.Good);
    }

    /// <summary>What is left in a medic's bag, right under its health.</summary>
    void Bandages(Vector2 p, float w, float left, float blink)
    {
        var box = new Rect2(p.X - w / 2, p.Y + 6, w, 3); DrawRect(box.Grow(1), new(0, 0, 0, .8f)); if (left > 0) DrawRect(new(box.Position, new(w * left, 3)), Models.Healing.Lerp(Colors.White, .35f)); else DrawRect(box, Ui.Bad with { A = .35f + .5f * blink });
    }

    /// <summary>Neighbours doing the same thing share one label, with a count.</summary>
    void Says(Vector2 p, string s, int team)
    {
        for (int i = 0; i < _says.Count; i++) { var q = _says[i]; if (q.Team == team && q.Text == s && (q.Sum / q.N).DistanceTo(p) < 170) { _says[i] = (s, team, q.Sum + p, Math.Min(q.Top, p.Y), q.N + 1); return; } }
        _says.Add((s, team, p, p.Y, 1));
    }

    void Label(Vector2 p, string s, Color c)
    {
        var size = Font.GetStringSize(s, HorizontalAlignment.Left, -1, Grid.Small); var q = p + new Vector2(-size.X / 2, -9); var box = new Rect2(q.X - 7, q.Y - 16, size.X + 14, 22);
        // In a crowd, leave out labels that would cover one another.
        foreach (var r in _taken) if (r.Intersects(box)) return; _taken.Add(box); DrawRect(box, Ui.Panel with { A = .86f }); DrawString(Font, q, s, HorizontalAlignment.Left, -1, Grid.Small, c);
    }

    /// <summary>The distances in the rule being read, around the unit closest to the enemy, with its own reach to compare them with.</summary>
    void Rings()
    {
        if (_b.Rulers.Count == 0) return; var f = _b.Now; var us = f.Units.Where(u => _b.Sel.Contains(u.Id) && !u.Kind.IsBuilding()).ToList(); if (us.Count == 0) return; int side = us[0].Team; var foes = f.Units.Where((u, i) => u.Team != side && (f.Seen[i] || _b.View.ShowsAll)).Select(u => u.Pos).ToList();
        var mid = us.Aggregate(V2.Zero, (a, u) => a + u.Pos) / us.Count; var one = us.MinBy(u => foes.Count > 0 ? foes.Min(p => V2.Distance(p, u.Pos)) : V2.Distance(mid, u.Pos)); float reach = _b.World.T[one.Kind].Range;
        foreach (var (far, tint) in _b.Rulers) Ring(one, far, tint, $"{far:0.##}", true); if (reach > 1.5f && _b.World.T[one.Kind].Damage > 0) Ring(one, reach, Colors.White with { A = .55f }, $"reach {reach:0.##}", false);
    }
    void Ring(UnitFrame u, float far, Color c, string says, bool top)
    {
        // Distances run from edge to edge, so an enemy that touches the ring is exactly that far away.
        var pts = new Vector2[65]; for (int i = 0; i <= 64; i++) { float a = i * MathF.Tau / 64; pts[i] = _b.View.Screen(u.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * (u.Radius + far), .05f); }
        DrawPolyline(pts, new(0, 0, 0, .35f), 4, true); DrawPolyline(pts, c, top ? 2 : 1.5f, true);
        // The label goes at the top of the ring, or as near to it as is clear of the panels. A unit's own reach is labelled at the bottom, so the two never meet.
        var clear = new Rect2(40, 74, Size.X - 80, Size.Y - 74 - 275); var at = pts[top ? 48 : 16]; foreach (int step in new[] { 0, 6, -6, 11, -11, 16, -16, 22, -22, 32 }) if (clear.HasPoint(pts[((top ? 48 : 16) + step + 64) % 64])) { at = pts[((top ? 48 : 16) + step + 64) % 64]; break; } float w = Font.GetStringSize(says, HorizontalAlignment.Left, -1, 17).X; var box = new Rect2(at.X - w / 2 - 6, at.Y - 11, w + 12, 22); DrawRect(box, Ui.Panel with { A = .9f }); DrawString(Font, box.Position + new Vector2(6, 17), says, HorizontalAlignment.Left, -1, 17, c with { A = 1 });
    }

    /// <summary>One line per order rather than per unit, which would turn into a web. Later orders follow on from it, numbered.</summary>
    void Orders()
    {
        _legs.Clear(); _swaps.Clear();
        foreach (int id in _b.Sel)
        {
            if (_b.World.Get(id) is not { Team: 0 } u || u.S.Building || _b.View.At(id) is not { } at) continue;
            var from = _b.View.Screen(at); int leg = 0, spot = 0; if (u.Plot is { } plot) Leg(new() { Kind = OrderKind.Build, Point = plot.Pos, Group = -plot.Id }); Leg(u.Order); foreach (var o in u.Queue) Leg(o);
            void Leg(Order o)
            {
                if (o.Kind == OrderKind.Swap) { var sw = _swaps.GetValueOrDefault(spot); _swaps[spot] = (sw.At + from, sw.N + 1, o.Package); return; }
                if (o.Kind is OrderKind.Idle or OrderKind.Hold) return; var goal = o.Kind is OrderKind.AttackUnit or OrderKind.Ability && _b.World.Get(o.Target) is { } t ? t.Pos : o.Way != default ? o.Spot : o.Point; var to = _b.View.Screen(goal);
                // Each order is drawn once, however far along the way each unit is. A patrol's way back has the same number, so it goes by its place in the list.
                spot = o.Loop && leg > 0 ? -o.Group * 8 - leg : o.Group; var was = _legs.GetValueOrDefault(spot); bool first = leg > was.Leg || was.N == 0; if (first) (was.From, was.Froms) = (default, 0); if (leg >= was.Leg) { was.From += from; was.Froms++; }
                _legs[spot] = (was.From, was.Froms, was.To + to, was.N + 1, u.Kind == UnitKind.Keg && o.Kind == OrderKind.Ability ? OrderKind.Attack : o.Kind, o.Loop, Math.Max(was.Leg, leg), was.More || u.Queue.Exists(q => q.Kind != OrderKind.Swap)); from = to; leg++;
            }
        }
        var seen = GetViewportRect().Grow(40); foreach (var (from, froms, to, n, kind, loop, leg, more) in _legs.Values)
        {
            var c = (kind == OrderKind.Move ? Ui.Good : kind == OrderKind.Ability ? Models.Healing : kind == OrderKind.Build ? Ui.Accent : loop ? Patrol : Ui.Bad) with { A = leg == 0 || loop ? .5f : .35f }; var a = from / froms; var b = to / n; DrawDashedLine(a, b, c, 1.5f, 8);
            // Both ends of a patrol get an arrow, since it goes there and back. Everything else ends in a dot. Tens of thousands of pixels away an arrow's corners all fall on one spot, which the engine can't draw.
            if (!seen.HasPoint(b)) continue; if (loop && a.DistanceTo(b) > 24) { var d = (b - a).Normalized(); var side = new Vector2(-d.Y, d.X) * 6; DrawColoredPolygon([b, b - d * 14 + side, b - d * 14 - side], c with { A = .95f }); } else DrawCircle(b, 4, c with { A = .9f });
            if (more) DrawString(Font, b + new Vector2(8, 5), $"{leg + 1}", HorizontalAlignment.Left, -1, 17, c with { A = .95f });
        }
        // Where a package will change: its flag stands on the spot, with its key beside it.
        foreach (var (at, n, p) in _swaps.Values)
        {
            PackageFlag.Planted(this, _b, at / n, p);
        }
    }

    /// <summary>At the edge of the screen, toward each squad being hit where the player is not looking.</summary>
    void Trouble(float blink)
    {
        float top = Math.Max(BasePanel.Warns(_b) ? 116 : 78, 78 + (_b.World.GoalText() != "" ? 44 : 0) + (_b.Waves.Any ? 23 : 0)); /* Below the lines under the balance bar, and the one under the mineral count. */ var safe = new Rect2(30, top, Size.X - 60, Size.Y - top - 262); var mid = safe.GetCenter();
        var placed = new List<Rect2>();
        foreach (int g in _b.Groups.Keys)
        {
            if (!_b.Watches.TryGetValue(g, out var watch) || _b.Away(watch) is not { } where) continue; var s = watch.State;
            var d = _b.View.Screen(where) - mid; if (d.LengthSquared() < 1) continue; float k = Math.Min(safe.Size.X / 2 / Math.Max(1, Math.Abs(d.X)), safe.Size.Y / 2 / Math.Max(1, Math.Abs(d.Y))); var at = mid + d * Math.Min(1, k); d = d.Normalized();
            var c = s.Losing ? Ui.Bad.Lerp(Colors.White, blink * .35f) : Ui.Accent; string word = s.Losing ? "losing" : "under fire"; float w = 40 + Font.GetStringSize(word, HorizontalAlignment.Left, -1, 17).X;
            // Never behind the panels at the bottom. The one on the right grows with the rules it shows.
            float Lowest(float x) => (x + w > Size.X - Grid.Edge - Grid.CardWide ? _b.CardTop : Size.Y - Grid.Shelf - Grid.TabTall) - 45; // An arrow below it needs the room.
            float left = Math.Clamp(at.X - w / 2, 14, Size.X - w - 14); var spot = new Vector2(left, Math.Min(at.Y - 15, Lowest(left))); var box = new Rect2(spot, w, 30);
            // Several squads the same way: each goes to the nearest free place along that edge.
            bool upright = at.X < 200 || at.X > Size.X - 200;
            for (int i = 2; i < 120 && placed.Exists(p => box.Grow(4).Intersects(p)); i++)
            {
                float by = i / 2 * (i % 2 == 0 ? 8 : -8); var to = spot + (upright ? new Vector2(0, by) : new Vector2(by, 0));
                if (to.Y <= Lowest(to.X) && (upright ? to.Y > safe.Position.Y - 16 : to.X >= 14 && to.X <= Size.X - w - 14)) box.Position = to;
            }
            placed.Add(box);
            DrawRect(box, Ui.Panel with { A = .94f }); DrawRect(box, c, false, 1.5f);
            DrawString(Font, box.Position + new Vector2(10, 21), g.ToString(), HorizontalAlignment.Left, -1, 19, Colors.White); DrawString(Font, box.Position + new Vector2(28, 21), word, HorizontalAlignment.Left, -1, 17, c);
            var tip = box.GetCenter() + new Vector2(d.X * (w / 2 + 14), d.Y * 28); var side = new Vector2(-d.Y, d.X) * 7; DrawColoredPolygon([tip, tip - d * 10 + side, tip - d * 10 - side], c);
        }
    }

    void Crosshair(Vector2 m, Color c)
    {
        DrawArc(m, 11, 0, MathF.Tau, 28, new(0, 0, 0, .6f), 4, true); DrawArc(m, 11, 0, MathF.Tau, 28, c, 2, true);
        foreach (var d in new[] { Vector2.Right, Vector2.Left, Vector2.Up, Vector2.Down }) { DrawLine(m + d * 8, m + d * 18, new(0, 0, 0, .6f), 4); DrawLine(m + d * 8, m + d * 18, c, 2); }
    }
}
