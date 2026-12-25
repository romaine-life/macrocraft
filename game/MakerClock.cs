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
        DrawStyleBox(Skin.Plate(0), new(Vector2.Zero, Size)); _drawn.Clear(); var all = Late.ToList(); float At(int i) => D.Now.Squads[i].At; bool Lit(int i) => D.Chosen(i) || i == _over; DrawLine(new(Side, Line), new(Size.X - Side, Line), Ui.Line.Lightened(.12f), 2);
        // Each picture as near to its time as the others leave room for, and none beyond either end.
        int many = all.Count; var left = new float[many]; float gap = MathF.Min(Pic + 3, (Size.X - 12 - Pic) / Math.Max(1, many - 1));
        for (int k = 0; k < many; k++) { var with = all.Where(n => At(n) == At(all[k])).ToList(); left[k] = MathF.Max(X(At(all[k])) + (with.IndexOf(all[k]) - (with.Count - 1) / 2f) * gap - Pic / 2, k == 0 ? 6 : left[k - 1] + gap); }
        for (int k = many - 1; k >= 0; k--) left[k] = MathF.Min(left[k], k == many - 1 ? Size.X - 6 - Pic : left[k + 1] - gap);
        for (int k = 0; k < many; k++)
        {
            int i = all[k]; var q = D.Now.Squads[i]; float at = X(q.At); var r = new Rect2(left[k], 5, Pic, Pic); var c = q.Team == 0 ? Ui.Mine : Ui.Theirs;
            DrawLine(new(r.GetCenter().X, r.End.Y), new(at, Line), c with { A = .8f }, 1.5f, true); DrawRect(r, Lit(i) ? Ui.Hover : Ui.Inset); DrawTextureRect(UnitPicture.Of(q.Kind, q.Team), r.Grow(-1), false); DrawRect(new(r.Position.X, r.End.Y - 3, Pic, 3), c); if (D.Chosen(i)) DrawRect(r, Ui.Accent, false, 2); _drawn.Add((i, r));
        }
        // The times below. Two never run into each other: whoever is picked comes first, then the waves in their order, then the marks of the clock.
        var taken = new List<(float From, float To)>(); foreach (int i in all.OrderByDescending(Lit)) { var c = At(i) > End ? Ui.Bad : D.Now.Squads[i].Team == 0 ? Ui.Mine : Ui.Theirs; DrawCircle(new(X(At(i)), Line), 4, c, true, -1, true); Write(At(i) == 0 ? "Start" : Hud.Clock(At(i)), X(At(i)), At(i) > End ? c : c.Lightened(.4f), 6); }
        float step = new float[] { 5, 10, 15, 30, 60, 120, 300 }.First(s => s / End * (Size.X - Side * 2) > 74 || s == 300); for (float t = 0; t <= End + .01f; t += step) Mark(t); if (End % step != 0) Mark(End);
        void Mark(float t) { float x = X(t); if (t < End && t > End - step * .6f && End % step != 0) return; if (all.All(i => At(i) != t)) DrawLine(new(x, Line - 4), new(x, Line + 4), Ui.Line.Lightened(.2f), 2); Write(t == 0 ? "Start" : Hud.Clock(t), x, new("8b979f"), 12); }
        void Write(string s, float x, Color c, float room) { float w = MenuParts.Width(Font, s, 17), from = Math.Clamp(x - w / 2, 6, Size.X - w - 6); if (taken.Any(t => from < t.To + room && from + w > t.From - room)) return; taken.Add((from, from + w)); DrawString(Font, new(from, Size.Y - 8), s, HorizontalAlignment.Left, -1, 17, c); }
        if (many == 0) { const string how = "Everybody is there from the start. Pick a squad, then drag it along here to make it come later."; float w = MenuParts.Width(Font, how, 17); if (w < Size.X - 20) DrawString(Font, new((Size.X - w) / 2, 28), how, HorizontalAlignment.Left, -1, 17, new("b4c0c9")); }
    }
    int Under(Vector2 p) { for (int i = _drawn.Count - 1; i >= 0; i--) if (_drawn[i].At.Grow(3).HasPoint(p)) return _drawn[i].Squad; return -1; }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m)
        {
            if (m.ButtonMask == 0) _held = -1; if (_held < 0) { int o = Under(m.Position); if (o != _over) { _over = o; MouseDefaultCursorShape = o < 0 ? CursorShape.Arrow : CursorShape.Hsize; TooltipText = o < 0 || o >= D.Now.Squads.Count ? "" : "Drag it to the moment they should come"; QueueRedraw(); } return; }
            if (!_moved && m.Position.DistanceTo(_down) < 5) return; _moved = true; float t = MathF.Round(Math.Clamp(Time(m.Position.X - _grab), 0, End)); float by = t - D.Now.Squads[_held].At; if (by == 0) return; D.Mark("when" + _held); foreach (int n in D.Chosen(_held) ? D.All.ToList() : [_held]) { var q = D.Now.Squads[n]; D.Now.Squads[n] = q with { At = MathF.Max(0, q.At + by) }; } _m.Moved(); QueueRedraw(); AcceptEvent();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            GetViewport().GuiReleaseFocus(); if (!b.Pressed) { if (_held >= 0 && _moved) Sfx.Play("click", .5f); _held = -1; AcceptEvent(); return; }
            int i = Under(b.Position); if (i < 0) return; _held = i; _moved = false; _down = b.Position; _grab = b.Position.X - X(D.Now.Squads[i].At); Sfx.Play("click", .5f); if (!D.Chosen(i)) _m.Pick(new(What.Squad, i)); AcceptEvent();
        }
    }
}
