using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>
/// In the briefing, one line per squad: who they are, and which package they go in with. Nothing moves yet, so this is the moment to hand them out,
/// with the same keys as in the fight or by clicking a line.
/// </summary>
public partial class BriefSquads : Drawn
{
    const float Head = 27, Row = 34, Gap = 4; /* Kegs without a package are not forgotten: they wait to be sent by hand, and that is often the best way to use them. */ sealed record Squad(int Id, string Who, Package? P, bool None, UnitKind Kind, (Package? P, int N) Rest);
    public BriefSquads(BattleScreen b) : base(b) { Tall(); }
    /// <summary>Only where there is a package to give. The very first try has none, so nothing is said about them there.</summary>
    public static bool Any(BattleScreen b) => !b.Sc.FullBase && b.Slots.Any(p => p != null) && Squads(b).Count > 0;

    readonly record struct Line(int Id, List<UnitFrame> Us);
    static List<Line> Squads(BattleScreen b) => b.Groups.Keys.OrderBy(g => g == 0 ? 10 : g).Select(g => new Line(g, b.Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && b.Groups[g].Contains(u.Id)).ToList())).Where(l => l.Us.Count > 0).ToList();
    readonly List<(Package? P, int N)> _by = new();
    /// <summary>Every squad with a number, as things stand right now. Numbers can be changed before the start as well.</summary>
    List<Squad> Now()
    {
        var all = Squads(B); var where = Muster.Places(all.Select(l => l.Us.Aggregate(V2.Zero, (a, u) => a + u.Pos) / l.Us.Count).ToList()); var r = new List<Squad>();
        for (int i = 0; i < all.Count; i++) { var us = all[i].Us; Tally(us, _by); var top = _by.Find(x => x.P != null); var rest = _by.Find(x => x.P?.Name != top.P?.Name); var kind = us.GroupBy(u => u.Kind).MaxBy(g => g.Count())!.Key; r.Add(new(all[i].Id, Muster.Who(where[i], us.Select(u => u.Kind)), top.P, top.P == null && kind != UnitKind.Keg, kind, rest)); }
        return r;
    }
    static string Cap(int g) => Keys.Map.Cap("squad" + g); static string Key(int slot) => Keys.Map.Cap("package" + (slot + 1));
    /// <summary>What the button should say, and whether everybody is ready.</summary>
    public (string Says, bool Ready) Start() { var all = Now(); var none = all.Where(q => q.None).Select(q => Cap(q.Id)).ToList(); return (Muster.Start(none, all.Count), none.Count == 0); }

    int _tall; void Tall() { int n = Squads(B).Count; if (n == _tall) return; _tall = n; CustomMinimumSize = new(0, Head + n * (Row + Gap) - Gap); }
    public override void _Process(double d) { base._Process(d); if (IsVisibleInTree()) Tall(); }

    /// <summary>Gives a squad the next package on the keys. The first one is what its kind of unit usually runs, if that is there, and after the last one it has none again.</summary>
    void Next(Squad q, int by)
    {
        var on = Enumerable.Range(0, HomeKeys.Count + B.Spare.Count).Where(i => B.At(i) != null).ToList(); if (on.Count == 0) return; string usual = Profile.Yours(q.Kind == UnitKind.Runner ? Packages.Headhunter() : Packages.Usual(q.Kind, false), B.Sc).Name; int first = Math.Max(0, on.FindIndex(i => B.At(i)!.Name == usual));
        var order = on.Skip(first).Concat(on.Take(first)).Append(-1).ToList(); int at = q.P == null ? order.Count - 1 : order.IndexOf(B.PlaceOf(q.P)); if (at < 0) at = by > 0 ? order.Count - 1 : 0;
        B.PickSquad(q.Id, false); B.UseAt(order[((at + by) % order.Count + order.Count) % order.Count]);
    }

    Rect2 Lane(int i) => new(0, Head + i * (Row + Gap), Size.X, Row);
    public override void _Draw()
    {
        Spots.Clear(); var all = Now(); float w = Size.X; Text(new(0, 19), "Nothing moves until you start.", 18, Ui.Text);
        // The keys that do it, for the first squad that is still waiting. They are the same ones as in the fight. With the mouse on a line, what a click does.
        string how = ""; if (Enumerable.Range(0, all.Count).Any(i => Over(Lane(i)))) how = "Click for the next package";
        else if (all.Find(q => q.None) is { } wait) { bool here = B.Sel.Count > 0 && B.Kind == null && B.Groups[wait.Id].SetEquals(B.Sel); how = Muster.Keys(here ? "" : Cap(wait.Id), Enumerable.Range(0, 4).Where(i => B.Slots[i] != null).Select(Key).ToList()); }
        Text(new(w, 19), how, 17, Ui.Dim, -1, HorizontalAlignment.Right);
        for (int i = 0; i < all.Count; i++)
        {
            var q = all[i]; var r = Lane(i); bool on = B.Groups[q.Id].All(B.Sel.Contains), hot = Over(r); var tint = q.None ? Ui.Accent : q.P == null ? Ui.Dim : B.Tint(q.P); float y = r.Position.Y + 23.5f, right = w - 14;
            DrawRect(r, hot || on ? Ui.Hover : Ui.Raised with { A = .55f }); DrawRect(r, on ? Ui.Text with { A = .75f } : hot ? new("8499a8") : Ui.Line, false, 1); DrawRect(new(r.Position, new(3, Row)), tint);
            float x = 16 + Text(new(16, y + 1), Cap(q.Id), 22, on ? Colors.White : Ui.Text) + 12; if (q.P != null && B.KeyFor(q.P) is { Length: > 0 } key) { MenuParts.Cap(this, new(right, r.Position.Y + Row / 2), key, tint, 15); right -= MenuParts.Width(ThemeDB.FallbackFont, key, 15) + 14 + 9; }
            string what = q.None ? "no package yet" : q.P == null ? "on Manual, they wait for you" : q.Rest.N > 0 ? $"{q.P!.Name}, {q.Rest.N} on {q.Rest.P?.Name ?? "Manual"}" : q.P!.Name; float wide = Text(new(right, y), what, 18, tint, -1, HorizontalAlignment.Right); if (!q.None) wide += 9 + Flag(q.Id, q.P, right - wide - 9, r.Position.Y + 4.5f, tint); Text(new(x, y), q.Who, 18, Ui.Text, right - wide - 14 - x);
            Glow(r, "squad" + q.Id); Spots.Add((r, b => { B.Touch("squad" + q.Id); Next(q, b.ButtonIndex == MouseButton.Right ? -1 : 1); }, null));
        }
    }
}

/// <summary>The button under them. It is amber once every squad has a package. Until then it is a plain one that says who would go in without.</summary>
public partial class BriefStart : MarginContainer
{
    readonly BriefSquads _s; readonly Button _ready, _short; string _says = "";
    public BriefStart(BriefSquads s, Action go) { _s = s; _ready = MenuParts.Go(go, 0, 50, () => ("Start", "Space", true, 0), 26); _ready.SetMeta("says", "Start"); _short = MenuParts.Keyed(() => _says, "Space", go, 21); _short.CustomMinimumSize = new(0, 50); this.With(_ready, _short); }
    public override void _Ready() => Look();
    public override void _Process(double d) { if (IsVisibleInTree()) Look(); }
    void Look() { var (says, ready) = _s.Start(); _ready.Visible = ready; _short.Visible = !ready; if (ready) _ready.QueueRedraw(); else if (_says != says) { _short.SetMeta("says", $"{_says = says} (Space)"); _short.QueueRedraw(); } }
}
