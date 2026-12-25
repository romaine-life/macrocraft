using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Everything drawn flat over the table: health, orders, rule labels, and pointers to squads in trouble off screen.</summary>
public partial class Overlay : Control
{
    readonly BattleScreen _b; readonly List<Rect2> _taken = new(); readonly List<(string Text, int Team, Vector2 Sum, float Top, int N)> _says = new(); readonly Dictionary<(int Group, int Leg), (Vector2 From, Vector2 To, int N, OrderKind Kind, bool Loop)> _legs = new();
    public Overlay(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    static Font Font => Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont;

    public override void _Draw()
    {
        var f = _b.Now; bool all = _b.Replaying || _b.Over, rules = _b.ShowRules || _b.Replaying, any = _b.Sel.Count > 0; float blink = .5f + .5f * MathF.Sin(Time.GetTicksMsec() * .012f); _taken.Clear(); _says.Clear();
        if (!all) Orders();
        for (int i = 0; i < f.Units.Length; i++)
        {
            var u = f.Units[i]; if (!_b.View.ShowsAll && !f.Seen[i]) continue; if (_b.View.At(u.Id) is not { } at) continue;
            var p = _b.View.Cam.UnprojectPosition(at + new Vector3(0, u.Kind.IsBuilding() ? 2.6f : 1.35f, 0)); float w = 20 + u.Radius * 26, share = u.Hp / u.MaxHp; bool sel = _b.Sel.Contains(u.Id), low = u.Team == 0 && share < .35f;
            if (sel || share < .999f || _b.Hovered == u.Id || _b.Preview.Contains(u.Id)) Health(p, w, share, u.Team, low ? blink : 0);
            if (u.ShellComing && u.Team == 0) { var q = p + new Vector2(0, -9); DrawColoredPolygon([q + new Vector2(-6, -11), q + new Vector2(6, -11), q], Ui.Bad); }
            // Whoever is selected shows a rule label, or everyone if nobody is.
            if (rules && (!any || sel) && u.Package != null && u.Rule >= 0 && u.Rule < u.Package[u.Part].Count) Says(p, RuleText.DescribeAct(u.Package[u.Part][u.Rule]), u.Team);
        }
        foreach (var (text, team, sum, top, n) in _says) Label(new(sum.X / n, top), n > 1 ? $"{text}  ×{n}" : text, team == 0 ? new("cfe4fa") : new("ffd0be"));
        if (!_b.Over || _b.Replaying) Trouble(blink);
        if (_b.DragFrom is { } d && d.DistanceTo(_b.Mouse) > 6) { var r = new Rect2(d, Vector2.Zero).Expand(_b.Mouse); DrawRect(r, Ui.Good with { A = .09f }); DrawRect(r, Ui.Good with { A = .9f }, false, 1.5f); }
        if (_b.Aim != BattleScreen.Cursor.None) Crosshair(_b.Mouse, _b.Aim == BattleScreen.Cursor.Attack ? Ui.Bad : Ui.Good);
    }

    void Health(Vector2 p, float w, float share, int team, float blink)
    {
        var box = new Rect2(p.X - w / 2, p.Y, w, 4); DrawRect(box.Grow(1), new(0, 0, 0, .8f));
        DrawRect(new(box.Position, new(w * share, 4)), team == 1 ? Ui.Theirs : share < .35f ? Ui.Bad.Lerp(new("ffd9c9"), blink * .6f) : share < .65f ? new("d9b64a") : Ui.Good);
    }

    /// <summary>Neighbours doing the same thing share one label, with a count.</summary>
    void Says(Vector2 p, string s, int team)
    {
        for (int i = 0; i < _says.Count; i++) { var q = _says[i]; if (q.Team == team && q.Text == s && (q.Sum / q.N).DistanceTo(p) < 170) { _says[i] = (s, team, q.Sum + p, Math.Min(q.Top, p.Y), q.N + 1); return; } }
        _says.Add((s, team, p, p.Y, 1));
    }

    void Label(Vector2 p, string s, Color c)
    {
        var size = Font.GetStringSize(s, HorizontalAlignment.Left, -1, 14); var q = p + new Vector2(-size.X / 2, -7); var box = new Rect2(q.X - 5, q.Y - 13, size.X + 10, 18);
        // In a crowd, leave out labels that would cover one another.
        foreach (var r in _taken) if (r.Intersects(box)) return; _taken.Add(box); DrawRect(box, new(.05f, .05f, .06f, .72f)); DrawString(Font, q, s, HorizontalAlignment.Left, -1, 14, c);
    }

    /// <summary>One line per order rather than per unit, which would turn into a web. Later orders follow on from it, numbered.</summary>
    void Orders()
    {
        _legs.Clear();
        foreach (int id in _b.Sel)
        {
            if (_b.World.Get(id) is not { Team: 0 } u || u.S.Building || _b.View.At(id) is not { } at) continue;
            var from = _b.View.Cam.UnprojectPosition(at); int leg = 0; int group = u.Order.Group; Leg(u.Order); foreach (var o in u.Queue) Leg(o);
            void Leg(Order o)
            {
                if (o.Kind is OrderKind.Idle or OrderKind.Hold) return; var goal = o.Kind == OrderKind.AttackUnit && _b.World.Get(o.Target) is { } t ? t.Pos : o.Point; var to = _b.View.Screen(goal);
                var was = _legs.GetValueOrDefault((group, leg)); _legs[(group, leg)] = (was.From + from, was.To + to, was.N + 1, o.Kind, o.Loop); from = to; leg++;
            }
        }
        foreach (var ((g, leg), (from, to, n, kind, loop)) in _legs)
        {
            var c = (kind == OrderKind.Move ? Ui.Good : loop ? Ui.Accent : Ui.Bad) with { A = leg == 0 ? .5f : .35f }; var a = from / n; var b = to / n; DrawDashedLine(a, b, c, 1.5f, 8); DrawCircle(b, 4, c with { A = .9f });
            if (leg > 0 || _legs.ContainsKey((g, 1))) DrawString(Font, b + new Vector2(8, 5), $"{leg + 1}", HorizontalAlignment.Left, -1, 14, c with { A = .95f });
        }
    }

    /// <summary>At the edge of the screen, toward each squad being hit where the player is not looking.</summary>
    void Trouble(float blink)
    {
        var safe = new Rect2(30, 78, Size.X - 60, Size.Y - 78 - 262); var mid = safe.GetCenter();
        foreach (int g in _b.Groups.Keys)
        {
            if (!_b.Watches.TryGetValue(g, out var watch)) continue; var s = watch.State; if (!s.Hit || _b.OnScreen(s.Where)) continue;
            var d = _b.View.Screen(s.Where) - mid; if (d.LengthSquared() < 1) continue; float k = Math.Min(safe.Size.X / 2 / Math.Max(1, Math.Abs(d.X)), safe.Size.Y / 2 / Math.Max(1, Math.Abs(d.Y))); var at = mid + d * Math.Min(1, k); d = d.Normalized();
            var c = s.Losing ? Ui.Bad.Lerp(Colors.White, blink * .35f) : Ui.Accent; string word = s.Losing ? "losing" : "under fire"; float w = 40 + Font.GetStringSize(word, HorizontalAlignment.Left, -1, 15).X;
            var box = new Rect2(Math.Clamp(at.X - w / 2, 14, Size.X - w - 14), at.Y - 15, w, 30); DrawRect(box, Ui.Panel with { A = .94f }); DrawRect(box, c, false, 1.5f);
            DrawString(Font, box.Position + new Vector2(10, 21), g.ToString(), HorizontalAlignment.Left, -1, 19, Colors.White); DrawString(Font, box.Position + new Vector2(28, 20), word, HorizontalAlignment.Left, -1, 15, c);
            var tip = box.GetCenter() + new Vector2(d.X * (w / 2 + 14), d.Y * 28); var side = new Vector2(-d.Y, d.X) * 7; DrawColoredPolygon([tip, tip - d * 10 + side, tip - d * 10 - side], c);
        }
    }

    void Crosshair(Vector2 m, Color c)
    {
        DrawArc(m, 11, 0, MathF.Tau, 28, new(0, 0, 0, .6f), 4, true); DrawArc(m, 11, 0, MathF.Tau, 28, c, 2, true);
        foreach (var d in new[] { Vector2.Right, Vector2.Left, Vector2.Up, Vector2.Down }) { DrawLine(m + d * 8, m + d * 18, new(0, 0, 0, .6f), 4); DrawLine(m + d * 8, m + d * 18, c, 2); }
    }
}
