using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The length of the fight as a line along the bottom. Whoever comes later stands on it at their time, and can be dragged along it like everything else.</summary>
public partial class MakerClock : Control
{
    public const float Tall = 76; const float Pic = 38, Side = 52, Line = 48; readonly MakerScreen _m; readonly List<(int Squad, Rect2 At)> _drawn = new(); int _held = -1, _over = -1; float _grab; bool _moved; Vector2 _down;
    static Font Font => ThemeDB.FallbackFont; static Desk D => MakerScreen.D; static float End => MathF.Max(1, D.Now.SurviveFor > 0 ? D.Now.SurviveFor : D.Now.TimeLimit);
    public bool Busy => _held >= 0; public MakerClock(MakerScreen m) { _m = m; MouseFilter = MouseFilterEnum.Stop; TextureFilter = TextureFilterEnum.LinearWithMipmaps; MouseExited += () => { _over = -1; QueueRedraw(); }; }
    float X(float t) => Side + (Size.X - Side * 2) * Math.Clamp(t / End, 0, 1); float Time(float x) => (x - Side) / (Size.X - Side * 2) * End;
    /// <summary>Everybody who comes later, and whoever is picked, so that they can be moved off the start.</summary>
    static IEnumerable<int> Late => Enumerable.Range(0, D.Now.Squads.Count).Where(i => D.Now.Squads[i].At > 0 || D.Chosen(i)).OrderBy(i => D.Now.Squads[i].At).ThenBy(i => i);

    public override void _Draw()
    {
        DrawStyleBox(Skin.Plate(0), new(Vector2.Zero, Size)); _drawn.Clear(); var all = Late.ToList(); var dim = new Color("8b979f"); DrawLine(new(Side, Line), new(Size.X - Side, Line), Ui.Line.Lightened(.12f), 2);
        // Marks as close together as there is room for their times.
        float step = new float[] { 5, 10, 15, 30, 60, 120, 300 }.First(s => s / End * (Size.X - Side * 2) > 74 || s == 300); var said = all.Select(i => X(D.Now.Squads[i].At)).ToList();
        for (float t = 0; t <= End + .01f; t += step) Mark(t, t == 0 ? "Start" : Hud.Clock(t)); if (End % step != 0) Mark(End, Hud.Clock(End));
        void Mark(float t, string s) { float x = X(t); if (t < End && t > End - step * .6f && End % step != 0) return; DrawLine(new(x, Line - 4), new(x, Line + 4), Ui.Line.Lightened(.2f), 2); if (said.All(a => MathF.Abs(a - x) > 44)) Write(s, x, dim); }
        // One wave after the other, each picture as near to its time as the one before leaves room for.
        float free = 0; foreach (int i in all)
        {
            var q = D.Now.Squads[i]; float at = X(q.At); int with = all.Count(n => D.Now.Squads[n].At == q.At), no = all.Where(n => D.Now.Squads[n].At == q.At).ToList().IndexOf(i); float x = MathF.Max(free, at + (no - (with - 1) / 2f) * (Pic + 3) - Pic / 2); free = x + Pic + 3; var r = new Rect2(x, 5, Pic, Pic); var c = q.Team == 0 ? Ui.Mine : Ui.Theirs; bool lit = D.Chosen(i);
            DrawLine(new(r.GetCenter().X, r.End.Y), new(at, Line), c with { A = .8f }, 1.5f, true); DrawRect(r, lit || i == _over ? Ui.Hover : Ui.Inset); DrawTextureRect(UnitPicture.Of(q.Kind, q.Team), r.Grow(-1), false); DrawRect(new(r.Position.X, r.End.Y - 3, Pic, 3), c); if (lit) DrawRect(r, Ui.Accent, false, 2); _drawn.Add((i, r)); if (no == 0) { DrawCircle(new(at, Line), 4, q.At > End ? Ui.Bad : c, true, -1, true); Write(q.At == 0 ? "Start" : Hud.Clock(q.At), at, q.At > End ? Ui.Bad : c.Lightened(.4f)); }
        }
        if (all.Count == 0) { const string how = "Everybody is there from the start. Pick a squad, then drag it along here to make it come later."; float w = MenuParts.Width(Font, how, 17); if (w < Size.X - 20) DrawString(Font, new((Size.X - w) / 2, 28), how, HorizontalAlignment.Left, -1, 17, new("b4c0c9")); }
        void Write(string s, float x, Color c) { float w = MenuParts.Width(Font, s, 16); DrawString(Font, new(Math.Clamp(x - w / 2, 6, Size.X - w - 6), Size.Y - 8), s, HorizontalAlignment.Left, -1, 16, c); }
    }
    int Under(Vector2 p) { for (int i = _drawn.Count - 1; i >= 0; i--) if (_drawn[i].At.Grow(3).HasPoint(p)) return _drawn[i].Squad; return -1; }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m)
        {
            if (_held < 0) { int o = Under(m.Position); if (o != _over) { _over = o; MouseDefaultCursorShape = o < 0 ? CursorShape.Arrow : CursorShape.Hsize; TooltipText = o < 0 || o >= D.Now.Squads.Count ? "" : "Drag it to the moment they should come"; QueueRedraw(); } return; }
            if (!_moved && m.Position.DistanceTo(_down) < 5) return; _moved = true; float t = MathF.Round(Math.Clamp(Time(m.Position.X - _grab), 0, End)); float by = t - D.Now.Squads[_held].At; if (by == 0) return; D.Mark("when" + _held); foreach (int n in D.Chosen(_held) ? D.All.ToList() : [_held]) { var q = D.Now.Squads[n]; D.Now.Squads[n] = q with { At = MathF.Max(0, q.At + by) }; } _m.Moved(); QueueRedraw(); AcceptEvent();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            GetViewport().GuiReleaseFocus(); if (!b.Pressed) { if (_held >= 0 && _moved) Sfx.Play("click", .5f); _held = -1; AcceptEvent(); return; }
            int i = Under(b.Position); if (i < 0) return; _held = i; _moved = false; _down = b.Position; _grab = b.Position.X - X(D.Now.Squads[i].At); Sfx.Play("click", .5f); if (!D.Chosen(i)) _m.Pick(new(What.Squad, i)); AcceptEvent();
        }
    }
}
