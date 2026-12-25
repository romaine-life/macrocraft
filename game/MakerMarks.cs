using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>What is drawn over the table while a fight is being made: where everybody is heading, who comes later, the ring and the gates, and the handles of whatever is picked.</summary>
public partial class MakerMarks : Control
{
    readonly MakerScreen _m; static Font Font => ThemeDB.FallbackFont; static Color Ours => Ui.MinePale; static Color Foes => Ui.TheirsPale;
    public MakerMarks(MakerScreen m) { _m = m; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    static Desk D => MakerScreen.D; static Color Side(int team) => team == 0 ? Ours : Foes;
    static V2 At(Squad q) => new(q.X, q.Y);

    /// <summary>The marks painted on the table itself, under the units. Asked for again before every picture.</summary>
    public void Ground(BattleView v)
    {
        var s = D.Now; var on = D.On;
        for (int i = 0; i < s.Squads.Count; i++)
        {
            var q = s.Squads[i]; bool lit = on == new Thing(What.Squad, i); var c = Side(q.Team); if (lit && q.Attack is { } a) v.MarkPath(At(q), a, c, .13f); if (q.March is { Length: > 0 } way) { if (lit) for (int n = 0; n < way.Length; n++) v.MarkPath(n == 0 ? At(q) : way[n - 1], way[n], c, .13f); v.MarkRing(way[^1], World.ExitSize, q.Team == 0 ? Ui.Good : Ui.Bad, .12f); }
            if (q.Attack is { } to) v.MarkRing(to, lit ? .75f : .5f, c with { A = lit ? 1 : .55f }, lit ? .35f : .15f, lit ? .12f : .08f); if (q.Target || q.Protect) v.MarkRing(At(q), 2.4f, q.Target ? Ui.Bad : Ui.Good, 0);
        }
        foreach (var (g, i) in s.Gates.Select((g, i) => (g, i))) v.MarkStrip(new(g.X, g.Y), new(g.W, g.H), Ui.Bad with { A = .85f }, on == new Thing(What.Gate, i) ? .3f : .16f);
        for (int i = 0; i < s.Spots.Length; i++) { bool lit = on == new Thing(What.Ring, i); v.MarkRing(s.Spots[i], s.SpotSize, i == 0 ? Ui.Accent : Colors.White with { A = .7f }, lit ? .2f : .1f, lit ? .17f : .12f, i > 0); if (i > 0 && s.Spots.Length < 5) v.MarkPath(s.Spots[i - 1], s.Spots[i], Colors.White with { A = .5f }, .06f); }
        if (on.What == What.Wall) { var w = s.Walls[on.At]; v.MarkStrip(new(w.X, w.Y), new(w.W, w.H), Ui.Accent, .25f, .1f); }
        if (_m.Shown != new V2(s.Width, s.Height)) v.MarkStrip(default, new(s.Width, s.Height), Ui.Accent, .06f, .16f);
        // What is being drawn, or still in the hand.
        bool gate = _m.Hand?.What == What.Gate; if (_m.Drawing is { } d) v.MarkStrip(new(d.X, d.Y), new(d.W, d.H), gate ? Ui.Bad : new("c9d3da"), .4f, .1f); else if (_m.Hand is { } h && _m.OverTable)
        {
            var p = FightMaker.Half(_m.MouseOn); if (h.What == What.Ring) v.MarkRing(p, s.SpotSize, Ui.Accent, .15f, .13f); if (h.What == What.Wall) { var w = FightMaker.NewWall(p); v.MarkStrip(new(w.X, w.Y), new(w.W, w.H), new("c9d3da"), .35f); } if (h.What == What.Gate) { var w = FightMaker.NewGate(p); v.MarkStrip(new(w.X, w.Y), new(w.W, w.H), Ui.Bad, .3f); }
        }
    }

    public override void _Draw()
    {
        var s = D.Now; var on = D.On;
        // Arrows first, so that no tag lies under one.
        for (int i = 0; i < s.Squads.Count; i++) if (on != new Thing(What.Squad, i)) { var q = s.Squads[i]; bool hot = D.Chosen(i) || _m.Hover == new Thing(What.Squad, i); if (q.Attack is { } a) Arrow(At(q), a, Side(q.Team) with { A = hot ? .8f : .34f }); if (q.March is { } m) for (int n = 0; n < m.Length; n++) Arrow(n == 0 ? At(q) : m[n - 1], m[n], Side(q.Team) with { A = hot ? .8f : .34f }); }
        Tags();
        foreach (var g in s.Gates) Say(new(g.X + g.W / 2, g.Y + g.H + .5f), s.LetPast == 0 ? "Nobody gets through" : $"{s.LetPast} may get through", Ui.Bad.Lightened(.3f));
        for (int i = 0; i < s.Spots.Length; i++) Say(s.Spots[i] - new V2(0, s.SpotSize), i > 0 ? $"Then here" : $"Hold it for {Hud.Clock(s.HoldFor)}", i > 0 ? Colors.White : Ui.Accent);
        foreach (var (team, route) in s.Routes) Say(route[^1] + new V2(0, World.ExitSize + .5f), team == 0 ? $"Your {(s.BringHome == 1 ? s.One : s.Many)} must get here" : s.Gates.Length > 0 ? "" : s.LetPast == 0 ? "Nobody may get away" : $"{s.LetPast} may get away", team == 0 ? Ui.Good : Ui.Bad.Lightened(.3f));
        if (_m.Box is { } r) { DrawRect(r, new(.55f, 1, .62f, .08f)); DrawRect(r, new(.55f, 1, .62f, .9f), false, 1.5f); }
        // Handles.
        if (on.What == What.Squad && on.At < s.Squads.Count) { var q = s.Squads[on.At]; if (q.Attack is { } a) Tip(At(q), a, Side(q.Team)); if (q.March is { } m) for (int n = 0; n < m.Length; n++) Grip(m[n], Side(q.Team)); }
        if (on.What == What.Wall && on.At < s.Walls.Length) foreach (var c in MakerScreen.Corners(s.Walls[on.At])) Grip(c, Ui.Accent); if (on.What == What.Gate && on.At < s.Gates.Length) { var g = s.Gates[on.At]; foreach (var c in MakerScreen.Corners(new(g.X, g.Y, g.W, g.H))) Grip(c, Ui.Bad.Lightened(.3f)); } if (on.What == What.Ring && on.At < s.Spots.Length) Grip(MakerScreen.Grip(s.Spots[on.At]), Ui.Accent);
    }

    void Arrow(V2 a, V2 b, Color c)
    {
        if (V2.Distance(a, b) < 2) return; var d = V2.Normalize(b - a); var p = _m.Screen(a + d * 1.6f, .05f); var q = _m.Screen(b - d * .5f, .05f); DrawLine(p, q, c, 2.2f, true); var u = (q - p).Normalized(); var n = u.Orthogonal(); DrawColoredPolygon([q + u * 4, q - u * 9 + n * 6.5f, q - u * 9 - n * 6.5f], c);
    }
    /// <summary>The end of the picked squad's arrow, big enough to take hold of.</summary>
    void Tip(V2 from, V2 to, Color c)
    {
        var p = _m.Screen(to, .05f); DrawCircle(p, 13, new(0, 0, 0, .5f), true, -1, true); DrawArc(p, 13, 0, MathF.Tau, 32, c, 2.6f, true); if (V2.Distance(from, to) < .5f) return; var u = (p - _m.Screen(from, .05f)).Normalized(); var n = u.Orthogonal(); DrawColoredPolygon([p + u * 7, p - u * 5 + n * 6, p - u * 5 - n * 6], c);
    }
    void Grip(V2 at, Color c) { var p = _m.Screen(at, .05f); DrawRect(new(p - Vector2.One * 6.5f, Vector2.One * 13), new(0, 0, 0, .75f)); DrawRect(new(p - Vector2.One * 4.5f, Vector2.One * 9), c); }

    /// <summary>What a glance at a squad has to tell: which key it is on, or when it comes. Its size shows when the mouse is on it.</summary>
    List<(string S, Color C, bool Cap)> Words(Squad q, bool big)
    {
        var parts = new List<(string, Color, bool)>(); if (q.Team == 0 && q.Group > 0 && q.Kind.IsSoldier()) parts.Add((q.Group.ToString(), Ours, true)); if (q.At > 0) parts.Add((Hud.Clock(q.At), Side(q.Team).Lightened(.3f), false)); if (big) parts.Add(($"{q.Count} {(q.Count == 1 ? RuleText.TypeNoun(q.Kind) : RuleText.TypeNames(q.Kind))}", Colors.White, false)); return parts;
    }
    const int Letter = 17;
    Rect2 Room(Squad q, List<(string S, Color C, bool Cap)> parts)
    {
        int wide = Math.Min(q.PerRow, q.Count); float gap = Profile.Tuning[q.Kind].Radius * 2 + .25f; var p = _m.Screen(At(q) + new V2(0, wide * gap / 2 + .55f), 0); float w = parts.Sum(x => MenuParts.Width(Font, x.S, Letter) + (x.Cap ? 14 : 0)) + (parts.Count - 1) * 9 + 14; return new(p.X - w / 2, p.Y, w, 26);
    }
    void Tag(Rect2 r, List<(string S, Color C, bool Cap)> parts)
    {
        DrawRect(r, new(.03f, .04f, .05f, .74f)); float x = r.Position.X + 7, y = r.Position.Y;
        foreach (var (t, c, cap) in parts) { float tw = MenuParts.Width(Font, t, Letter); if (cap) { DrawRect(new(x, y + 3, tw + 12, 20), c with { A = .16f }); DrawRect(new(x, y + 3, tw + 12, 20), c with { A = .8f }, false); DrawString(Font, new(x + 6, y + 19), t, HorizontalAlignment.Left, -1, Letter, c); x += tw + 14 + 9; } else { DrawString(Font, new(x, y + 19), t, HorizontalAlignment.Left, -1, Letter, c); x += tw + 9; } }
    }
    /// <summary>Every squad's tag. Where several wait on the same spot, the first to come speaks for all of them. Whoever is picked or under the mouse has a tag of its own, and nothing else is written there.</summary>
    void Tags()
    {
        var all = D.Now.Squads; bool Big(int i) => D.Chosen(i) || _m.Hover == new Thing(What.Squad, i); var quiet = new List<(Squad Q, int More)>(); var loud = Enumerable.Range(0, all.Count).Where(Big).Select(i => (Q: all[i], At: Room(all[i], Words(all[i], true)))).ToList();
        List<(string S, Color C, bool Cap)> Said(Squad q, int more) { var words = Words(q, false); if (more > 0) words.Add(($"and {more} more", Side(q.Team).Lightened(.3f), false)); return words; } static bool Waits(Squad q) => q.At > 0 && (q.Team == 1 || q.Group == 0);
        // The longer a tag gets, the more others it may reach, so it goes round until nobody is taken in any more.
        foreach (int i in Enumerable.Range(0, all.Count).Where(i => !Big(i) && Words(all[i], false).Count > 0).OrderBy(i => all[i].At)) quiet.Add((all[i], 0));
        for (bool again = true; again;) { again = false; for (int a = 0; a < quiet.Count; a++) for (int b = quiet.Count - 1; b > a; b--) { var (x, y) = (quiet[a], quiet[b]); if (x.Q.Team != y.Q.Team || !Waits(x.Q) || !Waits(y.Q) || !Room(x.Q, Said(x.Q, x.More)).Intersects(Room(y.Q, Said(y.Q, y.More)))) continue; quiet[a] = (x.Q, x.More + y.More + 1); quiet.RemoveAt(b); again = true; } }
        foreach (var (q, more) in quiet) { var words = Said(q, more); var r = Room(q, words); if (loud.All(x => !x.At.Intersects(r))) Tag(r, words); } foreach (var (q, r) in loud) Tag(r, Words(q, true));
    }
    void Say(V2 at, string t, Color c) { if (t == "") return; var p = _m.Screen(at, .05f); float w = MenuParts.Width(Font, t, 17); var free = _m.Between; p.X = Math.Clamp(p.X, free.Position.X + w / 2 + 2, MathF.Max(free.Position.X + w / 2 + 2, free.End.X - w / 2 - 2)); DrawRect(new(p.X - w / 2 - 8, p.Y - 13, w + 16, 26), new(.03f, .04f, .05f, .74f)); DrawString(Font, new(p.X - w / 2, p.Y + 6), t, HorizontalAlignment.Left, -1, 17, c); }
}
