using System.Numerics;
using System.Text.RegularExpressions;
using Macrocraft.Sim;
using Xunit;
using Xunit.Abstractions;
namespace Macrocraft.Tests;

/// <summary>
/// After a loss the card shows the line of a package that the cause comes down to. Here many fights are lost the way a plain player loses them, and each line shown is held against the recording
/// by somebody who does not know how the game counted: he watches where everybody walked, who was hit and whom they hit, and asks what they were following just then.
/// Then he changes that one line and plays the same orders again. If nothing he can do to it helps, it was not to blame.
/// LINES=600 plays that many instead of the usual ones, FROM=1000 other ones, and SEED=1234 looks at one of them.
/// </summary>
public class LineTests(ITestOutputHelper log)
{
    static int Env(string name, int usual) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : usual;

    [Fact] public void TheLineOnTheCardIsTheOneTheyWereFollowing()
    {
        int one = Env("SEED", -1), from = Env("FROM", 0), n = one >= 0 ? 1 : Env("LINES", 90); var said = new string?[n]; int lost = 0, named = 0, shown = 0, others = 0, slipped = 0, helped = 0; var wrong = new List<string>(); var by = new SortedDictionary<Fault, (int All, int Shown)>();
        Parallel.For(0, n, new() { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var g = Lost.Play(one >= 0 ? one : from + i); if (g.Card.Won) return; Interlocked.Increment(ref lost); if (g.Card.Cause is not { } c) { if (g.Card.Line != null) lock (wrong) wrong.Add($"{g}: a line without a cause"); return; }
            Interlocked.Increment(ref named); lock (by) by[c.Kind] = (by.GetValueOrDefault(c.Kind).All + 1, by.GetValueOrDefault(c.Kind).Shown + (g.Card.Line != null ? 1 : 0)); string say = $"{g}\n      {c.Kind}: {c.Text}";
            if (g.Card.Line is { } l)
            {
                Interlocked.Increment(ref shown); say += $"\n      => {l.Who} following: {l.Words}   [{l.Package.Name}, {l.Part} {l.Rule + 1}, at {l.At / 30f:0.0}]"; string better = g.Better(l); if (better != "") Interlocked.Increment(ref helped); var bad = new Watcher(g).Wrong(l, better != ""); if (bad != null) { say += "\n   ** " + bad; lock (wrong) wrong.Add($"{g}: {l.Words}: {bad}"); }
                // Any other line of the same package has to be noticed.
                foreach (var part in Enum.GetValues<Part>()) for (int k = 0; k < l.Package[part].Count; k++) if ((part, k) != (l.Part, l.Rule) && l.Package[part][k].On) { Interlocked.Increment(ref others); var other = l with { Part = part, Rule = k }; if (new Watcher(g).Wrong(other, g.Better(other) != "") == null) { Interlocked.Increment(ref slipped); say += $"\n   ?? would have been believed: {RuleText.Describe(l.Package[part], k)}"; } }
                say += better != "" ? $"\n      {better}" : "\n   ?? nothing done to this line helped";
            }
            said[i] = say;
        });
        foreach (var s in said) if (s != null) log.WriteLine(s); foreach (var (k, x) in by) log.WriteLine($"{k}: {x.Shown} of {x.All}"); log.WriteLine($"{n} fights, {lost} lost, {named} with a cause, {shown} with a line. {wrong.Count} wrong. {slipped} of {others} other lines would have been believed. A change to that line alone helped in {helped}.");
        Assert.True(wrong.Count == 0, string.Join("\n", wrong)); if (one >= 0) return; Assert.True(shown >= n / 12, $"only {shown} lines in {n} fights"); Assert.True(slipped * 8 <= others, $"{slipped} of {others} wrong lines went unnoticed"); Assert.True(helped * 10 >= shown * 8, $"only {helped} of {shown} lines were worth changing");
    }

    [Fact] public void NothingIsShownWhereNoPackageCanBeEdited() { foreach (var s in Campaign.All.Where(s => !s.CanEdit)) Assert.Null(Lost.Fight(s, s.Given.FirstOrDefault(), 1).Card.Line); }

    [Fact] public void ALineIsFoundAgainAfterItWasChanged()
    {
        var p = Packages.Kite(); int at = p.Attack.FindIndex(r => r.Do == Act.BackAway); var l = new FollowedLine(p, Part.Attack, at, -1, "Your rifles were", 0); Assert.Equal(RuleText.Describe(p.Attack, at), l.Words); Assert.Equal((Part.Attack, at), l.In(p.Clone()));
        var q = p.Clone(); q.Attack[at].Value += 2; Assert.Equal((Part.Attack, at), l.In(q)); q = p.Clone(); q.Attack.Insert(0, new(Act.AimWeakest)); Assert.Equal((Part.Attack, at + 1), l.In(q)); q = p.Clone(); q.Attack.RemoveAll(r => r.Do == Act.BackAway); Assert.Null(l.In(q));
    }
}

/// <summary>A fight that a plain player lost: every squad gets a package and an order, now and then another one, and that is all.</summary>
sealed class Lost
{
    public int Seed; public Scenario S = null!; public Recording R = new(); public World W = null!; public Story Card = null!; public string How = ""; List<(int Tick, Command Cmd)> _log = new();
    public override string ToString() => $"#{Seed} {S.Id} {W.Time:0.0}s, {How}";
    static readonly List<Scenario> Fights = Campaign.All.Concat(Challenges.All).Where(s => s is { CanEdit: true, FullBase: false, Economy: false }).ToList();
    static readonly List<Package> Shipped = [.. Packages.Starter(), Packages.HoldTheLine(), Packages.Guard(), Packages.KeepMoving(), Packages.AlwaysDodge(), Packages.ShieldBreaker(), Packages.LongLeash()];

    public static Lost Play(int seed)
    {
        var r = new Random(seed * 6967 + 5); var s = Fights[r.Next(Fights.Count)]; var offer = s.Given.Concat(Shipped).DistinctBy(p => p.Name).ToList(); var p = offer[r.Next(3) > 0 && s.Given.Count > 0 ? r.Next(s.Given.Count) : r.Next(offer.Count)].Clone();
        // Now and then with one number of the player's own.
        if (r.Next(2) == 0) { var part = p.Attack.Where(x => x.Value > 0 || x.When.Any(c => c.Value > 0)).ToList(); if (part.Count > 0) { var x = part[r.Next(part.Count)]; if (x.Value > 0) x.Value = MathF.Max(1, MathF.Round(x.Value * (.3f + 2 * r.NextSingle()) * 4) / 4); else { var c = x.When.First(c => c.Value > 0); c.Value = MathF.Max(1, MathF.Round(c.Value * (.3f + 2 * r.NextSingle()) * 4) / 4); } p.Name = "My " + p.Name.ToLowerInvariant(); } }
        return Fight(s, p, seed, r.Next(4));
    }

    /// <param name="hands">0: left alone. 1: attack once. 2: attack again whenever there is nothing to do. 3: the same, and another package for a while.</param>
    /// <param name="ask">Whether to ask what lost it, which takes much longer than the fight.</param>
    public static Lost Fight(Scenario s, Package? p, int seed, int hands = 2, bool ask = true)
    {
        var r = new Random(seed); var g = new Lost { Seed = seed, S = s, How = $"{p?.Name}, " + hands switch { 0 => "left alone", 1 => "one order", 2 => "sent on", _ => "sent on, with a swap" } }; var w = g.W = s.Build(new Tuning()); g.R.Add(w); var other = s.Given.Count > 1 ? s.Given[r.Next(s.Given.Count)] : Packages.HoldTheLine(); int swap = 120 + r.Next(300), back = swap + 60 + r.Next(120);
        while (w.Winner < 0)
        {
            foreach (var q in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).GroupBy(u => u.Tag))
            {
                var ids = q.Select(u => u.Id).ToArray(); void Give(Package? x) => w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: x)); if (w.Tick == 0 && p != null) Give(p); if (hands == 3 && w.Tick == swap) Give(other); if (hands == 3 && w.Tick == back) Give(p);
                if (hands == 0 || w.Tick % 30 != 15 || (hands == 1 && w.Tick > 15) || q.Any(u => u.Order.Kind != OrderKind.Idle || u.Vel.LengthSquared() > .05f || u.AttackersNow > 0)) continue; var mid = q.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / q.Count();
                if (s.HasPost(q.First().Start)) w.Issue(new(0, OrderKind.Attack, ids, q.First().Start)); else if (w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.DistanceSquared(u.Pos, mid)) is { } foe) w.Issue(new(0, OrderKind.Attack, ids, foe.Pos));
            }
            w.Step(); g.R.Add(w);
        }
        g._log = w.Log.ToList(); if (!ask) return g; g.Card = new Inquest(s, w.T, w.Log, g.R, g.R.Frames.Count - 1, s.Given.Concat(Packages.Starter())).Hold(); return g;
    }

    /// <summary>The same orders, with one thing done to this line and nothing else. Says what helped, or nothing.</summary>
    public string Better(FollowedLine l)
    {
        float was = Score(l.Package); string best = ""; float most = was + .1f; foreach (var (what, p) in Edits(l)) if (Score(p) is var now && now > most) (most, best) = (now, $"{what}: {was:0.00} to {now:0.00}"); return best;
        float Score(Package p)
        {
            Package? Now(Package? x) => x != null && x.Name == l.Package.Name ? p : x; var w = S.Build(new Tuning(), pick: q => Now(q.Package)); int i = 0; while (w.Winner < 0) { for (; i < _log.Count && _log[i].Tick <= w.Tick; i++) w.Issue(_log[i].Cmd.SetsPackage ? _log[i].Cmd with { Package = Now(_log[i].Cmd.Package) } : _log[i].Cmd); w.Step(); }
            float us = w.Units.Where(u => u.Team == 0 && u.Fights).Sum(u => u.S.Cost * u.HpShare), them = w.Units.Where(u => u.Team == 1 && u.Fights).Sum(u => u.S.Cost * u.HpShare), all = S.Squads.Where(q => q.Team == 1).Sum(q => q.Count * w.T[q.Kind].Cost); return w.Winner == 0 ? 1 + us / 1000 : -them / all - .5f * w.GotAway[1] / Math.Max(1f, S.Squads.Where(q => q.Team == 1).Sum(q => q.Count)) + (S.SurviveFor > 0 ? w.Time / S.SurviveFor * .5f : 0);
        }
    }
    static IEnumerable<(string, Package)> Edits(FollowedLine l)
    {
        Package With(Action<Rule> f) { var c = l.Package.Clone(); f(c[l.Part][l.Rule]); return c; } var r = l.Package[l.Part][l.Rule]; yield return ("without it", With(x => x.On = false));
        foreach (float k in new[] { .25f, .5f, .75f, 1.5f, 2, 3 }) if (r.Value > 0) yield return ($"{r.Value * k:0.##}", With(x => x.Value *= k)); for (int c = 0; c < r.When.Count; c++) if (r.When[c].Value > 0) foreach (float k in new[] { .25f, .5f, .75f, 1.5f, 2, 3 }) { int at = c; yield return ($"{RuleText.Describe(r.When[c])} times {k}", With(x => x.When[at].Value *= k)); }
        if (r.IsAim) { foreach (var a in new[] { Act.AimNearest, Act.AimWeakest, Act.AimMostDangerous, Act.AimWithSquad }) yield return (a.ToString(), With(x => { x.Do = a; x.Type = null; })); foreach (var k in new[] { UnitKind.Rifle, UnitKind.Brawler, UnitKind.Runner, UnitKind.Lobber, UnitKind.Shieldbearer, UnitKind.Jammer, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic }) yield return ("for " + k, With(x => { x.Do = Act.AimType; x.Type = k; })); }
        foreach (var c in new[] { new Condition(Cond.TargetWithin, 5), new Condition(Cond.WeaponReady), new Condition(Cond.Reloading), new Condition(Cond.EnemyAimedStraightInARow, 1), new Condition(Cond.EnemyWithin, 4), new Condition(Cond.WeOutnumber, 0, null, 6) }) yield return ("only if " + RuleText.Describe(c), With(x => x.When.Add(c)));
    }
}

/// <summary>Somebody watching the recording who was only told which line it is said to be. He goes by where people went and what was hit.</summary>
sealed class Watcher(Lost g)
{
    readonly List<Frame> _f = g.R.Frames; readonly Tuning _t = new();
    UnitFrame Get(int i, int id) { for (int k = i; k >= Math.Max(0, i - 1); k--) foreach (var u in _f[k].Units) if (u.Id == id) return u; return default; }
    static bool On(in UnitFrame u, FollowedLine l) => u.Package?.Name == l.Package.Name && (l.Package[l.Part][l.Rule].IsAim ? u.Aim == l.Rule && l.Package[l.Part][u.Aim].IsAim : u.Part == l.Part && u.Rule == l.Rule);
    /// <summary>Whether he was on that line at that moment, or just before.</summary>
    bool Lately(int i, int id, FollowedLine l, int back) { for (int k = i; k >= Math.Max(0, i - back); k--) if (On(Get(k, id), l)) return true; return false; }

    /// <param name="helps">Whether anything that is done to that line alone makes the fight go better.</param>
    public string? Wrong(FollowedLine l, bool helps)
    {
        var c = g.Card.Cause!; var rule = l.Package[l.Part][l.Rule]; if (rule.IsAim != (c.Kind is Fault.Aim or Fault.Shield) && c.Kind != Fault.Package) return rule.IsAim ? "a line that picks a target sends nobody anywhere" : "a line that sends them somewhere picks no target"; if (c.Kind == Fault.Package && !helps) return "nothing done to this line helped"; bool Ours(in UnitFrame u) => u.Id > 0 && u.Team == 0 && u.Kind.IsSoldier() && (l.Squad < 0 || u.Tag == l.Squad); var p = _f.SelectMany(f => f.Units).FirstOrDefault(u => u.Team == 0 && u.Package?.Name == l.Package.Name).Package; if (p == null) return "nobody had that package";
        if (RuleText.Describe(p[l.Part], l.Rule) != l.Words && ReferenceEquals(l.Package, p) && l == g.Card.Line) return "not what the package says"; int there = 0, on = 0; foreach (var u in _f[l.At].Units) if (Ours(u)) { there++; if (On(u, l)) on++; } if (on == 0 || on * 4 < there) return $"at that moment {on} of {there} were on it";
        float yes = 0, all = 0; void Say(bool was, float weight) { all += weight; if (was) yes += weight; }
        for (int i = 1; i < _f.Count; i++) foreach (var e in _f[i].Events)
        {
            if (e.Kind is not (EvKind.Hit or EvKind.Blocked)) continue; var hit = Get(i, e.Unit); var by = Get(i, e.Other);
            if (c.Kind == Fault.Chase && Ours(hit) && by.Team == 1 && _t[by.Kind].ChaseBonus > 0) { var was = Get(Math.Max(0, i - 3), hit.Id); if (was.Id > 0 && Vector2.Distance(hit.Pos, by.Pos) > .05f && Vector2.Dot(hit.Pos - was.Pos, Vector2.Normalize(hit.Pos - by.Pos)) > .1f) Say(Lately(i, hit.Id, l, 3), 1); }
            if (c.Kind == Fault.Led && Ours(hit) && by.Team == 1 && _t[by.Kind].ShellSpeed > 0) Say(Lately(i, hit.Id, l, 30), 1);
            if (c.Kind == Fault.Aim && Ours(by) && hit.Team == 1 && Regex.Match(c.Text, @"hits into (\w+)").Groups[1].Value == RuleText.TypeNames(hit.Kind)) Say(Lately(i, by.Id, l, 3), 1);
            if (c.Kind == Fault.Shield && Ours(by) && hit.Team == 1 && e.Kind == EvKind.Blocked) Say(Lately(i, by.Id, l, 3), 1);
        }
        if (c.Kind is Fault.Chase or Fault.Led or Fault.Aim or Fault.Shield) return all == 0 ? "nothing of that sort happened" : yes < .5f * all ? $"only {yes / all:P0} of it happened on that line" : null;
        if (c.Kind is Fault.Close or Fault.Far or Fault.Chaser && !Regex.IsMatch(c.Text, $@"(within|than) {Regex.Escape(l.Package[l.Part][l.Rule].Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))}\b")) return "another number is on the card"; if (c.Kind == Fault.Rule && !c.Text.Contains(RuleText.Describe(l.Package[l.Part][l.Rule]))) return "another rule is on the card";
        // Where they went, and what they were on while they did.
        void Walks(int from, int to, Func<int, UnitFrame, Vector2?> off, bool standing) { for (int i = Math.Max(1, from); i <= Math.Min(to, _f.Count - 1); i++) foreach (var u in _f[i].Units) if (Ours(u) && off(i, u) is { } away) { var step = u.Pos - Get(i - 1, u.Id).Pos; float d = Vector2.Dot(step, away); if (standing ? step.Length() < .01f : d > .02f) Say(On(u, l), standing ? 1 : d); } }
        if (c.Kind == Fault.Goal)
        {
            var home = _f[0].Units.Where(u => Ours(u)).Select(u => u.Pos).ToList(); var post = home.Aggregate(Vector2.Zero, (a, x) => a + x) / home.Count; int gone = _f.FindIndex(f => f.GotPast > 0);
            // A line that calls them back is to blame for how far it let them go: they have to have been that far out, and turned round on it.
            if (rule.When.Find(x => x.Kind == Cond.FarFromSpot) is { } leash) { var last = gone < 0 ? _f.Count - 1 : gone; float far = _f.Take(last + 1).SelectMany(f => f.Units).Where(u => Ours(u)).Max(u => Vector2.Distance(u.Pos, post)); bool back = false; for (int i = 1; i <= last; i++) foreach (var u in _f[i].Units) if (Ours(u) && On(u, l) && Vector2.Dot(u.Pos - Get(i - 1, u.Id).Pos, post - u.Pos) > 0) back = true; return far < leash.Value - 1 ? $"nobody got {leash.Value} away" : !back ? "nobody turned round on it" : helps ? null : "nothing done to this line helped"; }
            Walks(0, gone < 0 ? _f.Count : gone, (_, u) => Vector2.Distance(u.Pos, post) > 2 ? Vector2.Normalize(u.Pos - post) : null, false);
        }
        else if (c.Kind == Fault.Horn)
        {
            var m = Regex.Match(c.Text, @"^You (gave ground|stood your ground) at (\d+):(\d\d)"); int at = (int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value)) * World.Rate; Walks(at - 60, at + 30, (i, u) => _f[i].Units.Where(x => x is { Team: 1, Captain: true }).OrderBy(x => Vector2.Distance(x.Pos, u.Pos)).FirstOrDefault() is { Id: > 0 } x && Vector2.Distance(x.Pos, u.Pos) < 10 ? Vector2.Normalize(u.Pos - x.Pos) : null, m.Groups[1].Value != "gave ground");
        }
        else return c.Kind is Fault.Close or Fault.Far or Fault.Chaser or Fault.Rule or Fault.Package or Fault.Still or Fault.Planted ? null : $"a line for {c.Kind}";
        return all == 0 ? "nobody went anywhere" : yes < .5f * all ? $"only {yes / all:P0} of the way was on that line" : null;
    }
}
