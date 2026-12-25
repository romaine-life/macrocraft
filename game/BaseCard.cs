using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <param name="Face">Drawn as a picture. Null shows only the name.</param>
/// <param name="Why">Why it can't be done right now, or null if it can.</param>
public sealed record BaseButton(string Key, string Name, string Tip, Func<string?> Why, Action Do, UnitKind? Face = null, float Cost = 0, int Queued = 0, float Share = -1, bool On = false);

/// <summary>What a base can do right now, laid out like the keys that do it. Takes the place of the command card while a building or a worker is selected.</summary>
public partial class BaseCard : Drawn
{
    readonly BasePanel _p; readonly Portraits _faces;
    public BaseCard(BattleScreen b, BasePanel p, Portraits faces) : base(b) { _p = p; _faces = faces; TextureFilter = TextureFilterEnum.LinearWithMipmaps; SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); OffsetLeft = -Grid.Edge - Grid.CardWide; OffsetRight = -Grid.Edge; OffsetBottom = -Grid.Foot; OffsetTop = -Grid.Foot - Grid.Tall; }

    public override void _Draw()
    {
        Spots.Clear(); Back(new(Vector2.Zero, Size)); const float top = 104; var cells = _p.Cells; var extras = _p.Extras;
        for (int i = 0; i < 5; i++)
        {
            var r = new Rect2(8 + i * (Grid.Cell + 4), 8, Grid.Cell, top); string id = "train" + (i + 1), key = Keys.Map.Cap(id); if (i >= cells.Count) { Cell(r, false, true); Text(r.Position + new Vector2(10, 29), key, 24, Ui.Quiet with { A = .5f }); continue; }
            var c = cells[i]; string? why = c.Why(); bool can = why == null; Cell(r, c.On, !can && !c.On);
            if (c.Face is { } face) DrawTextureRect(_faces.Of(face, 0), new(r.Position + new Vector2(31, 14), new(62, 62)), false, new Color(1, 1, 1, can ? 1 : .4f));
            Text(r.Position + new Vector2(10, 29), key, 24, can ? Ui.Text : Ui.Quiet); if (c.Cost > 0) Text(r.Position + new Vector2(Grid.Cell - 8, 22), $"{c.Cost:0}", Grid.Small, _p.Money >= c.Cost ? Grid.Soft : Ui.Bad, -1, HorizontalAlignment.Right);
            if (c.Queued > 0) Text(r.Position + new Vector2(10, 64), $"x{c.Queued}", 18, Ui.Good); Text(r.Position + new Vector2(10, 93), c.Name, Wide(c.Name, 17) > Grid.Cell - 18 ? 15 : 17, can ? Ui.Text : Ui.Quiet, Grid.Cell - 16); if (c.Share >= 0) Bar(new(r.Position + new Vector2(1, top - 5), new(Grid.Cell - 2, 4)), c.Share, Ui.Accent);
            Glow(r, id); Spots.Add((r, _ => { B.Touch(id); _p.Do(c); }, new(c.Name + (c.Cost > 0 ? $", {c.Cost:0} minerals" : ""), c.Tip + (why != null ? "\n" + why : ""), key)));
        }
        for (int i = 0; i < 5; i++)
        {
            var r = new Rect2(8 + i * (Grid.Cell + 4), 8 + top + 6, Grid.Cell, Size.Y - top - 22); if (i >= extras.Count) { Cell(r, false, true); continue; }
            var c = extras[i]; string? why = c.Why(); bool can = c.On || why == null; string cap = c.Key == "menu" ? "Esc" : Keys.Map.Cap(c.Key), key = Short(cap); Cell(r, c.On, !can);
            float w = Text(r.Position + new Vector2(8, 32), key, Wide(key, 19) > 34 ? 15 : 19, can ? Ui.Text : Ui.Quiet); if (Wide(key, 19) > 34) w = Wide(key, 15); Text(r.Position + new Vector2(14 + w, 32), c.Name, Wide(c.Name, 17) > Grid.Cell - 18 - w ? 15 : 17, can ? Grid.Soft : Ui.Quiet, Grid.Cell - 16 - w);
            if (c.Share >= 0) Bar(new(r.Position + new Vector2(1, r.Size.Y - 5), new(Grid.Cell - 2, 4)), c.Share, Ui.Good); Glow(r, c.Key); Spots.Add((r, _ => { B.Touch(c.Key); _p.Do(c); }, new(c.Name.TrimEnd('!'), c.Tip + (why != null && !c.On ? "\n" + why : ""), cap)));
        }
        Asleep();
    }
    static string Short(string cap) => cap switch { "Backspace" => "Bksp", "Delete" => "Del", _ => cap };
}

/// <summary>The buildings that are selected: what they are working on, and what comes out of them. Takes the place of the unit pictures.</summary>
public partial class BaseInfo : Drawn
{
    readonly BasePanel _p; readonly Portraits _faces;
    public BaseInfo(BattleScreen b, BasePanel p, Portraits faces) : base(b) { _p = p; _faces = faces; TextureFilter = TextureFilterEnum.LinearWithMipmaps; SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); OffsetLeft = Grid.MidLeft; OffsetRight = -Grid.Edge - Grid.CardWide - Grid.Gap; OffsetBottom = -Grid.Foot; OffsetTop = -Grid.Foot - Grid.Tall; }

    static string Say(int n, UnitKind k) => n == 1 ? k.ToString() : $"{n} {RuleText.TypeNames(k)}";
    public override void _Draw()
    {
        Spots.Clear(); Back(new(Vector2.Zero, Size)); var all = _p.Mine().Where(u => u.S.Building).ToList(); if (_p.Kind() is not { } kind) return; var those = all.Where(u => u.Kind == kind).OrderBy(u => u.Id).ToList(); if (those.Count == 0) return;
        // One heading per kind. The lit one is the one the card belongs to.
        float x = 16; var kinds = BasePanel.Order.Where(k => all.Any(u => u.Kind == k)).ToList();
        foreach (var k in kinds) { string s = Say(all.Count(u => u.Kind == k), k); bool on = k == kind; float w = Text(new(x, 27), s, 19, kinds.Count > 1 && on ? Ui.Accent : on ? Ui.Text : Grid.Soft); if (kinds.Count > 1 && on) DrawLine(new(x, 33), new(x + w, 33), Ui.Accent, 2); var pick = k; if (kinds.Count > 1) Spots.Add((new(x - 6, 6, w + 12, 30), _ => B.Kind = pick, new(s, "The keys go to this kind of building.", Keys.Map.Cap("kind")))); x += w + 24; }
        if (kinds.Count > 1 && Size.X - x > 190) Text(new(Size.X - 16, 27), $"{Keys.Map.Cap("kind")}: next building", Grid.Small, Grid.Soft, -1, HorizontalAlignment.Right);
        // Each building with its queue beside it.
        int cols = those.Count > 3 ? 2 : 1, rows = 3; float cw = (Size.X - 32) / Math.Max(2, cols), rh = 42; var W = B.World;
        for (int i = 0; i < Math.Min(those.Count, cols * rows); i++)
        {
            var u = those[i]; var at = new Vector2(16 + i / rows * cw, 43 + i % rows * rh); var face = new Rect2(at, 38, 38); int id = u.Id; DrawRect(face, new(0, 0, 0, .35f)); DrawTextureRect(_faces.Of(kind, 0), face, false); Bar(new(at + new Vector2(0, 34), new(38, 4)), u.HpShare, HealthTint(u.HpShare)); DrawRect(face, Over(face) ? Ui.Text : new(0, 0, 0, .8f), false, 1);
            Spots.Add((face, b => B.PickUnit(id, b.ShiftPressed, false), new($"{W.T[kind].Name}, {MathF.Ceiling(u.Hp):0} of {u.S.Hp:0} health", those.Count > 1 ? "Click for this one only." : ""))); var to = at + new Vector2(48, 0); float wide = cw - 64;
            if (!u.Ready) { bool built = W.Units.Any(w => w.Site == u.Id && w.Job == 5); Text(to + new Vector2(0, 17), built ? $"Going up: {BasePanel.Share(u) * 100:0}%" : "Nobody is working on it. Right-click it with a worker.", Grid.Small, built ? Grid.Soft : Ui.Bad, built ? wide : Size.X - to.X - 16); Bar(new(to + new Vector2(0, 26), new(MathF.Min(wide, 210), 5)), BasePanel.Share(u), Ui.Accent); continue; }
            if (u.Learning is { } d) { Text(to + new Vector2(0, 17), $"Learning {PlanText.Name(d).ToLowerInvariant()}", Grid.Small, Ui.Text, wide); Bar(new(to + new Vector2(0, 26), new(MathF.Min(wide, 210), 5)), 1 - u.LearnLeft / W.T.DoctrineTime, Ui.Accent); continue; }
            float over = to.X; if (u.Making.Count == 0) over += Text(to + new Vector2(0, 25), kind == UnitKind.Tower ? "Shoots anything that comes close" : BasePanel.Rests(B, true), Grid.Small, kind != UnitKind.Tower && BasePanel.Warns(B) ? Ui.Accent : Grid.Soft, wide) + 14;
            for (int j = 0; j < u.Making.Count; j++) { var q = new Rect2(to + new Vector2(j * 42, 0), 38, 38); if (q.End.X > at.X + cw) break; DrawRect(q, new(0, 0, 0, .35f)); DrawTextureRect(_faces.Of(u.Making[j], 0), q, false, new Color(1, 1, 1, j == 0 ? 1 : .6f)); DrawRect(q, j == 0 ? Ui.Accent : new(0, 0, 0, .8f), false, 1); if (j == 0) Bar(new(q.Position + new Vector2(0, 34), new(38, 4)), 1 - u.MakeLeft / W.T[u.Making[0]].BuildTime, Ui.Accent); over = q.End.X + 10; }
            if (u.OvertimeLeft > 0 && over + 70 < at.X + cw) Text(new(over, at.Y + 25), "Overtime", Grid.Small, Ui.Good);
            if (kind == UnitKind.Depot && cols == 1 && those.Count > 1 && W.FullBase) Text(new(16 + cw + 6, at.Y + 25), $"{_p.MineralsNear(u):0} minerals left beside it", Grid.Small, Grid.Soft);
        }
        if (those.Count > cols * rows) Text(new(Size.X - 16, Size.Y - 8), $"and {those.Count - cols * rows} more", Grid.Small, Grid.Soft, -1, HorizontalAlignment.Right);
        // What comes out of them, on the right where there is room.
        if (cols > 1) return; float rx = 16 + cw + 6, rw = Size.X - rx - 16, ry = 62; void Note(string s, Color c, float gap = 0) { ry += gap; foreach (string l in Lines(s, Grid.Small, rw)) { if (ry > Size.Y - 8) return; Text(new(rx, ry), l, Grid.Small, c); ry += 21; } }
        if (kind == UnitKind.Depot) { if (those.Count == 1) Note($"Feeds {W.T.PeoplePerDepot:0} people", Ui.Text); if (W.FullBase && those.Count == 1) Note($"{_p.MineralsNear(those[0]):0} minerals left beside it", Grid.Soft); return; }
        if (W.MadeBy(kind).Length == 0) return;
        var packs = those.Select(u => u.Package).Distinct(ReferenceEqualityComparer.Instance).Cast<Package?>().ToList(); string pk = packs.Count > 1 ? "different packages" : packs[0]?.Name ?? (those.Any(u => u.Chosen) || !W.FullBase ? "no package" : "one that suits them"), keys = string.Join(" ", Enumerable.Range(1, 4).Select(i => Keys.Map.Cap("package" + i)));
        var line = _p.JoinLine(W.MadeBy(kind)); Note(line ?? $"New soldiers start with {pk}", packs.Count == 1 && line == null ? B.Tint(packs[0]) : Ui.Text); Note(line == null ? $"{keys} here changes that" : "and gives them their packages", Grid.Soft); Note("Right-click where they should gather", Grid.Soft, 4);
    }
}

/// <summary>What our side has seen of theirs and not yet destroyed. In a whole game it stands where other fights show the balance of strength, so that looking is worth something.</summary>
public partial class SeenBar : Drawn
{
    static readonly UnitKind[] Kinds = [.. World.Trainable.Skip(1), UnitKind.Worker, .. World.Buildings]; readonly Portraits _faces;
    public SeenBar(BattleScreen b, Portraits faces) : base(b) { _faces = faces; TextureFilter = TextureFilterEnum.LinearWithMipmaps; SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop); OffsetTop = 10; OffsetBottom = 48; MouseFilter = MouseFilterEnum.Pass; }
    public override bool _HasPoint(Vector2 p) => Spots.Any(s => s.R.HasPoint(p));
    public override void _Draw()
    {
        Spots.Clear(); var w = B.World; var seen = w.Bases[0].Met; var by = w.Units.Where(u => u.Team == 1 && seen.ContainsKey(u.Id)).GroupBy(u => u.Kind).ToDictionary(g => g.Key, g => g.Count()); const float face = 30;
        if (by.Count == 0) { string none = seen.Count == 0 ? "You haven't seen any of them yet" : "Everyone you saw of them is gone"; float nw = Wide(none, 17); Back(new(Size.X / 2 - nw / 2 - 14, 0, nw + 28, 38)); Text(new(Size.X / 2, 25), none, 17, Grid.Soft, -1, HorizontalAlignment.Center); return; }
        var show = Kinds.Where(by.ContainsKey).ToList(); const string head = "Seen of them"; float wide = 28 + Wide(head, 17) + 12 + show.Sum(k => face + 5 + Wide(by[k].ToString(), 18) + 14), x = Size.X / 2 - wide / 2; Back(new(x, 0, wide, 38)); x += 14; x += Text(new(x, 25), head, 17, Grid.Soft) + 12;
        foreach (var k in show)
        {
            int n = by[k]; DrawTextureRect(_faces.Of(k, 1), new(x, 4, face, face), false); float nw = Text(new(x + face + 5, 26), n.ToString(), 18, k.IsSoldier() ? Ui.TheirsPale : Grid.Soft); x += face + 5 + nw + 14;
        }
    }
}
