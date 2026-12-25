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
        // The rings in the order they come, and the gate to keep shut.
        var spots = _s.Spots ?? []; for (int i = 0; i < spots.Length; i++)
        {
            var at = P(spots[i]); DrawCircle(at, _s.SpotSize * k, Ui.Accent with { A = i == 0 ? .2f : .1f }); DrawArc(at, _s.SpotSize * k, 0, MathF.Tau, 40, Ui.Accent with { A = i == 0 ? 1 : .6f }, 2, true);
            if (spots.Length > 1) { string n = i == 0 ? "first" : i == 1 ? "then here" : "then"; var z = font.GetStringSize(n, HorizontalAlignment.Left, -1, 15); DrawString(font, at + new Vector2(-z.X / 2, _s.SpotSize * k - 8), n, HorizontalAlignment.Left, -1, 15, Ui.Accent); }
        }
        if (_s.Gate is { } gate) { DrawCircle(P(gate), _s.GateSize * k, Ui.Bad with { A = .18f }); DrawArc(P(gate), _s.GateSize * k, 0, MathF.Tau, 32, Ui.Bad, 2, true); }
        foreach (var (team, way) in _s.Routes)
        {
            var c = team == 0 ? Ui.Good : Ui.Bad; if (team == 0) { var q = _s.Squads.First(x => x.March == way); var at = P(new(q.X, q.Y)); foreach (var p in way) { DrawDashedLine(at, P(p), c with { A = .7f }, 2, 7); at = P(p); } }
            DrawCircle(P(way[^1]), World.ExitSize * k, c with { A = .18f }); DrawArc(P(way[^1]), World.ExitSize * k, 0, MathF.Tau, 32, c, 2, true);
        }
        foreach (var q in _s.Squads)
        {
            var at = P(new(q.X, q.Y)); bool house = q.Kind == UnitKind.Depot; if (q.Team == 1) { if (Them) Enemy(q, at, font); if (q.Target) { DrawRect(new(at - new Vector2(8, 8), new(16, 16)), Ui.Theirs); DrawArc(at, 15, 0, MathF.Tau, 28, Ui.Bad, 2, true); } continue; }
            if (house) { DrawRect(new(at - new Vector2(8, 8), new(16, 16)), Ui.Mine); if (q.Protect) DrawArc(at, 15, 0, MathF.Tau, 28, Ui.Good, 2, true); continue; }
            if (q.Group == 0) { DrawCircle(at, 6, q.March != null ? Ui.Good : Ui.Mine); continue; }
            DrawCircle(at, 11, Ui.Mine); DrawArc(at, 11, 0, MathF.Tau, 24, new(0, 0, 0, .5f), 1.5f, true); string n = q.Group.ToString(); var z = font.GetStringSize(n, HorizontalAlignment.Left, -1, 16); DrawString(font, at + new Vector2(-z.X / 2, 6), n, HorizontalAlignment.Left, -1, 16, Colors.White);
        }
        DrawRect(all, Ui.Line, false, 1);
    }

    void Enemy(Squad q, Vector2 at, Font font)
    {
        float r = 8 + 2.2f * MathF.Sqrt(q.Count); var c = Ui.Theirs with { A = q.At > 0 ? .55f : .95f }; DrawCircle(at, r, c); DrawArc(at, r, 0, MathF.Tau, 28, new(0, 0, 0, .5f), 1.5f, true); string n = q.Count.ToString(); var z = font.GetStringSize(n, HorizontalAlignment.Left, -1, 16); DrawString(font, at + new Vector2(-z.X / 2, 6), n, HorizontalAlignment.Left, -1, 16, Colors.White);
        string say = (q.Count == 1 ? RuleText.TypeNoun(q.Kind) : RuleText.TypeNames(q.Kind)) + (q.At > 0 ? $", {q.At:0}s in" : ""); z = font.GetStringSize(say, HorizontalAlignment.Left, -1, 15); float x = Math.Clamp(at.X - z.X / 2, 4, Size.X - z.X - 4), y = at.Y + r + 16 > Size.Y - 4 ? at.Y - r - 6 : at.Y + r + 16; DrawString(font, new(x, y), say, HorizontalAlignment.Left, -1, 15, Ui.Theirs.Lightened(.35f));
    }

    /// <summary>"12 rifles, 3 shieldbearers", in the order the squads are numbered.</summary>
    public static string Army(IEnumerable<Squad> squads) => string.Join(", ", squads.GroupBy(q => (q.Kind, q.Porter)).Select(g => { int n = g.Sum(q => q.Count); return g.Key.Porter ? n == 1 ? "a porter" : $"{n} porters" : $"{n} {(n == 1 ? g.Key.Kind.ToString().ToLowerInvariant() : RuleText.TypeNames(g.Key.Kind))}"; }));
}
