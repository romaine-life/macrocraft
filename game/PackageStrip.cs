using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Under the timeline of a replay: which package every squad was on, in the colour of its key. So every key press shows as a change of colour.
/// A click on one goes to just before it, and the one that won the fight is marked.
/// </summary>
public partial class PackageStrip : Drawn
{
    const float Gap = 3; readonly List<(int Tag, List<PackageRuns.Run> Runs)> _rows = new(); Frame? _for; public PackageStrip(BattleScreen b) : base(b) { TooltipText = " "; MouseDefaultCursorShape = CursorShape.PointingHand; }
    /// <summary>With one squad there is room for the names. The rest is thin, because the balance of strength above it matters more.</summary>
    float Tall => _rows.Count switch { 1 => 20, 2 => 11, 3 or 4 => 8, _ => 5 }; bool Names => _rows.Count == 1;
    float X(int i) => i / (float)Math.Max(1, B.Rec.Frames.Count - 1) * Size.X; int At_(float x) => (int)(Math.Clamp(x / Math.Max(1, Size.X), 0, 1) * (B.Rec.Frames.Count - 1));

    public override void _Process(double d)
    {
        // Two fights can be equally long, so it goes by the picture they end in.
        base._Process(d); var fr = B.Rec.Frames; if (!B.Replaying || ReferenceEquals(_for, fr[^1])) return; _for = fr[^1]; _rows.Clear();
        foreach (int tag in fr.SelectMany(f => f.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Tag)).Distinct().OrderBy(t => Story.Place(B.Rec, t)))
        {
            // Keys pressed after the last blow changed nothing, so the last package stays until the picture ends.
            var runs = PackageRuns.Of(B.Rec, u => u.Tag == tag && u.Kind.IsSoldier(), B.EndTick + 1); if (runs.Count > 0 && runs[^1].To > B.EndTick) runs[^1] = runs[^1] with { To = fr.Count }; _rows.Add((tag, runs));
        }
        CustomMinimumSize = new(0, _rows.Count * (Tall + Gap) - Gap);
    }

    /// <summary>What is under the mouse: a run of one package, or the one that starts right beside it.</summary>
    (int Tag, PackageRuns.Run Run, bool First)? Hit(Vector2 p)
    {
        int row = (int)(p.Y / (Tall + Gap)); if (row < 0 || row >= _rows.Count) return null; var (tag, runs) = _rows[row]; int i = runs.FindIndex(r => Math.Abs(X(r.From) - p.X) < 5 && r.From > 0); if (i < 0) i = runs.FindIndex(r => p.X >= X(r.From) && p.X < X(r.To)); return i < 0 ? null : (tag, runs[i], i == 0);
    }
    bool Won(int tag, PackageRuns.Run r) => B.Winning?.Found?.Named.Any(c => Math.Abs(c.Tick - r.From) <= 2 && c.Units.Any(id => B.World.GetAny(id)?.Tag == tag)) == true;

    public override string _GetTooltip(Vector2 at) => Hit(at) is not { } h ? "" : $"{(_rows.Count == 1 ? "" : $"{Story.Called(B.Rec, h.Tag)}: ")}{h.Run.Name}, {Hud.Clock(h.Run.From * World.Dt)} to {Hud.Clock(Math.Min(h.Run.To, B.EndTick) * World.Dt)}{(Won(h.Tag, h.Run) ? ". This won it" : "")}{(h.First ? "" : ". Click to watch the change")}";
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) At = m.Position; if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b) return; AcceptEvent(); bool play = !B.Paused;
        B.Seek(Hit(b.Position) is { First: false } h ? Math.Max(0, h.Run.From - 3 * World.Rate) : At_(b.Position.X)); B.Paused = !play; Sfx.Play("click", .5f);
    }

    public override void _Draw()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var (tag, runs) = _rows[i]; float y = i * (Tall + Gap); DrawRect(new(0, y, Size.X, Tall), Ui.Inset); int over = At.X >= 0 && Hit(At) is { } h && h.Tag == tag ? runs.IndexOf(h.Run) : -1;
            for (int n = 0; n < runs.Count; n++)
            {
                var r = runs[n]; float a = X(r.From), b = Math.Max(a + 2, X(r.To)); var c = B.Tint(r.Package).Darkened(over == n ? .1f : .32f); DrawRect(new(a, y, b - a, Tall), c); if (n > 0) DrawRect(new(a - 1, y, 2, Tall), Ui.Ink);
                if (!Names) continue; bool won = Won(tag, r); string name = won && B.Winning!.Found!.Named.Count == 1 ? $"{r.Name} won it" : r.Name; float left = won ? 14 : 6; if (b - a > Wide(name, Grid.Small) + left + 6) Text(new(a + left, y + 15.5f), name, Grid.Small, Ui.Ink);
            }
        }
        // On top of everything, so that a short run can carry its mark too.
        for (int i = 0; i < _rows.Count; i++) foreach (var r in _rows[i].Runs) if (Won(_rows[i].Tag, r)) { float y = i * (Tall + Gap), a = X(r.From), b = Math.Max(a + 4, X(r.To)); DrawRect(new(a, y + .5f, b - a, Tall - 1), Ui.Accent, false, 1.5f); float m = y + Tall / 2, k = Tall / 2 + 1; DrawColoredPolygon([new(a - k, m), new(a, m - k), new(a + k, m), new(a, m + k)], Ui.Accent); }
        float at = X(B.ReplayAt); DrawRect(new(at - 1.5f, 0, 3, Size.Y), Colors.White); if (At.X >= 0) DrawLine(new(At.X, 0), new(At.X, Size.Y), new(1, 1, 1, .4f), 1);
    }
}
