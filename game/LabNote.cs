using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// What you found out in the lab about your own orders, beside the next try: under the clock, the moment for each order you moved there.
/// It only reminds. The keys and the clicks are still yours, and the list is gone once the fight is won.
/// </summary>
public partial class LabNote : Drawn
{
    public sealed record Line(float At, string Who, string What); static string _for = ""; static Line[] _lines = [];
    /// <summary>Takes the place of whatever was noted before, for any fight. Only for fights that come out the same way each time they are tried.</summary>
    public static void Keep(Scenario s, IEnumerable<Line> lines) => (_for, _lines) = (s.Id, Campaign.All.Concat(Challenges.All).Any(x => x.Id == s.Id) ? lines.OrderBy(l => l.At).Take(5).ToArray() : []);
    public static bool Has(Scenario s) => _lines.Length > 0 && _for == s.Id;

    const float Row = 27, Head = 34; const int Letters = 17; /* How long before its moment an order lights up. */ const float Ready = 3; readonly Line[] _mine; readonly float _wide;
    public LabNote(BattleScreen b) : base(b)
    {
        _mine = _lines; _wide = MathF.Max(170, _mine.Max(l => Wide(Says(l), Letters)) + 84); MouseFilter = MouseFilterEnum.Ignore; Position = new(Grid.Edge, b.Sc.Economy ? 112 : 56); Size = new(_wide, Head + _mine.Length * Row + 6);
    }
    static string Says(Line l) => $"{l.Who}: {l.What}";
    public override void _Draw()
    {
        if (B.Over && B.World.Winner == 0) _lines = []; if (B.Over || B.Replaying) return; Back(new(default, Size)); Text(new(14, 23), "FROM THE LAB", Grid.Small, Ui.Dim); float now = B.ClockTick * World.Dt; bool first = true;
        for (int i = 0; i < _mine.Length; i++)
        {
            var l = _mine[i]; float y = Head + i * Row, left = l.At - now; bool past = left < -.6f, soon = !past && first && B.Started && left < Ready; if (!past) first = false;
            // The bar runs full as the moment comes up.
            if (soon) { DrawRect(new(6, y, _wide - 12, Row - 2), Ui.Lit); DrawRect(new(6, y + Row - 5, (_wide - 12) * Math.Clamp(1 - left / Ready, 0, 1), 3), Ui.Accent); }
            Text(new(14, y + 18), Hud.Clock(l.At), Letters, past ? Ui.Quiet : soon ? Ui.Accent : Colors.White); Text(new(66, y + 18), Says(l), Letters, past ? Ui.Quiet : Ui.Text);
        }
    }
}
