using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>
/// Fight 2. Shields only cover the front, so somebody has to stand on every side of them. Encircle does, whenever and wherever it is pressed. The ring stays together until somebody touches it,
/// so nobody can walk up, turn back and fight them as they come, one at a time.
/// </summary>
public class AllSidesTests(ITestOutputHelper log)
{
    static readonly Scenario S = Campaign.All.First(s => s.Id == "ring"); static readonly Vector2 Middle = new(S.Squads[1].X, S.Squads[1].Y);
    static IEnumerable<Unit> Ours(World w) => w.Units.Where(u => u.Team == 0); static IEnumerable<Unit> Ring(World w) => w.Units.Where(u => u.Team == 1);
    static Vector2 Mid(IEnumerable<Unit> units) { var all = units.ToList(); return all.Count == 0 ? Middle : all.Aggregate(Vector2.Zero, (sum, u) => sum + u.Pos) / all.Count; }
    /// <summary>How far the nearest of them are apart.</summary>
    static float Apart(World w) => Ours(w).SelectMany(u => Ring(w), World.Gap).DefaultIfEmpty(99).Min();
    static void Order(World w, OrderKind how, Vector2 to) => w.Issue(new(0, how, Ours(w).Select(u => u.Id).ToArray(), to));

    /// <summary>
    /// Presses the key for a package, if there is one, and then attacks. Before that it steps up to them until they are so near and back again for so many seconds, as often as asked.
    /// Whenever the squad has nobody left to fight, it is sent at the next one.
    /// </summary>
    static World Play(Package? p = null, float at = 0, int lures = 0, float near = 0, float back = 0, Vector2? click = null, ulong seed = 1, float shift = 0, Action<World>? watch = null)
    {
        var w = S.Build(new Tuning(), seed, shift); int stage = -1; float turned = 0, bored = 0;
        while (w.Winner < 0)
        {
            if (stage < 0) { if (w.Time >= at) { stage = 0; if (p != null) w.Issue(new(0, OrderKind.Idle, Ours(w).Select(u => u.Id).ToArray(), SetsPackage: true, Package: p)); Order(w, lures > 0 ? OrderKind.Move : OrderKind.Attack, click ?? Middle); } }
            else if (stage < 2 * lures)
            {
                if (stage % 2 == 0 && Apart(w) <= near) { stage++; turned = w.Time; var us = Mid(Ours(w)); Order(w, OrderKind.Move, w.Map.Clamp(us + Vector2.Normalize(us - Mid(Ring(w))) * 9, .6f)); }
                else if (stage % 2 == 1 && w.Time - turned >= back) { stage++; Order(w, stage < 2 * lures ? OrderKind.Move : OrderKind.Attack, Mid(Ring(w))); }
            }
            else if ((bored = Ours(w).Count(u => u.Order.Kind == OrderKind.Idle) * 2 > Ours(w).Count() ? bored + World.Dt : 0) > .8f) { bored = 0; var us = Mid(Ours(w)); if (Ring(w).MinBy(e => Vector2.Distance(e.Pos, us)) is { } next) Order(w, OrderKind.Attack, next.Pos); }
            w.Step(); watch?.Invoke(w);
        }
        return w;
    }
    int Won<T>(string what, IReadOnlyCollection<T> tries, Func<T, World> play) { int won = 0; Parallel.ForEach(tries, x => { if (play(x).Winner == 0) Interlocked.Increment(ref won); }); log.WriteLine($"{what}: {won} of {tries.Count}"); return won; }
    /// <summary>Every sort of teasing: from far off to nose to nose, a short step back or a long one, once or twice.</summary>
    static List<(float Near, float Back, int Times, ulong Seed)> Teases => (from near in new[] { 8f, 6, 3, 1 } from back in new[] { .7f, 1.5f, 2.5f, 3.5f } from times in new[] { 1, 2 } from seed in new ulong[] { 1, 2 } select (near, back, times, seed)).ToList();

    [Fact] public void NobodyLeavesTheRingForSomebodyWhoOnlyTeases()
    {
        var w = S.Build(new Tuning()); var home = Ring(w).ToDictionary(u => u.Id, u => u.Pos); bool away = true; Order(w, OrderKind.Move, Middle); float closest = 99, strayed = 0;
        while (w.Time < 25) { float gap = Apart(w); closest = MathF.Min(closest, gap); if (away && gap < 3) { away = false; Order(w, OrderKind.Move, new(13, 14)); } else if (!away && gap > 8) { away = true; Order(w, OrderKind.Move, Middle); } w.Step(); strayed = MathF.Max(strayed, Ring(w).Max(u => Vector2.Distance(u.Pos, home[u.Id]))); }
        log.WriteLine($"as close as {closest:0.0}, and the one who strayed most went {strayed:0.0}"); Assert.InRange(closest, 2, 3); Assert.InRange(strayed, 0, 1); Assert.All(w.Units, u => Assert.Equal(u.S.Hp, u.Hp));
    }
    [Fact] public void TouchOneAndAllOfThemCome()
    {
        float struck = -1; int there = 0; Play(watch: w => { if (struck < 0 && w.Units.Any(u => u.Hp < u.S.Hp)) struck = w.Time; if (struck >= 0 && w.Time <= struck + 3) there = Math.Max(there, Ring(w).Count(e => Ours(w).Any(u => World.Gap(u, e) < 2.5f))); });
        log.WriteLine($"first blow at {struck:0.0}, and three seconds later {there} of them are there"); Assert.InRange(there, 9, 11);
    }

    [Fact] public void EncircleWinsWheneverItIsPressed() { var at = Enumerable.Range(0, 41).Select(i => i * .5f).ToList(); Assert.Equal(at.Count, Won("Encircle, whenever", at, t => Play(Packages.Encircle(), t))); }
    [Fact] public void EncircleWinsWhereverYouClick() { var to = (from x in new[] { 22f, 25, 28, 31, 34, 38 } from y in new[] { 6f, 10, 14, 18, 22 } select new Vector2(x, y)).ToList(); Assert.Equal(to.Count, Won("Encircle, wherever", to, c => Play(Packages.Encircle(), click: c))); }
    [Fact] public void EncircleWinsFromAnySlightlyDifferentStart() { var seeds = Enumerable.Range(1, 60).ToList(); Assert.InRange(Won("Encircle, shifted", seeds, i => Play(Packages.Encircle(), i % 14 * .5f, seed: (ulong)i, shift: .4f)), 57, 60); }

    [Fact] public void OnTheirOwnTheyLose()
    {
        var at = Enumerable.Range(0, 16).Select(i => i * .4f).ToList(); Assert.Equal(0, Won("by hand, whenever", at, t => Play(at: t)));
        var seeds = Enumerable.Range(1, 48).ToList(); Assert.InRange(Won("by hand, shifted", seeds, i => Play(seed: (ulong)i, shift: .4f)), 0, 8);
    }
    /// <summary>A squad that steps back between blows must not pull them apart either, or the first package of the game would do here as well.</summary>
    [Fact] public void KiteLoses() { var seeds = Enumerable.Range(1, 32).ToList(); Assert.InRange(Won("Kite", seeds, i => Play(Packages.Kite(), seed: (ulong)i, shift: .4f)), 0, 5); }
    /// <summary>Stepping up to them and back used to win it by hand.</summary>
    [Fact] public void TeasingThemWinsNothing() => Assert.InRange(Won("teased, then by hand", Teases, x => Play(null, 0, x.Times, x.Near, x.Back, seed: x.Seed, shift: .25f)), 0, Teases.Count / 5);
    [Fact] public void TeasingThemCostsNothingEither() => Assert.InRange(Won("teased, then Encircle", Teases, x => Play(Packages.Encircle(), 0, x.Times, x.Near, x.Back, seed: x.Seed, shift: .25f)), Teases.Count * 95 / 100, Teases.Count);
}
