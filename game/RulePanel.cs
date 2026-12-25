using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The rules the selected units are following right now. Only the part in force is listed, and the bar behind each rule
/// is the share of the units on it, so a squad's behaviour can be read without picking out one unit.
/// </summary>
public partial class RulePanel : Drawn
{
    const float Row = 27, Tall = 44; readonly Dictionary<(Part, int), float> _share = new(); Package? _was; Part _part;
    public RulePanel(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); OffsetRight = -Grid.Edge; OffsetLeft = -Grid.Edge - Grid.CardWide; OffsetBottom = -Grid.Edge - Grid.Tall - Grid.Gap; OffsetTop = OffsetBottom - 60; MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    public void Tick(float dt)
    {
        var us = B.Now.Units.Where(u => B.Sel.Contains(u.Id) && u.Package != null && !u.Kind.IsBuilding() && (B.Kind == null || u.Kind == B.Kind) && (u.Team == 0 || B.Replaying)).ToList(); Visible = B.Started && us.Count > 0 && (!B.Over || B.Replaying) && !WhyPanel.Showing; if (!Visible) return;
        var top = us.GroupBy(u => u.Package!, ReferenceEqualityComparer.Instance).MaxBy(g => g.Count())!.ToList(); var p = top[0].Package!; if (!ReferenceEquals(p, _was)) { _was = p; _share.Clear(); _part = Part.Attack; }
        // Show the part most of them are in. When nobody is following a rule, go by what they were told.
        int atk = top.Count(u => u.Rule >= 0 ? u.Part == Part.Attack : u.Order is OrderKind.Attack or OrderKind.AttackUnit), left = top.Count(u => u.Rule >= 0 ? u.Part == Part.LeftAlone : u.Order == OrderKind.Idle); if (atk > left) _part = Part.Attack; else if (left > atk) _part = Part.LeftAlone; if (p[_part].Count == 0) _part = _part == Part.Attack ? Part.LeftAlone : Part.Attack;
        _title = p.Name; _tint = B.Tint(p); _others = us.Count - top.Count;
        _state = top.Count(u => u.Order == OrderKind.Move) * 2 > top.Count ? "moving, so only reflexes count" : top.Count(u => u.Order == OrderKind.Hold) * 2 > top.Count ? "holding, so only reflexes count" : _part == Part.Attack ? "attacking" : top.All(u => u.Rule < 0) ? "left alone, nothing near" : "left alone";
        _rows.Clear(); foreach (var part in new[] { Part.Reflexes, _part }) for (int i = 0; i < p[part].Count; i++)
        {
            var r = p[part][i]; if (!r.On) continue; int n = top.Count(u => u.Part == part && u.Rule >= 0 && (r.IsAim ? u.Aim == i : u.Rule == i)); float now = n / (float)top.Count, was = _share.GetValueOrDefault((part, i));
            // Rules can change thirty times a second. Smoothed, a flicker becomes a proportion.
            _share[(part, i)] = was + (now - was) * (1 - MathF.Exp(-Math.Max(dt, .001f) * (top.Count == 1 ? 14 : 7))); _rows.Add((RuleText.Describe(r), _share[(part, i)], part == Part.Reflexes));
        }
        OffsetTop = OffsetBottom - 40 - _rows.Sum(r => High(r.Text, r.Reflex)) - 6;
    }
    static float Room(bool reflex) => Grid.CardWide - 70 - (reflex ? Wide("Reflex", 13) + 8 : 0); static float High(string s, bool reflex) => Wide(s, 16) > Room(reflex) ? Tall : Row;
    string _title = "", _state = ""; Color _tint; int _others; readonly List<(string Text, float Share, bool Reflex)> _rows = new();

    public override void _Draw()
    {
        Back(new(Vector2.Zero, Size)); DrawRect(new(0, 0, 3, Size.Y), _tint); float w = Text(new(14, 26), _title, 19, _tint); Text(new(26 + w, 26), _state, 15, Ui.Dim); if (_others > 0) Text(new(Size.X - 12, 26), $"{_others} more on other packages", 14, Ui.Dim, -1, HorizontalAlignment.Right);
        float y = 38; foreach (var (text, share, reflex) in _rows)
        {
            float high = High(text, reflex), room = Room(reflex); var ink = Ui.Dim.Lerp(Colors.White, Math.Min(1, share * 1.6f));
            if (share > .02f) DrawRect(new(3, y, (Size.X - 4) * share, high - 3), _tint with { A = .10f + .16f * share }); float x = 14; if (reflex) x += Text(new(x, y + 17), "Reflex", 13, Ui.Accent) + 8;
            if (high == Row) Text(new(x, y + 18), text, 16, ink, room); else { var two = Lines(text, 15, room); Text(new(x, y + 17), two[0], 15, ink, room); if (two.Count > 1) Text(new(x, y + 35), string.Join(" ", two.Skip(1)), 15, ink, room); }
            if (share > .06f) Text(new(Size.X - 12, y + high / 2 + 4), $"{MathF.Round(share * 20) * 5:0}%", 14, Ui.Dim, -1, HorizontalAlignment.Right); y += high;
        }
    }
}
