using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The marks of mastery on screen: a mouse pointer for By hand, two short rules for Lean, a key for Quick keys, a cog for Hands off, a shield for Clean and two arrowheads for Swift. Bright once earned, dark until then, and never amber: they wait, they do not ask.</summary>
public static class MarkArt
{
    public static readonly Color Lit = new("dfe7ec"), Unlit = new("4d5a65"), Slot = new("0a0e12");

    /// <param name="r">Half the height of the sign.</param>
    public static void Paint(CanvasItem c, Mark m, Vector2 o, float r, Color k)
    {
        void F(params Vector2[] p) => c.DrawColoredPolygon(p.Select(q => o + q * r).ToArray(), k); void E(params Vector2[] p) { var q = p.Append(p[0]).Select(x => o + x * r).ToArray(); c.DrawPolyline(q, k, MathF.Max(1, r * .12f), true); }
        switch (m)
        {
            // A polygon has hard edges, so each gets a thin smooth line round it.
            case Mark.ByHand: { F(new(-.55f, -1), new(-.55f, .62f), new(.68f, .2f)); F(new(-.2f, .3f), new(.1f, .98f), new(.4f, .84f), new(.12f, .16f)); E(new(-.55f, -1), new(-.55f, .62f), new(-.2f, .3f), new(.1f, .98f), new(.4f, .84f), new(.12f, .22f), new(.68f, .2f)); break; }
            case Mark.Lean: foreach (float y in new[] { -.45f, .45f }) { c.DrawRect(new(o + new Vector2(-.95f, y - .24f) * r, new Vector2(.48f, .48f) * r), k); c.DrawRect(new(o + new Vector2(-.2f, y - .24f) * r, new Vector2(1.15f, .48f) * r), k); } break;
            case Mark.QuickKeys: { float a = .88f, t = .26f; foreach (var x in new Rect2[] { new(-a, -a, 2 * a, t), new(-a, a - t, 2 * a, t), new(-a, -a + t, t, 2 * (a - t)), new(a - t, -a + t, t, 2 * (a - t)), new(-.34f, -.42f, .68f, .68f) }) c.DrawRect(new(o + x.Position * r, x.Size * r), k); break; }
            case Mark.HandsOff: c.DrawArc(o, r * .55f, 0, MathF.Tau, 28, k, r * .34f, true); for (int i = 0; i < 8; i++) { var d = Vector2.Right.Rotated(i * MathF.Tau / 8); c.DrawLine(o + d * r * .66f, o + d * r * 1.02f, k, r * .32f, true); } break;
            case Mark.Clean: { Vector2[] p = [new(0, -1), new(.82f, -.74f), new(.82f, .05f), new(.52f, .58f), new(0, 1), new(-.52f, .58f), new(-.82f, .05f), new(-.82f, -.74f)]; F(p); E(p); break; }
            default: foreach (float x in new[] { -.95f, 0 }) { F(new(x, -.85f), new(x + .36f, -.85f), new(x + .95f, 0), new(x + .59f, 0)); F(new(x + .59f, 0), new(x + .95f, 0), new(x + .36f, .85f), new(x, .85f)); E(new(x, -.85f), new(x + .36f, -.85f), new(x + .95f, 0), new(x + .36f, .85f), new(x, .85f), new(x + .59f, 0)); } break;
        }
    }

    /// <summary>The marks earned in a fight, small, in the lower right corner of its picture on the menu. Those that are missing are not shown here: a wall of empty places would only nag.</summary>
    public static void Earned(CanvasItem c, Scenario s, Rect2 picture)
    {
        var got = Mastery.Of(s).Where(g => Profile.Has(s, g.Mark)).ToList(); if (got.Count == 0) return; const float each = 20, high = 20; var r = new Rect2(picture.End.X - got.Count * each - 4, picture.End.Y - high, got.Count * each + 4, high); c.DrawRect(r, Slot with { A = .82f });
        for (int i = 0; i < got.Count; i++) Paint(c, got[i].Mark, new(r.Position.X + 2 + each * (i + .5f), r.GetCenter().Y), 6, Lit);
    }

    /// <summary>17, or a little less where a line would run into the edge.</summary>
    public static int Fit(Font f, string s, float wide) { int size = 17; while (size > 14 && MenuParts.Width(f, s, size) > wide) size--; return size; }

    /// <summary>"9 of 34 marks", or nothing before there are any to earn.</summary>
    public static string Count(IReadOnlyList<Scenario> fights) { var (got, of) = Profile.MarkCount(fights); return of == 0 ? "" : $"{got} of {of} marks"; }
}

/// <summary>
/// One row beside a won fight, in the same two columns as the facts above it: "Win again", and the next mark that is not earned yet. Never the whole list: one more thing to try is an invitation, and three are chores.
/// Once all of them are earned it says "Won again" and names them, with a tick.
/// </summary>
public partial class MasteryRow : HBoxContainer
{
    public const string What = "Marks: other ways to win a fight, each for another skill.";
    /// <summary>Marks are for going back, so nothing is said of them before the first win.</summary>
    public static bool Any(Scenario s) => Profile.I.Won.Contains(s.Id) && Mastery.Of(s).Count > 0;
    static List<MarkGoal> Left(Scenario s) => Mastery.Of(s).Where(g => !Profile.Has(s, g.Mark)).ToList();
    /// <summary>What to say while the mouse rests on it. A mark can be earned in any order, so the others are named here.</summary>
    public static string About(Scenario s) { var more = Left(s).Skip(1).Select(g => Mastery.Name(g.Mark)).ToList(); return What + (more.Count == 0 ? " Once earned, they stay yours." : $" This fight also has {string.Join(" and ", more)}."); }
    public MasteryRow(Scenario s)
    {
        MouseFilter = MouseFilterEnum.Pass; AddThemeConstantOverride("separation", 0); var left = Left(s); bool done = left.Count == 0; var l = Ui.Label(done ? "Won again" : "Win again", 17, MenuParts.Shut); l.CustomMinimumSize = new(92, 0); l.SizeFlagsVertical = SizeFlags.ShrinkBegin; AddChild(l);
        AddChild(Sign(c => { if (done) IconBtn.Paint(c, Glyph.Tick, new(8, 12), 5.5f, Ui.Good); else MarkArt.Paint(c, left[0].Mark, new(7, 13), 6.5f, MenuParts.Shut); })); var t = Ui.Label(done ? string.Join(", ", Mastery.Of(s).Select(g => Mastery.Name(g.Mark))) : $"{Mastery.Name(left[0].Mark)}. {Mastery.Asks(left[0], s)}.", 17, null, true).Fill(); t.AddThemeConstantOverride("line_spacing", 0); AddChild(t);
    }
    static Control Sign(Action<Control> paint) { var c = new Control { CustomMinimumSize = new(21, 23), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore }; c.Draw += () => paint(c); return c; }
}

/// <summary>
/// On the card after a win: the marks this very win has earned, each dropping into its line. If it earned none and the fight had been won before, the one that was closest says what was missing.
/// A first win that earns none says nothing of marks, and a loss never does.
/// </summary>
public partial class MarkCard : Control
{
    const float High = 34, First = .55f, Each = .32f, Fall = .16f; readonly BattleScreen _b; readonly List<MarkGoal> _all; readonly bool _new; float _t; int _landed;
    MarkCard(BattleScreen b, List<MarkGoal> all) { _b = b; _all = all; _new = b.NewMarks.Count > 0; CustomMinimumSize = new(0, all.Count * (High + 4) - 4); MouseFilter = MouseFilterEnum.Pass; TooltipText = MasteryRow.What + " Once earned, they stay yours."; }
    /// <summary>The lines for this win, or null when there is nothing to say.</summary>
    public static MarkCard? Of(BattleScreen b)
    {
        var all = b.NewMarks.Count > 0 ? b.Marks.Where(g => b.NewMarks.Contains(g.Mark)).ToList() : !b.FirstWin && b.NoMarks == null && b.NearestMark is { } near ? [near] : []; return all.Count == 0 ? null : new(b, all);
    }
    float Down(int i) => _new ? Math.Clamp((_t - First - i * Each) / Fall, 0, 1) : 1;
    public override void _Process(double d) { if (!_new || !IsVisibleInTree() || _t > 9) return; _t += (float)d; while (_landed < _all.Count && Down(_landed) >= 1) { _landed++; Sfx.Play("package", .55f); } QueueRedraw(); }
    public override void _Draw()
    {
        var f = ThemeDB.FallbackFont; for (int i = 0; i < _all.Count; i++)
        {
            var g = _all[i]; float k = Down(i), since = _t - First - i * Each - Fall, flash = _new && k >= 1 ? MathF.Exp(-since * 3.5f) : 0; bool on = _new && k >= 1; var r = new Rect2(0, i * (High + 4), Size.X, High); var at = new Vector2(20, r.GetCenter().Y);
            DrawRect(r, (on ? new Color("2a3843") : Ui.Inset).Lerp(Colors.White, flash * .35f)); if (on) DrawRect(r, new Color("8fa3b1"), false); if (!on) MarkArt.Paint(this, g.Mark, at, 9, MarkArt.Unlit.Lightened(_new ? 0 : .12f)); if (_new && k > 0) MarkArt.Paint(this, g.Mark, at, 9 * (1 + 1.6f * (1 - k) * (1 - k)), MarkArt.Lit with { A = k });
            float y = r.Position.Y + 23, text = 52 + MenuParts.Width(f, Mastery.Name(g.Mark), 18); string says = _new ? Mastery.Asks(g, _b.Sc) : Mastery.Missing(g, _b.Deeds); DrawString(f, new(42, y), Mastery.Name(g.Mark), HorizontalAlignment.Left, -1, 18, on ? Colors.White : Ui.Text); float right = Size.X - 12; if (on) { right -= MenuParts.Width(f, "earned", 16); DrawString(f, new(right, y), "earned", HorizontalAlignment.Left, -1, 16, Ui.Good); right -= 10; } DrawString(f, new(text, y), says, HorizontalAlignment.Left, -1, MarkArt.Fit(f, says, right - text), _new ? Ui.Dim : MenuParts.Shut);
        }
    }
}
