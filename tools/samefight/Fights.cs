using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.SameFight;

public sealed record Fight(string Name, Action<Look> Play);

/// <summary>A broad set of fights, always the same ones: everything the game ships, and a lot that nobody would think of trying.</summary>
public static class Fights
{
    static readonly UnitKind[] Kinds = Enum.GetValues<UnitKind>(), Soldiers = Kinds.Where(k => k.IsSoldier()).ToArray();
    static readonly Tuning Plain = new();
    /// <summary>Every fight with a map of its own: the campaign, the ones after it, and the drafts.</summary>
    static readonly List<Scenario> Made = [.. Campaign.All, .. Challenges.All, .. Challenges.Drafts];

    /// <param name="share">Below 1, only that share of each group, for a quick look.</param>
    public static List<Fight> All(float share = 1)
    {
        var l = new List<Fight>(); int N(int n) => Math.Max(1, (int)(n * share)); var ship = Packages.Starter().Concat([Packages.Chaser(), Packages.Wall(), Packages.Behind(), Packages.Gunner(), Packages.Straight(), Packages.Guesser(), Packages.Pack(), Packages.Bait()]).ToList();

        // Every such fight, unattended: no package, every shipped one, and random ones; the fixed fight and shifted ones.
        foreach (var s in Made)
        {
            foreach (var p in ship.Take(N(ship.Count)).Prepend(null)) for (int seed = 0; seed < 2; seed++) { int k = seed; l.Add(new($"campaign {s.Id}, {p?.Name ?? "no package"}, start {k}", x => Unattended(s, Plain, _ => p, k, x))); }
            for (int i = 0; i < N(16); i++) { int k = i; l.Add(new($"campaign {s.Id}, random packages {k}", x => { var r = new Random(k * 77 + s.Id.Length); var packs = s.Squads.Select(q => Random(r, q.Kind)).ToList(); Unattended(s, Plain, q => packs[s.Squads.IndexOf(q)], k % 5, x); })); }
            // The same with a person at the keyboard.
            foreach (var skill in BotSkill.All) for (int i = 0; i < N(4); i++) { int k = i; l.Add(new($"hands {s.Id}, {skill.Name} {k}", x => Hands(s, skill, k, x))); }
        }
        // Every drill in the lab, with its first package and its answer.
        foreach (var d in Drills.All) foreach (bool answer in new[] { false, true }) for (int seed = 0; seed < N(8); seed++) { ulong k = (ulong)seed; l.Add(new($"drill {d.Id}, {(answer ? "answer" : "starter")}, start {k}", x => Lab(d.Fight(answer ? d.Answer : d.Starter), Plain, k, x))); }
        // Every kind against every kind, on every ground.
        foreach (var g in Enum.GetValues<Ground>()) foreach (var a in Soldiers) foreach (var b in Soldiers)
        {
            if (new Random((int)g * 1000 + (int)a * 50 + (int)b).NextSingle() > share) continue;
            l.Add(new($"matchup {g}, {a} v {b}", x => { var r = new Random((int)g * 1000 + (int)a * 50 + (int)b); Lab(Match(r, g, a, b).Build(), Plain, (ulong)r.Next(4), x, r.Next(3) == 0 ? r : null); }));
        }
        for (int i = 0; i < N(500); i++) { int k = i; l.Add(new($"free-for-all {k}", x => Brawl(k, x))); }
        for (int i = 0; i < N(60); i++) { int k = i; l.Add(new($"base {k}", x => Base(k, x))); }
        for (int i = 0; i < N(24); i++) { int k = i; l.Add(new($"big battle {k}", x => Big(k, x))); }
        // Whole games with two bases, half of them with somebody meddling.
        foreach (var level in Enum.GetValues<Level>()) foreach (var a in Enum.GetValues<Opening>()) for (int i = 0; i < N(2); i++) { int k = i; l.Add(new($"whole game {level} {a} {k}", x => WholeGame(level, a, k, x))); }
        // What the screen gets to see: frames, fog, the story at the end, and the reasons units give.
        foreach (var s in Made) l.Add(new($"screen {s.Id}", x => Screen(s, x)));
        for (int i = 0; i < N(60); i++) { int k = i; l.Add(new($"reasons {k}", x => Reasons(k, x))); }
        for (int i = 0; i < N(60); i++) { int k = i; l.Add(new($"ground {k}", x => Ways(k, x))); }
        return l;
    }

    public static void Alone(Scenario s, Tuning t, Package? p) => Unattended(s, t, _ => p, 0, new(-2));

    // ---------------------------------------------------------------- ways to play

    /// <summary>Sends whoever stands idle at the nearest enemy it knows of.</summary>
    static void Unattended(Scenario s, Tuning t, Func<Squad, Package?> pick, int start, Look x)
    {
        var w = s.Build(t, (ulong)start + 1, start == 0 ? 0 : .4f, q => q.Team == 0 ? pick(q) : q.Package); x.See(w);
        if (s.Economy) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Worker, AtMinerals = 50, UpTo = 9 }, new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 60 }]));
        while (w.Winner < 0 && !x.Enough)
        {
            if (w.Tick % 15 == 0) foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag).ToList())
            {
                var mid = g.First().Pos; var foe = w.SeenBy(0).OrderBy(e => Vector2.Distance(e.Pos, mid)).FirstOrDefault(); if (foe == null && s.SurviveFor > 0) continue;
                w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), foe?.Pos ?? w.Units.FirstOrDefault(u => u.Team == 1)?.Pos ?? new Vector2(w.Rand() * s.Width, w.Rand() * s.Height)));
            }
            w.Step(); x.See(w);
        }
    }

    static void Hands(Scenario s, BotSkill skill, int k, Look x)
    {
        var r = new Random(k * 31 + s.Id.Length); var keys = s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).SelectMany(q => new[] { HumanBot.KeyOf(q.Group, q.Kind, false), HumanBot.KeyOf(q.Group, q.Kind, true) }).Distinct().ToList();
        var plan = new BotPlan { Standing = s.Economy && k % 2 == 1 }; for (int i = 0; i < k * 2; i++) plan = plan.Mutate(r, keys, k % 2 == 0 ? 0 : s.Given.Count, s.Economy);
        var w = s.Build(Plain, 1, 0, q => q.Team == 0 ? null : q.Package); var bot = new HumanBot(s, skill, plan, k + 1); x.See(w);
        while (w.Winner < 0 && !x.Enough) { bot.Act(w); w.Step(); x.See(w); } x.See(bot.Deeds); x.See(w.Log.Select(c => c.Cmd).ToList());
    }

    static void Lab(LabFight f, Tuning t, ulong seed, Look x, Random? swap = null)
    {
        var run = new LabRun(f.Snapshot(), t, seed); x.See(run.W); int at = swap?.Next(300) ?? -1;
        while (!run.Over && !x.Enough) { if (run.W.Tick == at) run.Swap(f.Scenario.Squads.Select(q => (Package?)Random(swap!, q.Kind)).ToArray()); run.Step(); x.See(run.W); } if (run.Over) x.See(run.Result());
    }

    static Matchup Match(Random r, Ground g, UnitKind a, UnitKind b)
    {
        Matchup.Entry E(UnitKind k, bool enemy) => new() { Kind = k, Count = r.Next(2, 13), Package = r.Next(3) switch { 0 => null, 1 => Random(r, k), _ => Packages.Usual(k, enemy) } };
        var m = new Matchup { Ground = g, Ours = { E(a, false) }, Theirs = { E(b, true) }, OurOrder = (LabOrder)r.Next(2), TheirOrder = LabOrder.Attack };
        if (r.Next(2) == 0) m.Ours.Add(E(Pick(r, Soldiers), false)); if (r.Next(2) == 0) m.Theirs.Add(E(Pick(r, Soldiers), true)); return m;
    }

    /// <summary>Random walls, units, packages, tuning and orders, for both sides, most of them silly.</summary>
    static void Brawl(int k, Look x)
    {
        var r = new Random(k * 7919 + 11); var t = r.Next(3) == 0 ? Bent(r) : Plain; float wide = r.Next(18, 60), high = r.Next(14, 45);
        var w = new World(new Map(wide, high, Walls(r, wide, high, r.Next(3) == 0 ? 0 : r.Next(1, 8))), t, (ulong)k + 1) { TimeLimit = r.Next(15, 45), NoFog = r.Next(10) == 0, MoreComing = r.Next(8) == 0, SurviveFor = r.Next(8) == 0 ? 20 : 0 };
        int squads = r.Next(2, 9); for (int i = 0; i < squads; i++)
        {
            var kind = r.Next(12) == 0 ? Pick(r, Kinds) : Pick(r, Soldiers); var p = r.Next(4) == 0 ? null : r.Next(2) == 0 ? Packages.Usual(kind, i % 2 == 1) : Random(r, kind); var at = new Vector2(r.NextSingle() * wide, r.NextSingle() * high); int n = r.Next(1, 9);
            for (int j = 0; j < n; j++) { var u = w.Spawn(kind, i % 2, at + new Vector2(r.NextSingle() - .5f, r.NextSingle() - .5f) * r.Next(6), p, r.NextSingle() * 6); if (r.Next(9) == 0) w.Protect = r.Next(6) == 0 ? u.Id : w.Protect; }
        }
        x.See(w); while (w.Winner < 0 && !x.Enough) { Meddle(w, r, wide, high, 25); w.Step(); x.See(w); }
    }

    static void Base(int k, Look x)
    {
        var r = new Random(k * 104729 + 5); var t = r.Next(3) == 0 ? Bent(r) : Plain; var s = new Scenario { Id = "base", Width = 60, Height = 40, Walls = Walls(r, 60, 40, r.Next(4)), Economy = true, StartMinerals = r.Next(50, 2000), Rally = r.Next(2) == 0 ? new(26, 21) : null, TimeLimit = 60 };
        for (int i = 0; i < r.Next(1, 8); i++) s.Minerals.Add(new(r.Next(1, 14), r.Next(3, 37)));
        for (int team = 0; team < 2; team++)
        {
            float X(float v) => team == 0 ? v : 60 - v; s.Squads.Add(new(team, UnitKind.Depot, 1, X(9), 20)); s.Squads.Add(new(team, UnitKind.Barracks, r.Next(1, 4), X(16), 12) { Package = Random(r, UnitKind.Rifle), Group = 4 }); s.Squads.Add(new(team, UnitKind.Worker, r.Next(1, 14), X(6), 21) { PerRow = 6 });
            for (int i = 0; i < 2; i++) { var kind = Pick(r, Soldiers); s.Squads.Add(new(team, kind, r.Next(2, 10), X(22), 14 + 12 * i) { Group = 1 + i, Package = r.Next(2) == 0 ? Packages.Usual(kind, team == 1) : Random(r, kind), At = i * r.Next(20), Attack = team == 1 ? new Vector2(9, 20) : null, Delay = r.Next(8) }); }
        }
        var w = s.Build(t, (ulong)k + 1, .3f); x.See(w); while (w.Winner < 0 && !x.Enough) { Meddle(w, r, 60, 40, 60); w.Step(); x.See(w); }
    }

    static void WholeGame(Level level, Opening a, int k, Look x)
    {
        var r = new Random((int)level * 100 + (int)a * 10 + k); var w = Skirmish.Versus(Skirmish.Enemy(level, a), Skirmish.Enemy(level, Pick(r, Enum.GetValues<Opening>())), (ulong)k + 1, k * .5f); x.See(w);
        while (w.Winner < 0 && w.Tick < 9000 && !x.Enough)
        {
            if (k > 0) { Meddle(w, r, w.Map.Width, w.Map.Height, 90); if (r.Next(300) == 0) BaseOrder(w, r); } w.Step(); x.See(w);
        }
    }
    static void BaseOrder(World w, Random r)
    {
        int team = r.Next(2); var ids = w.Units.Where(u => u.Team == team && (u.S.Building || u.Kind == UnitKind.Worker) && r.Next(2) == 0).Select(u => u.Id).ToArray(); var at = new Vector2(r.NextSingle() * w.Map.Width, r.NextSingle() * w.Map.Height);
        w.Issue(r.Next(5) switch { 0 => new(team, OrderKind.Idle, ids, Cancel: true), 1 => new(team, OrderKind.Idle, ids, Overtime: true), 2 => new(team, OrderKind.Idle, ids, Learn: Pick(r, Enum.GetValues<Doctrine>())), 3 => new(team, OrderKind.Idle, ids, Train: Pick(r, Kinds)), _ => new(team, OrderKind.Idle, ids, at, Build: Pick(r, World.Buildings)) });
    }

    static void Big(int k, Look x)
    {
        var r = new Random(k * 31337 + 3); int each = k % 3 == 0 ? 100 : k % 3 == 1 ? 60 : 30; float wide = 80, high = 60; var w = new World(new Map(wide, high, Walls(r, wide, high, k % 4 < 2 ? 0 : r.Next(2, 7))), Plain, (ulong)k + 1) { TimeLimit = 14 };
        for (int team = 0; team < 2; team++) for (int left = each; left > 0;)
        {
            var kind = Pick(r, Soldiers); int n = Math.Min(left, r.Next(8, 25)); left -= n; var p = r.Next(3) == 0 ? Random(r, kind) : Packages.Usual(kind, team == 1); var at = new Vector2(team == 0 ? r.Next(12, 32) : r.Next(48, 68), r.Next(8, 52)); var ids = new List<int>();
            for (int i = 0; i < n; i++) ids.Add(w.Spawn(kind, team, at + new Vector2(i % 5, i / 5), p, team == 0 ? 0 : MathF.PI).Id); if (r.Next(6) > 0) w.Issue(new(team, OrderKind.Attack, ids.ToArray(), new(team == 0 ? 60 : 20, r.Next(20, 40))));
        }
        x.See(w); while (w.Winner < 0 && !x.Enough) { if (k % 2 == 0) Meddle(w, r, wide, high, 40); w.Step(); x.See(w); }
    }

    static void Screen(Scenario s, Look x)
    {
        var rec = new Recording(); var fog = new Vision(s.Width, s.Height, s.Walls); var w = s.Build(Plain, 1, 0, q => q.Team == 0 ? s.Given[0] : q.Package); rec.Add(w); foreach (var g in w.StartGroups) w.Issue(new(0, OrderKind.Attack, g.Value.ToArray(), new(s.Width * .7f, w.Get(g.Value[0])!.Pos.Y)));
        while (w.Winner < 0 && !x.Enough) { w.Step(); rec.Add(w); var f = rec.Frames[^1]; x.See(f); if (w.Tick % 20 == 0) { fog.Look(f); x.See(fog.Seen); x.See(fog.First); } }
        if (w.Winner < 0) return; x.See(Story.Of(rec, Plain, w.Winner, w.Protect)); x.See(rec.TurningPoint()); x.See(World.Rerun(s, Plain, w.Log, w.Tick / 2).Tick);
    }

    /// <summary>What units say they are thinking, by their own package and by another.</summary>
    static void Reasons(int k, Look x)
    {
        var r = new Random(k * 613 + 7); var f = k % 2 == 0 ? Match(r, Pick(r, Enum.GetValues<Ground>()), Pick(r, Soldiers), Pick(r, Soldiers)).Build() : Drills.All[k / 2 % Drills.All.Count].Fight(); var other = f.Scenario.Squads.Select(q => (Package?)Random(r, q.Kind)).ToArray();
        for (int i = 0; i < 6 && !x.Enough; i++) x.See(Moment.Of(f, Plain, (ulong)r.Next(3), r.Next(1, 700), i % 2 == 0 ? null : other).OrderBy(p => p.Key).Select(p => p.Value).ToList());
    }

    /// <summary>The map's own answers: ways round walls, clear lines, and being pushed out of them.</summary>
    static void Ways(int k, Look x)
    {
        var r = new Random(k * 271 + 9); float wide = r.Next(10, 70), high = r.Next(10, 60); var m = new Map(wide, high, Walls(r, wide, high, r.Next(0, 9))); Vector2 At() => new(r.NextSingle() * (wide + 4) - 2, r.NextSingle() * (high + 4) - 2);
        for (int i = 0; i < 40 && !x.Enough; i++) { var got = new List<Vector2>(); for (int j = 0; j < 60; j++) { var a = At(); var b = At(); float size = r.Next(3) == 0 ? 0 : r.NextSingle() * 2; a = m.PushOut(a, size); got.Add(a); got.Add(m.Next(a, b, size)); got.Add(new(m.Clear(a, b, size) ? 1 : 0, m.Blocked(b, size) ? 1 : 0)); got.Add(m.Clamp(b, size)); } x.See(got); }
    }

    // ---------------------------------------------------------------- random pieces

    static T Pick<T>(Random r, IReadOnlyList<T> l) => l[r.Next(l.Count)];

    /// <summary>Orders of every sort, to random units, for random reasons.</summary>
    static void Meddle(World w, Random r, float wide, float high, int every)
    {
        if (r.Next(every) > 0) return; int team = r.Next(2); var mine = w.Units.Where(u => u.Team == team).ToList(); if (mine.Count == 0) return; var at = r.Next(3) == 0 ? Pick(r, w.Units).Pos : new Vector2(r.NextSingle() * wide, r.NextSingle() * high);
        var some = r.Next(3) == 0 ? mine : mine.Where(_ => r.Next(3) == 0).ToList(); var ids = some.Select(u => u.Id).Append(r.Next(40)).ToArray(); int target = r.Next(5) == 0 ? r.Next(60) : Pick(r, w.Units).Id;
        w.Issue(r.Next(12) switch
        {
            0 => new(team, OrderKind.Idle, ids), 1 => new(team, OrderKind.Hold, ids), 2 or 3 => new(team, OrderKind.Move, ids, at, Queue: r.Next(3) == 0, Loop: r.Next(5) == 0), 4 or 5 => new(team, OrderKind.AttackUnit, ids, default, target, r.Next(4) == 0),
            6 => new(team, OrderKind.Idle, ids, SetsPackage: true, Package: r.Next(4) == 0 ? null : Random(r, Pick(r, some.DefaultIfEmpty(mine[0]).ToList()).Kind)), 7 or 8 => new(team, OrderKind.Ability, ids, at, target),
            9 when w.MineralNodes.Count > 0 => new(team, OrderKind.Idle, ids, Train: Pick(r, Kinds)), 10 when w.MineralNodes.Count > 0 => new(0, OrderKind.Idle, [], Standing: Enumerable.Range(0, r.Next(1, 4)).Select(_ => new StandingOrder { Make = Pick(r, World.FromBarracks.Append(UnitKind.Worker).ToArray()), AtMinerals = r.Next(4) * 50, UpTo = r.Next(3, 30), After = r.Next(20) }).ToList(), StandingOn: r.Next(6) > 0),
            _ => new(team, OrderKind.Attack, ids, at, Queue: r.Next(3) == 0, Loop: r.Next(5) == 0),
        });
    }

    static Wall[] Walls(Random r, float wide, float high, int n) => Enumerable.Range(0, n).Select(_ => new Wall(r.NextSingle() * wide * .9f, r.NextSingle() * high * .9f, r.Next(3) == 0 ? 1 + r.NextSingle() * 14 : 1 + r.NextSingle() * 3, r.Next(3) == 0 ? 1 + r.NextSingle() * 10 : 1 + r.NextSingle() * 3)).ToArray();

    /// <summary>The usual numbers with some of them dragged somewhere else.</summary>
    static Tuning Bent(Random r) { var t = new Tuning(); var all = t.Entries(); for (int i = r.Next(1, 25); i > 0; i--) { var e = Pick(r, all); e.Set(e.Min + r.NextSingle() * (e.Max - e.Min)); } return t; }

    static float Num(Random r, RuleText.Info i) => i.Step <= 0 ? 0 : r.Next(3) == 0 ? i.Default : i.Min + r.Next((int)((i.Max - i.Min) / i.Step) + 1) * i.Step;
    /// <summary>A package made of any pieces at all, half of them ones that suit the unit.</summary>
    static Package Random(Random r, UnitKind kind)
    {
        Condition C() { var k = Pick(r, Enum.GetValues<Cond>()); var i = RuleText.Conds[k]; return new(k, Num(r, i), r.Next(3) == 0 ? Pick(r, Kinds) : null, i.WithinDefault > 0 ? 1 + r.Next(13) : 0); }
        Rule R() { var a = Pick(r, Enum.GetValues<Act>()); return new(a, Enumerable.Range(0, r.Next(0, 3)).Select(_ => C()).ToArray()) { Value = Num(r, RuleText.Acts[a]), Type = r.Next(3) == 0 ? Pick(r, Kinds) : null, On = r.Next(12) > 0 }; }
        var p = r.Next(2) == 0 ? new Package() : Packages.Usual(kind, r.Next(2) == 0); p.Name = "random " + r.Next(1000000); if (r.Next(2) == 0) p.AloneByItself();
        foreach (var part in new[] { p.Attack, p.LeftAlone }) for (int i = r.Next(1, 6); i > 0; i--) part.Insert(r.Next(part.Count + 1), R()); for (int i = r.Next(3); i > 0; i--) p.Reflexes.Add(R());
        if (r.Next(3) > 0) p.Attack.Add(new(Act.Shoot)); return p;
    }
}
