using System.IO.Compression; using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>How squads move: how long they take, how far they walk, whether they jam, and how well they keep together. It can also draw a march from above.</summary>
public static class March
{
    sealed class Case { public string Name = ""; public World W = null!; public List<int[]> Squads = new(); public float Seconds = 60; public List<(float At, int Squad, Vector2 To)> Later = new(); }
    static readonly Tuning T = new();

    static int[] Block(World w, UnitKind k, int n, float x, float y, int team = 0, Package? p = null)
    {
        // The same rows a fight starts with.
        int per = n <= 8 ? 4 : n <= 16 ? 5 : n <= 40 ? 8 : 12; float gap = T[k].Radius * 2 + .25f; int rows = (n + per - 1) / per;
        return Enumerable.Range(0, n).Select(i => { int row = i / per, col = i % per, inRow = Math.Min(per, n - row * per); return w.Spawn(k, team, new(x + (row - (rows - 1) / 2f) * gap * (team == 0 ? -1 : 1), y + (col - (inRow - 1) / 2f) * gap), p, team == 0 ? 0 : MathF.PI).Id; }).ToArray();
    }
    static int[] Scattered(World w, UnitKind k, int n, Vector2 mid, float wide, int seed = 3) { var r = new Random(seed); return Enumerable.Range(0, n).Select(_ => { float a = r.NextSingle() * MathF.Tau, d = MathF.Sqrt(r.NextSingle()) * wide; return w.Spawn(k, 0, mid + new Vector2(MathF.Cos(a), MathF.Sin(a)) * d).Id; }).ToArray(); }
    static World Ground(float w, float h, params Wall[] walls) { var g = new World(new Map(w, h, walls), new Tuning()) { TimeLimit = 9999 }; g.Spawn(UnitKind.Depot, 1, new(w - 2, h - 2)); return g; }
    static void Go(World w, int[] ids, Vector2 to, OrderKind k = OrderKind.Move) => w.Issue(new(0, k, ids, to));

    static IEnumerable<(string Name, Func<Case> Make)> Marches()
    {
        foreach (int n in new[] { 4, 8, 16, 40, 100 }) yield return ($"open-{n}", () => { var w = Ground(90, 40); var a = Block(w, UnitKind.Rifle, n, 14, 20); Go(w, a, new(50, 20)); return new() { W = w, Squads = { a } }; });
        yield return ("scattered-16-far", () => { var w = Ground(90, 40); var a = Scattered(w, UnitKind.Rifle, 16, new(14, 20), 8); Go(w, a, new(50, 20)); return new() { W = w, Squads = { a } }; });
        yield return ("scattered-16-short", () => { var w = Ground(90, 40); var a = Scattered(w, UnitKind.Rifle, 16, new(24, 20), 6); Go(w, a, new(33, 20)); return new() { W = w, Squads = { a } }; });
        yield return ("close-up-16", () => { var w = Ground(90, 40); var a = Scattered(w, UnitKind.Rifle, 16, new(30, 20), 7); Go(w, a, new(31, 20)); return new() { W = w, Squads = { a } }; });
        yield return ("mixed-16", () => { var w = Ground(90, 40); var a = Block(w, UnitKind.Lobber, 2, 10, 20).Concat(Block(w, UnitKind.Rifle, 6, 13, 20)).Concat(Block(w, UnitKind.Shieldbearer, 4, 16, 20)).Concat(Block(w, UnitKind.Runner, 4, 8, 20)).ToArray(); Go(w, a, new(50, 20)); return new() { W = w, Squads = { a } }; });
        foreach (int n in new[] { 8, 16, 40 }) yield return ($"gap-5-wide-{n}", () => { var w = Ground(90, 40, new Wall(31, 0, 2, 17.5f), new Wall(31, 22.5f, 2, 17.5f)); var a = Block(w, UnitKind.Rifle, n, 18, 14); Go(w, a, new(48, 20)); return new() { W = w, Squads = { a } }; });
        foreach (int n in new[] { 8, 16, 40 }) yield return ($"gap-2-wide-{n}", () => { var w = Ground(90, 40, new Wall(31, 0, 2, 19), new Wall(31, 21, 2, 19)); var a = Block(w, UnitKind.Rifle, n, 18, 14); Go(w, a, new(48, 20)); return new() { W = w, Squads = { a } }; });
        foreach (int n in new[] { 8, 16, 40 }) yield return ($"corner-{n}", () => { var w = Ground(90, 40, new Wall(26, 0, 2, 24)); var a = Block(w, UnitKind.Rifle, n, 18, 10); Go(w, a, new(38, 10)); return new() { W = w, Squads = { a } }; });
        yield return ("crossing-16-16", () => { var w = Ground(90, 60); var a = Block(w, UnitKind.Rifle, 16, 14, 30); var b = Block(w, UnitKind.Brawler, 16, 30, 14); Go(w, a, new(46, 30)); Go(w, b, new(30, 46)); return new() { W = w, Squads = { a, b } }; });
        yield return ("head-on-16-16", () => { var w = Ground(90, 60); var a = Block(w, UnitKind.Rifle, 16, 14, 30); var b = Block(w, UnitKind.Rifle, 16, 46, 30); Go(w, a, new(46, 30)); Go(w, b, new(14, 30)); return new() { W = w, Squads = { a, b } }; });
        yield return ("past-a-standing-squad", () => { var w = Ground(90, 40); var a = Block(w, UnitKind.Rifle, 12, 14, 20); var b = Block(w, UnitKind.Rifle, 12, 30, 20); Go(w, a, new(46, 20)); return new() { W = w, Squads = { a, b } }; });
        yield return ("onto-a-standing-squad", () => { var w = Ground(90, 40); var a = Block(w, UnitKind.Rifle, 12, 14, 20); var b = Block(w, UnitKind.Rifle, 12, 34, 20); Go(w, a, new(34, 20)); return new() { W = w, Squads = { a, b } }; });
        yield return ("turn-round-12", () => { var w = Ground(90, 40); var a = Block(w, UnitKind.Rifle, 12, 14, 20); Go(w, a, new(50, 20)); return new() { W = w, Squads = { a }, Later = { (4, 0, new(20, 30)), (6.5f, 0, new(12, 12)) } }; });
    }

    static readonly Package Statue = new() { Name = "Statue", Reflexes = { new(Act.HoldStill) } };
    static int[] Target(World w, UnitKind k, int n, float x, float y) => Enumerable.Range(0, n).Select(i => { var u = w.Spawn(k, 1, new(x, y + (i - (n - 1) / 2f) * (T[k].Radius * 2 + .3f)), Statue, MathF.PI); u.S = u.S.Clone(); u.S.Hp = u.Hp = 99999; return u.Id; }).ToArray();
    /// <summary>Attacks on enemies who stand still and cannot die, to see how the attackers place themselves.</summary>
    static IEnumerable<(string Name, Func<Case> Make)> Attacks()
    {
        foreach (var (k, n, foes) in new[] { (UnitKind.Rifle, 8, 1), (UnitKind.Rifle, 16, 1), (UnitKind.Rifle, 16, 6), (UnitKind.Rifle, 40, 8), (UnitKind.Rifle, 100, 12), (UnitKind.Brawler, 6, 1), (UnitKind.Brawler, 8, 1), (UnitKind.Brawler, 12, 3), (UnitKind.Runner, 12, 1), (UnitKind.Runner, 24, 4) })
            yield return ($"attack-{n}-{k}s-on-{foes}".ToLowerInvariant(), () => { var w = Ground(70, 40); var a = Block(w, k, n, 14, 20); Target(w, UnitKind.Rifle, foes, 34, 20); Go(w, a, new(34, 20), OrderKind.Attack); return new() { W = w, Squads = { a }, Seconds = 14 }; });
        foreach (var (n, foes) in new[] { (6, 1), (8, 1), (12, 3) })
            yield return ($"attack-{n}-brawlers-with-encircle-on-{foes}", () => { var w = Ground(70, 40); var a = Block(w, UnitKind.Brawler, n, 14, 20, 0, Packages.Encircle()); Target(w, UnitKind.Rifle, foes, 34, 20); Go(w, a, new(34, 20), OrderKind.Attack); return new() { W = w, Squads = { a }, Seconds = 14 }; });
        yield return ("attack-in-a-line-12", () => { var w = Ground(70, 40); var a = Enumerable.Range(0, 12).Select(i => w.Spawn(UnitKind.Rifle, 0, new(14 + i * 1.1f, 20)).Id).ToArray(); Target(w, UnitKind.Rifle, 3, 40, 20); Go(w, a, new(40, 20), OrderKind.Attack); return new() { W = w, Squads = { a }, Seconds = 14 }; });
        yield return ("attack-through-a-gap-16", () => { var w = Ground(90, 40, new Wall(31, 0, 2, 18), new Wall(31, 22, 2, 18)); var a = Block(w, UnitKind.Rifle, 16, 18, 20); Target(w, UnitKind.Rifle, 4, 40, 20); Go(w, a, new(40, 20), OrderKind.Attack); return new() { W = w, Squads = { a }, Seconds = 16 }; });
    }

    /// <summary>How soon and how many of the attackers get to hit, and from how many sides.</summary>
    static int Attack(string[] only)
    {
        Console.WriteLine($"{"attack",-32}{"first hit",10}{"half hitting",13}{"most hitting",13}{"at the end",12}{"sides",7}{"on average",12}{"front, degrees",16}");
        foreach (var (name, make) in Attacks().Where(m => only.Length == 0 || only.Any(m.Name.Contains)))
        {
            var c = make(); var w = c.W; int n = c.Squads[0].Length, most = 0, end = 0; float all = 0, first = 0, half = 0, sides = 0, wide = 0; var last = new Dictionary<int, int>(); var foes = w.Units.Where(u => u.Team == 1 && !u.S.Building).ToList(); int k = 0;
            for (int i = 0; i < c.Seconds * World.Rate; i++)
            {
                w.Step(); foreach (var e in w.Events) if (e.Kind is EvKind.Shot or EvKind.Melee) last[e.Unit] = i; int now = last.Values.Count(t => i - t < 60); if (now > 0 && first == 0) first = w.Time; if (now * 2 >= n && half == 0) half = w.Time; most = Math.Max(most, now); end = now; all += foes.Max(w.Sides) / (c.Seconds * World.Rate);
                if (i > (c.Seconds - 4) * World.Rate) { k++; sides += foes.Max(w.Sides); var mid = Sum(foes.Select(f => f.Pos)) / foes.Count; var a = c.Squads[0].Select(id => w.Get(id)!).Where(u => last.TryGetValue(u.Id, out int t) && i - t < 60).Select(u => MathF.Atan2(u.Pos.Y - mid.Y, -(u.Pos.X - mid.X)) * 57.3f).ToList(); if (a.Count > 0) wide += a.Max() - a.Min(); }
            }
            Console.WriteLine($"{name,-32}{first,10:0.0}{half,13:0.0}{most + "/" + n,13}{end + "/" + n,12}{sides / k,7:0.0}{all,12:0.0}{wide / k,16:0}");
        }
        return 0;
    }

    /// <summary>What it costs to stand close together: enemies hit by each lobber shell and each keg, for the same sixteen rifles in different order.</summary>
    static int Blasts()
    {
        static Package Loose(float apart) => new() { Name = "Apart", LeftAlone = { new(Act.Spread) { Value = apart }, new(Act.HoldStill) }, Attack = { new(Act.Spread) { Value = apart }, new(Act.HoldStill) } };
        Console.WriteLine($"{"sixteen rifles",-44}{"hit by a shell",16}{"lost to 9 shells",18}{"hit by a keg",14}{"lost to 4 kegs",16}");
        foreach (var (name, groups, rule) in new[] { ("as they arrive from a march", 1, 0f), ("split by hand in two", 2, 0f), ("split by hand in four", 4, 0f), ("a rule: spread out to 1", 1, 1f), ("a rule: spread out to 1.75", 1, 1.75f), ("a rule: spread out to 2.5", 1, 2.5f) })
        {
            string line = $"{name,-44}";
            foreach (bool kegs in new[] { false, true })
            {
                var w = Ground(80, 40); var a = Block(w, UnitKind.Rifle, 16, 12, 20, 0, rule > 0 ? Loose(rule) : null); foreach (int id in a) if (rule == 0) w.Get(id)!.Package = Loose(0); float full = a.Sum(id => w.Get(id)!.Hp);
                // Everyone marches there. Then, by hand, each part of the squad is sent a few steps its own way.
                Go(w, a, new(34, 20)); while (w.Tick == 0 || (w.Time < 40 && a.Any(id => w.Get(id)!.Order.Kind != OrderKind.Idle))) w.Step();
                if (groups > 1) { var by = a.OrderBy(id => MathF.Atan2(w.Get(id)!.Pos.Y - 20, w.Get(id)!.Pos.X - 34)).Chunk(16 / groups).ToArray(); for (int g = 0; g < groups; g++) { var mid = Sum(by[g].Select(id => w.Get(id)!.Pos)) / by[g].Length; Go(w, by[g], new Vector2(34, 20) + Vector2.Normalize(mid - new Vector2(34, 20)) * 3.5f); } }
                for (int i = 0; i < 90; i++) w.Step();
                int booms = 0, hits = 0;
                foreach (var u in w.Units.Where(u => u.Team == 0)) { u.S = u.S.Clone(); u.S.Hp = u.Hp = 9999; } float start = w.Units.Where(u => u.Team == 0).Sum(u => u.Hp);
                var foes = Enumerable.Range(0, kegs ? 4 : 3).Select(i => w.Spawn(kegs ? UnitKind.Keg : UnitKind.Lobber, 1, new Vector2(kegs ? 46 : 43.5f, 16 + i * 2.6f), kegs ? Packages.RollIn() : null, MathF.PI).Id).ToArray(); Go2(w, foes, new(34, 20));
                for (int i = 0; i < 16 * World.Rate && booms < (kegs ? 4 : 9); i++) { w.Step(); foreach (var e in w.Events) if (e.Kind is EvKind.ShellLanded or EvKind.Blast) booms++; else if (e.Kind == EvKind.Hit && w.Units.FirstOrDefault(u => u.Id == e.Unit)?.Team == 0) hits++; }
                line += $"{hits / MathF.Max(1, booms),16:0.0}{((start - w.Units.Where(u => u.Team == 0).Sum(u => u.Hp)) / full).ToString("P0").PadLeft(kegs ? 16 : 18)}"; if (kegs) line += $"   ({booms} went off)";
            }
            Console.WriteLine(line);
        }
        return 0;
    }
    static void Go2(World w, int[] ids, Vector2 to) => w.Issue(new(1, OrderKind.Attack, ids, to));

    public static int Run(string[] a)
    {
        if (a.FirstOrDefault() == "check") return Check(int.Parse(a.ElementAtOrDefault(1) ?? "40"));
        if (a.FirstOrDefault() == "blasts") return Blasts();
        if (a.FirstOrDefault() == "one") return One(a[1], a.Length > 2 ? int.Parse(a[2]) : 0, a.Contains("plain"));
        if (a.FirstOrDefault() == "attack") return Attack(a.Skip(1).ToArray());
        if (a.FirstOrDefault() == "fights") return Fights(a.Skip(1).ToArray());
        if (a.FirstOrDefault() == "film") return Film(a[1], a[2], a.Length > 3 ? float.Parse(a[3]) : .5f, a.Length > 4 ? int.Parse(a[4]) : 12, a.Length > 5 ? float.Parse(a[5]) : 0);
        Console.WriteLine($"{"march",-24}{"seconds",9}{"at best",9}{"walked",9}{"straight",9} | {"farthest from the middle",-26} | {"gap",6} | {"stuck",6} | {"alone",6} | off the spot");
        Console.WriteLine($"{"",-24}{"to settle",9}{"",9}{"each",9}{"line",9} | {"start",7}{"half way",10}{"end",8} | {"at end",6} | {"time",6} | {"time",6} |");
        foreach (var (name, make) in Marches().Where(m => a.Length == 0 || a.Any(m.Name.Contains)))
        {
            var c = make(); var w = c.W; w.Step(); var us = c.Squads.SelectMany(s => s).Select(id => w.Get(id)!).ToList(); var squad = c.Squads.Select(s => s.Select(id => w.Get(id)!).ToList()).ToList(); var goals = c.Squads.Select((s, k) => c.Later.LastOrDefault(l => l.Squad == k) is { At: > 0 } l ? l.To : w.Get(s[0])!.Order.Kind == OrderKind.Idle ? (Vector2?)null : Sum(s.Select(id => w.Get(id)!.Order.Point)) / s.Length).ToList();
            var from = us.ToDictionary(u => u, u => u.Pos); var walked = us.ToDictionary(u => u, _ => 0f); float stuck = 0, alone = 0, wantTime = 0, all = 0, start = squad.Max(Far), half = 0; int last = 0; var moving = us.Where(u => u.Order.Kind != OrderKind.Idle).ToHashSet(); float best = moving.Max(u => Vector2.Distance(u.Pos, u.Order.Point) / u.S.Speed);
            for (int i = 0; i < c.Seconds * World.Rate; i++)
            {
                foreach (var l in c.Later) if (i == (int)(l.At * World.Rate)) Go(w, c.Squads[l.Squad], l.To);
                w.Step();
                foreach (var u in us) { float d = Vector2.Distance(u.Pos, u.Prev); walked[u] += d; all++; if (u.Order.Kind != OrderKind.Idle) { last = i; wantTime++; if (d < u.S.Speed * World.Dt * .3f && Vector2.Distance(u.Pos, u.Order.Point) > .3f) stuck++; } if (!us.Any(o => o != u && World.Gap(u, o) < 3)) alone++; }
                if (half == 0 && i > best * World.Rate / 2) half = squad.Max(Far);
                if (us.All(u => u.Order.Kind == OrderKind.Idle) && c.Later.All(l => l.At * World.Rate < i)) break;
            }
            float off = squad.Zip(goals).Where(x => x.Second != null).Select(x => Vector2.Distance(Sum(x.First.Select(u => u.Pos)) / x.First.Count, x.Second!.Value)).DefaultIfEmpty(0).Max();
            float gap = us.Average(u => us.Where(o => o != u).Min(o => World.Gap(u, o)));
            Console.WriteLine($"{name,-24}{last / 30f,9:0.0}{best,9:0.0}{moving.Average(u => walked[u]),9:0.0}{moving.Average(u => Vector2.Distance(from[u], u.Pos)),9:0.0} | {start,7:0.0}{half,10:0.0}{squad.Max(Far),8:0.0} | {gap,6:0.00} | {stuck / MathF.Max(1, wantTime),6:P0} | {alone / all,6:P0} | {off:0.00}");
        }
        return 0;
    }
    // ---------------------------------------------------------------- keeping together in a fight

    static Rule R(Act a, float v = 0, params Condition[] c) => new(a, c) { Value = v };
    static Rule Of(Act a, UnitKind k, params Condition[] c) => new(a, c) { Type = k };
    static readonly Package Stand = new() { Name = "Stands against runners", Attack = { Of(Act.AimType, UnitKind.Runner, new Condition(Cond.EnemyWithin, 5, UnitKind.Runner)), R(Act.AimNearest), R(Act.Chase, .1f, new Condition(Cond.Reloading), new Condition(Cond.EnemyWithin, 5, UnitKind.Runner)), R(Act.BackAway, 4.5f, new Condition(Cond.Reloading), new Condition(Cond.NoEnemyWithin, 5, UnitKind.Runner)), R(Act.Shoot) } };

    /// <summary>Unattended fights with packages that back away: who wins, and how well the squads keep together while enemies are near.</summary>
    static int Fights(string[] only)
    {
        Stand.LeftAlone = Stand.Attack.Select(r => r.Clone()).ToList(); int copies = 48; Console.WriteLine($"{"fight",-18}{"package",-26}{"won",9}{"seconds",9}{"left",7}{"farthest",10}{"alone",8}{"touching",10}");
        foreach (string id in new[] { "overrun", "two-fronts", "short-leash", "change-of-plan", "stop-running", "three-fronts" }) foreach (var p in new[] { Packages.Kite(), Stand })
        {
            if (only.Length > 0 && !only.Contains(id)) continue; var s = Campaign.All.First(x => x.Id == id);
            var r = Runner.Map(Enumerable.Range(0, copies + 1).ToList(), i =>
            {
                float far = 0, alone = 0, touch = 0; int n = 0, k = 0, left = 0;
                var o = Runner.Alone(s, T, q => q.Kind == UnitKind.Brawler ? Packages.Encircle() : p, (ulong)Math.Max(1, i), i == 0 ? 0 : .4f, w =>
                {
                    left = w.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()); if (w.Tick % 6 != 0) return;
                    foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle).GroupBy(u => u.Tag)) { var us = g.ToList(); if (us.Count < 3 || us.Min(u => u.SinceEnemy) > .5f) continue; far += Far(us); n++; foreach (var u in us) { k++; float near = us.Where(m => m != u).Min(m => World.Gap(u, m)); if (near > 3) alone++; if (near < .15f) touch++; } }
                });
                return (o.Win, o.Secs, left, Far: n == 0 ? 0 : far / n, Alone: k == 0 ? 0 : alone / k, Touch: k == 0 ? 0 : touch / k);
            });
            var v = r.Skip(1).ToList(); Console.WriteLine($"{id,-18}{p.Name,-26}{v.Count(x => x.Win) + "/" + copies + (r[0].Win ? " W" : " -"),9}{v.Average(x => x.Secs),9:0.0}{v.Average(x => x.left),7:0.0}{v.Average(x => x.Far),10:0.0}{v.Average(x => x.Alone),8:P0}{v.Average(x => x.Touch),10:P0}");
        }
        return 0;
    }

    /// <summary>One fight or drill, once: how it ends, and how both sides stand every few seconds.</summary>
    static int One(string id, int copy, bool plain)
    {
        void Say(World w) { if (w.Tick % 90 == 1 || w.Winner >= 0) Console.WriteLine($"{w.Time,5:0.0}s  us {w.Units.Count(u => u.Team == 0),2} hp {w.Units.Where(u => u.Team == 0).Sum(u => u.Hp),5:0}   them {w.Units.Count(u => u.Team == 1),2} hp {w.Units.Where(u => u.Team == 1).Sum(u => u.Hp),5:0}   {string.Join("  ", w.StartGroups.Select(g => (g.Key, Us: g.Value.Select(w.Get).Where(u => u != null).ToList())).Where(g => g.Us.Count > 0).Select(g => $"{g.Key}: {g.Us.Count} at {g.Us.Average(u => u!.Pos.X):0},{g.Us.Average(u => u!.Pos.Y):0} {g.Us[0]!.Order.Kind}"))}"); }
        if (Campaign.All.FirstOrDefault(s => s.Id == id) is { } c) { var w = Solutions.Run(c, (ulong)Math.Max(1, copy), copy == 0 ? 0 : .4f, plain ? _ => null : null, plain ? null : Solutions.For[id], null, Say); Console.WriteLine(w.Winner == 0 ? "WON" : "LOST"); return 0; }
        if (Challenges.All.FirstOrDefault(s => s.Id == id) is { } h) { var w = ChallengeSolutions.Run(h, plain ? [] : ChallengeSolutions.For[id], (ulong)Math.Max(1, copy), copy == 0 ? 0 : .4f, null, Say); Console.WriteLine(w.Winner == 0 ? "WON" : "LOST"); return 0; }
        var d = Drills.All.First(x => x.Id == id); var r = d.Fight(plain ? null : d.Answer).Run(T, (ulong)copy); Console.WriteLine(r); return 0;
    }

    /// <summary>
    /// Everything that must stay true when movement changes: each fight's worked answer wins, each drill's starter fails and its answer passes.
    /// Shares are of shifted starts. Drills are short, so they always get at least 24: one lucky start says nothing.
    /// </summary>
    static int Check(int copies)
    {
        var bad = new List<string>(); var line = new List<string>();
        foreach (var s in Campaign.All)
        {
            var r = Runner.Map(Enumerable.Range(0, copies + 1).ToList(), i => { Interlocked.Increment(ref Runner.Fights); return Solutions.Run(s, (ulong)Math.Max(1, i), i == 0 ? 0 : .4f, null, Solutions.For[s.Id]).Winner == 0; });
            bool plain = Solutions.Run(s, 1, 0, _ => null).Winner == 0; line.Add($"{s.Id} {(r[0] ? "W" : "LOST")} {r.Skip(1).Count(x => x)}/{copies}{(plain ? " PLAIN WINS" : "")}"); if (!r[0] || plain) bad.Add(s.Id);
        }
        Console.WriteLine("answers: " + string.Join("  ", line)); line.Clear();
        foreach (var s in Challenges.All)
        {
            var r = Runner.Map(Enumerable.Range(0, 9).ToList(), i => ChallengeSolutions.Run(s, ChallengeSolutions.For[s.Id], (ulong)Math.Max(1, i), i == 0 ? 0 : .4f).Winner == 0);
            bool plain = ChallengeSolutions.Run(s, []).Winner == 0; line.Add($"{s.Id} {(r[0] ? "W" : "LOST")} {r.Skip(1).Count(x => x)}/8{(plain ? " PLAIN WINS" : "")}"); if (!r[0] || plain) bad.Add(s.Id);
        }
        Console.WriteLine("goals:   " + string.Join("  ", line)); line.Clear();
        copies = Math.Max(copies, 24);
        foreach (var d in Drills.All)
        {
            var f = d.Fight(); var g = d.Fight(d.Answer); bool starts = f.Run(T).Passed, ends = g.Run(T).Passed; var all = Runner.Map(Enumerable.Range(0, copies * 2).ToList(), i => (i < copies ? f : g).Run(T, (ulong)(i % copies + 1)).Passed); int x = 100 * all.Take(copies).Count(p => p) / copies, y = 100 * all.Skip(copies).Count(p => p) / copies;
            line.Add($"{d.Id} {x}%/{y}%{(starts ? " STARTER PASSES" : "")}{(ends ? "" : " ANSWER FAILS")}"); if (starts || !ends || x > 50 || y < 80) bad.Add("drill " + d.Id);
        }
        Console.WriteLine("drills:  (how often the starting package passes / the answer passes)  " + string.Join("  ", line)); Console.WriteLine("broken:  " + (bad.Count == 0 ? "nothing" : string.Join(", ", bad))); return bad.Count;
    }

    static Vector2 Sum(IEnumerable<Vector2> v) => v.Aggregate(Vector2.Zero, (a, b) => a + b);
    static float Far(List<Unit> us) { var m = Sum(us.Select(u => u.Pos)) / us.Count; return us.Max(u => Vector2.Distance(u.Pos, m)); }

    // ---------------------------------------------------------------- pictures

    /// <summary>One picture made of small ones, each a little later than the last, seen from straight above.</summary>
    static int Film(string name, string file, float every, int frames, float from = 0)
    {
        // "fight:overrun", "goal:before-the-bell" and "drill:the-count" show their worked answer, "plain:..." the same without one.
        if (name.Split(':') is [var what, var id, ..] parts)
        {
            bool plain = parts.Length > 2; var shots = new List<(float, List<(Vector2 P, float R, int Team, bool Fires, Vector2 To, float Face)>)>(); Map? map = null;
            void See(World w) { map = w.Map; if (w.Time >= from && shots.Count < frames && (w.Tick - 1) % (int)(every * World.Rate) == 0) shots.Add((w.Time, Snap(w))); }
            if (what == "fight") Solutions.Run(Campaign.All.First(s => s.Id == id), 1, 0, plain ? _ => null : null, plain ? null : Solutions.For[id], null, See);
            else if (what == "goal") ChallengeSolutions.Run(Challenges.All.First(s => s.Id == id), plain ? [] : ChallengeSolutions.For[id], 1, 0, null, See);
            else { var d = Drills.All.First(x => x.Id == id); var r = new LabRun(d.Fight(plain ? null : d.Answer), T, 0); while (!r.Over) { r.Step(); See(r.W); } }
            Draw(file, map!, shots); Console.WriteLine(file); return 0;
        }
        var c = Marches().Concat(Attacks()).First(m => m.Name == name).Make(); var w = c.W; var pics = new List<(float, List<(Vector2 P, float R, int Team, bool Fires, Vector2 To, float Face)>)>();
        for (int i = 0; pics.Count < frames; i++) { foreach (var l in c.Later) if (i == (int)(l.At * World.Rate)) Go(w, c.Squads[l.Squad], l.To); if (i % (int)(every * World.Rate) == 0) pics.Add((w.Time, Snap(w))); w.Step(); }
        Draw(file, w.Map, pics); Console.WriteLine(file); return 0;
    }
    public static List<(Vector2 P, float R, int Team, bool Fires, Vector2 To, float Face)> Snap(World w) => w.Units.Select(u => (u.Pos, u.S.Radius, u.Team, u.Phase != Phase.Ready, u.MoveTo ?? u.Pos, u.Facing)).ToList();

    /// <summary>All pictures share one frame, just big enough for everything that ever happens in them.</summary>
    public static void Draw(string file, Map map, List<(float Time, List<(Vector2 P, float R, int Team, bool Fires, Vector2 To, float Face)> Us)> pics, int cols = 3)
    {
        var pts = pics.SelectMany(p => p.Us).Where(u => u.R < 1.2f).Select(u => u.P).ToList(); float x0 = MathF.Max(0, pts.Min(p => p.X) - 1.5f), x1 = MathF.Min(map.Width, pts.Max(p => p.X) + 1.5f), y0 = MathF.Max(0, pts.Min(p => p.Y) - 1.5f), y1 = MathF.Min(map.Height, pts.Max(p => p.Y) + 1.5f);
        float px = MathF.Min(1600f / cols / (x1 - x0), 34); int cw = (int)((x1 - x0) * px), ch = (int)((y1 - y0) * px), rows = (pics.Count + cols - 1) / cols, W = cols * (cw + 4), H = rows * (ch + 4); var img = new byte[W * H * 3];
        void Dot(int x, int y, int cx, int cy, (byte, byte, byte) c) { if (x < 0 || y < 0 || x >= cw || y >= ch) return; int i = ((cy + y) * W + cx + x) * 3; (img[i], img[i + 1], img[i + 2]) = c; }
        for (int k = 0; k < pics.Count; k++)
        {
            int cx = k % cols * (cw + 4), cy = k / cols * (ch + 4);
            for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) { var p = new Vector2(x0 + x / px, y0 + y / px); bool wall = map.Walls.Any(b => p.X > b.X && p.X < b.X + b.W && p.Y > b.Y && p.Y < b.Y + b.H); Dot(x, y, cx, cy, wall ? ((byte)95, (byte)90, (byte)85) : ((byte)28, (byte)30, (byte)33)); }
            for (int s = 0; s <= pics[k].Time * 4 && s * 3 < cw; s++) for (int y = 0; y < 5; y++) Dot(s * 3 + 2, y + 2, cx, cy, (240, 200, 90)); // one tick for each quarter of a second
            foreach (var u in pics[k].Us)
            {
                var col = u.Team == 0 ? (u.Fires ? ((byte)255, (byte)245, (byte)170) : ((byte)90, (byte)170, (byte)255)) : u.Fires ? ((byte)255, (byte)190, (byte)120) : ((byte)230, (byte)80, (byte)70); float r = u.R * px; var m = new Vector2((u.P.X - x0) * px, (u.P.Y - y0) * px);
                for (int y = (int)(m.Y - r); y <= m.Y + r; y++) for (int x = (int)(m.X - r); x <= m.X + r; x++) if (Vector2.DistanceSquared(new(x, y), m) <= r * r) Dot(x, y, cx, cy, col);
                for (float s = 0; s < r; s++) Dot((int)(m.X + MathF.Cos(u.Face) * s), (int)(m.Y + MathF.Sin(u.Face) * s), cx, cy, (10, 10, 12));
            }
        }
        Png(file, img, W, H);
    }
    static void Png(string file, byte[] rgb, int w, int h)
    {
        using var f = File.Create(file); f.Write([137, 80, 78, 71, 13, 10, 26, 10]); var raw = new byte[h * (w * 3 + 1)]; for (int y = 0; y < h; y++) Array.Copy(rgb, y * w * 3, raw, y * (w * 3 + 1) + 1, w * 3);
        var z = new MemoryStream(); using (var d = new ZLibStream(z, CompressionLevel.Fastest, true)) d.Write(raw); byte[] Big(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        void Chunk(string t, byte[] data) { var body = System.Text.Encoding.ASCII.GetBytes(t).Concat(data).ToArray(); f.Write(Big(data.Length)); f.Write(body); uint c = ~0u; foreach (byte b in body) { c ^= b; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; } f.Write(Big((int)~c)); }
        Chunk("IHDR", [.. Big(w), .. Big(h), 8, 2, 0, 0, 0]); Chunk("IDAT", z.ToArray()); Chunk("IEND", []);
    }
}
