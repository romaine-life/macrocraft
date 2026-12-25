using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The rules the selected units are following right now. Only the part in force is listed, and the bar behind each rule
/// is the share of the units on it, so a squad's behaviour can be read without picking out one unit.
/// </summary>
public partial class RulePanel : Drawn
{
    const float Row = 30, Tall = 50; readonly Dictionary<(Part, int), float> _share = new(); Package? _was; Part _part;
    public RulePanel(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); OffsetRight = -Grid.Edge; OffsetLeft = -Grid.Edge - Grid.CardWide; OffsetBottom = -Grid.Edge - Grid.Tall - Grid.Gap; OffsetTop = OffsetBottom - 60; MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    public void Tick(float dt, TipPanel tip)
    {
        B.SpotRulers.Clear(); if (tip.Reading is { } read) Ruler(read, Enum.GetValues<Part>().SelectMany(x => read[x]).Where(r => r.On));
        var us = _us; us.Clear(); if (B.Started && (!B.Over || B.Replaying) && !WhyPanel.Showing && !tip.Visible) foreach (var u in B.Now.Units) if (u.Package != null && B.Sel.Contains(u.Id) && !u.Kind.IsBuilding() && (B.Kind == null || u.Kind == B.Kind) && (u.Team == 0 || B.Replaying)) us.Add(u); Visible = us.Count > 0; if (!Visible) return;
        var p = Most(us); var top = _top; top.Clear(); foreach (var u in us) if (ReferenceEquals(u.Package, p)) top.Add(u); if (!ReferenceEquals(p, _was)) { _was = p; _share.Clear(); _part = Part.Attack; }
        // Show the part most of them are in. When nobody is following a rule, go by what they were told.
        int atk = top.Count(u => u.Rule >= 0 ? u.Part == Part.Attack : u.Order is OrderKind.Attack or OrderKind.AttackUnit), left = top.Count(u => u.Rule >= 0 ? u.Part == Part.LeftAlone : u.Order == OrderKind.Idle); if (atk > left) _part = Part.Attack; else if (left > atk) _part = Part.LeftAlone; if (p[_part].Count == 0) _part = _part == Part.Attack ? Part.LeftAlone : Part.Attack;
        _title = p.Name; _tint = B.Tint(p); _others = us.Count - top.Count; bool close = Words.Close(top[0].Kind, B.World.T); _reach = close || B.World.T[top[0].Kind].Damage <= 0 ? 0 : B.World.T[top[0].Kind].Range;
        bool off = AbilityBar.Off(top), moving = top.Count(u => u.Order == OrderKind.Move) * 2 > top.Count, holding = top.Count(u => u.Order == OrderKind.Hold) * 2 > top.Count; _count = off ? Counting.None : moving || holding ? Counting.Reflexes : Counting.All;
        _state = off ? "switched off by a jammer" : moving ? "moving, so only reflexes count" : holding ? "holding, so only reflexes count" : top.Count(u => u.Order == OrderKind.Ability) * 2 > top.Count ? "staying with the friend you chose" : _part == Part.Attack ? "attacking" : top.All(u => u.Rule < 0) ? "left alone, nothing near" : "left alone";
        _rows.Clear(); foreach (var part in new[] { Part.Reflexes, _part }) for (int i = 0; i < p[part].Count; i++)
        {
            var r = p[part][i]; if (!r.On) continue; int n = top.Count(u => u.Part == part && u.Rule >= 0 && (r.IsAim ? u.Aim == i : u.Rule == i)); float now = n / (float)top.Count, was = _share.GetValueOrDefault((part, i));
            // Rules can change thirty times a second. Smoothed, a flicker becomes a proportion.
            _share[(part, i)] = was + (now - was) * (1 - MathF.Exp(-Math.Max(dt, .001f) * (top.Count == 1 ? 14 : 7))); _rows.Add((Words.For(RuleText.Describe(p[part], i), close), _share[(part, i)], part == Part.Reflexes, r, r.For <= 0 || n == 0 ? 0 : top.Where(u => u.Part == part && u.Rule == i).Max(u => u.Kept)));
        }
        // The mouse over a rule with a distance in it draws that distance on the ground. Clicks still go through to the battle.
        _over = -1; var m = B.Mouse - GlobalPosition; if (m.X >= 0 && m.X < Size.X) { float y = 40; for (int i = 0; i < _rows.Count; i++) { float h = High(_rows[i].Text, _rows[i].Reflex); if (m.Y >= y && m.Y < y + h) _over = i; y += h; } } if (_over >= 0) Ruler(p, [_rows[_over].R]);
        OffsetTop = OffsetBottom - 42 - _rows.Sum(r => High(r.Text, r.Reflex)) - 6;
    }
    // Counted by hand into kept lists: a unit's record is big, and grouping them would copy every one of them on every frame.
    readonly List<UnitFrame> _us = new(), _top = new(); readonly List<(Package P, int N)> _runs = new();
    Package Most(List<UnitFrame> us)
    {
        _runs.Clear(); foreach (var u in us) { int i = 0; while (i < _runs.Count && !ReferenceEquals(_runs[i].P, u.Package)) i++; if (i == _runs.Count) _runs.Add((u.Package!, 1)); else _runs[i] = (u.Package!, _runs[i].N + 1); }
        var most = _runs[0]; foreach (var r in _runs) if (r.N > most.N) most = r; return most.P;
    }
    void Ruler(Package p, IEnumerable<Rule> rules) { foreach (float d in rules.SelectMany(Words.SpotDistances).Distinct()) B.SpotRulers.Add((d, B.Tint(p))); foreach (float d in rules.SelectMany(Words.Distances).Distinct().OrderBy(d => d).Take(3)) B.Rulers.Add((d, B.Tint(p))); }
    const int Size1 = 17, Size2 = 16; static float Room(bool reflex) => Grid.CardWide - 70 - (reflex ? Wide("Reflex", Grid.Small) + 8 : 0); static float High(string s, bool reflex) => Wide(s, Size1) > Room(reflex) ? Tall : Row;
    enum Counting { All, Reflexes, None } Counting _count; string _title = "", _state = ""; Color _tint; int _others, _over = -1; float _reach; readonly List<(string Text, float Share, bool Reflex, Rule R, float Kept)> _rows = new();

    public override void _Draw()
    {
        Back(new(Vector2.Zero, Size)); DrawRect(new(0, 0, 3, Size.Y), _tint); float w = Text(new(14, 28), _title, 20, _tint); Text(new(26 + w, 28), _state, Grid.Small, Grid.Soft); if (_others > 0 || _reach > 0) Text(new(Size.X - 12, 28), _others > 0 ? $"{_others} more on other packages" : $"reach {_reach:0.##}", Grid.Small, Grid.Soft, -1, HorizontalAlignment.Right);
        float y = 40; int at = 0; foreach (var (text, share, reflex, rule, kept) in _rows)
        {
            float high = High(text, reflex), room = Room(reflex); bool counts = _count == Counting.All || _count == Counting.Reflexes && reflex; var ink = counts ? Grid.Soft.Lerp(Colors.White, Math.Min(1, share * 1.6f)) : Grid.Soft with { A = .45f }; if (at++ == _over && Words.Distances(rule).Any()) DrawRect(new(3, y, Size.X - 4, high - 3), Ui.Hover with { A = .6f });
            if (share > .02f) DrawRect(new(3, y, (Size.X - 4) * share, high - 3), _tint with { A = .10f + .16f * share }); float x = 14; if (reflex) x += Text(new(x, y + 20), "Reflex", Grid.Small, counts ? Ui.Accent : Ui.Accent with { A = .45f }) + 8;
            if (high == Row) Text(new(x, y + 20), text, Size1, ink, room); else { var two = Lines(text, Size2, room); Text(new(x, y + 19), two[0], Size2, ink, room); if (two.Count > 1) Text(new(x, y + 40), string.Join(" ", two.Skip(1)), Size2, ink, room); }
            // A rule being kept up says how much longer, and its line runs down.
            if (kept > 0) { DrawRect(new(3, y + high - 5, (Size.X - 4) * Math.Min(1, kept / rule.For), 2), Ui.Accent); Text(new(Size.X - 12, y + high / 2 + 4), $"{kept:0.0} s", Grid.Small, Ui.Accent, -1, HorizontalAlignment.Right); }
            else if (share > .06f) Text(new(Size.X - 12, y + high / 2 + 4), $"{MathF.Round(share * 20) * 5:0}%", Grid.Small, Grid.Soft, -1, HorizontalAlignment.Right); y += high;
        }
    }
}
