using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The same two armies under each flag: which ways of fighting a captain punishes, how hard, and how much a person who looks at him gains.</summary>
public static class CaptainProbe
{
    static List<Package> Ways => CaptainWays.All;

    public static Tuning Tuned(IEnumerable<string> args)
    {
        var t = new Tuning(); foreach (var a in args) if (a.Split('=') is [var n, var v] && typeof(Tuning).GetField(n) is { } f && f.FieldType == typeof(float)) f.SetValue(t, float.Parse(v)); return t;
    }

    static Scenario Make(UnitKind ours, int us, UnitKind theirs, int them, Flag f)
    {
        var s = new Scenario { Id = $"{us}v{them}{f}", Width = 48, Height = 32, TimeLimit = 120 }; s.Squads.Add(new(0, ours, us, 14, 16) { Group = 1 });
        s.Squads.Add(new(1, theirs, them, 38, 16) { Attack = new(12, 16), Delay = 1, Package = theirs == UnitKind.Rifle ? Packages.Behind() : theirs == UnitKind.Shieldbearer ? Packages.Wall() : Packages.Chaser(), Captain = f }); return s;
    }

    /// <summary>What one fight says about the first horn: when it went up, and the share of the army lost while they charged.</summary>
    record struct Look(bool Win, bool Horn, float Lost, float Left, float At);

    /// <param name="react">Seconds after the horn goes up that the player changes package, or below zero for never.</param>
    static Look One(Scenario s, Tuning t, Package first, Package? then, float react, ulong seed, bool snipe = false, bool run = false)
    {
        var w = s.Build(t, seed, seed == 0 ? 0 : .4f, q => q.Team == 0 ? first : q.Package); int raised = -1, blown = -1, n0 = 0, n1 = -1, all = w.Units.Count(u => u.Team == 0); bool done = false, back = false; float left = 0;
        int[] Mine() => w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(); void Go(int[] us) { if (us.Length > 0 && w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.DistanceSquared(u.Pos, w.Get(us[0])!.Pos)) is { } foe) w.Issue(new(0, OrderKind.Attack, us, foe.Pos)); } Go(Mine());
        while (w.Winner < 0)
        {
            if (w.Tick % 15 == 0) Go(w.Units.Where(u => u.Team == 0 && u.Order.Kind == OrderKind.Idle).Select(u => u.Id).ToArray());
            if (raised >= 0 && !done && react >= 0 && w.Tick >= raised + react * World.Rate) { done = true; if (snipe && w.Units.Find(u => u.IsCaptain) is { } c) w.Issue(new(0, OrderKind.AttackUnit, Mine(), c.Pos, c.Id)); if (then != null) w.Issue(new(0, OrderKind.Idle, Mine(), SetsPackage: true, Package: then)); }
            // Told to run, they run until the charge is over, and only then fight on.
            if (done && run && !back) { if (w.Units.Any(u => u.Charge > 0) || w.Horns.Any(h => h.Raised)) { if (w.Tick % 6 == 0) foreach (int id in Mine()) if (w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.DistanceSquared(u.Pos, w.Get(id)!.Pos)) is { } foe) { var me = w.Get(id)!; var d = Vector2.Normalize(me.Pos - foe.Pos + new Vector2(.01f, 0)); w.Issue(new(0, OrderKind.Move, [id], w.Map.Clamp(me.Pos + d * 4, 1))); } } else { back = true; Go(Mine()); } }
            w.Step(); foreach (var e in w.Events) if (e.Kind == EvKind.HornRaised && raised < 0) raised = w.Tick; else if (e.Kind == EvKind.HornBlown && blown < 0) { blown = w.Tick; n0 = w.Units.Count(u => u.Team == 0); }
            if (blown >= 0 && n1 < 0 && w.Tick >= blown + (t.ChargeTime + .3f) * World.Rate) n1 = w.Units.Count(u => u.Team == 0);
        }
        left = w.Units.Count(u => u.Team == 0) / (float)all; if (blown >= 0 && n1 < 0) n1 = w.Units.Count(u => u.Team == 0); return new(w.Winner == 0, blown >= 0, blown < 0 ? 0 : (n0 - n1) / (float)all, left, raised < 0 ? 0 : raised * World.Dt);
    }

    static string Pct(float v) => $"{v * 100:0}%";

    /// <summary>One line for a set of numbers: what each kind of player gets out of the same fight under either flag.</summary>
    static void Line(string name, Tuning t, UnitKind ours, int us, UnitKind theirs, int them, int tries, Package kite, Package hold)
    {
        Look[] Of(Flag f, Package a, Package? b, float d, bool snipe = false, bool run = false) => Runner.Map(Enumerable.Range(1, tries).ToList(), k => One(Make(ours, us, theirs, them, f), t, a, b, d, (ulong)k, snipe, run));
        string S(Look[] l) => $"{l.Average(x => x.Win ? 100f : 0),4:0} {(l.Any(x => x.Horn) ? l.Where(x => x.Horn).Average(x => x.Lost * 100).ToString("0") : "-"),3} "; var kiteRule = Ways.First(p => p.Name == "Kite, stand at horn"); var holdRule = Ways.First(p => p.Name == "Hold, run at horn");
        Console.WriteLine($"{name,-44}{S(Of(Flag.None, kite, null, -1))}{S(Of(Flag.None, hold, null, -1))}| {S(Of(Flag.Hound, hold, null, -1))}| {S(Of(Flag.Hound, kite, null, -1))}| {S(Of(Flag.Hound, kiteRule, null, -1))}| {S(Of(Flag.Hound, kite, hold, .4f))}{S(Of(Flag.Hound, kite, hold, .55f))}{S(Of(Flag.Hound, kite, hold, .8f))}{S(Of(Flag.Hound, kite, hold, 1.5f))}{S(Of(Flag.Hound, kite, hold, .55f, false, true))}{S(Of(Flag.Hound, kite, null, .8f, true))}|| {S(Of(Flag.Ram, kite, null, -1))}| {S(Of(Flag.Ram, hold, null, -1))}| {S(Of(Flag.Ram, holdRule, null, -1))}| {S(Of(Flag.Ram, hold, kite, .4f))}{S(Of(Flag.Ram, hold, kite, .55f))}{S(Of(Flag.Ram, hold, kite, .8f))}{S(Of(Flag.Ram, hold, kite, 1.5f))}{S(Of(Flag.Ram, hold, kite, .55f, false, true))}{S(Of(Flag.Ram, hold, null, .8f, true))}");
    }
    const string Head = "(won %, army lost to the first charge %)      no flag            | HOUND: hold| kite    | kite+rule | press hold .4    .55      .8      1.5     run .55 snipe .8|| RAM: kite| hold     | hold+rule| press kite .4    .55      .8      1.5     run .55 snipe .8";

    /// <summary>Tries sets of numbers from a file or the command line, one set per argument: "HornRaise=0.9 ChargeTime=3".</summary>
    static void Sweep(string[] sets, UnitKind ours, int us, UnitKind theirs, int them, int tries)
    {
        var kite = Ways.First(p => p.Name == "Kite 5.75"); Console.WriteLine($"{us} {ours}s v {them} {theirs}s, {tries} each\n{Head}"); foreach (var set in sets) Line(set, Tuned(set.Split(' ')), ours, us, theirs, them, tries, kite, Packages.HoldTheLine());
    }

    /// <summary>How much ground each way of fighting gives in a captain's eyes, from the moment he has watched long enough. He never blows here.</summary>
    static void Eyes(Tuning t, UnitKind ours, int us, UnitKind theirs, int them, int tries)
    {
        t.HornRest = 1e6f; Console.WriteLine($"{"share giving ground: lowest tenth, a quarter, half, three quarters, highest tenth",-22}\n");
        foreach (var p in Ways)
        {
            var all = Runner.Map(Enumerable.Range(1, tries).ToList(), k =>
            {
                var w = Make(ours, us, theirs, them, Flag.Hound).Build(t, (ulong)k, .4f, q => q.Team == 0 ? p : q.Package); foreach (var h in w.Horns) h.Rest = 1e6f; var seen = new List<float>();
                while (w.Winner < 0) { if (w.Tick % 15 == 0) { var idle = w.Units.Where(u => u.Team == 0 && u.Order.Kind == OrderKind.Idle).Select(u => u.Id).ToArray(); if (idle.Length > 0 && w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.DistanceSquared(u.Pos, w.Get(idle[0])!.Pos)) is { } foe) w.Issue(new(0, OrderKind.Attack, idle, foe.Pos)); } w.Step(); if (w.Horns.Count > 0 && w.Horns[0] is { } g && g.Watched >= t.HornPatience && w.Get(g.Captain) != null) seen.Add(g.Giving); }
                return seen;
            }).SelectMany(x => x).OrderBy(x => x).ToList();
            float At(float q) => all.Count == 0 ? -1 : all[(int)((all.Count - 1) * q)]; Console.WriteLine($"{p.Name,-22}{At(.1f),7:0.00}{At(.25f),7:0.00}{At(.5f),7:0.00}{At(.75f),7:0.00}{At(.9f),7:0.00}   at least .4: {Pct(all.Count(x => x >= .4f) / (float)Math.Max(1, all.Count)),4}  under .25: {Pct(all.Count(x => x < .25f) / (float)Math.Max(1, all.Count)),4}  under .15: {Pct(all.Count(x => x < .15f) / (float)Math.Max(1, all.Count)),4}");
        }
    }

    /// <summary>The best single package a search can find for this one fight, on starts it was not chosen on.</summary>
    static void Hunt(Tuning t, UnitKind ours, int us, UnitKind theirs, int[] them, int tries, float seconds)
    {
        foreach (int n in them) foreach (var f in new[] { Flag.Hound, Flag.Ram })
        {
            var found = Search.Solve(Make(ours, us, theirs, n, f), t, seconds); var p = found.Best!.For(1)!; var l = Runner.Map(Enumerable.Range(1001, tries).ToList(), k => One(Make(ours, us, theirs, n, f), t, p, null, -1, (ulong)k));
            Console.WriteLine($"{us} v {n} {f,-6} best of {found.Tried} packages: {Pct(l.Average(x => x.Win ? 1f : 0))} won, {Pct(l.Average(x => x.Left))} left, a charge in {Pct(l.Average(x => x.Horn ? 1f : 0))}\n{string.Join("\n", Genes.Words(p, "    "))}");
        }
    }

    /// <summary>The same fight for a careful person who baits, and for the packages, with everybody carrying them.</summary>
    static void Bait(Tuning t, UnitKind ours, int us, UnitKind theirs, int[] them, int tries, bool trace)
    {
        var kite = Packages.Kite(5.75f); var strike = theirs is UnitKind.Brawler or UnitKind.Shieldbearer ? kite : Packages.HoldTheLine(); Package After(Flag f) => f == Flag.Hound ? Packages.HoldTheLine() : kite; World New(int n, Flag f, int k) => Make(ours, us, theirs, n, f).Build(t, (ulong)k, .4f, q => q.Team == 0 ? null : q.Package);
        if (trace) foreach (var f in new[] { Flag.Hound, Flag.Ram }) foreach (bool bot in new[] { false, true })
        {
            Console.WriteLine($"{f}, {(bot ? "the simulated player" : "bait and strike")}"); int lone = 0; string S(World w, int team) { var l = w.Units.Where(u => u.Team == team && u.Id != lone).ToList(); return l.Count == 0 ? "-" : $"{l.Count} at {l.Average(u => u.Pos.X):0},{l.Average(u => u.Pos.Y):0} hp {l.Sum(u => u.Hp):0}"; }
            void Say(World w)
            {
                foreach (var e in w.Events) if (e.Kind is EvKind.HornRaised or EvKind.HornBlown or EvKind.HornLowered) Console.WriteLine($"  {w.Time,5:0.0} {e.Kind}");
                if (w.Tick % 30 == 0) Console.WriteLine($"  {w.Time,5:0.0} us {S(w, 0)}{(w.Get(lone) is { } b ? $", bait at {b.Pos.X:0},{b.Pos.Y:0} {b.Order.Kind}" : "")} | them {S(w, 1)} {(w.Units.Any(u => u.Charge > 0) ? "charging" : w.Units.Any(u => u.Worn > 0) ? "worn" : "")}");
            }
            World end;
            if (!bot) end = Baiter.Play(New(them[0], f, 1), strike, After(f), Say);
            else
            {
                var s = Make(ours, us, theirs, them[0], f); s.Given.Add(kite); s.Given.Add(Packages.HoldTheLine()); end = s.Build(t, 1, 0, q => q.Team == 0 ? null : q.Package);
                var man = new HumanBot(s, BotSkill.Good, new() { Baits = true, Wait = true, Use = new Dictionary<int, PackageUse> { [HumanBot.KeyOf(1, ours, false)] = f == Flag.Hound ? new(0, 1, SwapWhen.FacingHound) : new(1, 0, SwapWhen.FacingRam) } }, 1);
                while (end.Winner < 0) { int before = end.Log.Count; man.Act(end); end.Step(); foreach (var x in end.Log.Skip(before)) Console.WriteLine($"        {end.Time,5:0.0} {x.Cmd.Kind} {(x.Cmd.SetsPackage ? x.Cmd.Package?.Name ?? "no package" : $"{x.Cmd.Point.X:0},{x.Cmd.Point.Y:0}")} for {x.Cmd.Units.Length}"); lone = man.Bait; Say(end); }
            }
            Console.WriteLine(end.Winner == 0 ? "  won" : "  lost");
        }
        foreach (int n in them) foreach (var f in new[] { Flag.Hound, Flag.Ram })
        {
            var all = Runner.Map(Enumerable.Range(1, tries).ToList(), k => { var w = Baiter.Play(New(n, f, k), strike, After(f)); return (Win: w.Winner == 0, Left: w.Units.Count(u => u.Team == 0) / (float)us); });
            // The simulated player with good hands: with the right key for the flag, and by hand, each without and with a bait.
            var sc = Make(ours, us, theirs, n, f); sc.Given.Add(kite); sc.Given.Add(Packages.HoldTheLine()); int key = HumanBot.KeyOf(1, ours, false); var keys = new Dictionary<int, PackageUse> { [key] = f == Flag.Hound ? new(0, 1, SwapWhen.FacingHound) : new(1, 0, SwapWhen.FacingRam) };
            string Bot(BotPlan p) => Pct(Runner.Map(Enumerable.Range(1, tries).ToList(), k => HumanBot.Play(sc, t, BotSkill.Good, p, k).Winner == 0 ? 1f : 0).Average());
            var best = Ways.Select(p => (p.Name, L: Runner.Map(Enumerable.Range(1, tries).ToList(), k => One(Make(ours, us, theirs, n, f), t, p, null, -1, (ulong)k)))).OrderByDescending(x => x.L.Average(l => l.Win ? 1f : 0)).ThenByDescending(x => x.L.Average(l => l.Left)).Take(3).ToList();
            Console.WriteLine($"{us} v {n} {f,-6} bait and strike: {Pct(all.Average(x => x.Win ? 1f : 0)),5} won, {Pct(all.Average(x => x.Left))} left | good player: right key {Bot(new() { Use = keys })}, and a bait {Bot(new() { Use = keys, Baits = true, Wait = true })}, by hand {Bot(new())}, and a bait {Bot(new() { Baits = true, Wait = true })} | best packages: {string.Join(", ", best.Select(b => $"{b.Name} {Pct(b.L.Average(l => l.Win ? 1f : 0))} ({Pct(b.L.Average(l => l.Left))} left)"))}");
        }
    }

    public static void Run(string[] args)
    {
        var t = Tuned(args); int us = 11; int[] them = [6]; UnitKind ours = UnitKind.Rifle, theirs = UnitKind.Brawler; int tries = 24; string[]? rows = null;
        foreach (var a in args) if (a.Split('=') is [var n, var v]) switch (n) { case "us": us = int.Parse(v); break; case "them": them = v.Split(',').Select(int.Parse).ToArray(); break; case "ours": ours = Enum.Parse<UnitKind>(v); break; case "theirs": theirs = Enum.Parse<UnitKind>(v); break; case "tries": tries = int.Parse(v); break; case "rows": rows = v.Split(','); break; }
        Console.WriteLine($"{us} {ours}s against {string.Join(", ", them)} {theirs}s, {tries} shifted starts each. {string.Join(" ", args.Where(a => typeof(Tuning).GetField(a.Split('=')[0]) != null))}");
        if (args.Contains("hunt")) { Hunt(t, ours, us, theirs, them, tries, float.TryParse(args.FirstOrDefault(a => a.StartsWith("for="))?[4..], out float secs) ? secs : 25); return; }
        if (args.Contains("bait")) { Bait(t, ours, us, theirs, them, tries, args.Contains("trace")); return; }
        if (args.Contains("eyes")) { Eyes(t, ours, us, theirs, them[0], tries); return; }
        if (args.Contains("sweep")) { Sweep(args.Where(a => a.Contains(' ') || a == "" || typeof(Tuning).GetField(a.Split('=')[0]) != null).ToArray(), ours, us, theirs, them[0], tries); return; }
        if (args.Contains("react")) { React(t, ours, us, theirs, them[0], tries); return; }
        // Won, how often he blew at all, and how much of the army was lost while the first charge lasted.
        Console.WriteLine($"{"",-22}{string.Concat(them.Select(n => $"| {n,-8}{"none",6}{"hound",8}{"ram",8}   horns h/r   lost to the first charge h/r "))}");
        foreach (var p in Ways.Where(p => rows == null || rows.Any(p.Name.StartsWith)))
        {
            var cells = them.Select(n => new[] { Flag.None, Flag.Hound, Flag.Ram }.Select(f => Runner.Map(Enumerable.Range(1, tries).ToList(), k => One(Make(ours, us, theirs, n, f), t, p, null, -1, (ulong)k))).ToArray()).ToList();
            Console.WriteLine($"{p.Name,-22}{string.Concat(cells.Select(c => $"| {"",-8}{Pct(c[0].Average(x => x.Win ? 1f : 0)),6}{Pct(c[1].Average(x => x.Win ? 1f : 0)),8}{Pct(c[2].Average(x => x.Win ? 1f : 0)),8}   {Pct(c[1].Average(x => x.Horn ? 1f : 0)),5} {Pct(c[2].Average(x => x.Horn ? 1f : 0)),5}   {Lost(c[1]),5} {Lost(c[2]),5}                "))}");
        }
        static string Lost(Look[] l) => l.Any(x => x.Horn) ? Pct(l.Where(x => x.Horn).Average(x => x.Lost)) : "-";
    }

    /// <summary>A person who started on the wrong foot: what changing package some time after the horn goes up is worth.</summary>
    static void React(Tuning t, UnitKind ours, int us, UnitKind theirs, int them, int tries)
    {
        var kite = Ways.First(p => p.Name == "Kite 5.75"); var hold = Packages.HoldTheLine(); float[] late = [-1, 0, .4f, .55f, .7f, .9f, 1.2f, 2f];
        Console.WriteLine($"{"horn up for",-34}{string.Concat(late.Select(d => $"{(d < 0 ? "never" : $"{d:0.0#} s"),13}"))}\n(won, and the share of the army lost while the first charge lasted)");
        foreach (float up in new[] { .5f, .7f, .9f, 1.1f, 1.4f })
        {
            t.HornRaise = up; foreach (var (name, f, a, b, snipe) in new[] { ("hound: on Kite, press Hold", Flag.Hound, kite, hold, false), ("ram: on Hold, press Kite", Flag.Ram, hold, kite, false), ("hound: on Kite, shoot captain", Flag.Hound, kite, (Package?)null, true), ("ram: on Hold, shoot captain", Flag.Ram, hold, null, true) })
                Console.WriteLine($"{up:0.0} {name,-30}{string.Concat(late.Select(d => { var l = Runner.Map(Enumerable.Range(1, tries).ToList(), k => One(Make(ours, us, theirs, them, f), t, a, b, d, (ulong)k, snipe)); return $"{Pct(l.Average(x => x.Win ? 1f : 0)),7}{(l.Any(x => x.Horn) ? Pct(l.Where(x => x.Horn).Average(x => x.Lost)) : "-"),6}"; }))}");
        }
    }
}
