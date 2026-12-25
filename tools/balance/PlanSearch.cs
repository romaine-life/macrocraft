using System.Diagnostics; using System.Globalization; using System.Numerics; using Macrocraft.Sim; using Step = ChallengeSolutions.Step;
namespace Macrocraft.Balance;

/// <summary>Looks for a plan of a few orders and package swaps that wins a later fight. Starts from the worked answer and prints a better one if it finds it.</summary>
public static class PlanSearch
{
    static List<(string Code, Package P)> Pool() =>
        typeof(Packages).GetMethods().Where(m => m.IsStatic && m.ReturnType == typeof(Package) && m.GetParameters().Length == 0).Select(m => ($"Packages.{m.Name}()", (Package)m.Invoke(null, null)!))
        .Append(("Packages.Kite()", Packages.Kite())).Concat(typeof(ChallengeSolutions).GetFields().Where(f => f.FieldType == typeof(Package)).Select(f => (f.Name, (Package)f.GetValue(null)!))).ToList();

    /// <summary>One to two for a win, by how much is left; below one for a loss, by how close it came.</summary>
    static float Score(Scenario s, Tuning t, Step[] plan, ulong seed, float jitter)
    {
        Interlocked.Increment(ref Runner.Fights); var w = ChallengeSolutions.Run(s, plan, seed, jitter, t); float a = 0, a0 = 0, b = 0, b0 = 0;
        foreach (var q in s.Squads) if (q.Team == 0) a0 += q.Count * t[q.Kind].Cost; else b0 += q.Count * t[q.Kind].Cost; foreach (var u in w.Units) if (u.Team == 0) a += u.S.Cost * u.HpShare; else b += u.S.Cost * u.HpShare;
        if (w.Winner == 0) return 1 + a / a0 * .5f;
        float near = s.BringHome > 0 ? w.Units.Where(u => w.IsMarching(u.Id)).Select(u => 1 - Vector2.Distance(u.Pos, s.Squads.First(q => q.Team == 0 && q.March != null).March![^1]) / 70).DefaultIfEmpty(0).Max() * .5f + w.Time / 100 : s.Squads.Any(q => q.Target) ? 1 - w.Units.Where(u => w.IsTarget(u.Id)).Sum(u => u.HpShare) : s.LetPast > 0 ? w.Time / 60 : s.SurviveFor > 0 ? w.Time / s.SurviveFor : 1 - b / b0;
        return Math.Clamp(near, 0, 1) * .6f + Math.Clamp(1 - b / b0, 0, 1) * .3f;
    }

    public static void Run(string id, double seconds)
    {
        var s = Challenges.All.Concat(Challenges.Drafts).First(x => x.Id == id); var t = new Tuning(); var pool = Pool(); var clock = Stopwatch.StartNew(); var groups = s.Squads.Where(q => q.Team == 0 && q.Group > 0).Select(q => q.Group).Distinct().ToArray(); int gen = 0;
        float Rate(Step[] p) { float v = Score(s, t, p, 1, 0) * 2; for (ulong j = 1; j <= 4; j++) v += Score(s, t, p, 40 + j, .4f); return v / 6; }
        Step[] Vary(Random r, Step[] from)
        {
            var l = from.ToList(); Vector2 Spot() => new(MathF.Round(3 + r.NextSingle() * (s.Width - 6)), MathF.Round(3 + r.NextSingle() * (s.Height - 6))); Vector2 Near(Vector2 p) => new(Math.Clamp(MathF.Round(p.X + r.Next(-5, 6)), 1, s.Width - 1), Math.Clamp(MathF.Round(p.Y + r.Next(-5, 6)), 1, s.Height - 1));
            for (int n = r.Next(1, 4); n > 0; n--)
            {
                int i = r.Next(l.Count); var x = l[i]; Package Any() => pool[r.Next(pool.Count)].P;
                switch (r.Next(9))
                {
                    case 0: case 1: l[i] = x with { Package = Any() }; break;
                    case 2: case 3: if (x.Move is { } m) l[i] = x with { Move = Near(m) }; else if (x.Attack is { } a) l[i] = x with { Attack = Near(a) }; else l[i] = r.Next(2) == 0 ? x with { Attack = Spot() } : x with { Move = Spot() }; break;
                    case 4: if (x.At > 0) l[i] = x with { At = Math.Max(.5f, x.At + r.Next(-4, 5)) }; else l[i] = x with { Stay = !x.Stay }; break;
                    case 5: l[i] = x with { Stay = !x.Stay }; break;
                    case 6: if (l.Count < groups.Length * 3) l.Add(new(r.Next(2, 40), groups[r.Next(groups.Length)], Any(), r.Next(2) == 0 ? Spot() : null, null, r.Next(2) == 0)); break;
                    case 7: if (x.At > 0) l.RemoveAt(i); break;
                    case 8: l[i] = x with { Move = null, Attack = null }; break;
                }
            }
            return l.OrderBy(x => x.At).ToArray();
        }
        var best = new List<(Step[] P, float V)> { (ChallengeSolutions.For[id], Rate(ChallengeSolutions.For[id])) };
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            gen++; var kids = Enumerable.Range(0, Runner.Threads * 8).Select(i => { var r = new Random(gen * 1009 + i); return Vary(r, best[(int)(best.Count * r.NextSingle() * r.NextSingle())].P); }).ToList();
            var v = Runner.Map(kids, Rate); best = best.Concat(kids.Zip(v)).OrderByDescending(x => x.Item2).DistinctBy(x => x.Item2).Take(24).ToList();
        }
        var top = best[0].P; float sturdy = Runner.Map(Enumerable.Range(1, 24).ToList(), i => ChallengeSolutions.Run(s, top, (ulong)i, .4f, t).Winner == 0 ? 1f : 0).Average();
        string V(Vector2 p) => $"new({p.X.ToString(CultureInfo.InvariantCulture)}, {p.Y.ToString(CultureInfo.InvariantCulture)})"; string Name(Package? p) => p == null ? "null" : pool.FirstOrDefault(x => ReferenceEquals(x.P, p)).Code ?? pool.FirstOrDefault(x => x.P.ToJson() == p.ToJson()).Code ?? p.Name;
        Console.WriteLine($"{id}: score {best[0].V:0.00}, {(ChallengeSolutions.Run(s, top, 1, 0, t).Winner == 0 ? "wins" : "loses")}, {sturdy:P0} of shifted copies, {gen} rounds in {clock.Elapsed.TotalSeconds:0}s");
        Console.WriteLine($"        [\"{id}\"] = [{string.Join(", ", top.Select(x => $"new({x.At}{(x.At % 1 != 0 ? "f" : "")}, {x.Group}, {Name(x.Package)}{(x.Attack is { } a ? $", Attack: {V(a)}" : "")}{(x.Move is { } m ? $", Move: {V(m)}" : "")}{(x.Stay ? ", Stay: true" : "")}{(x.With is { } o ? $", With: {V(o)}" : "")}{(x.Ring ? ", Ring: true" : "")}{(x.Kill is { } k ? $", Kill: UnitKind.{k}" : "")}{(x.Lead ? ", Lead: true" : "")}{(x.Hook is { } h ? $", Hook: UnitKind.{h}" : "")}{(x.Captain ? ", Captain: true" : "")})"))}],");
    }
}
