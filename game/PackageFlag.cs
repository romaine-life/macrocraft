using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Every package has a small flag, drawn from its rules (see sim/PackageSign.cs and sim/FlagPaint.cs). This puts it on screen, wherever a package has a name.</summary>
public static class PackageFlag
{
    static readonly Dictionary<Package, (PackageSign S, ulong Until)> Known = new(ReferenceEqualityComparer.Instance);
    /// <summary>What the flag of a package shows. A package the player made is theirs even while its rules are still the same as somebody else's.</summary>
    /// <param name="fresh">Reads the rules now. Otherwise they are read a few times a second, which is enough wherever nobody is changing them.</param>
    public static PackageSign Sign(Package? p, FlagLook look = FlagLook.Ours, bool fresh = false)
    {
        if (p == null) return default; ulong now = Time.GetTicksMsec(); if (fresh || !Known.TryGetValue(p, out var k) || now >= k.Until) { if (Known.Count > 300) Known.Clear(); var s = PackageSign.Of(p); if (!s.Own && Profile.Mine.Exists(m => ReferenceEquals(m, p) || m.Name == p.Name)) s = s with { Own = true }; k = Known[p] = (s, now + 200); }
        return look == FlagLook.Theirs ? k.S with { Own = false } : k.S;
    }

    static readonly Dictionary<(PackageSign, uint, int, FlagLook, bool), ImageTexture> Made = new(); static Palette? _worn;
    /// <summary>The flag as a picture, painted for the size it is shown at.</summary>
    static ImageTexture Art(PackageSign s, Color? stripe, float k, FlagLook look, float px = 0)
    {
        if (!ReferenceEquals(_worn, Colours.Now)) { _worn = Colours.Now; Made.Clear(); } uint? rgb = stripe is { } c ? c.ToRgba32() >> 8 : null; int fine = (int)MathF.Round(k * 32); var id = (s, rgb ?? uint.MaxValue, fine, look, px > 0); if (Made.TryGetValue(id, out var t)) return t;
        // Windows of other sizes ask for other pictures. Old ones are let go before they add up.
        if (Made.Count > 600) Made.Clear(); k = fine / 32f; var (w, h) = FlagPaint.Size(k); using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, FlagPaint.Paint(s, rgb, k, look, false, _worn)); t = ImageTexture.CreateFromImage(img); if (px > 0) t.SetSizeOverride(new((int)MathF.Round(w / px), (int)MathF.Round(h / px))); return Made[id] = t;
    }
    public static Vector2 Size(float high) => new(high * FlagPaint.Wide / FlagPaint.High, high);

    /// <summary>Draws a flag with the top of its pole at a point, on whole pixels.</summary>
    /// <param name="stripe">The colour of the key the package is on.</param>
    /// <param name="lean">How far it is held out from its foot, in radians. <paramref name="open"/> is how much of the cloth has unrolled.</param>
    public static void Draw(CanvasItem on, Vector2 at, PackageSign s, float high, Color? stripe = null, FlagLook look = FlagLook.Ours, float fade = 1, float lean = 0, float open = 1)
    {
        float px = MenuParts.Px(on), k = MathF.Round(high * px / FlagPaint.High * 32) / 32; if (k <= 0) return; var t = Art(s, stripe, k, look); var size = t.GetSize() / px; var edge = Vector2.One * (FlagPaint.Room * k / px);
        if (lean == 0 && open == 1) { var p = on.GetViewport().GetFinalTransform() * (on.GetGlobalTransformWithCanvas() * (at - edge)); on.DrawTextureRect(t, new(at - edge + (p.Round() - p) / px, size), false, new(1, 1, 1, fade)); return; }
        var foot = new Vector2(1.35f, FlagPaint.High) * k / px; on.DrawSetTransform(at + foot, lean, new(open, 1)); on.DrawTextureRect(t, new(-foot - edge, size), false, new(1, 1, 1, fade)); on.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>How long a change of flags takes to be over.</summary>
    public const float Lasts = .55f;
    /// <summary>One flag turning into another, some seconds after the change: an arrowhead drops off, or the old cloth falls and the new one snaps open.</summary>
    public static void Turn(CanvasItem on, Vector2 at, PackageSign was, PackageSign now, float t, float high, Color? wasStripe = null, Color? stripe = null, FlagLook look = FlagLook.Ours)
    {
        if (t >= Lasts) { Draw(on, at, now, high, stripe, look); return; } float k = high / FlagPaint.High;
        if (was.Main == now.Main && (was with { Back = now.Back, In = now.In, Own = now.Own }) == now)
        {
            // Only the number of arrowheads changed: one that is gone drops off, and a new one lights up.
            Draw(on, at, now, high, stripe, look); var had = FlagPaint.Arrows(was); var has = FlagPaint.Arrows(now); static bool Same(FlagPaint.Arrow a, FlagPaint.Arrow b) => a.Way == b.Way && MathF.Abs(a.X - b.X) < 4 && MathF.Abs(a.H - b.H) < 2;
            void Head(FlagPaint.Arrow a, Vector2 by, float turn, float size, float fade) { if (fade <= 0) return; var mid = new Vector2(a.X - a.Way * a.W / 2, a.Y); var c = a.Corners.Select(q => (((new Vector2(q.X, q.Y) - mid) * size).Rotated(turn) + mid) * k + at + by).ToArray(); var ink = Colors.White with { A = fade }; on.DrawColoredPolygon([c[0], c[1], c[2]], ink); on.DrawColoredPolygon([c[0], c[2], c[3]], ink); }
            foreach (var a in had) if (!has.Exists(b => Same(a, b))) Head(a, new(-8 * k * t, (190 * t * t - 14 * t) * k), t * 2.6f * a.Way, 1, 1 - t / Lasts); foreach (var a in has) if (!had.Exists(b => Same(a, b))) Head(a, Vector2.Zero, 0, 1 + .9f * MathF.Max(0, 1 - t / .25f), 1 - t / .4f); return;
        }
        if (was.Main != Macrocraft.Sim.Sign.Manual && t < .3f) Draw(on, at + new Vector2(0, 360 * k * t * t), was, high, wasStripe, look, 1 - t / .3f); Draw(on, at, now, high, stripe, look, 1, 0, Unrolled(t));
    }
    /// <summary>How much of a new cloth is open: nearly all at once, a little too far, and back.</summary>
    public static float Unrolled(float t) => t < .04f ? .03f : t < .22f ? MathF.Max(.03f, 1 - MathF.Pow(1 - (t - .04f) / .18f, 2.4f)) : t < .34f ? 1 + .05f * MathF.Sin((t - .22f) * 26) : 1;

    /// <summary>A flag for a button, beside its words.</summary>
    public static Texture2D Icon(Package? p, float high, Color? stripe = null, FlagLook look = FlagLook.Ours) { float px = ((SceneTree)Engine.GetMainLoop()).Root.GetFinalTransform().Scale.X; if (px <= 0) px = 1; return Art(Sign(p, look), stripe, high * px / FlagPaint.High, look, px); }

    /// <summary>One package to choose, with its flag in front of its name.</summary>
    public static Button Choice(Package? p, string text, string help, Action go, bool current = false, bool fresh = false)
    {
        const float high = 32; var b = Modal.Choice(text, help, go, current, fresh: fresh); b.GetChild<Control>(0).OffsetLeft = 12 + Size(high).X + 12; var f = new FlagView(() => p, high); b.AddChild(f); f.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft); f.Position = new(12, 9); f.Size = Size(high); return b;
    }

    /// <summary>A flag and the name beside it on the result card, in the room there is. The card only knows names.</summary>
    /// <param name="ways">What to say instead of the name, from long to short. The longest one that fits is taken.</param>
    public static void Row(CanvasItem on, Vector2 at, string name, float room, string[]? ways = null)
    {
        var p = name == "" || Main.I.Current is not BattleScreen b ? null : Named(b, name); if (name == "" || p != null) Draw(on, at, Sign(p), 21); if (name == "") name = "Manual"; var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float x = Size(21).X + 7; int size = 16; float Wide(string s) => font.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
        if (ways is { Length: > 0 }) { size = 14; name = WonByLine.Fits(ways, room - x, Wide); size = 16; }
        while (size > 14 && Wide(name) > room - x) size--; if (Wide(name) > room - x) { while (name.Length > 3 && Wide(name + "…") > room - x) name = name[..^1].TrimEnd(); name += "…"; } on.DrawString(font, at + new Vector2(x, 17), name, HorizontalAlignment.Left, -1, size, Ui.Dim);
    }
    /// <summary>A flag standing on a spot of the table where a squad will switch to its package, with the key it is on.</summary>
    public static void Planted(CanvasItem on, BattleScreen b, Vector2 foot, Package? p)
    {
        const float high = 32; int slot = b.SlotOf(p); var tint = b.Tint(p); string key = p == null ? Keys.Map.Cap("manual") : slot >= 0 ? Keys.Map.Cap("package" + (slot + 1)) : ""; var top = foot + new Vector2(-1.4f, -high - 3); Draw(on, top, Sign(p), high, tint); if (key == "") return;
        var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float w = Math.Max(22, font.GetStringSize(key, HorizontalAlignment.Left, -1, 17).X + 10); var box = new Rect2(top + new Vector2(-w - 4, 2), new(w, 23)); on.DrawRect(box, Ui.Panel with { A = .94f }); on.DrawRect(box, tint, false, 1.5f); on.DrawString(font, box.Position + new Vector2(0, 17), key, HorizontalAlignment.Center, w, 17, tint);
    }
    /// <summary>The package of that name that somebody of ours ran in this fight.</summary>
    static Package? Named(BattleScreen b, string name)
    {
        foreach (var p in b.Slots) if (p?.Name == name) return p; if (b.Rec != null) for (int i = b.Rec.Frames.Count - 1; i >= 0; i -= 15) foreach (var u in b.Rec.Frames[i].Units) if (u.Team == 0 && u.Package?.Name == name) return u.Package; return null;
    }
}

/// <summary>A flag on a page. When the package it stands for is changed or swapped while the player looks, they see it happen.</summary>
public partial class FlagView : Control
{
    readonly Func<Package?> _of; readonly Func<Color?>? _stripe; readonly float _high; readonly FlagLook _look; readonly bool _reads; PackageSign _now, _was; Color? _tint, _wasTint; double _t = 9; bool _known;
    /// <param name="reads">Says what each mark means when the mouse rests on it.</param>
    public FlagView(Func<Package?> of, float high, Func<Color?>? stripe = null, FlagLook look = FlagLook.Ours, bool reads = false) { _of = of; _high = high; _stripe = stripe; _look = look; _reads = reads; CustomMinimumSize = PackageFlag.Size(high); MouseFilter = reads ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore; SizeFlagsVertical = SizeFlags.ShrinkCenter; }

    public override void _Process(double dt)
    {
        if (!IsVisibleInTree()) return; var s = PackageFlag.Sign(_of(), _look, _reads); var tint = _stripe?.Invoke();
        if (!_known) { _known = true; (_now, _tint) = (s, tint); Say(); QueueRedraw(); } else if (s != _now || tint != _tint) { (_was, _wasTint, _now, _tint, _t) = (_now, _tint, s, tint, 0); Say(); QueueRedraw(); }
        if (_t < PackageFlag.Lasts) { _t += dt; QueueRedraw(); }
    }
    void Say() { if (_reads) TooltipText = "This flag is drawn from the rules, and changes when they do.\n" + (_look == FlagLook.Theirs ? "The pole is them, the dot is you.\n" : "The pole is whoever runs the package, the dot is their enemy.\n") + string.Join("\n", FlagPaint.Reads(_now)) + (_look == FlagLook.Ours && Calls.On ? "\n" + Calls.Words(_now) + " Click to hear it." : ""); }
    public override void _Draw() { if (_known) PackageFlag.Turn(this, Vector2.Zero, _was, _now, (float)_t, _high, _wasTint, _tint, _look); }
}

public partial class CommandCard
{
    /// <summary>The flag of the package on a key, how many units run it, and whether it is only borrowed: then the flag is held out, until the key comes up.</summary>
    void Flag(Rect2 r, Package? p, Color tint, int all, bool held)
    {
        bool low = r.Size.Y < 90; float high = low ? 27 : 42; PackageFlag.Draw(this, r.Position + new Vector2(low ? 37 : held ? 45 : 39, low ? 6 : 8), PackageFlag.Sign(p), high, tint, FlagLook.Ours, 1, held ? -.14f : 0);
        if (low) { if (held) Text(r.Position + new Vector2(Grid.Cell - 5, 26), "held", Grid.Small, Ui.Accent, -1, HorizontalAlignment.Right); else if (all > 0) Text(r.Position + new Vector2(Grid.Cell - 9, 26), all.ToString(), 18, Grid.Soft, -1, HorizontalAlignment.Right); }
        else if (held) Text(r.Position + new Vector2(5, 50), "held", Grid.Small, Ui.Accent); else if (all > 0) Text(r.Position + new Vector2(10, 50), all.ToString(), 18, Grid.Soft);
    }
}

public partial class SquadTabs
{
    const float FlagHigh = 25; static float FlagWide => PackageFlag.Size(FlagHigh).X; readonly FlagMemory _flags = new();
    /// <summary>The flag a squad follows, in the corner of its tab. It changes before the player's eyes when they press a key, and is grey while its package is jammed.</summary>
    void Flag(Rect2 r, int squad, Package? p, Color tint, bool jam) => _flags.Draw(this, squad, r.Position + new Vector2(r.Size.X - 9 - FlagWide, 26), PackageFlag.Sign(p), FlagHigh, tint, jam ? FlagLook.Jammed : FlagLook.Ours);
}

public partial class BriefSquads
{
    readonly FlagMemory _flags = new();
    /// <summary>The flag of the package a squad goes in with, left of its name. Gives back the room it takes.</summary>
    float Flag(int squad, Package? p, float right, float top, Color tint) { const float high = 25; float wide = PackageFlag.Size(high).X; _flags.Draw(this, squad, new(right - wide, top), PackageFlag.Sign(p), high, tint); return wide + 9; }
}

/// <summary>Remembers which flags a page drawn by hand has shown, so that whoever switches a package sees the flag change.</summary>
public sealed class FlagMemory
{
    readonly Dictionary<int, (PackageSign Was, PackageSign Now, Color WasTint, Color Tint, ulong At)> _all = new();
    public void Draw(CanvasItem on, int whose, Vector2 at, PackageSign s, float high, Color tint, FlagLook look = FlagLook.Ours)
    {
        ulong now = Time.GetTicksMsec(); if (!_all.TryGetValue(whose, out var f)) _all[whose] = f = (s, s, tint, tint, 0); else if (f.Now != s || f.Tint != tint) _all[whose] = f = (f.Now, s, f.Tint, tint, now); PackageFlag.Turn(on, at, f.Was, f.Now, f.At == 0 ? 9 : (now - f.At) / 1000f, high, f.WasTint, f.Tint, look);
    }
}
