using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape; using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

/// <summary>A palisade with a double door across a road the enemy wants to cross. Its state is the score: each one who gets through leaves it more broken, and the doors hang wider.</summary>
public partial class GateView : Node3D
{
    readonly Node3D[] _leaf = new Node3D[2]; readonly MeshInstance3D[] _wood = new MeshInstance3D[2]; readonly float _half; float _open, _speed; int _harm = -1; public readonly V2 Corner, Far; readonly Transform3D _to;
    /// <summary>The middle of the doorway on the table, and the direction the enemy comes from.</summary>
    public readonly Vector3 Door, Front;
    public readonly Vector3[] Lamps;
    static readonly P Log = new(new("8a5f38"), .82f, 0, 0, .35f), Old = new(new("6b4a2d"), .86f, 0, 0, .3f), Fresh = new(new("e2bf8a"), .7f, 0, 0, .3f), Iron = new(new("3b4046"), .45f, .7f, 0, .5f), Dirt = new(new("4a3a29"), 1), Roof = new(new("2f6fb8"), .7f, 0, 0, .35f), Trim = new(new("d3a04a"), .35f, .7f, .05f, .5f), Glass = new(new("ffd58c"), .4f, 0, .55f);

    /// <param name="corner">The strip of ground the enemy must not reach, in the ground's own units.</param>
    public GateView(V2 corner, V2 size, float w, float h)
    {
        Corner = corner; Far = corner + size; var mid = corner + size / 2;
        // It stands on the far side of the strip, along the edge of the table it is nearest to, and faces the middle.
        float l = mid.X, r = w - mid.X, t = mid.Y, b = h - mid.Y, near = MathF.Min(MathF.Min(l, r), MathF.Min(t, b)); bool tall = size.Y > size.X * 1.2f, wide = size.X > size.Y * 1.2f; bool side = tall || !wide && MathF.Min(l, r) <= MathF.Min(t, b);
        float turn = side ? l < r ? 90 : -90 : t < b ? 0 : 180, len = side ? size.Y : size.X, deep = .55f; var at = side ? new V2(l < r ? corner.X + deep : Far.X - deep, mid.Y) : new V2(mid.X, t < b ? corner.Y + deep : Far.Y - deep);
        _to = new(new Basis(Vector3.Up, Mathf.DegToRad(turn)), new(at.X, 0, at.Y)); Transform = _to; Door = _to.Origin; Front = _to.Basis.Z; float hw = _half = Math.Clamp(len * .2f, 1.25f, 1.9f);
        var s = new Sculpt(); var rng = new Random((int)(corner.X * 7 + corner.Y * 13 + len)); float R(float a, float c) => a + (c - a) * (float)rng.NextDouble();
        foreach (int q in new[] { -1, 1 })
        {
            // Sharpened logs, not quite in line, tied to two rails.
            float x0 = hw + .78f, x1 = len / 2 - .28f; for (float x = x0; x < x1; x += .37f) { float high = R(1.25f, 1.6f), z = R(-.05f, .05f), lean = R(-.05f, .05f), rad = R(.155f, .185f); s.Bar(new(q * x, -.1f, z), new(q * x + lean, high, z), rad, rad * .94f, rng.Next(3) == 0 ? Old : Log, 7).Bar(new(q * x + lean, high, z), new(q * x + lean * 1.2f, high + .45f, z), rad * .94f, .012f, Fresh, 7); }
            foreach (float y in new[] { .5f, 1.05f }) s.Box(new(x1 - x0 + .5f, .13f, .1f), new(q * (x0 + x1) / 2, y, .2f), Old, new(0, 0, R(-1.5f, 1.5f)), .03f);
            for (float x = x0 + .25f; x < x1; x += .95f) s.Bar(new(q * x, .02f, .3f), new(q * x + R(-.1f, .1f), .68f, .92f), .085f, .008f, Fresh, 6);
            for (float x = x0; x < x1; x += .6f) s.Ball(new(.9f, .34f, .7f), new(q * x, -.02f, .1f), Dirt, default, 8);
            // A low tower on either side of the doors, capped in the player's blue. Higher ones would hide the doors from where the player looks.
            float tx = q * (hw + .36f); s.Bar(new(tx, -.1f, 0), new(tx, 1.72f, 0), .37f, .33f, Log, 8); foreach (float y in new[] { .35f, 1.25f }) s.Bar(new(tx, y, 0), new(tx, y + .13f, 0), .395f, .385f, Iron, 8);
            for (int k = -2; k <= 2; k++) s.Box(new(.98f, .12f, .185f), new(tx, 1.78f, k * .197f), k % 2 == 0 ? Log : Old, default, .02f); foreach (int a in new[] { -1, 1 }) foreach (int c in new[] { -1, 1 }) s.Bar(new(tx + a * .41f, 1.7f, c * .41f), new(tx + a * .41f, 2.12f, c * .41f), .07f, .012f, Fresh, 5);
            s.Box(new(.3f, .34f, .3f), new(tx, 2.0f, 0), Glass, default, .05f).Bar(new(tx, 2.16f, 0), new(tx, 2.5f, 0), .33f, .02f, Roof, 4);
            s.At = new(new Basis(Vector3.Right, Mathf.DegToRad(-18)), new(tx, 1.02f, .42f)); s.Bar(new(0, 0, -.05f), new(0, 0, .05f), .34f, .34f, Trim, 14).Bar(new(0, 0, .04f), new(0, 0, .08f), .28f, .27f, Roof, 14).Bar(new(0, 0, .07f), new(0, 0, .15f), .08f, .05f, Trim, 8); s.At = Transform3D.Identity;
            // The last post of the wall, against the end of the strip.
            float ex = q * (len / 2 - .1f); s.Bar(new(ex, -.1f, 0), new(ex, 1.9f, 0), .25f, .23f, Old, 8).Bar(new(ex, 1.9f, 0), new(ex, 2.05f, 0), .29f, .22f, Iron, 8);
        }
        s.Box(new(hw * 2, .1f, .5f), new(0, .02f, 0), Old, default, .03f);
        AddChild(new MeshInstance3D { Mesh = s.Mesh(Clear) }); for (int i = 0; i < 2; i++) { _leaf[i] = new Node3D { Position = new(i == 0 ? -hw : hw, 0, .04f) }; AddChild(_leaf[i]); _leaf[i].AddChild(_wood[i] = new MeshInstance3D()); }
        Lamps = [_to * new Vector3(-hw - .36f, 2.02f, 0), _to * new Vector3(hw + .36f, 2.02f, 0)]; Show(0); _open = Rest(0, 1); Turn();
    }

    static ShaderMaterial? _clear;
    /// <summary>The usual paint, drawn after the fog: a player always knows what has become of the gate they guard.</summary>
    static ShaderMaterial Clear
    {
        get
        {
            if (_clear != null) return _clear; var m = (ShaderMaterial)Models.Paint.Duplicate(); m.Shader = new Shader { Code = Models.Paint.Shader.Code.Replace("shader_type spatial;", "shader_type spatial;\nrender_mode depth_draw_always;").Replace("\tALBEDO = ", "\tALPHA = 1.0;\n\tALBEDO = ") }; m.RenderPriority = 101; return _clear = m;
        }
    }
    static readonly Dictionary<(int, int, int), Mesh> Leaves = new();
    /// <summary>One wing of the door: whole, with a board stove in, or in splinters.</summary>
    static Mesh Leaf(float wide, int side, int harm)
    {
        var key = ((int)(wide * 100), side, harm); if (Leaves.TryGetValue(key, out var m)) return m; var s = new Sculpt(); const int n = 5; float w = wide / n; int dir = side == 0 ? 1 : -1; var rng = new Random(side * 7 + 3);
        for (int i = 0; i < n; i++)
        {
            float x = dir * (i + .5f) * w, high = 1.72f + (float)rng.NextDouble() * .1f; bool gone = harm == 2 && i is 1 or 2 && harm == 2, cracked = harm >= 1 && i == (side == 0 ? 3 : 4) || harm == 2 && i is 3 or 0; var p = i % 2 == 0 ? Log : Old;
            if (gone) { s.Bar(new(x, 0, 0), new(x + .04f, .34f, .03f), w * .45f, .02f, Fresh, 4); continue; }
            if (!cracked) { s.Box(new(w * .95f, high, .13f), new(x, high / 2 + .03f, 0), p, default, .025f); continue; }
            // Snapped off, pale wood showing where it broke.
            float cut = harm == 2 ? .55f : .8f; s.Box(new(w * .95f, cut, .13f), new(x, cut / 2 + .03f, 0), p, default, .02f); foreach (int k in new[] { -1, 0, 1 }) s.Bar(new(x + k * w * .3f, cut, 0), new(x + k * w * .34f, cut + .2f + .09f * (k + 1), .02f), w * .17f, .008f, Fresh, 4); if (harm == 1) s.Box(new(w * .9f, .45f, .12f), new(x, high - .2f, 0), p, new(0, 0, 7), .02f);
        }
        foreach (float y in new[] { .42f, 1.32f }) if (harm < 2 || y < 1) s.Box(new(wide * .96f, .12f, .19f), new(dir * wide / 2, y, 0), Iron, new(0, 0, harm == 2 ? dir * -6 : 0), .02f); if (harm < 2) s.Ball(new(.15f, .15f, .15f), new(dir * (wide - .16f), .9f, .12f), Trim); return Leaves[key] = s.Mesh(Clear);
    }
    static float Rest(int through, int most) => through == 0 ? .03f : .28f + .75f * Math.Min(1, (through - 1f) / Math.Max(1, most - 1f));
    void Show(int harm) { if (harm == _harm) return; _harm = harm; for (int i = 0; i < 2; i++) _wood[i].Mesh = Leaf(_half - .05f, i, harm); }
    void Turn() { _leaf[0].Rotation = new(0, _open, 0); _leaf[1].Rotation = new(0, -_open * (_harm == 2 ? 1.25f : .9f), _harm == 2 ? .06f : 0); }
    /// <summary>Runs from 1 to 0 after somebody has got through.</summary>
    public float Alarm;
    /// <summary>The doors are thrown open.</summary>
    public void Burst() { _speed = 13; Alarm = 1; }
    /// <param name="most">How many may still get through without the fight being lost.</param>
    public void Step(float dt, int through, int most)
    {
        Alarm = MathF.Max(0, Alarm - dt * 1.1f); Show(through == 0 ? 0 : through >= most ? 2 : 1); float to = Rest(through, most); dt = MathF.Min(dt, .05f); _speed += ((to - _open) * 55 - _speed * 6.5f) * dt; _open += _speed * dt; if (_open > 1.75f) { _open = 1.75f; _speed *= -.3f; } if (_open < 0) { _open = 0; _speed *= -.35f; } Turn();
    }
    /// <summary>How far a point is from the strip.</summary>
    public float Off(V2 p) => V2.Distance(p, V2.Clamp(p, Corner, Far));
}

public partial class BattleView
{
    readonly List<GateView> _gates = new(); readonly List<(Models.Mini M, Vector3 From, Vector3 To, float T)> _slipping = new(); int _most;
    /// <summary>Every strip of ground this fight asks the player to keep shut.</summary>
    /// <remarks>The corner and the size of each. The only place that knows how a scenario stores its gates.</remarks>
    static IEnumerable<(V2 At, V2 Size)> GatesOf(Scenario s) { foreach (var g in s.Gates) yield return (new(g.X, g.Y), new(g.W, g.H)); }

    void PlaceGates(Scenario s) { _most = s.LetPast; foreach (var (at, size) in GatesOf(s)) { var g = new GateView(at, size, _w, _h); AddChild(g); _gates.Add(g); } }

    /// <summary>Somebody has reached the strip: he runs on through the doors instead of vanishing. False when no gate is near.</summary>
    /// <param name="gone">He is not seen again. Whoever decides the fight stays instead.</param>
    bool SlipThrough(UnitView v, bool gone = true)
    {
        if (GateBy(v) is not { } g) return false; bool seen = v.M.Root.Visible; if (seen && gone) { _slipping.Add((v.M, v.At, g.Door - g.Front * .7f, 0)); v.M.Body.Rotation = new(0, MathF.Atan2(g.Front.Z, -g.Front.X), -.3f); } g.Burst(); var at = g.Door + new Vector3(0, 1, 0); bool near = OnScreen(new(g.Door.X, g.Door.Z), out float pan);
        // Wood flies inward, away from whoever broke through, and the alarm is heard wherever the player is looking.
        for (int i = 0; i < 22; i++) _fx.Chip(at + new Vector3(_fx.R(-.9f, .9f), _fx.R(-.6f, .7f), _fx.R(-.9f, .9f)), -g.Front * _fx.R(-1.5f, 4.5f) + new Vector3(_fx.R(-2.2f, 2.2f), _fx.R(1.5f, 5.5f), _fx.R(-2.2f, 2.2f)), i % 3 == 0 ? new("e2bf8a") : i % 3 == 1 ? new("8a5f38") : new("5a3e26"), _fx.R(.07f, .19f), _fx.R(.6f, 1.1f));
        for (int i = 0; i < 7; i++) _fx.Smoke(g.Door + new Vector3(_fx.R(-.8f, .8f), .2f, _fx.R(-.8f, .8f)), -g.Front * _fx.R(0, 2) + new Vector3(0, _fx.R(.4f, 1.4f), 0), Dust with { A = .5f }, .3f, _fx.R(.9f, 1.4f), _fx.R(.6f, 1));
        if (near) _shake = MathF.Max(_shake, .55f); if (_loud) Sfx.Play("gate", near ? .95f : .75f, 1, pan * .7f); return seen || !gone;
    }
    /// <summary>The gate an enemy has just reached.</summary>
    GateView? GateBy(UnitView v) { if (v.F.Team != 1) return null; var p = new V2(v.At.X, v.At.Z); GateView? g = null; foreach (var x in _gates) if (x.Off(p) < 1.6f && (g == null || x.Off(p) < g.Off(p))) g = x; return g; }

    void DrawGates(Frame b, float dt)
    {
        for (int i = _slipping.Count - 1; i >= 0; i--) { var (m, from, to, t) = _slipping[i]; t += dt / .42f; if (t >= 1) { m.Root.QueueFree(); _slipping.RemoveAt(i); continue; } m.Root.Position = from.Lerp(to, t) + new Vector3(0, MathF.Abs(MathF.Sin(t * 9)) * .1f, 0); m.Root.Scale = Vector3.One * MathF.Min(1, (1 - t) * 4); _slipping[i] = (m, from, to, t); }
        float now = Time.GetTicksMsec() * .001f; bool last = b.GotPast >= _most;
        foreach (var g in _gates)
        {
            g.Step(dt, b.GotPast, _most); float beat = last ? .1f + .9f * Options.Beat(.007f) : .9f + .1f * MathF.Sin(now * 9 + g.Door.X); var c = last ? Ui.Alarm : new Color("ffcf8a");
            foreach (var l in g.Lamps) { _fx.Over(Shape.Glow, l, .6f + .5f * g.Alarm, c with { A = .75f * beat }, 1.3f + g.Alarm); _fx.Flat(Shape.Glow, new(l.X + g.Front.X * .7f, .05f, l.Z + g.Front.Z * .7f), 1.7f, c with { A = .34f * beat }, 0, .9f, .8f); }
            if (g.Alarm > 0) { float t = 1 - g.Alarm; for (int i = 0; i < 2; i++) { float q = t * 1.6f - i * .3f; if (q is > 0 and < 1) _fx.Mark(Shape.Ring, g.Door + new Vector3(0, .06f, 0), .8f + 4.6f * q, Alarm with { A = 1 - q * q }, .75f, 0, 2.2f); } }
        }
    }
}
