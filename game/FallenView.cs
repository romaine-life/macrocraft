using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

// The fallen stay on the table until the fight is over, grey and on their side, so the ground tells where it was hard. Whoever is still alive walks over them.
public partial class BattleView
{
    sealed class Fallen { public UnitView V = null!; public float T, Force, Air = .28f, Gone = -1; public Vector3 From, Axis; public Basis Start; /* What blew itself up leaves nothing lying about. */ public bool Goes, Last, Landed, Still, Unseen; }
    /// <summary>As many as lie about at once. After that the oldest sink away.</summary>
    const int MostFallen = 80;

    /// <summary>Knocked back by the blow, landing flat and sliding to a stop.</summary>
    static void Lay(Fallen f)
    {
        if (f.V.F.Kind.IsBuilding()) { Crumble(f); return; }
        float q = MathF.Min(1, f.T / f.Air), slide = 1 - MathF.Exp(-f.T * 5), push = .35f + f.Force * .5f, r = f.V.F.Radius, away = MathF.Max(0, f.Gone); var root = f.V.M.Root;
        root.Basis = new Basis(f.Axis, q * (2 - q) * 1.52f) * new Basis(Vector3.Up, f.Force * slide * .8f) * f.Start; root.Position = f.From + f.V.Push * push * slide + new Vector3(0, MathF.Sin(q * MathF.PI) * f.Force * .45f + r * .3f * q - away * away * .9f, 0);
        Fade(f, 5);
    }

    /// <summary>First his colours go. Half a second later he turns dark and loses his outline, so that among many bodies the eye goes to whoever still stands.</summary>
    static void Fade(Fallen f, float quick) { float cold = Math.Clamp((f.T - .5f) / .75f, 0, 1); f.V.Tint(f.T < .06f ? 1 : -MathF.Min(1, f.T * quick) - cold); f.V.Mark(-cold); }

    /// <summary>A building does not tip over. It comes down on its own foundations, and the heap stays.</summary>
    static void Crumble(Fallen f)
    {
        float q = MathF.Min(1, f.T / .5f), down = q * q, away = MathF.Max(0, f.Gone), rattle = q < 1 ? MathF.Sin(f.T * 60) * .05f : 0; var root = f.V.M.Root;
        root.Basis = new Basis(f.Axis, .09f * down) * f.Start * Basis.FromScale(new(1 + .1f * down, 1 - .7f * down, 1 + .1f * down)); root.Position = f.From + new Vector3(rattle, -away * away * .9f, 0); Fade(f, 2.5f);
    }

    void Topple(float dt)
    {
        int over = -MostFallen; foreach (var f in _fallen) if (f.Gone < 0 && !f.Goes) over++;
        for (int i = 0; i < _fallen.Count; i++)
        {
            var f = _fallen[i]; if (f.Unseen && ShowsAll) { f.Unseen = false; f.V.M.Root.Visible = true; } if (f.Gone < 0 && (f.Goes ? f.T > 1.2f : over-- > 0)) { f.Gone = 0; f.Still = false; } if (!f.Unseen) Shade(f); if (f.Still) continue; f.T += dt; Lay(f);
            if (f.Last && !f.Landed && f.T >= (f.V.F.Kind.IsBuilding() ? .5f : f.Air)) Land(f); if (f.Gone >= 0) { if ((f.Gone += dt / .5f) >= 1) { f.V.M.Root.QueueFree(); _fallen.RemoveAt(i--); } } else if (f.T > 1.3f) Rest(f);
        }
    }
    /// <summary>A soft patch under him, so he lies on the table and not over it. His real shadow is switched off after a moment, because eighty of them would cost too much.</summary>
    void Shade(Fallen f)
    {
        bool big = f.V.F.Kind.IsBuilding(); float r = f.V.F.Radius, k = MathF.Min(1, f.T * 3) * (1 - MathF.Max(0, f.Gone)); var at = f.V.M.Root.Position + (big ? Vector3.Zero : f.V.Push * r * 1.2f);
        _fx.Flat(Shape.Disc, new(at.X + .05f, .013f, at.Z + .05f), r * (big ? 1.5f : 1.9f), new(0, 0, 0, .4f * k));
    }
    /// <summary>Whoever died in the fog is found there when it lifts.</summary>
    void Hide(UnitView v) { var f = new Fallen { V = v, T = 9, Force = .6f, From = v.At, Start = v.M.Root.Basis, Axis = Vector3.Up.Cross(v.Push).Normalized(), Unseen = true }; Lay(f); Rest(f); _fallen.Add(f); }
    /// <summary>From now on he costs nothing but the drawing.</summary>
    static void Rest(Fallen f) { f.Still = true; foreach (var m in new[] { f.V.M.Base, f.V.M.Body, f.V.M.Arm }) m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }

    /// <summary>The body that decided the fight hits the table.</summary>
    void Land(Fallen f)
    {
        f.Landed = true; var at = f.V.M.Root.Position with { Y = .1f }; if (_loud) Sfx.Play("lastfall", .95f); _shake = MathF.Max(_shake, .4f); _fx.Scorch(at with { Y = .02f }, f.V.F.Radius * 1.6f, 6);
        for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12 + _fx.R(-.2f, .2f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); _fx.Smoke(at + d * .35f, d * _fx.R(1.6f, 2.8f) + new Vector3(0, _fx.R(.1f, .5f), 0), Dust with { A = .5f }, .16f, _fx.R(.5f, .8f), _fx.R(.5f, .8f)); }
        for (int i = 0; i < 6; i++) _fx.Chip(at, new(_fx.R(-1.8f, 1.8f), _fx.R(1.4f, 3), _fx.R(-1.8f, 1.8f)), i % 2 == 0 ? new("6b5a41") : new("8f7a58"), _fx.R(.04f, .08f), .6f);
    }

    static bool LeavesNothing(UnitKind k) => k == UnitKind.Keg;

    /// <summary>Puts everybody back who had fallen by some moment of a recording, for a replay that jumps there or a fight that is played on from there.</summary>
    /// <param name="all">Those too whom the player could not see fall.</param>
    public void LayOut(Recording rec, int at, bool all)
    {
        var fell = new List<(UnitFrame U, int I)>(); for (int i = 1; i <= at && i < rec.Frames.Count; i++) foreach (var e in rec.Frames[i].Events) if (e.Kind == EvKind.Death) { var was = rec.Frames[i - 1]; int k = Array.FindIndex(was.Units, u => u.Id == e.Unit); if (k >= 0 && !LeavesNothing(was.Units[k].Kind) && (all || was.Seen[k])) fell.Add((was.Units[k], i)); }
        foreach (var (u, _) in fell.Skip(fell.Count - MostFallen))
        {
            float a = u.Id * 2.4f; var push = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var v = new UnitView { M = Models.Build(u.Kind, u.Team, u.Radius), F = u, At = W(u.Pos), Push = push }; AddChild(v.M.Root); v.M.Body.Rotation = new(0, -u.Facing, 0);
            var f = new Fallen { V = v, T = 9, Force = .6f, From = v.At, Axis = Vector3.Up.Cross(push), Start = Basis.Identity }; Lay(f); Rest(f); _fallen.Add(f);
        }
    }

    /// <summary>Where the player's own fell on the last try. A chalk cross marks each place, clearest before the start and gone ten seconds in.</summary>
    public IReadOnlyList<V2> Chalk = [];
    void DrawChalk(int tick)
    {
        float k = Math.Clamp((10 * World.Rate - tick) / (7f * World.Rate), 0, 1); if (k <= 0) return;
        for (int i = 0; i < Chalk.Count; i++) _fx.Flat(Shape.Chalk, W(Chalk[i], .022f), .5f, new(.93f, .92f, .86f, .62f * k), i * .37f % 1, 0, .8f, i * 1.7f);
    }
}
