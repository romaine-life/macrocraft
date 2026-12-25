using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Puts on one of the sets in <see cref="Palette"/>. Miniatures, flags, photographs, maps and pages that are already on show all change where they stand.</summary>
public static class Colours
{
    static Eyes _eyes; public static Palette Now { get; private set; } = Palette.Of(Eyes.Usual); public static event Action? Changed;

    public static void Use(Eyes e)
    {
        if (e == _eyes) return; var old = Now; _eyes = e; Now = Palette.Of(e); Wear(); Models.Repaint(); FlagArt.Repaint(); UnitPicture.Repaint(); Changed?.Invoke();
        // Pages keep the colours they were built with. Rather than ask every page to build itself again, whatever has a colour of the old set gets the same one of the new.
        var swap = new Dictionary<uint, Color>(); foreach (var (a, b) in Pairs(old).Zip(Pairs(Now))) for (int i = -19; i <= 19; i++) swap.TryAdd(Key(Shade(a, i)), Shade(b, i)); var root = ((SceneTree)Engine.GetMainLoop()).Root; Retint(root, swap, new()); root.PropagateCall(CanvasItem.MethodName.QueueRedraw);
    }
    static void Wear()
    {
        var p = Now; Ui.Mine = new(p.Mine); Ui.Theirs = new(p.Theirs); Ui.Good = new(p.Good); Ui.Fair = new(p.Fair); Ui.Bad = new(p.Bad); Ui.Alarm = new(p.Alarm); (Ui.MineMap, Ui.TheirsMap) = (new(p.Map[0]), new(p.Map[1])); (Ui.MinePale, Ui.TheirsPale) = (new(p.Pale[0]), new(p.Pale[1])); Ui.Slots = p.Keys.Select(k => new Color(k)).ToArray();
    }
    static IEnumerable<Color> Pairs(Palette p) => new[] { p.Mine, p.Theirs, p.Good, p.Fair, p.Bad, p.Map[0], p.Map[1], p.Pale[0], p.Pale[1] }.Concat(p.Keys).Select(h => new Color(h));
    static Color Shade(Color c, int step) => step < 0 ? c.Darkened(-step * .05f) : c.Lightened(step * .05f);
    static uint Key(Color c) => (c with { A = 1 }).ToRgba32();

    static readonly string[] Inks = ["font_color", "font_hover_color", "font_pressed_color", "default_color"], Boxes = ["panel", "normal", "hover", "pressed", "fill", "grabber_area"];
    static void Retint(Node n, Dictionary<uint, Color> swap, HashSet<StyleBoxFlat> done)
    {
        if (n is Control c)
        {
            foreach (var ink in Inks) if (c.HasThemeColorOverride(ink) && c.GetThemeColor(ink) is var had && swap.TryGetValue(Key(had), out var now)) c.AddThemeColorOverride(ink, now with { A = had.A });
            foreach (var name in Boxes) if (c.HasThemeStyleboxOverride(name) && c.GetThemeStylebox(name) is StyleBoxFlat b && done.Add(b)) { if (swap.TryGetValue(Key(b.BgColor), out var fill)) b.BgColor = fill with { A = b.BgColor.A }; if (swap.TryGetValue(Key(b.BorderColor), out var edge)) b.BorderColor = edge with { A = b.BorderColor.A }; }
            if (c is ColorRect r && swap.TryGetValue(Key(r.Color), out var plain)) r.Color = plain with { A = r.Color.A };
        }
        for (int i = 0, k = n.GetChildCount(); i < k; i++) Retint(n.GetChild(i), swap, done);
    }
}

public static partial class Models
{
    /// <summary>New paint for both sides. Miniatures built from now on wear it; a table repaints its own.</summary>
    public static void Repaint()
    {
        static Kitbag Dip(Kitbag k, SidePaint p) => k with { Team = k.Team with { C = C(p.Team) }, Cloth = k.Cloth with { C = C(p.Cloth) }, Light = k.Light with { C = C(p.Lamp) }, Rim = k.Rim with { C = C(p.Rim) } };
        Ours = Dip(Ours, Colours.Now.Ours); Foe = Dip(Foe, Colours.Now.Foes); Kits.Clear(); Helms.Clear();
    }
}

public partial class BattleView
{
    /// <summary>The sides changed colour: everyone on the table gets the new paint where he stands.</summary>
    public void Repaint()
    {
        foreach (var v in _views.Values)
        {
            var was = v.M; var m = v.M = Models.Build(v.F.Kind, v.F.Team, v.F.Radius); AddChild(m.Root); m.Root.Transform = was.Root.Transform; m.Root.Visible = was.Root.Visible; m.Body.Transform = was.Body.Transform; m.Arm.Transform = was.Arm.Transform; m.Arm.Visible = was.Arm.Visible; if (m.Load is { } load && was.Load is { } had) load.Visible = had.Visible;
            v.Shown = 0; v.Marked = false; was.Root.QueueFree(); if (v.Lead is { } c) c.Horn = Models.Promote(m, v.F.Kind, v.F.Team, v.F.Flag);
        }
    }
}
