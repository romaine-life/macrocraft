using System.Diagnostics; using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.SameFight;

/// <summary>The work that people and tools really wait for, on one thread, measured in processor time so a busy PC matters less.</summary>
public static class Workloads
{
    static readonly Tuning T = new();
    static readonly (string Name, Action Work)[] All = [("lab", LabBatch), ("unattended", Unattended), ("hands", Hands), ("big", Big), ("watch", Watch), ("base", TwoBases)];
    public static IEnumerable<string> Names => All.Select(w => w.Name);

    public static void Run(string which, int times)
    {
        foreach (var (name, work) in All)
        {
            if (which != "all" && which != name) continue; work(); // once to warm up
            double best = double.MaxValue, sum = 0; for (int i = 0; i < times; i++) { double t0 = Cpu(); work(); double t = Cpu() - t0; best = Math.Min(best, t); sum += t; }
            Console.WriteLine($"{name,-12}{best,9:0} ms at best, {sum / times,7:0} ms on average");
        }
    }
    static double Cpu() => Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;

    /// <summary>A hundred varied starts of every drill, as after every change in the lab.</summary>
    static void LabBatch() { foreach (var d in Drills.All) { var f = d.Fight(d.Answer).Snapshot(); for (ulong i = 1; i <= 100; i++) f.Run(T, i); } }

    /// <summary>Every campaign fight with one package for everybody, as the package hunt plays them.</summary>
    static void Unattended() { foreach (var p in new[] { Packages.Kite(), Packages.Press(), Packages.Encircle(), Packages.Headhunter() }) foreach (var s in Campaign.All) Fights.Alone(s, T, p); }

    /// <summary>The simulated player on every campaign fight, as the campaign report plays them.</summary>
    static void Hands() { foreach (var s in Campaign.All) for (int i = 1; i <= 6; i++) HumanBot.Play(s, T, BotSkill.Good, new() { Wait = i % 2 == 0 }, i); }

    /// <summary>75 a side for twenty seconds.</summary>
    static void Big() { foreach (bool walls in new[] { false, true }) { var w = Army(75, walls); for (int i = 0; i < 20 * World.Rate; i++) w.Step(); } }

    /// <summary>The same with every frame recorded, as on screen.</summary>
    static void Watch() { var w = Army(75, false); var rec = new Recording(); for (int i = 0; i < 20 * World.Rate; i++) { w.Step(); rec.Add(w); } }

    /// <summary>Eight minutes of a whole game with two bases.</summary>
    static void TwoBases() { var w = Skirmish.Versus(Skirmish.Enemy(Level.General, Opening.Greedy), Skirmish.Enemy(Level.Sergeant, Opening.Steady)); while (w.Winner < 0 && w.Tick < 8 * 60 * World.Rate) w.Step(); }

    static World Army(int each, bool walls)
    {
        var w = new World(new Map(80, 60, walls ? [new(38, 10, 3, 14), new(38, 36, 3, 14), new(24, 26, 6, 3), new(50, 30, 6, 3)] : []), T, 5) { MoreComing = true }; UnitKind[] mix = [UnitKind.Shieldbearer, UnitKind.Brawler, UnitKind.Rifle, UnitKind.Rifle, UnitKind.Lobber];
        for (int team = 0; team < 2; team++) { var ids = new List<int>(); for (int i = 0; i < each; i++) { var k = mix[i / 15 % mix.Length]; ids.Add(w.Spawn(k, team, new(team == 0 ? 26 - i / 15 * 1.3f : 54 + i / 15 * 1.3f, 20 + i % 15 * 1.3f), Packages.Usual(k, team == 1), team == 0 ? 0 : MathF.PI).Id); } w.Issue(new(team, OrderKind.Attack, ids.ToArray(), new(team == 0 ? 56 : 24, 30))); }
        return w;
    }
}
