using System.Numerics; using System.Diagnostics; using Macrocraft.Sim;
(int win, float left, float secs) Fight(Package? mine, UnitKind a, int na, UnitKind b, int nb, Package? theirs = null)
{
    var w = new World(new Map(48, 32), new Tuning());
    for (int i = 0; i < na; i++) w.Spawn(a, 0, new(14 - i / 4 * 1f, 13 + i % 4 * 1.1f), mine);
    for (int i = 0; i < nb; i++) w.Spawn(b, 1, new(32 + i / 4 * 1.1f, 13 + i % 4 * 1.2f), theirs);
    w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(34, 15)));
    w.Issue(new(1, OrderKind.Attack, w.Units.Where(u => u.Team == 1).Select(u => u.Id).ToArray(), new(12, 15)));
    while (w.Winner < 0) w.Step();
    return (w.Winner, w.Units.Sum(u => u.HpShare), w.Time);
}
var sw = Stopwatch.StartNew(); int n = 0;
void Show(string s, (int win, float left, float secs) r) { n++; Console.WriteLine($"{s,-46} {(r.win == 0 ? "WIN " : "loss")} left {r.left,5:0.0}  {r.secs,5:0.0}s"); }
foreach (int nb in new[] { 3, 4, 5, 6, 8 })
{
    Show($"8 rifles none   vs {nb} brawlers", Fight(null, UnitKind.Rifle, 8, UnitKind.Brawler, nb));
    Show($"8 rifles kite   vs {nb} brawlers", Fight(Packages.Kite(), UnitKind.Rifle, 8, UnitKind.Brawler, nb));
}
foreach (int nb in new[] { 6, 9, 12 }) { Show($"8 rifles none vs {nb} runners", Fight(null, UnitKind.Rifle, 8, UnitKind.Runner, nb)); Show($"8 rifles kite vs {nb} runners", Fight(Packages.Kite(), UnitKind.Rifle, 8, UnitKind.Runner, nb)); }
foreach (int nb in new[] { 2, 3 }) { Show($"6 brawlers none vs {nb} shields", Fight(null, UnitKind.Brawler, 6, UnitKind.Shieldbearer, nb)); Show($"6 brawlers encircle vs {nb} shields", Fight(Packages.Encircle(), UnitKind.Brawler, 6, UnitKind.Shieldbearer, nb)); }
Show("8 rifles none vs 8 rifles none", Fight(null, UnitKind.Rifle, 8, UnitKind.Rifle, 8));
Show("8 rifles press vs 8 rifles none", Fight(Packages.Press(), UnitKind.Rifle, 8, UnitKind.Rifle, 8));
Console.WriteLine($"{n} fights in {sw.ElapsedMilliseconds} ms");
