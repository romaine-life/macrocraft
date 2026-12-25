using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The later fights, judged: lost by plain attack-move, winnable with the worked answer, and not all beaten by the best single package.</summary>
public static class ChallengeReport
{
    /// <summary>The worked answer to one fight (or plain attack-move), told every few seconds: who is left, where, and how the objective stands. With a number, one of the slightly shifted copies. With the name of a package the fight gives, everyone carries it and nobody steers.</summary>
    public static void Trace(string id, int every, bool plain, ulong shifted = 0, string? all = null)
    {
        var s = Challenges.All.Concat(Challenges.Drafts).First(x => x.Id == id); var clock = Stopwatch.StartNew();
        void Say(World w)
        {
            string Side(int team) => string.Join("  ", w.Units.Where(u => u.Team == team).GroupBy(u => (u.Tag, u.Kind)).OrderBy(g => g.Key).Select(g => $"{(g.Key.Tag > 0 ? g.Key.Tag + ":" : "")}{g.Key.Kind}x{g.Count()} {g.Average(u => u.HpShare):P0} ({g.Average(u => u.Pos.X):0},{g.Average(u => u.Pos.Y):0})"));
            if (Environment.GetEnvironmentVariable("DETAIL") != null) foreach (var u in w.Units) Console.WriteLine($"      {u.Team} {u.Kind} {u.Pos.X:0.0},{u.Pos.Y:0.0} {u.Order.Kind} to {u.Order.Point.X:0.0},{u.Order.Point.Y:0.0} rule {u.RulePart} {u.RuleIndex} {(u.RuleIndex >= 0 && u.Package != null ? u.Package[u.RulePart][u.RuleIndex].Do : null)}");
            Console.WriteLine($"{w.Time,4:0}s {w.GoalText()}\n   us:   {Side(0)}\n   them: {Side(1)}");
        }
        void Watch(World w) { if (w.Tick % (every * World.Rate) == 1 || w.Winner >= 0) Say(w); }
        if (all != null) { var p = s.Given.First(p => p.Name.Replace(" ", "").Equals(all, StringComparison.OrdinalIgnoreCase)); var o = Runner.Alone(s, new(), _ => p, shifted == 0 ? 1 : shifted, shifted == 0 ? 0 : .4f, Watch); Console.WriteLine(o.Win ? "WON" : "LOST"); return; }
        var end = ChallengeSolutions.Run(s, plain ? [] : ChallengeSolutions.For[id], shifted == 0 ? 1 : shifted, shifted == 0 ? 0 : .4f, watch: Watch); Console.WriteLine($"{(end.Winner == 0 ? "WON" : "LOST")}, {clock.Elapsed.TotalMilliseconds / end.Tick:0.00} ms a step");
    }

    const int Tries = 8;
    static float Share(Func<ulong, bool> wins) => Runner.Map(Enumerable.Range(1, Tries).ToList(), i => wins((ulong)i) ? 1f : 0f).Average();

    /// <param name="attempts">Zero for the quick check. More adds the simulated player, who practises each fight and is then scored on this many fresh attempts.</param>
    public static int Run(int attempts, string[] only)
    {
        var t = new Tuning(); var sw = Stopwatch.StartNew(); var fights = (only.Length == 0 ? Challenges.All : only.Contains("drafts") ? Challenges.Drafts : Challenges.All.Concat(Challenges.Drafts).Where(s => only.Contains(s.Id))).ToList(); int bad = 0; var champs = Champions.All; var won = new int[champs.Count];
        Console.WriteLine($"{"",-19}{"",9}| {"plain attack-move",-18}| {"worked answer",-20}| {"given",-7}| {"best all-round",-15}|{(attempts > 0 ? $" good player, {attempts} fresh attempts" : "")}");
        Console.WriteLine($"{"fight",-19}{"units",8} | {"fixed",-7}{"shifted",-11}| {"fixed",-7}{"shifted",-8}{"secs",4} | {"on all",-7}| {"packages",-15}|{(attempts > 0 ? $"{"hands",7}{"+given",8}{"+answer",9}" : "")}"); var notes = new List<string>();
        foreach (var s in fights)
        {
            var steps = ChallengeSolutions.For[s.Id]; bool lost = !Runner.Alone(s, t, _ => null).Win && ChallengeSolutions.Run(s, [], 1, 0, t).Winner == 1; float careless = Share(i => ChallengeSolutions.Run(s, [], i, .4f, t).Winner == 0);
            var w = ChallengeSolutions.Run(s, steps, 1, 0, t); float sturdy = Share(i => ChallengeSolutions.Run(s, steps, i, .4f, t).Winner == 0);
            var c = Runner.Map(champs, p => Runner.Alone(s, t, _ => p)); for (int i = 0; i < c.Length; i++) if (c[i].Win) won[i]++;
            var given = Runner.Map(s.Given, p => Runner.Alone(s, t, _ => p)); string hands = ""; if (attempts > 0)
            {
                var a = Runner.Practise(s, t, BotSkill.Good, false, attempts, 24); var b = Runner.Practise(s, t, BotSkill.Good, true, attempts, 24); var offered = Runner.Offering(s, steps.Select(x => x.Package!).Where(p => p != null)); var d = Runner.Practise(offered, t, BotSkill.Good, true, attempts, 30);
                hands = $"{a.Wins,7:P0}{b.Wins,8:P0}{d.Wins,9:P0}"; notes.Add($"{s.Id}\n  hands:  {a.Plan.Words(s.Given)}\n  given:  {b.Plan.Words(s.Given)}\n  answer: {d.Plan.Words(offered.Given)}");
            }
            bool ok = lost && careless <= .25f && !given.All(o => o.Win) && w.Winner == 0 && sturdy >= .75f; if (!ok) bad++;
            Console.WriteLine($"{s.Id,-19}{s.Squads.Where(q => q.Team == 0).Sum(q => q.Count) + "v" + s.Squads.Where(q => q.Team == 1).Sum(q => q.Count),8} | {(lost ? "loses" : "WINS"),-7}{careless,-11:P0}| {(w.Winner == 0 ? "wins" : "LOSES"),-7}{sturdy,-8:P0}{w.Time,4:0} | {string.Join(" ", given.Select(o => o.Win ? "W" : ".")),-7}| {string.Join(" ", c.Select(o => o.Win ? "W" : ".")),-15}|{hands}{(ok ? "" : "   <- check")}");
        }
        bool spread = won.All(n => n * 2 <= fights.Count + 1) || only.Length > 0; if (!spread) bad++;
        Console.WriteLine($"\nThe best all-round packages won {string.Join(", ", won)} of {fights.Count}. {(bad == 0 ? "All good" : $"{bad} to look at")}. {sw.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads."); if (notes.Count > 0) Console.WriteLine(string.Join("\n", notes)); return bad;
    }
}
