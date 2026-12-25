using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>A fight's ground drawn small: walls, where your squads start with their numbers, and what the fight is about. Enemies are left out, or it would give the surprise away.</summary>
public partial class MapPicture : Control
{
    Scenario _s; /// <summary>Shows where the enemy comes from as well, and when.</summary>
    public bool Them;
    public MapPicture(Scenario s) { _s = s; MouseFilter = MouseFilterEnum.Ignore; Resized += QueueRedraw; }
    public void Show(Scenario s) { _s = s; QueueRedraw(); }
    public override void _Draw()
    {
        float k = Math.Min(Size.X / _s.Width, Size.Y / _s.Height); var o = new Vector2(Size.X - _s.Width * k, Size.Y - _s.Height * k) / 2; Vector2 P(V2 p) => o + new Vector2(p.X, p.Y) * k; var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont;
        var all = new Rect2(o, new Vector2(_s.Width, _s.Height) * k); DrawRect(all, TableLook.Of(_s.Table).Map); foreach (var w in _s.Walls) { DrawRect(new(P(new(w.X, w.Y)), new Vector2(w.W, w.H) * k), new("6d6a60")); DrawRect(new(P(new(w.X, w.Y)), new Vector2(w.W, w.H) * k), new("8b877a"), false, 1); }
        // The rings in the order they come, and the gates to keep shut.
        var spots = _s.Spots ?? []; for (int i = 0; i < spots.Length; i++)
        {
            var at = P(spots[i]); DrawCircle(at, _s.SpotSize * k, Ui.Accent with { A = i == 0 ? .2f : .1f }); DrawArc(at, _s.SpotSize * k, 0, MathF.Tau, 40, Ui.Accent with { A = i == 0 ? 1 : .6f }, 2, true);
            if (spots.Length > 1) { string n = i == 0 ? "first" : i == 1 ? "then here" : "then"; var z = font.GetStringSize(n, HorizontalAlignment.Left, -1, 15); Say(this, at + new Vector2(-z.X / 2, _s.SpotSize * k - 8), n, Ui.Accent); }
        }
        for (int i = 0; i < _s.Gates.Length; i++) { var g = _s.Gates[i]; Strip(this, new(P(new(g.X, g.Y)), new Vector2(g.W, g.H) * k), i > 0 ? "" : _s.Gates.Length > 1 ? "gates" : "gate"); }
        foreach (var (team, way) in _s.Routes)
        {
            var c = team == 0 ? Ui.Good : Ui.Bad; if (team == 0) { var q = _s.Squads.First(x => x.March == way); var at = P(new(q.X, q.Y)); foreach (var p in way) { DrawDashedLine(at, P(p), c with { A = .7f }, 2, 7); at = P(p); } }
            DrawCircle(P(way[^1]), World.ExitSize * k, c with { A = .18f }); DrawArc(P(way[^1]), World.ExitSize * k, 0, MathF.Tau, 32, c, 2, true);
        }
        var taken = new List<Rect2>(); var ours = Apart(_s.Squads.Where(q => q.Team == 0 && q.Group > 0).Select(q => P(new(q.X, q.Y))).ToArray(), 23); int nth = 0; bool packed = _s.Squads.Count(q => q.Team == 1) > 6; if (Them && packed) Lots(P, font);
        foreach (var q in _s.Squads)
        {
            var at = q.Team == 0 && q.Group > 0 ? ours[nth++] : P(new(q.X, q.Y)); bool house = q.Kind == UnitKind.Depot; if (q.Team == 1) { if (Them && !packed) Enemy(q, at, font, taken); if (q.Target) { DrawRect(new(at - new Vector2(8, 8), new(16, 16)), Ui.Theirs); DrawArc(at, 15, 0, MathF.Tau, 28, Ui.Bad, 2, true); } continue; }
            if (house) { DrawRect(new(at - new Vector2(8, 8), new(16, 16)), Ui.Mine); if (q.Protect) DrawArc(at, 15, 0, MathF.Tau, 28, Ui.Good, 2, true); continue; }
            if (q.Kind == UnitKind.Tower) { DrawRect(new(at - new Vector2(6, 6), new(12, 12)), Ui.Mine); var w = font.GetStringSize("tower", HorizontalAlignment.Left, -1, 15); Say(this, at + new Vector2(-w.X / 2, 21), "tower", Ui.Mine.Lightened(.35f)); continue; }
            if (q.Group == 0) { DrawCircle(at, 6, q.March != null ? Ui.Good : Ui.Mine); continue; }
            DrawCircle(at, 11, Ui.Mine); DrawArc(at, 11, 0, MathF.Tau, 24, new(0, 0, 0, .5f), 1.5f, true); string n = q.Group.ToString(); var z = font.GetStringSize(n, HorizontalAlignment.Left, -1, 16); DrawString(font, at + new Vector2(-z.X / 2, 6), n, HorizontalAlignment.Left, -1, 16, Colors.White);
        }
        DrawRect(all, Ui.Line, false, 1);
    }

    /// <summary>Marks that would cover each other step aside until every number can be read.</summary>
    static Vector2[] Apart(Vector2[] at, float gap)
    {
        for (int round = 0; round < 40; round++)
        {
            bool moved = false;
            for (int i = 0; i < at.Length; i++) for (int j = i + 1; j < at.Length; j++)
            {
                var d = at[j] - at[i]; float l = d.Length(); if (l >= gap - .5f) continue; var push = (l < .1f ? new Vector2(0, 1) : d / l) * (gap - l) / 2; at[i] -= push; at[j] += push; moved = true;
            }
            if (!moved) break;
        }
        return at;
    }

    void Enemy(Squad q, Vector2 at, Font font, List<Rect2> taken)
    {
        float r = 8 + 2.2f * MathF.Sqrt(q.Count); // Lots that set out from the same place are listed one below the other, or above where there is no room below.
        Rect2 Room(float y) => new(at.X - 45, y - r, 90, r * 2 + 20); float up = at.Y, down = at.Y; while (taken.Any(t => t.Intersects(Room(down)))) down += 4; while (taken.Any(t => t.Intersects(Room(up)))) up -= 4; at.Y = down + r + 22 < Size.Y && down - at.Y <= at.Y - up || up - r < 0 ? down : up; taken.Add(Room(at.Y));
         Mark(at, r, q.Count, q.At > 0, font);
        string say = (q.Count == 1 ? RuleText.TypeNoun(q.Kind) : RuleText.TypeNames(q.Kind)) + (q.At > 0 ? $", {q.At:0}s in" : ""); var z = font.GetStringSize(say, HorizontalAlignment.Left, -1, 15); float x = Math.Clamp(at.X - z.X / 2, 4, Size.X - z.X - 4), y = at.Y + r + 16 > Size.Y - 4 ? at.Y - r - 6 : at.Y + r + 16; Say(this, new(x, y), say, Ui.Theirs.Lightened(.35f));
    }

    void Mark(Vector2 at, float r, int count, bool later, Font font)
    {
        DrawCircle(at, r, Ui.Theirs with { A = later ? .55f : .95f }); DrawArc(at, r, 0, MathF.Tau, 28, new(0, 0, 0, .5f), 1.5f, true); string n = count.ToString(); var z = font.GetStringSize(n, HorizontalAlignment.Left, -1, 16); DrawString(font, at + new Vector2(-z.X / 2, 6), n, HorizontalAlignment.Left, -1, 16, Colors.White);
    }

    /// <summary>With more than six lots their names would run into each other and out of the picture. Then every place just shows how many wait there.</summary>
    void Lots(Func<V2, Vector2> place, Font font)
    {
        var lots = new List<(V2 At, int N, bool Later)>();
        foreach (var q in _s.Squads)
        {
            if (q.Team != 1 || !q.Kind.IsSoldier()) continue; V2 at = new(q.X, q.Y); int i = lots.FindIndex(l => V2.Distance(l.At, at) < 6);
            if (i < 0) lots.Add((at, q.Count, q.At > 0)); else { var l = lots[i]; lots[i] = ((l.At * l.N + at * q.Count) / (l.N + q.Count), l.N + q.Count, l.Later && q.At > 0); }
        }
        foreach (var l in lots) Mark(place(l.At), 8 + 2.2f * MathF.Sqrt(l.N), l.N, l.Later, font);
    }

    /// <summary>A gate to keep shut. On a small map it is only a few dots wide, so it never gets thinner than can be seen.</summary>
    public static void Strip(CanvasItem c, Rect2 r, string name = "")
    {
        if (r.Size.X < 5) r.Size = new(5, r.Size.Y); if (r.Size.Y < 5) r.Size = new(r.Size.X, 5); c.DrawRect(r, Ui.Bad with { A = .35f }); c.DrawRect(r, Ui.Bad, false, 2); if (name == "") return;
        // The word goes above it, or below when there is no room, so the number of the squad in front of it does not cover it.
        Say(c, new(r.Position.X + 3, r.Position.Y > 22 ? r.Position.Y - 5 : r.End.Y + 15), name, Ui.Bad.Lightened(.2f));
    }

    /// <summary>A word on the map. Snow and sand are nearly as light as the words themselves, so each has a dark edge of its own.</summary>
    static void Say(CanvasItem c, Vector2 at, string s, Color ink)
    {
        var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; c.DrawStringOutline(font, at, s, HorizontalAlignment.Left, -1, 15, 6, Ui.Ink with { A = .85f }); c.DrawString(font, at, s, HorizontalAlignment.Left, -1, 15, ink);
    }

    /// <summary>"12 rifles, 3 shieldbearers", in the order the squads are numbered.</summary>
    public static string Army(IEnumerable<Squad> squads) => string.Join(", ", squads.GroupBy(q => (q.Kind, q.Porter)).Select(g => { int n = g.Sum(q => q.Count); return g.Key.Porter ? n == 1 ? "a porter" : $"{n} porters" : $"{n} {(n == 1 ? g.Key.Kind.ToString().ToLowerInvariant() : RuleText.TypeNames(g.Key.Kind))}"; }));
}
