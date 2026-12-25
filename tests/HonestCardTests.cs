using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using Macrocraft.Sim;
using Xunit;
using Xunit.Abstractions;
namespace Macrocraft.Tests;

/// <summary>
/// Plays many varied fights, badly, and checks every sentence on every card against the recording.
/// Nothing here uses the card's own counting: numbers are counted again from the frames, and a cause is tried out by playing the fight again with other orders.
/// Then every number on every card is changed in turn, and the same checks have to notice.
/// CARDS=500 plays that many instead of the usual hundred or so, and SEED=1234 looks at one of them.
/// </summary>
public class HonestCardTests(ITestOutputHelper log)
{
    static int Env(string name, int usual) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : usual;

    [Fact] public void EveryLessonSaysWhichMistakesItIsAbout()
    {
        // Without this the advice would show after any loss, or after none. See Scenario.Answers.
        Assert.All(Campaign.All.Concat(Challenges.All), s => Assert.True(s.Lesson == "" == (s.Answers.Length == 0), $"{s.Id}: say which mistakes its lesson answers, or the player never gets to read it"));
    }

    [Fact] public void ANewFightLeavesTheOtherGamesAsTheyWere()
    {
        // This once drew 24 other games with every fight that was added, and among those there could be too few causes by bad luck.
        int most = 0; foreach (var s in Game.Fights) { var before = Game.Fights.Where(x => x != s).ToList(); var other = Enumerable.Range(0, 120).Where(i => Game.Drawn(i, Game.Fights, x => x.Id) != Game.Drawn(i, before, x => x.Id)).ToList(); Assert.All(other, i => Assert.Same(s, Game.Drawn(i, Game.Fights, x => x.Id))); most = Math.Max(most, other.Count); }
        log.WriteLine($"{Game.Fights.Count} fights, and the one played most takes {most} of 120 games"); Assert.InRange(most, 1, 8);
    }

    /// <summary>In these games somebody was killed by a shell or a fuse of a soldier who had already fallen. The cards count that, and were once called wrong for it.</summary>
    [Theory, InlineData(331), InlineData(391), InlineData(524)] public void AShellCountsForWhoeverFiredItEvenAfterHisDeath(int seed) => Assert.Empty(new Check(Game.Play(seed)).All());

    [Fact] public void EveryCardIsTrueAndNamesWhatMattered()
    {
        int one = Env("SEED", -1), n = one >= 0 ? 1 : Env("CARDS", 120); var said = new string[n]; var wrong = new List<string>[n]; var missed = new List<string>[n]; int lost = 0, named = 0, told = 0, blamed = 0, believed = 0;
        Parallel.For(0, n, new() { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var g = Game.Play(one >= 0 ? one : i); wrong[i] = new Check(g).All(); (int lies, missed[i]) = new Check(g).Lies(); Interlocked.Add(ref told, lies); if (new Check(g).Blame() is { } lie) { Interlocked.Increment(ref blamed); if (!lie.Noticed) { Interlocked.Increment(ref believed); missed[i].Add("believed: " + lie.Told); } } if (!g.Card.Won) Interlocked.Increment(ref lost); if (g.Card.Cause != null) Interlocked.Increment(ref named);
            said[i] = $"{g}\n      {string.Join("\n      ", g.Card.Lines)}{(g.Card.Advice != null ? "\n      > " + g.Card.Advice : "")}{string.Concat(g.Q.Tried.OrderByDescending(x => x.Mean).Take(4).Select(x => $"\n         {(x.Passed ? "yes" : "no ")} {x.Kind} {x.First:+0.00;-0.00} {x.Mean:+0.00;-0.00} {x.Text}"))}{string.Concat(wrong[i].Select(x => "\n   ** " + x))}{string.Concat(missed[i].Select(x => "\n   ?? " + x))}";
        });
        foreach (var s in said) log.WriteLine(s); log.WriteLine($"{n} fights, {lost} lost, {named} with a cause. {missed.Sum(m => m.Count) - believed} of {told} changed numbers went unnoticed, and {believed} of {blamed} wrong reasons.");
        Assert.True(wrong.All(w => w.Count == 0), string.Join("\n", Enumerable.Range(0, n).Where(i => wrong[i].Count > 0).Select(i => $"seed {(one >= 0 ? one : i)}: {string.Join("; ", wrong[i])}")));
        if (one < 0) { Assert.True(lost >= n / 2, "too few of these fights are lost to learn anything"); Assert.True(named >= n / 4, "hardly any card names a cause"); }
        // Now and then a changed sentence is true as well, and a reason that made no difference from other starts did in this one. More than that, and whoever checks here has gone blind.
        int slipped = missed.Sum(m => m.Count) - believed; Assert.True(slipped * 50 <= told, $"{slipped} of {told} changed numbers went unnoticed"); Assert.True(believed * 2 <= blamed + 1, $"{believed} of {blamed} wrong reasons were believed");
    }
}

/// <summary>One fight played badly by a random player, and the card it got.</summary>
sealed class Game
{
    public int Seed; public Scenario S = null!; public Recording R = new(); public World W = null!; public List<Package> Offer = new(); public Story Card = null!; public Inquest Q = null!; public string How = "";
    public override string ToString() => $"#{Seed} {S.Id} {(W.Winner == 0 ? "WON" : "LOST")} {W.Time:0.0}s, {How}";
    static readonly List<Package> Shipped = typeof(Package).Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static)).Where(m => m.ReturnType == typeof(Package) && m.GetParameters().All(p => p.HasDefaultValue)).OrderBy(m => m.DeclaringType!.Name + m.Name).Select(m => (Package)m.Invoke(null, m.GetParameters().Select(p => p.DefaultValue).ToArray())!).Where(p => p.Name != "").DistinctBy(p => p.Name).ToList();
    public static readonly List<Scenario> Fights = Campaign.All.Concat(Challenges.All).Concat(Drills.All.Select(d => d.Scenario)).ToList();

    /// <summary>
    /// Everything there is draws a number for this game, and the highest is played. So a new fight or package only takes over the few games it wins,
    /// and all the others stay the games they were. Counting through a list would turn every game into another one.
    /// </summary>
    public static T Drawn<T>(int game, List<T> all, Func<T, string> name) => all.MaxBy(x => { ulong h = 14695981039346656037; foreach (char c in $"{game}/{name(x)}") h = (h ^ c) * 1099511628211; h = (h ^ h >> 33) * 0xff51afd7ed558ccd; return h ^ h >> 33; })!;

    public static Game Play(int seed)
    {
        var r = new Random(seed * 7919 + 17); var g = new Game { Seed = seed, S = seed % 4 == 3 ? Field(r, seed) : Drawn(seed, Fights, s => s.Id) }; var s = g.S; if (s.FullBase) g.S = s = Field(r, seed);
        g.Offer = s.Given.Concat(Enumerable.Range(1, 2).Select(k => Drawn(seed * 3 + k, Shipped, p => p.Name))).DistinctBy(p => p.Name).ToList(); for (int i = 0, n = g.Offer.Count; i < n; i++) if (r.Next(2) == 0) g.Offer.Add(Edited(g.Offer[i], r, i + 2));
        var w = g.W = s.Build(new Tuning()); g.R.Add(w); int hands = r.Next(5); g.How = hands switch { 0 => "left alone", 1 => "by hand", 2 => "one order", 3 => "keeps changing", _ => "a plan" };
        if (hands == 1) { var bot = new HumanBot(s, BotSkill.All[r.Next(3)], new() { Step = (StepWay)r.Next(3), Focus = (FocusOn)r.Next(3), Room = 1 + 6 * r.NextSingle(), Together = r.Next(2) == 0, Wait = r.Next(2) == 0 }, seed); while (w.Winner < 0) { bot.Act(w); w.Step(); g.R.Add(w); } }
        else
        {
            var next = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Tag).Distinct().ToDictionary(t => t, _ => 0);
            while (w.Winner < 0)
            {
                foreach (int tag in next.Keys.ToList())
                {
                    if (w.Tick < next[tag]) continue; var ids = w.Units.Where(u => u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier()).Select(u => u.Id).ToArray(); next[tag] = hands switch { 3 => w.Tick + 30 + r.Next(200), 4 => w.Tick + 200 + r.Next(300), _ => 99999999 }; if (ids.Length == 0) continue;
                    if (w.Tick == 0 ? r.Next(4) > 0 : r.Next(hands == 3 ? 3 : 2) == 0) w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: r.Next(9) == 0 ? null : g.Offer[r.Next(g.Offer.Count)]));
                    if (hands == 0) continue; var foes = w.Units.Where(u => u.Team == 1).ToList(); var foe = foes.Count > 0 ? foes[r.Next(foes.Count)] : null; var to = foe != null && r.Next(3) > 0 ? foe.Pos : new Vector2(r.NextSingle() * s.Width, r.NextSingle() * s.Height);
                    w.Issue(r.Next(10) switch { 0 or 1 => new(0, OrderKind.Move, ids, to), 2 when foe != null => new(0, OrderKind.AttackUnit, ids, Target: foe.Id), 3 when hands == 3 => new(0, OrderKind.Idle, ids), _ => new(0, OrderKind.Attack, ids, to) });
                }
                w.Step(); g.R.Add(w);
            }
        }
        g.Q = new Inquest(s, w.T, w.Log, g.R, g.R.Frames.Count - 1, g.Offer); g.Card = g.Q.Hold(); return g;
    }

    /// <summary>An open field with whoever turns up.</summary>
    static Scenario Field(Random r, int seed)
    {
        UnitKind[] ours = [UnitKind.Rifle, UnitKind.Rifle, UnitKind.Brawler, UnitKind.Runner, UnitKind.Lobber, UnitKind.Shieldbearer], theirs = [.. ours, UnitKind.Decoy, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Jammer]; Package?[] use = [null, Packages.Chaser(), Packages.Straight(), Packages.Guesser(), Packages.Pack(), Packages.Behind(), Packages.Kite(), Packages.Gunner()];
        var s = new Scenario { Id = "field-" + seed, Title = "Field", Width = 50, Height = 34, CanEdit = r.Next(4) > 0, TimeLimit = 90, Given = { Packages.Kite(), Packages.Press() } }; int mine = 1 + r.Next(3), waves = 1 + r.Next(3);
        for (int i = 0; i < mine; i++) s.Squads.Add(new(0, ours[r.Next(ours.Length)], 3 + r.Next(6), 8, 34f * (i + 1) / (mine + 1)) { Group = i + 1 });
        for (int i = 0; i < waves; i++) { float y = 6 + 22 * r.NextSingle(), at = i * (6 + 8 * r.NextSingle()); for (int k = 0; k < 1 + r.Next(2); k++) { var kind = theirs[r.Next(k == 0 ? 6 : theirs.Length)]; s.Squads.Add(new(1, kind, kind >= UnitKind.Keg ? 1 + r.Next(3) : 3 + r.Next(6), 42, y + k * 3) { At = at, Attack = new(8, 17), Package = kind == UnitKind.Lobber ? use[2 + r.Next(2)] : kind >= UnitKind.Decoy ? null : use[r.Next(use.Length)] }); } }
        return s;
    }
    static Package Edited(Package p, Random r, int n)
    {
        var c = p.Clone(); c.Name = $"{p.Name} {n}";
        for (int i = 0; i < 1 + r.Next(3); i++)
        {
            var part = c[(Part)r.Next(3)]; if (part.Count == 0) continue; int k = r.Next(part.Count); var rule = part[k];
            switch (r.Next(4))
            {
                case 0: rule.On = false; break; case 1: (part[k], part[0]) = (part[0], part[k]); break;
                case 2: if (rule.When.Find(x => x.Value > 0) is { } x) x.Value = MathF.Max(.5f, MathF.Round(x.Value * (.3f + 1.7f * r.NextSingle()) * 4) / 4); break;
                default: if (rule.Value > 0) rule.Value = MathF.Max(1, MathF.Round(rule.Value * (.25f + 1.75f * r.NextSingle()) * 4) / 4); break;
            }
        }
        return c;
    }
}

/// <summary>Somebody watching the recording with a notebook. Everything is counted from the frames.</summary>
sealed class Eyes
{
    public sealed class Life { public int Id, Tag, Team, Born, Band = -1, Squad = -1, DiedAt = -1, Killer; public UnitKind Kind; public Vector2 At; public readonly List<int> HitAt = new(); }
    public readonly record struct Blow(int At, int On, int By, float Value, bool Blocked);
    public sealed class Group { public float At; public readonly List<int> Squads = new(); public readonly List<(UnitKind Kind, int Count)> Kinds = new(); }

    public readonly Dictionary<int, Life> All = new(); public readonly List<Blow> Blows = new(); public readonly List<(int At, int By, EvKind Kind)> Shots = new(); public readonly List<(int At, int By, EvKind Kind)> Landed = new(); public readonly List<(int At, int On)> Hooked = new(); /* kegs that went off and hooks that were thrown */ public readonly List<(int At, int By)> Other = new(); public readonly List<Group> Bands = new();
    public readonly Recording R; public readonly Tuning T; public readonly List<int> Tags; readonly Dictionary<int, int[]> _facing = new();

    public Eyes(Recording r, Scenario s, Tuning t)
    {
        R = r; T = t;
        for (int i = 0; i < r.Frames.Count; i++)
        {
            foreach (var u in r.Frames[i].Units) if (!All.ContainsKey(u.Id)) All[u.Id] = new() { Id = u.Id, Tag = u.Tag, Team = u.Team, Born = i, Kind = u.Kind, At = u.Pos };
            foreach (var e in r.Frames[i].Events) switch (e.Kind)
            {
                case EvKind.Hit or EvKind.Blocked: Blows.Add(new(i, e.Unit, e.Other, e.Value, e.Kind == EvKind.Blocked)); if (All.TryGetValue(e.Unit, out var v)) { v.HitAt.Add(i); v.Killer = e.Other; } break;
                case EvKind.Shot or EvKind.Melee or EvKind.ShellFired: Shots.Add((i, e.Unit, e.Kind)); break; case EvKind.ShellLanded or EvKind.Blast: Landed.Add((i, e.Unit, e.Kind)); if (e.Kind == EvKind.Blast) Other.Add((i, e.Unit)); break; case EvKind.HookThrown: Other.Add((i, e.Unit)); break;
                case EvKind.Hooked: Hooked.Add((i, e.Unit)); break; case EvKind.Death: if (All.TryGetValue(e.Unit, out var d)) d.DiedAt = i; break;
            }
        }
        Tags = All.Values.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Tag).Distinct().Order().ToList();
        // One attack is everybody who sets out within four seconds and ten steps of each other.
        for (int pass = 0; pass < 1; pass++) foreach (var (q, i) in s.Squads.Select((q, i) => (q, i)).Where(x => x.q.Team == 1 && x.q.Count > 0 && x.q.Kind.IsSoldier()).OrderBy(x => x.q.At))
        {
            var with = Bands.FirstOrDefault(b => q.At <= b.At + 4 && b.Squads.Any(j => new Vector2(s.Squads[j].X - q.X, s.Squads[j].Y - q.Y).Length() <= 10)); if (with == null) Bands.Add(with = new() { At = q.At }); with.Squads.Add(i);
            int k = with.Kinds.FindIndex(x => x.Kind == q.Kind); if (k < 0) with.Kinds.Add((q.Kind, q.Count)); else with.Kinds[k] = (q.Kind, with.Kinds[k].Count + q.Count);
        }
        foreach (var u in All.Values) if (s.Squads.Select((q, i) => (q, i)).Where(x => x.q.Team == u.Team && x.q.Kind == u.Kind && Math.Abs(Math.Max(0, x.q.At) * World.Rate - u.Born) <= 2).OrderBy(x => Vector2.Distance(new(x.q.X, x.q.Y), u.At)).Select(x => (int?)x.i).FirstOrDefault() is { } squad) { u.Squad = squad; if (u.Team == 1) u.Band = Bands.FindIndex(b => b.Squads.Contains(squad)); }
    }

    public UnitFrame? See(int frame, int id)
    {
        for (int i = Math.Min(frame, R.Frames.Count - 1); i >= Math.Max(0, frame - 2); i--) { var us = R.Frames[i].Units; int a = 0, b = us.Length - 1; while (a <= b) { int m = (a + b) / 2; if (us[m].Id == id) return us[m]; if (us[m].Id < id) a = m + 1; else b = m - 1; } }
        return null;
    }
    public static float Gap(in UnitFrame a, in UnitFrame b) => Vector2.Distance(a.Pos, b.Pos) - a.Radius - b.Radius;
    /// <summary>It has an enemy near enough to matter.</summary>
    public bool Busy(int i, in UnitFrame u) { foreach (int h in All[u.Id].HitAt) if (h <= i && i - h < World.Rate) return true; float reach = T[u.Kind].Range + 3; foreach (var e in R.Frames[i].Units) if (e.Team == 1 && Gap(u, e) < reach) return true; return false; }
    /// <summary>Which attack a squad is up against: the last to arrive of those close by.</summary>
    public int Facing(int tag, int frame)
    {
        if (!_facing.TryGetValue(tag, out var f))
        {
            f = new int[R.Frames.Count]; int now = -1;
            for (int i = 0; i < f.Length; i++)
            {
                if (i % 5 == 0)
                {
                    var us = R.Frames[i].Units; var near = new Dictionary<int, float>(); foreach (var u in us) if (u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier()) foreach (var e in us) if (e.Team == 1 && All[e.Id].Band is >= 0 and var b && Vector2.Distance(u.Pos, e.Pos) is < 15 and var d) near[b] = MathF.Min(near.GetValueOrDefault(b, 99), d);
                    if (near.Count > 0) { float late = near.Keys.Max(b => Bands[b].At); now = near.Where(x => late - Bands[x.Key].At <= 4).MinBy(x => x.Value - (x.Key == now ? 2 : 0)).Key; }
                }
                f[i] = now;
            }
            _facing[tag] = f;
        }
        return f[Math.Clamp(frame, 0, f.Length - 1)];
    }
}

/// <summary>Reads a card sentence by sentence. Every sentence has to be one it knows, and every number, name and time in it has to be what the recording shows.</summary>
sealed class Check(Game g)
{
    readonly Eyes _e = new(g.R, g.S, g.W.T); readonly List<string> _bad = new(); readonly Tuning _t = g.W.T; readonly List<Frame> _f = g.R.Frames;
    const string Vs = @"(?: against (?<foe>the .+?))?", Share = @"(?<share>\d+% of the fight|the whole fight)", While = @"(?:While (?<part>attacking|left alone), )?";
    /// <summary>Somebody the card talks about: some squads, and only while they carried this, unless it does not matter.</summary>
    sealed record Who(List<int> Tags, bool Any, string? Pack);

    void Bad(string s) => _bad.Add(s);
    void Near(string what, float shown, float real, float slack) { if (MathF.Abs(shown - real) > slack) Bad($"{what}: the card says {shown:0.##}, the recording {real:0.##}"); }

    /// <param name="prove">Whether to play the fight again to see that the cause matters, which takes most of the time.</param>
    public List<string> All(bool prove = true)
    {
        var c = g.Card; if (!g.Q.Matched) Bad("the same orders did not give the same fight"); if (c.Lines.Count is < 1 or > 3) Bad($"{c.Lines.Count} lines");
        foreach (var l in c.Lines) { if (l.Contains("  ") || l.Contains("..") || !l.EndsWith('.') || Regex.IsMatch(l, ", (Squad \\d|Your squad|Both squads|New units|All \\d)")) Bad($"untidy: \"{l}\""); Read(l.StartsWith("That was close. ") ? l[16..] : l); }
        if (c.TurnedAt < 0 || c.TurnedAt >= _f.Count) Bad("it turned outside the fight"); else if (c.Lines.Any(l => l.Contains("It turned"))) Turned(c);
        if (c.Cause is { } why) { if (!c.Lines.Any(l => l.Contains(why.Text))) Bad("the cause is not on the card"); if (_bad.Count == 0 && prove) new Trial(g, _e).Run(why, c.Lines.First(l => l.Contains(why.Text)), Bad); }
        // Two mistakes at once lose fights that putting right only one of them does not win. The advice may still show then, but only about one of them, and that one has to do half as much as a cause.
        else if (c.Advice != null)
        {
            if (c.Advice != g.S.Lesson || !g.S.HasObjective && _e.Tags.Count < 2 || c.Half is not { } half || !g.S.Answers.Contains(half.Kind)) Bad("advice without a cause"); else { Read(half.Text); if (_bad.Count == 0 && prove) new Trial(g, _e).Run(half, half.Text, Bad, .5f); }
        }
        return _bad;
    }

    /// <summary>
    /// Names a mistake as the reason that made no difference: of those the inquest tried and dropped, the one that helped least from other starts. It is the hardest lie there is, because
    /// all of those looked good in this very fight. Returns the sentence, and whether anybody noticed. Null when nothing like it was tried.
    /// </summary>
    public (string Told, bool Noticed)? Blame() { if (g.Q.Tried.Where(x => !x.Passed && x.Mean < .04f).MinBy(x => x.Mean) is not { } x) return null; bool no = false; new Trial(g, _e).Run(x.Of, x.Text, _ => no = true); return ($"{x.Text} ({x.First:+0.00;-0.00} here, {x.Mean:+0.00;-0.00} on average)", no); }

    /// <summary>Changes every number on the card in turn and returns the changed sentences that nobody would have noticed.</summary>
    public (int Told, List<string> Missed) Lies()
    {
        var c = g.Card; int told = 0; var missed = new List<string>();
        for (int i = 0; i < c.Lines.Count; i++) foreach (Match m in Regex.Matches(c.Lines[i], @"\d+:\d\d|\d+(?:\.\d+)?%?"))
        {
            string was = c.Lines[i], n = m.Value, lie = n.Contains(':') ? Later(n) : n.EndsWith('%') ? $"{(int.Parse(n[..^1]) is var p && p > 60 ? p - 25 : p + 25)}%" : n.Contains('.') ? (float.Parse(n, CultureInfo.InvariantCulture) + 3).ToString("0.0#", CultureInfo.InvariantCulture) : $"{int.Parse(n) + 3}"; var why = c.Cause;
            string now = c.Lines[i] = was[..m.Index] + lie + was[(m.Index + n.Length)..]; if (why != null && was.IndexOf(why.Text, StringComparison.Ordinal) is >= 0 and var at) c.Cause = why with { Text = now[at..(at + why.Text.Length + now.Length - was.Length)] };
            told++; _bad.Clear(); if (All(false).Count == 0) missed.Add($"\"{now}\" (it was {n})"); (c.Lines[i], c.Cause) = (was, why);
        }
        return (told, missed);
        static string Later(string t) { int s = int.Parse(t.Split(':')[0]) * 60 + int.Parse(t.Split(':')[1]) + 7; return $"{s / 60}:{s % 60:00}"; }
    }

    /// <summary>A sentence about somebody who was never there, or about something nobody did, leaves nothing to count.</summary>
    void Read(string s) { try { if (!Known(s)) Bad($"no idea what this means: \"{s}\""); } catch (InvalidOperationException) { Bad($"nothing like it happened: \"{s}\""); } }

    bool Known(string s)
    {
        Match m; bool Is(string pattern) => (m = Regex.Match(s, "^" + pattern + "$")).Success; string G(string n) => m.Groups[n].Value; float N(string n) => G(n) == "nobody" ? 0 : float.Parse(G(n), CultureInfo.InvariantCulture); bool Has(string n) => m.Groups[n].Success;

        if (Is(@"(?<who>.+?) fought(?: (?<foe>the .+?))? without a package: (?<you>you|it) lost (?<a>\d+) and they lost (?<b>\d+|nobody)\.")) { var w = Subject(G("who")) with { Any = false, Pack = null }; Losses(w, G("foe"), N("a"), N("b")); return true; }
        if (Is(@"(?<who>.+?) against (?<foe>the .+?|all of them): (?<you>you|it) lost (?<a>\d+) and they lost (?<b>\d+|nobody)\.")) { Losses(Subject(G("who")), G("foe"), N("a"), N("b")); return true; }
        if (Is(@"(?<foe>The .+?) did the most harm: you lost (?<a>\d+) and they lost (?<b>\d+|nobody)\."))
        {
            var all = new Who(_e.Tags, true, null); string foe = "the" + G("foe")[3..]; Losses(all, foe, N("a"), N("b")); int b = Band(foe, all); foreach (int o in Met(all)) if (o != b && Lost(all, o).Known > N("a")) Bad($"{Name(o)} killed more than {foe}"); return true;
        }
        if (Is(While + @"(?<who>.+?) let (?<foe>the .+?|them) come within (?<d>[\d.]+) before backing off\.")) { TooClose(Subject(G("who")), G("foe"), G("part"), N("d")); return true; }
        if (Is(While + $@"(?<who>.+?) spent {Share}{Vs} backing away from anyone closer than (?<d>[\d.]+)\. It fired (?<n>\d+) shots?\."))
        {
            var w = Subject(G("who")); Spent(w, G("foe"), G("part"), G("share"), r => r.Do == Act.BackAway && r.Value == N("d")); int band = Band(G("foe"), w); Near("shots", N("n"), Shots(w, band), band < 0 ? 0 : 2); return true;
        }
        if (Is(While + $@"(?<who>.+?) spent {Share}{Vs} closing in on anyone farther than (?<d>[\d.]+)\.")) { Spent(Subject(G("who")), G("foe"), G("part"), G("share"), r => r.Do == Act.Chase && r.Value == N("d")); return true; }
        if (Is(While + $@"(?<who>.+?) spent {Share}{Vs} on one rule: ""(?<rule>.+)""\.")) { string rule = G("rule"); Spent(Subject(G("who")), G("foe"), G("part"), G("share"), r => RuleText.Describe(r) == rule); return true; }
        if (Is($@"(?<who>.+?) spent {Share}{Vs} inside a jammer's field, where packages don't run\.(?<alive> The jammer was still standing at the end(?<weak>, and it falls to a few shots)?\.)?")) { var w = Subject(G("who")); if (Has("alive") != _f[^1].Units.Any(u => u.Team == 1 && u.Kind == UnitKind.Jammer)) Bad("the jammer was gone, or was not"); if (Has("weak") && _t[UnitKind.Jammer].Hp > 12 * _e.All.Values.Where(u => u.Team == 0 && w.Tags.Contains(u.Tag)).Max(u => _t[u.Kind].Damage)) Bad("it takes more than a few shots"); Fits("jammed", G("share"), Part(w, Band(G("foe"), w), (_, u) => u.Jammed), G("foe")); return true; }
        if (Is($@"(?<who>.+?)(?<sent> had got where you sent (?:it|them) and)? had no orders for {Share}{Vs}\."))
        {
            var w = Subject(G("who")); bool sent = _f.Any(f => f.Units.Any(u => u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag) && u.Order != OrderKind.Idle)); if (sent != Has("sent") && (Has("sent") || G("share") == "the whole fight")) Bad(sent ? "it did get an order" : "it was never sent anywhere"); Fits("without orders", G("share"), Part(w, Band(G("foe"), w), (_, u) => u.Order == OrderKind.Idle), G("foe")); return true; }
        if (Is(@"(?:Against (?<foe>the .+), )?(?<who>.+?) put (?<p>\d+)% of (?:its|their) hits into (?:canvas )?(?<kind>\w+)\."))
        {
            var w = Subject(G("who")); int band = Band(G("foe"), w); var hits = Ours(w, band); Near("hits into " + G("kind"), N("p"), 100f * hits.Count(b => RuleText.TypeNames(_e.All[b.On].Kind) == G("kind")) / Math.Max(1, hits.Count), 4); return true;
        }
        if (Is($@"(?<p>\d+)% of (?<who>.+?)(?:'s|') hits{Vs} landed on the front of a shield, which stops most of the damage\.")) { var w = Subject(G("who")); var hits = Ours(w, Band(G("foe"), w)); Near("blocked", N("p"), 100f * hits.Count(b => b.Blocked) / Math.Max(1, hits.Count), 4); if (_t[UnitKind.Shieldbearer].FrontBlock < .5f) Bad("a shield does not stop most of it"); return true; }
        if (Is($@"{While}(?<who>.+?) stood still for (?<p>\d+)% of (?:its|their) reloads{Vs}\. A (?<kind>\w+) that steps after each shot reloads (?<x>[\d.]+) times as fast\."))
        {
            var w = Subject(G("who")); int band = Band(G("foe"), w); Near("reloads standing still", N("p"), 100 * Planted(w, band, Has("part")), band < 0 ? 5 : 8); var kind = Enum.GetValues<UnitKind>().First(k => RuleText.TypeNoun(k) == G("kind")); Near("reload", N("x"), 1 / _t[kind].PlantedReload, .06f); if (!_e.All.Values.Any(u => u.Team == 0 && w.Tags.Contains(u.Tag) && u.Kind == kind)) Bad($"no {kind} there"); return true;
        }
        if (Is($@"(?<who>.+?) backed away from (?<kinds>.+?), which hit harder on anyone moving away\. (?<p>\d+)% of the damage{Vs} came that way\.")) { var w = Subject(G("who")); Chased(w, Band(G("foe"), w), N("p"), G("kinds")); if (!Running(w, -1, r => r.Do == Act.BackAway).Any()) Bad("it never backed away"); return true; }
        if (Is($@"(?<p>\d+)% of the damage to (?<who>.+?){Vs} came from (?<kinds>.+?) hitting units that were moving away, which hurts more\.")) { var w = Subject(G("who")); Chased(w, Band(G("foe"), w), N("p"), G("kinds")); return true; }
        if (Is(@"(?:Against (?<foe>the .+?), )?(?<a>\d+) of the (?<b>\d+) shells that hit were aimed ahead, at where (?<who>.+?) jumps to\.")) { var w = Subject(G("who")); var flew = Shells(Band(G("foe"), w), w).Where(x => x.Caught > 0).ToList(); Near("shells that hit", N("b"), flew.Count, 0); Near("aimed ahead", N("a"), flew.Count(x => x.Ahead), 0); if (!Running(w, -1, r => r.Do == Act.Dodge).Any()) Bad("it never dodged"); return true; }
        if (Is($@"Shells did (?<p>\d+)% of the damage to (?<who>.+?){Vs}\. (?<a>\d+) of the (?<b>\d+) fired hit somebody(?:, up to (?<m>\d+) at once)?\."))
        {
            var w = Subject(G("who")); int band = Band(G("foe"), w); Damage(w, band, N("p"), k => _t[k].ShellSpeed > 0); var flew = Shells(band, w); Near("shells that hit", N("a"), flew.Count(x => x.Caught > 0), 0); Near("shells fired", N("b"), Fired(band, w), 0); if (Has("m")) Near("most at once", N("m"), flew.Max(x => x.Caught), 0); return true;
        }
        if (Is($@"Kegs did (?<p>\d+)% of the damage to (?<who>.+?){Vs}\.(?: The worst blast caught (?<m>\d+) at once\.)?")) { var w = Subject(G("who")); int band = Band(G("foe"), w); Damage(w, band, N("p"), k => k == UnitKind.Keg); if (Has("m")) Near("worst blast", N("m"), _e.Landed.Where(x => x.Kind == EvKind.Blast && Theirs(x.By, band, w)).Max(x => Caught(x.At, x.By)), 0); return true; }
        if (Is($@"Hooks pulled (?<a>\d+) of (?<who>.+?) away{Vs}, and (?<b>\d+) of them died within 4 seconds\."))
        {
            var w = Subject(G("who")); int band = Band(G("foe"), w); var hooked = _e.Hooked.Where(h => Is2(w, h.At, h.On)).ToList(); Near("hooked", N("a"), hooked.Count, band < 0 ? 0 : 2); Near("died of it", N("b"), hooked.Select(h => h.On).Distinct().Count(id => _e.All[id].DiedAt is >= 0 and var d && hooked.Any(h => h.On == id && d >= h.At && d - h.At <= 4 * World.Rate)), band < 0 ? 0 : 2); return true;
        }
        if (Is($@"(?<who>.+?) stood still for (?<s>[\d.]+) seconds while being hit{Vs}, without firing back\.")) { var w = Subject(G("who")); Near("seconds standing still", N("s"), w.Tags.Min(t => Stood(t, Band(G("foe"), w))) * World.Dt, 1.2f); return true; }
        if (Is($@"(?<who>.+?) took (?<p>\d+)% of (?:its|their) damage{Vs} while walking where you sent (?:it|them), not fighting\."))
        {
            var w = Subject(G("who")); var b = On(w, Band(G("foe"), w)); Near("damage while walking", N("p"), 100 * b.Where(x => _e.See(x.At, x.On) is { } u && u.Order == OrderKind.Move && u.Vel.LengthSquared() > .3f && u.Rule < 0).Sum(x => x.Value) / MathF.Max(1, b.Sum(x => x.Value)), 6); return true;
        }
        if (Is(@"(?<who>.+?) never attacked anything\.")) { var w = Subject(G("who")); if (_e.Blows.Any(b => _e.All[b.On].Team == 1 && Is2(w, b.At, b.By)) || _e.Shots.Any(x => Is2(w, x.At, x.By))) Bad($"{G("who")} did attack"); if (_e.All.Values.Where(u => u.Team == 0 && w.Tags.Contains(u.Tag) && u.Kind.IsSoldier()).All(u => _t[u.Kind].Damage <= 0)) Bad($"{G("who")} has nothing to attack with"); return true; }
        if (Is(@"(?<who>.+?) first attacked at (?<t>\d+:\d\d)\. (?<other>.+?) was (?:already gone|down to (?<a>\d+) of (?<b>\d+)) by then\."))
        {
            var w = Subject(G("who")); int at = _e.Shots.Select(x => (x.At, x.By)).Concat(_e.Other).Where(x => Is2(w, x.At, x.By)).Min(x => x.At); if (Clock(at) != G("t")) Bad($"first attacked at {Clock(at)}"); var o = Subject(G("other")); int left = _f[at].Units.Count(u => u.Team == 0 && o.Tags.Contains(u.Tag) && u.Kind.IsSoldier()); Near("left by then", Has("a") ? N("a") : 0, left, 0); if (Has("b")) Near("size", N("b"), _e.All.Values.Count(u => u.Team == 0 && o.Tags.Contains(u.Tag) && u.Kind.IsSoldier()), 0); return true;
        }
        if (Is(@"You still had (?<a>\d+) minerals to spend when it ended\.")) { Near("minerals", N("a"), _f[^1].Minerals, .6f); return true; }

        if (Is(@"(?<who>.+?) never threw a hook\.")) { var w = Subject(G("who")); if (_f.Any(f => f.Events.Any(e => e.Kind == EvKind.HookThrown && w.Tags.Contains(_e.All[e.Unit].Tag) && _e.All[e.Unit].Team == 0))) Bad("somebody did throw one"); if (!_e.All.Values.Any(u => u.Team == 0 && u.Kind == UnitKind.Harpooner && w.Tags.Contains(u.Tag))) Bad("nobody there has a hook"); return true; }
        if (Is(@"(?<who>.+?) threw (?<n>\d+) hooks(?: and caught (?<c>nobody|one enemy|\d+ enemies)\. (?:Shields turned (?<t>every one|\d+) of them aside\.|(?<dodge>They step out of a hook's way, but not inside a jammer's field\.)|(?<slow>A hook takes up to a second to arrive, so throw ahead of anyone who is walking\.))|, and (?<all>every one|\d+) of them caught somebody\.)"))
        {
            var w = Subject(G("who")); int thrown = _e.Other.Count(x => _f[x.At].Events.Any(e => e.Kind == EvKind.HookThrown && e.Unit == x.By) && Is2(w, x.At, x.By)), caught = _f.SelectMany((f, i) => f.Events.Where(e => e.Kind == EvKind.Hooked && Is2(w, i, e.Other))).Count(); Near("hooks thrown", N("n"), thrown, 0);
            Near("caught", Has("all") ? G("all") == "every one" ? thrown : N("all") : G("c") == "nobody" ? 0 : G("c") == "one enemy" ? 1 : int.Parse(G("c").Split(' ')[0]), caught, 0); if (Has("t")) Near("turned aside", G("t") == "every one" ? thrown : N("t"), _e.Blows.Count(b => b.Blocked && b.Value <= 0 && _e.All[b.On].Team == 1 && Is2(w, b.At, b.By)), 0);
            if (Has("dodge") && !_f.Any(f => f.Units.Any(u => u.Team == 1 && Rule(u)?.Do == Act.Sidestep))) Bad("none of them ever stepped aside"); return true;
        }

        if (Is(@"You (?<did>gave|stood your) ground at (?<t>\d+:\d\d) while their captain flew a (?<flag>hound|ram)\. He charged, and you lost (?<n>\d+) in the next (?<s>\d+) seconds\."))
        {
            bool hound = G("flag") == "hound"; if (hound != (G("did") == "gave")) Bad("that flag waits for the opposite"); if (!g.Card.Won && Clock(g.Card.TurnedAt) != G("t")) Bad($"the mark in the replay is at {Clock(g.Card.TurnedAt)}"); var ups = _f.SelectMany((f, i) => f.Events.Select(e => (At: i, e.Kind, Who: e.Unit, Flag: (Flag)e.Other))).Where(e => e.Kind is EvKind.HornRaised or EvKind.HornLowered or EvKind.HornBlown && _e.All[e.Who].Team == 1).ToList();
            // A horn that went up at that moment and was then blown, not lowered again.
            var blown = ups.Where(e => e.Kind == EvKind.HornBlown && e.Flag == (hound ? Flag.Hound : Flag.Ram)).Select(e => (Up: ups.LastOrDefault(x => x.Who == e.Who && x.At < e.At), Blown: e)).Where(x => x.Up.Kind == EvKind.HornRaised && Clock(x.Up.At) == G("t")).ToList(); if (blown.Count == 0) { Bad("no horn went up then"); return true; }
            int Fell(int from) => _e.All.Values.Count(u => u.Team == 0 && u.Kind.IsSoldier() && u.DiedAt > from && u.DiedAt <= from + N("s") * World.Rate); if (!blown.Any(x => Fell(x.Blown.At) == N("n"))) Bad($"lost after the charge: the card says {G("n")}, the recording {string.Join(" or ", blown.Select(x => Fell(x.Blown.At)))}");
            // How many of those near his men were walking away from them in the last moments before.
            float Away(int up, int captain)
            {
                int near = 0, away = 0; for (int i = Math.Max(0, up - 20); i <= up; i++) { var his = _f[i].Units.Where(u => u.Leader == captain).ToList(); if (his.Count > 0) foreach (var u in _f[i].Units) if (u.Team == 0 && u.Kind.IsSoldier() && his.MinBy(x => Eyes.Gap(u, x)) is var m && Eyes.Gap(u, m) <= _t.HornReach) { near++; if (u.Vel.LengthSquared() > .5f && Vector2.Dot(Vector2.Normalize(u.Vel), Vector2.Normalize(u.Pos - m.Pos)) > .3f) away++; } }
                return away / (float)Math.Max(1, near);
            }
            if (!blown.Any(x => Away(x.Up.At, x.Up.Who) is var share && (hound ? share > .2f : share < .45f))) Bad($"they had not {(hound ? "given ground" : "stood their ground")}: {string.Join(" or ", blown.Select(x => $"{Away(x.Up.At, x.Up.Who):0.00}"))} of them were walking away"); return true;
        }

        // Fights about something else than killing everyone.
        if (Is(@"(?:Nobody ever|(?<who>.+?) never) hit (?:an?|the) (?<it>\w+)\.")) { var w = Has("who") ? Subject(G("who")) : new(_e.Tags, true, null); if (OnGoal(w) > 0) Bad($"{G("who")} did hit the {G("it")}"); if (G("it") != g.S.One) Bad("that is not what it was about"); return true; }
        if (Is(@"Only (?<p>\d+)% of (?:all your|(?<who>.+?)(?:'s|')) hits landed on (?:the )?(?<it>\w+)\.")) { var w = Has("who") ? Subject(G("who")) : new(_e.Tags, true, null); Near("hits that counted", N("p"), 100f * OnGoal(w) / Math.Max(1, Ours(w, -1).Count), 4); if (G("it") != g.S.One && G("it") != g.S.Many) Bad("that is not what it was about"); return true; }
        if (Is(@"(?<who>.+?) was (?<d>\d+) away, on average, whenever the (?<it>\w+) was hit\."))
        {
            var w = Subject(G("who")); var ward = _e.All.Values.Where(u => u.Team == 0 && u.Squad >= 0 && g.S.Squads[u.Squad].March != null).Select(u => u.Id).ToHashSet();
            var off = _e.Blows.Where(b => ward.Contains(b.On)).Select(b => (Us: _f[b.At].Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag)).ToList(), It: _e.See(b.At, b.On)!.Value)).Where(x => x.Us.Count > 0).Select(x => x.Us.Min(u => Eyes.Gap(u, x.It))).ToList(); Near("distance", N("d"), off.Average(), .8f); return true;
        }
        if (Is(@"(?<who>.+?) had gone (?<d>\d+) away from the gate(?:, after (?:a )?(?<kind>\w+))?\."))
        {
            var w = Subject(G("who")); int first = _f.FindIndex(f => f.Units.Length > 0 && f.Events.Any(e => e.Kind == EvKind.Through)); if (first < 0) { Bad("nobody got through"); return true; } bool Its(UnitFrame u) => u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag);
            static float To(Gate x, Vector2 p) { float dx = MathF.Max(0, MathF.Max(x.X - p.X, p.X - x.X - x.W)), dy = MathF.Max(0, MathF.Max(x.Y - p.Y, p.Y - x.Y - x.H)); return MathF.Sqrt(dx * dx + dy * dy); }
            var post = _f[0].Units.Where(Its).Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / Math.Max(1, _f[0].Units.Count(Its)); var its = g.S.Gates.MinBy(x => To(x, post)); float Off(int i) => _f[i].Units.Where(Its).Average(u => To(its, u.Pos)); Near("away from the gate", N("d"), Off(first), .6f); if (Off(first) < Off(0) + 3) Bad("it was still about where it started");
            if (Has("kind") && !_f.Take(first + 1).Any(f => f.Units.Any(u => Its(u) && f.Units.Any(x => x.Id == u.Target && x.Team == 1 && (RuleText.TypeNoun(x.Kind) == G("kind") || RuleText.TypeNames(x.Kind) == G("kind")))))) Bad($"it never went after a {G("kind")}"); return true;
        }
        // A gate that is too long to look after from one spot.
        if (Is(@"(?:They came through at the (?<end>\w+) end of the gate\. )?(?<who>.+?) was (?<d>\d+) away from (?:there|where they came through)\."))
        {
            var w = Subject(G("who")); if (Hole() is not { } hole) { Bad("no more got through than may"); return true; } Near("away from where they came through", N("d"), From(hole.Place, w, hole.At), .6f);
            var x = g.S.Gates.MinBy(x => Vector2.Distance(hole.Place, new(Math.Clamp(hole.Place.X, x.X, x.X + x.W), Math.Clamp(hole.Place.Y, x.Y, x.Y + x.H)))); bool tall = x.H > x.W; float part = tall ? (hole.Place.Y - x.Y) / x.H : (hole.Place.X - x.X) / x.W; string end = part < 1 / 3f ? tall ? "north" : "west" : part > 2 / 3f ? tall ? "south" : "east" : "";
            if (MathF.Max(x.W, x.H) <= 16) Bad("one spot is enough to look after that gate"); if (G("end") != end) Bad($"they came through at the {(end == "" ? "middle" : end + " end")}"); return true;
        }
        if (Is(@"(?<who>.+?) had nobody left to fight from (?<t>\d+:\d\d) on, and was (?<d>\d+) away when they came through\."))
        {
            var w = Subject(G("who")); if (Hole() is not { } hole) { Bad("no more got through than may"); return true; } Near("away when they came through", N("d"), From(hole.Place, w, hole.At), .6f); int last = _e.Blows.Where(b => _e.All[b.On].Team == 1 ? Is2(w, b.At, b.By) : Is2(w, b.At, b.On)).Max(b => b.At);
            if (Clock(last) != G("t")) Bad($"its last blow was at {Clock(last)}"); if (last >= hole.At) Bad("it was still fighting when they came through"); return true;
        }

        // Gunners who watch.
        if (Is(@"Their eyes were open when you went in\. (?<a>\d+) of the (?<b>\d+) shells they fired hit somebody(?:, up to (?<m>\d+) at once)?\."))
        {
            var eyes = Eyelids(); if (eyes.Band < 0) { Bad("nobody there watches"); return true; } if (eyes.Shut >= 0) Bad($"their eyes were shut at {Clock(eyes.Shut)}"); var flew = Shells(eyes.Band);
            Near("shells that hit", N("a"), flew.Count(x => x.Caught > 0), 0); Near("shells fired", N("b"), _e.Shots.Count(x => x.Kind == EvKind.ShellFired && Theirs(x.By, eyes.Band, null)), 0); if (Has("m")) Near("most at once", N("m"), flew.Max(x => x.Caught), 0); return true;
        }
        if (Is(@"Their eyes were shut from (?<t>\d+:\d\d) to (?<u>\d+:\d\d)\. (?:All (?<b>\d+)|(?<a>\d+) of the (?<b>\d+)) guns were still standing when they opened\."))
        {
            var eyes = Eyelids(); if (eyes.Shut < 0 || eyes.Open < 0) { Bad("their eyes never shut, or never opened again"); return true; } if (Clock(eyes.Shut) != G("t") || Clock(eyes.Open) != G("u")) Bad($"their eyes were shut from {Clock(eyes.Shut)} to {Clock(eyes.Open)}");
            Near("guns before", N("b"), eyes.Had, 0); Near("guns after", Has("a") ? N("a") : N("b"), eyes.Left, 0); return true;
        }
        if (Is(@"Your harpooners hooked (?<n>\d+) enemies, and (?:every one of them was|(?<c>\d+) of them were) canvas\. The real guns fired (?<s>\d+) shells\."))
        {
            var hooks = _f.SelectMany(f => f.Events.Where(e => e.Kind == EvKind.Hooked && Mine(e.Other))).ToList(); Near("hooked", N("n"), hooks.Count, 0); Near("canvas", Has("c") ? N("c") : N("n"), hooks.Count(e => _e.All[e.Unit].Kind == UnitKind.Decoy), 0);
            Near("shells", N("s"), _e.Shots.Count(x => x.Kind == EvKind.ShellFired && _e.All[x.By].Team == 1), 0); return true;
        }
        if (Is(@"(?<who>.+?) (?:was|were) outside the ring for (?<p>\d+)% of the time\."))
        {
            var w = Subject(G("who")); int n = 0, outside = 0; for (int i = 1; i < _f.Count; i++) foreach (var u in _f[i].Units) if (u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag)) { n++; if (Vector2.Distance(u.Pos, g.S.SpotAt((i - 1) * World.Dt)) > g.S.SpotSize) outside++; }
            Near("time outside the ring", N("p"), 100f * outside / Math.Max(1, n), 4); return true;
        }

        // How it ended, and when it turned.
        if (Is(@"It turned(?<way> your way)? at (?<t>\d+:\d\d), with (?<a>\d+) of yours left against (?<b>\d+) of theirs\.")) { int at = g.Card.TurnedAt; if (Clock(at) != G("t")) Bad($"it turned at {Clock(at)}"); Near("ours at the turn", N("a"), Heads(at, 0), 0); Near("theirs at the turn", N("b"), Heads(at, 1), 0); if (Has("way") != g.Card.Won) Bad("it turned the wrong way"); return true; }
        if (Is(@"(?<kind>\w+) reached (?<who>.+?) at (?<t>\d+:\d\d) with (?:(?:all|both)(?: (?<all>\d+))?|(?<a>\d+) of (?<b>\d+)) still alive\.")) { Reached(Subject(G("who")), G("kind").ToLowerInvariant(), G("t"), Has("a") ? (int)N("a") : Has("all") ? (int)N("all") : 2, Has("b") ? (int)N("b") : Has("all") ? (int)N("all") : 2); return true; }
        if (s == "Your depot was destroyed.") { if (g.S.Squads.Any(q => q.Protect) && _f[^1].Units.Any(u => u.Team == 0 && u.Kind == UnitKind.Depot)) Bad("the depot is still there"); return true; }
        if (s == "The last of both sides fell at the same moment. That counts as a loss.") { if (_f[^1].Units.Any(u => u.Kind.IsSoldier() && _t[u.Kind].Damage > 0)) Bad("somebody was left"); return true; }
        if (Is(@"Only your (?<kinds>.+) (?:was left, and it|were left, and they) can't win a fight\."))
        {
            var last = _f[^1].Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); if (last.Count == 0 || last.Any(u => _t[u.Kind].Damage > 0)) Bad("somebody was left who can fight, or nobody at all"); if (last.Any(u => !G("kinds").Contains(RuleText.TypeNoun(u.Kind)))) Bad("others were left too"); if (s.Contains(" was ") != (last.Count == 1)) Bad("one, or several?"); return true;
        }
        if (Is(@"Time ran out with (?<a>\d+) (?:enemy|enemies) still standing\.(?<never> The two sides never met\.)?")) { Near("still standing", N("a"), _f[^1].Units.Count(u => u.Team == 1), 0); if (Has("never") != (_e.Blows.Count == 0)) Bad("they did meet, or did not"); if (g.W.Time < g.S.TimeLimit - 1) Bad("there was time left"); return true; }
        if (Is(@"Nobody was hit after (?<t>\d+:\d\d)\.")) { if (Clock(_e.Blows[^1].At) != G("t")) Bad($"the last hit was at {Clock(_e.Blows[^1].At)}"); return true; }
        if (g.S.HasObjective) { var goal = new Story(); g.W.TellGoal(goal); if (goal.Lines.Contains(s)) return true; }

        // What went well.
        if (Is(@"(?<who>.+?) did (?<p>\d+)% of the damage(?: with (?<pack>.+?))? and lost (?:(?<none>nobody)|(?<a>\d+) of (?<b>\d+))\."))
        {
            var w = Subject(G("who")); var all = _e.Blows.Where(b => _e.All[b.On].Team == 1 && Mine(b.By)).ToList(); Near("share of the damage", N("p"), 100 * all.Where(b => w.Tags.Contains(_e.All[b.By].Tag)).Sum(b => b.Value) / MathF.Max(1, all.Sum(b => b.Value)), 4); Near("lost", Has("a") ? N("a") : 0, _e.All.Values.Count(u => u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag) && u.DiedAt >= 0), 0); if (Has("b")) Near("size", N("b"), _e.All.Values.Count(u => u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag)), 0);
            if (Has("pack")) foreach (var u in _f.SelectMany(f => f.Units).Where(u => u.Team == 0 && w.Tags.Contains(u.Tag) && u.Package != null && u.Package.Name != G("pack")).Take(1)) Bad($"it used {u.Package!.Name} as well"); return true;
        }
        if (Is(@"(?<who>.+?) kept its distance: (?<a>\d+) damage dealt for (?<b>\d+) taken\.")) { var w = Subject(G("who")); Near("dealt", N("a"), Ours(w, -1).Sum(b => b.Value), 1); Near("taken", N("b"), On(w, -1).Sum(b => b.Value), 1); return true; }
        if (Is(@"(?:Only (?<a>[1-9]\d*)|None) of the (?<b>\d+) shells they fired hit anybody\.")) { var s2 = Shells(-1); Near("shells that hit", Has("a") ? N("a") : 0, s2.Count(x => x.Caught > 0), 0); Near("shells fired", N("b"), _e.Shots.Count(x => x.Kind == EvKind.ShellFired && _e.All[x.By].Team == 1), 0); return true; }
        if (Is(@"You took down all (?<b>\d+) without losing anybody\.") || Is(@"You lost (?<a>\d+|nobody) and took down (?<b>\d+|nobody)\.")) { Near("lost", Has("a") ? N("a") : 0, _e.All.Values.Count(u => u.Team == 0 && u.Kind.IsSoldier() && u.DiedAt >= 0), 0); Near("took down", N("b"), _e.All.Values.Count(u => u.Team == 1 && u.DiedAt >= 0), 0); return true; }
        return false;
    }

    /// <summary>Where and when the one came through who was one too many.</summary>
    (int At, Vector2 Place)? Hole() { foreach (var e in _f.SelectMany((f, i) => f.Events.Where(e => e.Kind == EvKind.Through).Select(e => (At: i, Place: e.A))).Skip(g.S.LetPast)) return e; return null; }
    float From(Vector2 place, Who w, int at) => _f[at].Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && w.Tags.Contains(u.Tag)).Select(u => Vector2.Distance(u.Pos, place)).DefaultIfEmpty(-1).Average();
    /// <summary>The gunners who shut their eyes now and then: which attack they are, when half of them first rested while half of the player's men still stood, and when all who were left were awake again.</summary>
    (int Band, int Shut, int Had, int Open, int Left) Eyelids()
    {
        int band = -1, shut = -1, had = 0, most = 0; for (int i = 0; i < _f.Count; i++)
        {
            var guns = _f[i].Units.Where(u => u.Team == 1 && u.Watches).ToList(); int ours = Heads(i, 0), rest = guns.Count(u => u.WornOut > 0); most = Math.Max(most, ours); if (guns.Count == 0) continue; band = _e.All[guns[^1].Id].Band;
            if (shut < 0) { if (rest * 2 >= guns.Count && ours * 2 >= most) (shut, had) = (i, guns.Count); } else if (rest == 0) return (band, shut, had, i, guns.Count);
        }
        return (band, shut, had, -1, 0);
    }

    /// <summary>
    /// From where it turned to the last blow, the loser has to have lost more than the winner, each as a share of what it brought.
    /// That is about the clash the card names, or, for a squad that did not lose that one, about all of its fight or everybody's.
    /// </summary>
    void Turned(Story c)
    {
        var squads = c.Cause is { Squad: >= 0 } x ? [x.Squad] : _e.Tags; int band = c.Cause?.Band ?? (c.Lines.Select(l => Regex.Match(l, "^The (.+?) did the most harm")).FirstOrDefault(m => m.Success) is { } most ? Band("the " + most.Groups[1].Value, new(_e.Tags, true, null)) : -1);
        var why = new List<string>(); foreach (var (tags, b) in new[] { (squads, band), (squads, -1), (_e.Tags, -1) }.DistinctBy(x => (x.Item1.Count, x.Item2))) { string? no = Slipped(c, tags, b); if (no == null) return; why.Add(no); }
        Bad($"it turned at {Clock(c.TurnedAt)}, but {string.Join("; ", why)}");
    }
    string? Slipped(Story c, List<int> tags, int band)
    {
        tags = tags.Where(t => Met(new([t], true, null)).Any(b => band < 0 || b == band)).ToList();
        var mine = _e.All.Values.Where(u => u.Team == 0 && u.Kind.IsSoldier() && tags.Contains(u.Tag)).Select(u => u.Id).ToHashSet(); var foes = _e.All.Values.Where(u => u.Team == 1 && u.Band >= 0 && (band < 0 || u.Band == band)).Select(u => u.Id).ToHashSet();
        var clash = _e.Blows.Where(b => mine.Contains(b.On) && foes.Contains(b.By) || foes.Contains(b.On) && mine.Contains(b.By)).Select(b => b.At).ToList(); if (clash.Count == 0) return "they never met"; int last = clash.Max();
        if (c.TurnedAt < clash.Min() - 2 || c.TurnedAt > last) return $"that clash went from {Clock(clash.Min())} to {Clock(last)}";
// What each had from there on (or when it came, if that was later), less what it had left after the last blow.
        float Lost(HashSet<int> who) => who.Sum(id => { float Had(int at) => _f[at].Units.FirstOrDefault(u => u.Id == id) is { Id: > 0 } u ? MathF.Max(0, u.Hp) : 0; return (Had(Math.Max(c.TurnedAt, _e.All[id].Born)) - Had(last)) / _t[_e.All[id].Kind].Hp * _t[_e.All[id].Kind].Cost; }) / MathF.Max(1, who.Sum(id => _t[_e.All[id].Kind].Cost));
        float us = Lost(mine), them = Lost(foes); return c.Won ? them > us ? null : $"after that they lost only {them:0%} and we lost {us:0%}" : us > them ? null : $"after that we lost only {us:0%} and they lost {them:0%}";
    }

    // ---- who and whom

    Who Subject(string text)
    {
        string x = text.StartsWith("Without a package, ", StringComparison.OrdinalIgnoreCase) ? text[19..] : text; bool bare = x != text, one = _e.Tags.Count == 1; string low = x.ToLowerInvariant();
        if (low == "your squad") { if (!one) Bad("there are more squads than one"); return new(_e.Tags, !bare, null); }
        if (low == "both squads") { if (_e.Tags.Count != 2) Bad("not two squads"); return new(_e.Tags, !bare, null); }
        if (Regex.Match(low, @"^all (\d+) squads$") is { Success: true } a) { if (_e.Tags.Count != int.Parse(a.Groups[1].Value)) Bad("not that many squads"); return new(_e.Tags, !bare, null); }
        if (low == "new units") return new([There(0)], !bare, null);
        if (Regex.Match(low, @"^squad (\d+)$") is { Success: true } q) { if (one) Bad("there is only one squad"); return new([There(int.Parse(q.Groups[1].Value))], !bare, null); }
        var tags = _e.Tags; if (Regex.Match(x, @"^(?:[Ss]quad (\d+)'s|[Nn]ew units') (.+)$") is { Success: true } p) { tags = [There(p.Groups[1].Success ? int.Parse(p.Groups[1].Value) : 0)]; x = p.Groups[2].Value; }
        if (!_f.Any(f => f.Units.Any(u => u.Team == 0 && tags.Contains(u.Tag) && u.Package?.Name == x))) Bad($"nobody carried \"{x}\""); return new(tags, false, x);
    }
    int There(int tag) { if (!_e.Tags.Contains(tag)) Bad(tag == 0 ? "there were no new units" : $"there is no squad {tag}"); return tag; }
    bool Mine(int id) => _e.All.TryGetValue(id, out var u) && u.Team == 0 && u.Kind.IsSoldier();
    /// <summary>A shell can land and a fuse can burn down after whoever is to blame has fallen. It still counts for the package he had last.</summary>
    bool Is2(Who w, int at, int id) => Mine(id) && w.Tags.Contains(_e.All[id].Tag) && (w.Any || _e.See(_e.All[id].DiedAt is >= 0 and var fell && fell < at ? fell : at, id) is { } u && u.Package?.Name == w.Pack);
    static readonly string[] Nth = ["first", "second", "third", "fourth", "fifth", "sixth"];
    string Name(int b) { var k = _e.Bands[b].Kinds.Select(x => x.Count == 1 ? RuleText.TypeNoun(x.Kind) : RuleText.TypeNames(x.Kind)).ToList(); return k.Count == 1 ? k[0] : string.Join(", ", k.SkipLast(1)) + " and " + k[^1]; }
    List<int> Met(Who w) => _e.Blows.Select(b => _e.All[b.On].Team == 1 && Mine(b.By) && w.Tags.Contains(_e.All[b.By].Tag) ? _e.All[b.On].Band : Mine(b.On) && w.Tags.Contains(_e.All[b.On].Tag) && _e.All.TryGetValue(b.By, out var by) ? by.Band : -1).Where(b => b >= 0).Distinct().ToList();
    int Band(string foe, Who w)
    {
        if (foe is "" or "them" or "all of them") return -1; string name = foe[4..]; int nth = Array.FindIndex(Nth, o => name.StartsWith(o + " ")); if (nth >= 0) name = name[(Nth[nth].Length + 1)..];
        var same = Met(w).Where(b => Name(b) == name).OrderBy(b => _e.Bands[b].At).ToList(); if (same.Count == 0) { Bad($"nobody met {foe}"); return -1; } if (nth < 0 && same.Count > 1) Bad($"which {name}?"); if (nth >= same.Count) { Bad($"there were no {foe}"); return -1; } return same[Math.Max(0, nth)];
    }

    // ---- counting

    (int Known, int Unsure) Lost(Who w, int band) { var dead = _e.All.Values.Where(u => u.DiedAt >= 0 && Is2(w, u.DiedAt - 1, u.Id)).ToList(); return (dead.Count(u => band < 0 || _e.All.TryGetValue(u.Killer, out var k) && k.Band == band), dead.Count(u => !_e.All.TryGetValue(u.Killer, out var k) || k.Band < 0)); }
    void Losses(Who w, string foe, float a, float b)
    {
        int band = Band(foe, w); var (known, unsure) = Lost(w, band); if (a < known || a > known + unsure) Bad($"lost {known}{(unsure > 0 ? $" to {known + unsure}" : "")}, not {a}");
        int killed = _e.All.Values.Count(u => u.Team == 1 && u.DiedAt >= 0 && u.Band >= 0 && (band < 0 || u.Band == band) && u.HitAt.Count > 0 && Is2(w, u.HitAt[^1], u.Killer)); Near("they lost", b, killed, 0);
    }
    List<Eyes.Blow> Ours(Who w, int band) => _e.Blows.Where(b => _e.All[b.On].Team == 1 && (band < 0 || _e.All[b.On].Band == band) && Is2(w, b.At, b.By)).ToList();
    List<Eyes.Blow> On(Who w, int band) => _e.Blows.Where(b => Is2(w, b.At, b.On) && (band < 0 || _e.All.TryGetValue(b.By, out var by) && by.Band == band)).ToList();
    int Shots(Who w, int band) => _e.Shots.Count(x => Is2(w, x.At, x.By) && (band < 0 || _f[x.At].Events.First(e => e.Unit == x.By && e.Kind == x.Kind).Other is var on && _e.All.TryGetValue(on, out var v) && v.Band == band));
    void Damage(Who w, int band, float shown, Func<UnitKind, bool> by) { var b = On(w, band); Near("share of the damage", shown, 100 * b.Where(x => _e.All.TryGetValue(x.By, out var k) && by(k.Kind)).Sum(x => x.Value) / MathF.Max(1, b.Sum(x => x.Value)), 4); }
    void Chased(Who w, int band, float shown, string kinds)
    {
        var b = On(w, band); float sum = 0; var who = new HashSet<string>();
        foreach (var x in b) if (_e.All.TryGetValue(x.By, out var k) && _t[k.Kind].ChaseBonus > 0) { who.Add(RuleText.TypeNames(k.Kind)); if (x.Value > _t[k.Kind].Damage * (1 + _t[k.Kind].ChaseBonus * .6f) * (x.Blocked ? 1 - _t[_e.All[x.On].Kind].FrontBlock : 1)) sum += x.Value; }
        Near("damage while moving away", shown, 100 * sum / MathF.Max(1, b.Sum(x => x.Value)), 4); foreach (var n in who) if (!kinds.Contains(n)) Bad($"{n} did it too");
    }
    /// <summary>Hits on whoever the fight is about.</summary>
    int OnGoal(Who w) => _e.Blows.Count(b => _e.All[b.On] is { Team: 1, Squad: >= 0 } u && (g.S.Squads[u.Squad].March != null || g.S.Squads[u.Squad].Target) && Is2(w, b.At, b.By));
    bool Theirs(int id, int band, Who? w) => _e.All.TryGetValue(id, out var u) && u.Team == 1 && (band >= 0 ? u.Band == band : w == null || Met(w).Contains(u.Band));
    int Caught(int at, int by) => _f[at].Events.Count(e => e.Kind == EvKind.Hit && e.Other == by && Mine2(e.Unit)); bool Mine2(int id) => _e.All.TryGetValue(id, out var u) && u.Team == 0;
    int Fired(int band, Who w) => _e.Shots.Count(x => x.Kind == EvKind.ShellFired && Theirs(x.By, band, w));
    List<(int Caught, bool Ahead)> Shells(int band, Who? w = null) => _e.Landed.Where(x => x.Kind == EvKind.ShellLanded && Theirs(x.By, band, w)).Select(x => { var e = _f[x.At].Events.First(e => e.Kind == EvKind.ShellLanded && e.Unit == x.By); var s = _f[x.At - 1].Shells.First(s => s.Src == e.B && s.Impact == e.A); return (Caught(x.At, x.By), Vector2.Distance(s.VictimAt, s.Impact) > .3f); }).ToList();
    int Heads(int at, int team) => _f[at].Units.Count(u => u.Team == team && u.Kind.IsSoldier());
    static string Clock(int frame) => $"{frame / World.Rate / 60}:{frame / World.Rate % 60:00}";

    /// <summary>Of the time these units had an enemy near enough to matter, how much was like this.</summary>
    float Part(Who w, int band, Func<int, UnitFrame, bool> what)
    {
        int n = 0, yes = 0; for (int i = 3; i < _f.Count; i += 3) foreach (var u in _f[i].Units) { if (u.Team != 0 || !Is2(w, i, u.Id) || (band >= 0 && _e.Facing(u.Tag, i) != band) || !_e.Busy(i, u)) continue; n++; if (what(i, u)) yes++; }
        return 100f * yes / Math.Max(1, n);
    }
    void Fits(string what, string share, float real, string foe) => Near(what, share == "the whole fight" ? 100 : float.Parse(share.Split('%')[0]), real, foe == "" ? 5 : 9);
    static Rule? Rule(in UnitFrame u) => u.Package is { } p && u.Rule >= 0 && u.Rule < p[u.Part].Count ? p[u.Part][u.Rule] : null;
    static bool In(string part, in UnitFrame u) => part switch { "attacking" => u.Part == Macrocraft.Sim.Part.Attack, "left alone" => u.Part == Macrocraft.Sim.Part.LeftAlone, _ => true };
    IEnumerable<(int At, UnitFrame U)> Running(Who w, int band, Func<Rule, bool> which) { for (int i = 1; i < _f.Count; i++) foreach (var u in _f[i].Units) if (u.Team == 0 && Is2(w, i, u.Id) && Rule(u) is { } r && which(r) && (band < 0 || _e.Facing(u.Tag, i) == band)) yield return (i, u); }
    void Spent(Who w, string foe, string part, string share, Func<Rule, bool> which) { int band = Band(foe, w); if (!Running(w, band, which).Any()) { Bad("no such rule ran"); return; } Fits("time on the rule", share, Part(w, band, (_, u) => Rule(u) is { } r && which(r)), foe); if (part != "" && Running(w, band, which).Any(x => !In(part, x.U))) Bad($"it ran outside \"{part}\" as well"); }

    /// <summary>The distance on the card has to be the one in the rule that ran, in the part that ran, and they have to have been that close.</summary>
    void TooClose(Who w, string foe, string part, float d)
    {
        int band = Band(foe, w); var ran = Running(w, band, r => r.Do == Act.BackAway && MathF.Abs(r.Value - d) < .001f).ToList(); if (ran.Count == 0) { Bad($"no rule to back away at {d} ran"); return; }
        if (part != "" && ran.Any(x => !In(part, x.U))) Bad($"it ran outside \"{part}\" as well"); int close = 0, theirs = 0;
        foreach (var (at, u) in ran) { var near = _f[at - 1].Units.Where(e => e.Team == 1).OrderBy(e => Eyes.Gap(_e.See(at - 1, u.Id) ?? u, e)).FirstOrDefault(); if (near.Id == 0) continue; if (Eyes.Gap(_e.See(at - 1, u.Id) ?? u, near) <= d + .25f) close++; if (band < 0 || _e.All[near.Id].Band == band) theirs++; }
        if (close < .9f * ran.Count) Bad($"they were within {d} only {close} times of {ran.Count}"); if (theirs < .5f * ran.Count) Bad($"it was mostly backing away from somebody else than {foe}");
    }
    float Planted(Who w, int band, bool alone)
    {
        int n = 0, still = 0; foreach (var shots in _e.Shots.Where(x => Mine(x.By)).GroupBy(x => x.By)) { var at = shots.Select(x => x.At).ToList(); for (int k = 1; k < at.Count; k++) { if (!Is2(w, at[k], shots.Key) || (alone && _e.See(at[k], shots.Key) is not { Rule: >= 0, Part: Macrocraft.Sim.Part.LeftAlone })) continue; if (band >= 0 && !(_f[at[k]].Events.FirstOrDefault(e => e.Unit == shots.Key && e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired).Other is var on && _e.All.TryGetValue(on, out var v) && v.Band == band)) continue; float far = 0; for (int i = at[k - 1]; i < at[k]; i++) far += Vector2.Distance(_e.See(i, shots.Key)!.Value.Pos, _e.See(i + 1, shots.Key)!.Value.Pos); n++; if (far < _t.RecoilClearDistance) still++; } }
        return still / (float)Math.Max(1, n);
    }
    /// <summary>The longest stretch, in ticks, that half a squad or more neither moved nor fired for over a second, with somebody in it hit in the last four.</summary>
    int Stood(int tag, int band)
    {
        var moved = new Dictionary<int, int>(); var fired = new Dictionary<int, int>(); int run = 0, best = 0; var shots = _e.Shots.ToLookup(x => x.At, x => x.By);
        for (int i = 0; i < _f.Count; i++)
        {
            foreach (int id in shots[i]) fired[id] = i; var us = _f[i].Units.Where(u => u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier()).ToList(); int idle = 0; bool hit = false;
            foreach (var u in us) { if (u.Vel.LengthSquared() > .3f || !moved.ContainsKey(u.Id)) moved[u.Id] = i; if (i - moved[u.Id] >= World.Rate && i - fired.GetValueOrDefault(u.Id, _e.All[u.Id].Born) >= World.Rate * (1.5f + _t[u.Kind].Cooldown) && u.Phase == Phase.Ready) idle++; foreach (int h in _e.All[u.Id].HitAt) hit |= h <= i && i - h < 4 * World.Rate; }
            run = hit && us.Count > 0 && idle * 2 >= us.Count ? run + 1 : 0; if (band < 0 || _e.Facing(tag, i) == band) best = Math.Max(best, run);
        }
        return best;
    }
    void Reached(Who w, string kind, string time, int alive, int all)
    {
        foreach (var b in _e.Blows)
        {
            if (Clock(b.At) != time || !Is2(w, b.At, b.On) || !_e.All.TryGetValue(b.By, out var by) || RuleText.TypeNames(by.Kind) != kind) continue; int there = _f[b.At].Units.Count(u => u.Team == 1 && u.Kind == by.Kind && _e.All[u.Id].Band == by.Band), came = _e.Bands[by.Band].Kinds.First(k => k.Kind == by.Kind).Count;
            if (there != alive || came != all) continue; if (_e.Blows.Any(x => x.At < b.At && Is2(w, x.At, x.On) && _e.All.TryGetValue(x.By, out var y) && y.Band == by.Band && y.Kind == by.Kind)) Bad($"{kind} had already reached them before {time}"); return;
        }
        Bad($"{kind} did not reach them at {time} with {alive} of {all}");
    }
}

/// <summary>
/// Plays the fight again as if the player had done that one thing differently, by giving orders and packages the way a player would.
/// If no way of doing it differently helps, here and from slightly different starts, the card had no business naming it.
/// </summary>
sealed class Trial(Game g, Eyes e)
{
    /// <summary>How many varied starts there are at first. From <see cref="Hair"/> on everybody starts where he did, give or take a hair's breadth.</summary>
    const int Starts = 6, Hair = 1000;
    /// <param name="Order">Changes an order the player gave.</param>
    /// <param name="Hands">Gives orders the player did not.</param>
    sealed record Else(Func<Package?, Package?>? Swap = null, Func<World, Command, Command>? Order = null, Action<World, List<Unit>>? Hands = null);

    /// <param name="part">How much of what a cause has to do is enough.</param>
    public void Run(Cause c, string line, Action<string> bad, float part = 1)
    {
        var tags = c.Squad >= 0 ? [c.Squad] : e.Tags; var plain = new Dictionary<int, float>(); float Plain(int i) => plain.TryGetValue(i, out float p) ? p : plain[i] = Worth(Again(i, null, tags, -1));
        List<float> Gains(Else way, int band, int from, int to) => Enumerable.Range(from, to - from).Select(i => Worth(Again(i, way, tags, band)) - Plain(i)).ToList(); bool Better(List<float> g) => g[0] > .05f * part && g.Average() >= .1f * part && g.Count(x => x > .02f * part) * 2 > g.Count;
        var tried = new List<(Else Way, int Band, List<float> Gain)>(); foreach (var way in Ways(c)) foreach (int band in c.Band >= 0 ? new[] { c.Band, -1 } : [-1]) { var g = Gains(way, band, 0, Starts + 1); if (Better(g)) return; tried.Add((way, band, g)); }
        // A handful of starts can miss by luck, one way or the other. Those that came nearest get four times as many before the card is called wrong.
        foreach (var (way, band, g) in tried.Where(x => x.Gain[0] > .05f * part).OrderByDescending(x => x.Gain.Average()).Take(3)) { g.AddRange(Gains(way, band, Starts + 1, 5 * Starts + 1)); if (Better(g)) return; }
        // The fight itself is a single throw of the dice too, and other hands than the inquest's can have bad luck in it. What helps elsewhere has to help in six fights that begin a hair's breadth from this one.
        foreach (var (way, band, g) in tried.Where(x => x.Gain[0] <= .05f * part && x.Gain.Skip(1).Average() >= .1f * part && x.Gain.Skip(1).Count(y => y > .02f * part) * 2 > x.Gain.Count - 1).OrderByDescending(x => x.Gain.Average()).Take(2)) { var here = Gains(way, band, Hair, Hair + 6); g.AddRange(here); if (here.Average() > .1f * part && here.Count(x => x > .02f * part) > 3) return; }
        bad($"doing it otherwise is no better ({string.Join("; ", tried.Select(x => $"{x.Gain[0]:+0.00;-0.00} here, {x.Gain.Average():+0.00;-0.00} on average over {x.Gain.Count}"))}): \"{line}\"");
    }

    (int At, Vector2 Place)? Hole { get { for (int i = 0, n = 0; i < g.R.Frames.Count; i++) foreach (var x in g.R.Frames[i].Events) if (x.Kind == EvKind.Through && n++ == g.S.LetPast) return (i, x.A); return null; } }

    IEnumerable<Else> Ways(Cause c)
    {
        string text = c.Text; float Said(string pattern) => float.Parse(Regex.Match(text, pattern).Groups[1].Value, CultureInfo.InvariantCulture); static Command Free(World w, Command o) => o.Kind == OrderKind.AttackUnit && w.Get(o.Target) is { } t ? o with { Kind = OrderKind.Attack, Point = t.Pos, Target = 0 } : o; static Command Fight(World w, Command o) => o.Kind == OrderKind.Move ? o with { Kind = OrderKind.Attack } : Free(w, o);
        // Only while it carried what the card says, for causes that are about the package.
        Func<Package?, Package?> For(Func<Package?, Package?> f) => p => (p?.Name ?? "") == c.Package ? f(p) : p;
        Else Rules(Action<Rule> f) => new(For(p => Edit(p, x => { foreach (var r in x.Attack.Concat(x.LeftAlone).Concat(x.Reflexes)) f(r); }))); Else First(params Rule[] rules) => new(p => Edit(p, x => { foreach (var l in new[] { x.Attack, x.LeftAlone }) { l.InsertRange(0, rules.Select(r => r.Clone())); Shoots(l); } }), Free);
        Else Between(params Rule[] rules) => new(p => Edit(p, x => { foreach (var l in new[] { x.Attack, x.LeftAlone }) { int i = l.FindIndex(r => r.On && !r.IsAim && r.Do is Act.Shoot or Act.ShootStraight or Act.ShootAhead or Act.Surround or Act.HoldStill); l.InsertRange(i < 0 ? l.Count : i, rules.Select(r => r.Clone())); Shoots(l); } }), Free); Else Dodge(params Condition[] more) => new(p => Edit(p, x => x.Reflexes.Insert(0, new(Act.Dodge, [new(Cond.ShellComing), .. more]))));
        Action<World, List<Unit>> go = (w, us) => { if (w.Tick % 20 == 1 && us.Where(u => u.Order.Kind == OrderKind.Idle).ToList() is { Count: > 0 } idle) Send(w, idle); };
        Action<World, List<Unit>> turn = (w, us) => { foreach (var u in us) if (u.Order.Kind == OrderKind.Move && w.Events.Any(e => e.Kind is EvKind.Hit or EvKind.Blocked && e.Unit == u.Id)) w.Issue(new(0, OrderKind.Attack, [u.Id], u.Order.Point)); };
        switch (c.Kind)
        {
            case Fault.Package: foreach (var o in g.Offer.Concat(g.S.Given).Append(null).Where(o => (o?.Name ?? "") != c.Package).DistinctBy(o => o?.Name ?? "")) yield return new(For(_ => o?.Clone())); break;
            case Fault.Close: { float d = Said(@"within ([\d.]+) before"); foreach (float more in new[] { 1.5f, 3 }) yield return Rules(r => { if (r.Do == Act.BackAway && r.Value == d) r.Value += more; }); break; }
            case Fault.Far: { float d = Said(@"closer than ([\d.]+)\."); yield return Rules(r => { if (r.Do == Act.BackAway && r.Value == d) r.Value /= 2; }); yield return Rules(r => { if (r.Do == Act.BackAway && r.Value == d) r.On = false; }); break; }
            case Fault.Chaser: { float d = Said(@"farther than ([\d.]+)\."); yield return Rules(r => { if (r.Do == Act.Chase && r.Value == d) r.Value += 2.5f; }); yield return Rules(r => { if (r.Do == Act.Chase && r.Value == d) r.On = false; }); break; }
            case Fault.Rule: yield return Rules(r => { if (text.Contains(RuleText.Describe(r))) r.On = false; }); break;
            case Fault.Led: yield return Rules(r => { if (r.Do == Act.Dodge) r.On = false; }); break;
            // Rules can't tell canvas from a real gun, and eyes can: the player points at the real ones himself, and whoever has a hook throws it at them.
            case Fault.Aim when text.Contains("decoys") || text.Contains("canvas"):
                Action<World, List<Unit>> point = (w, us) =>
                {
                    if (w.Tick % 8 != 3) return; var real = w.SeenBy(0).Where(x => x.Alive && x.Kind.IsSoldier() && x.Kind != UnitKind.Decoy).ToList(); if (real.Count == 0) return;
                    foreach (var u in us) { var to = real.MinBy(x => Vector2.Distance(x.Pos, u.Pos))!; if (u.Kind == UnitKind.Harpooner && u.AbilityLeft <= 0 && Vector2.Distance(to.Pos, u.Pos) < u.S.Reach) w.Issue(new(0, OrderKind.Ability, [u.Id], to.Pos)); else if (!u.Helpless && w.Get(u.Target) is not { Kind: not UnitKind.Decoy }) w.Issue(new(0, OrderKind.AttackUnit, [u.Id], Target: to.Id)); }
                }; yield return new(Hands: point); yield return new(_ => null, Hands: point); break;
            case Fault.Aim: foreach (var k in e.All.Values.Where(u => u.Team == 1 && u.Kind != UnitKind.Decoy).Select(u => u.Kind).Distinct()) { yield return First(new Rule(Act.AimType) { Type = k }); yield return new(p => { var x = p?.Clone() ?? new Package(); x.Attack.Insert(0, new(Act.AimType) { Type = k }); x.LeftAlone.Insert(0, new(Act.AimType) { Type = k }); return x; }, Free); } break;
            case Fault.Shield: yield return Between(new Rule(Act.AimWithSquad), new Rule(Act.Surround)); yield return Between(new Rule(Act.Surround)); yield return Between(new Rule(Act.Flank, new Condition(Cond.TargetIs, 0, UnitKind.Shieldbearer))); break;
            // The player's own orders stay as they were: whom to shoot is not what the card is about.
            case Fault.Planted: yield return Between(new Rule(Act.BackAway, new Condition(Cond.Reloading)) { Value = 4.5f }) with { Order = null }; yield return Between(new Rule(Act.Chase, new Condition(Cond.Reloading)) { Value = 1.5f }, new Rule(Act.BackAway, new Condition(Cond.Reloading)) { Value = 1.5f }) with { Order = null }; break;
            // Nobody turns his back once he is being hit: not because of a rule, and not because he was sent somewhere.
            case Fault.Chase: { static Package? Stay(Package? p) => p == null ? null : Edit(p, x => { foreach (var r in x.Attack.Concat(x.LeftAlone).Concat(x.Reflexes)) if (r.Do is Act.BackAway or Act.BackToSquad or Act.BackToStart) r.On = false; }); yield return new(Stay, Hands: turn); yield return new(Stay, Fight); yield return new(_ => null, Fight); break; }
            case Fault.Shell: yield return Dodge(); yield return Dodge(new Condition(Cond.EnemyAimedStraightInARow, 1)); break;
            // Shooting kegs before they are there, keeping away from them, or both.
            case Fault.Blast: { var spot = new Rule(Act.AimType, new Condition(Cond.EnemyWithin, 8, UnitKind.Keg)) { Type = UnitKind.Keg }; var off = Between(new Rule(Act.BackAway, new Condition(Cond.Reloading)) { Value = 5 }); yield return First(spot); yield return off; yield return new(p => First(spot).Swap!(off.Swap!(p)), Free); break; }
            case Fault.Hook: yield return new(p => Edit(p, x => x.Reflexes.Insert(0, new(Act.Sidestep, new Condition(Cond.HookComing))))); yield return First(new Rule(Act.AimType) { Type = UnitKind.Harpooner }); break;
            case Fault.Jam: yield return new(Hands: (w, us) => { if (w.Tick % 10 == 0 && us.Where(u => u.Jammed).ToList() is { Count: > 0 } j && w.SeenBy(0).Where(x => x.Kind == UnitKind.Jammer && x.Alive).MinBy(x => Vector2.Distance(x.Pos, j[0].Pos)) is { } jam) w.Issue(new(0, OrderKind.AttackUnit, j.Select(u => u.Id).ToArray(), Target: jam.Id)); }); break;
            case Fault.Still: yield return new(_ => null, Fight, go); yield return new(null, Fight, go); break;
            case Fault.Walk: yield return new(null, Fight); yield return new(Hands: turn); break;
            case Fault.Alone: case Fault.Unused: case Fault.Late: yield return new(Hands: go); break;
            case Fault.Minerals: yield return new(Hands: (w, _) => { if (w.Tick % 15 == 0) foreach (var b in w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Barracks && u.Making.Count < 2).ToList()) w.Issue(new(0, OrderKind.Idle, [b.Id], Train: g.W.Log.Select(x => x.Cmd.Train).LastOrDefault(k => k is { } s && s.IsSoldier()) ?? UnitKind.Rifle)); }); break;
            // No other stance is tried here, only the charge taken away, because that is what the card says did it.
            case Fault.Horn: yield return new(Hands: (w, _) => { foreach (var h in w.Horns) if (w.GetAny(h.Captain) is { Team: 1 }) (h.Raise, h.Rest) = (0, 9); }); break;
            // They rest once when somebody first comes near, or sleep on, whichever the card is about.
            case Fault.Awake: { bool on = text.Contains("shut from"); yield return new(Hands: (w, _) => w.Lull(1, on)); break; }
            case Fault.Goal when (text.Contains("came through")) && Hole is { } hole:
                // Being where they came through: all the time, or from shortly before. Or where the next of them will, once anybody sees him.
                Action<World, List<Unit>, Vector2> stand = (w, us, to) => { if (us.Where(u => u.Order.Kind != OrderKind.Attack || Vector2.Distance(u.Order.Point, to) > 2).Select(u => u.Id).ToArray() is { Length: > 0 } ids) w.Issue(new(0, OrderKind.Attack, ids, to)); }; var inside = Vector2.Lerp(hole.Place, new Vector2(g.S.Width, g.S.Height) / 2, .12f);
                foreach (int early in new[] { 99, 15, 8 }) yield return new(Hands: (w, us) => { if (w.Tick % 12 == 5 && w.Tick > hole.At - early * World.Rate) stand(w, us, inside); });
                yield return new(Hands: (w, us) => { if (w.Tick % 6 != 5 || us.Count == 0) return; var gate = g.S.Gates.MaxBy(x => MathF.Max(x.W, x.H)); Vector2 At(Vector2 p) => new(Math.Clamp(p.X, gate.X, gate.X + gate.W), Math.Clamp(p.Y, gate.Y, gate.Y + gate.H)); if (w.SeenBy(0).Where(x => x.Alive && x.Kind.IsSoldier() && x.Kind != UnitKind.Decoy && Vector2.Distance(At(x.Pos), x.Pos) < 30).MinBy(x => Vector2.Distance(At(x.Pos), x.Pos)) is { } first) stand(w, us, Vector2.Lerp(At(first.Pos + first.Vel * 2), first.Pos, .2f)); }); break;
            case Fault.Goal:
                Action<World, List<Unit>> mind = (w, us) =>
                {
                    if (w.Tick % 12 != 5 || us.Count == 0) return; void Do(OrderKind kind, List<Unit> who, Vector2 to, int target = 0) { if (who.Count > 0) w.Issue(new(0, kind, who.Select(u => u.Id).ToArray(), to, target)); }
                    if (g.S.Holds) { var spot = g.S.SpotAt(w.Time); Do(OrderKind.Move, us.Where(u => Vector2.Distance(u.Pos, spot) > .7f * g.S.SpotSize).ToList(), spot); Do(OrderKind.Attack, us.Where(u => u.Order.Kind == OrderKind.Move && Vector2.Distance(u.Pos, spot) <= .7f * g.S.SpotSize).ToList(), spot); return; }
                    var goals = w.Units.Where(u => u.Team == 1 && (w.IsMarching(u.Id) || w.IsTarget(u.Id))).ToList(); if (goals.Count > 0) { foreach (var x in us.GroupBy(u => goals.MinBy(e => Vector2.Distance(e.Pos, u.Pos))!)) Do(OrderKind.AttackUnit, x.Where(u => u.Order.Target != x.Key.Id).ToList(), default, x.Key.Id); return; }
                    if (w.Units.Find(u => u.Team == 0 && w.IsMarching(u.Id)) is { } ward) Do(OrderKind.Attack, us, w.Units.Where(e => e.Team == 1 && e.Kind != UnitKind.Decoy && Vector2.Distance(e.Pos, ward.Pos) < 9).OrderBy(e => Vector2.Distance(e.Pos, ward.Pos)).Select(e => (Vector2?)e.Pos).FirstOrDefault() ?? ward.Pos);
                    // Nobody to go after or to look after, so it is about the gate behind them.
                    else { Do(OrderKind.Attack, us.Where(u => u.Order.Kind == OrderKind.Move && Vector2.Distance(u.Pos, u.Start) <= 3).ToList(), us.Aggregate(Vector2.Zero, (a, u) => a + u.Start) / us.Count); foreach (var u in us) if (Vector2.Distance(u.Pos, u.Start) > 5) Do(OrderKind.Move, [u], u.Start); }
                }; yield return new(Hands: mind); yield return new(_ => null, Hands: mind); if (!text.Contains(" from the gate")) break;
                // Nobody leaves the gate, whatever else he was told, and everybody fights from there.
                Action<World, List<Unit>> post = (w, us) => { if (w.Tick % 10 == 5) foreach (var u in us) { var want = Vector2.Distance(u.Pos, u.Start) > 5 ? OrderKind.Move : OrderKind.Attack; if (u.Order.Kind != want || u.Order.Point != u.Start) w.Issue(new(0, want, [u.Id], u.Start)); } };
                yield return new(Hands: post); yield return new(_ => null, Hands: post); foreach (var o in g.Offer.Concat(g.S.Given)) yield return new(_ => o.Clone()); break;
            default: throw new InvalidOperationException("No way to try out " + c.Kind);
        }
        static Package Edit(Package? p, Action<Package> f) { var x = p?.Clone() ?? new Package(); f(x); return x; } static void Shoots(List<Rule> l) { if (!l.Any(r => r.On && r.Do is Act.Shoot or Act.ShootStraight or Act.ShootAhead)) l.Add(new(Act.Shoot, new Condition(Cond.EnemyWithin, 8))); }
    }

    World Again(int start, Else? way, List<int> tags, int band)
    {
        var w = g.S.Build(new Tuning(), start == 0 ? 1 : (ulong)(300 + start), start == 0 ? 0 : start >= Hair ? .02f : .25f); int at = 0, end = g.R.Frames.Count - 1, cap = Math.Max(end + 40 * World.Rate, (int)(g.S.SurviveFor * World.Rate) + 2); var log = g.W.Log; var given = new Dictionary<int, Package?>(); var ours = new Dictionary<Package, Package?>(ReferenceEqualityComparer.Instance); var made = new HashSet<object>(ReferenceEqualityComparer.Instance); Package? bare = null; bool bareMade = false;
        while (w.Winner < 0 && w.Tick < cap)
        {
            bool now = way != null && (band < 0 || w.Units.Any(x => x.Team == 1 && e.All.TryGetValue(x.Id, out var l) && l.Band == band && w.Units.Any(u => u.Team == 0 && tags.Contains(u.Tag) && Vector2.Distance(u.Pos, x.Pos) < 15)));
            var us = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && tags.Contains(u.Tag)).ToList();
            // Before the player's own orders of this moment, so that a package given now is the one that counts.
            if (way?.Swap != null)
                foreach (var u in us)
                {
                    if (u.Package == null ? !given.TryGetValue(u.Id, out var last) || last == null || !ReferenceEquals(Swapped(last), null) : !made.Contains(u.Package)) given[u.Id] = u.Package;
                    var want = now ? Swapped(given.GetValueOrDefault(u.Id)) : given.GetValueOrDefault(u.Id); if (!ReferenceEquals(u.Package, want)) w.Issue(new(0, OrderKind.Idle, [u.Id], SetsPackage: true, Package: want));
                }
            while (at < log.Count && log[at].Tick <= w.Tick) { var o = log[at++].Cmd; w.Issue(now && way!.Order != null && o.Units.Any(id => w.Get(id) is { } u && tags.Contains(u.Tag)) ? way.Order(w, o) : o); }
            if (now) way!.Hands?.Invoke(w, us);
            if (w.Tick > end && w.Tick % 40 == 0 && (g.S.SurviveFor <= 0 || g.S.Rally != null)) foreach (var q in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag)) Send(w, q.ToList());
            w.Step();
        }
        return w;
        Package? Swapped(Package? p) { if (p == null) { if (!bareMade) { bareMade = true; bare = way!.Swap!(null); if (bare != null) made.Add(bare); } return bare; } if (!ours.TryGetValue(p, out var x)) { ours[p] = x = way!.Swap!(p); if (x != null && !ReferenceEquals(x, p)) made.Add(x); } return x; }
    }
    void Send(World w, List<Unit> us) { var mid = us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count; if ((g.S.Rally ?? w.Units.Where(u => u.Team == 1).OrderBy(u => Vector2.Distance(u.Pos, mid)).Select(u => (Vector2?)u.Pos).FirstOrDefault()) is { } to) w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), to)); }

    /// <summary>How well a fight went: more than a half if it was won, and below zero if it was lost. Only those who can hurt anybody count: whoever is left with nothing but decoys has lost.</summary>
    float Worth(World w)
    {
        bool Counts(UnitKind k) => k.IsSoldier() && w.T[k].Damage > 0; float Strength(IEnumerable<Unit> us) => us.Where(u => Counts(u.Kind)).Sum(u => u.S.Cost * MathF.Max(0, u.Hp) / u.S.Hp); var s = g.S; var t = w.T; float all = MathF.Max(1, s.Squads.Where(q => q.Team == 1 && Counts(q.Kind)).Sum(q => q.Count * t[q.Kind].Cost)), mine = MathF.Max(1, e.All.Values.Where(u => u.Team == 0 && Counts(u.Kind)).Sum(u => t[u.Kind].Cost));
        if (w.Winner == 0) return .5f + Strength(w.Units.Where(u => u.Team == 0)) / mine; float left = MathF.Min(1, (Strength(w.Units.Where(u => u.Team == 1)) + s.Squads.Where(q => q.Team == 1 && Counts(q.Kind) && q.At * World.Rate > w.Tick).Sum(q => q.Count * t[q.Kind].Cost)) / all);
        if (s.SurviveFor > 0 && !s.HasObjective) return -MathF.Min(1, 2 * (1 - w.Time / s.SurviveFor)); if (!s.HasObjective) return -left;
        // A gate falls to those who were sent to it, so what counts is how much of them was beaten before it did. Whoever walked through it was not.
        float done; if (s.Gates.Length > 0)
        {
            var raid = s.Squads.Where(q => q.Team == 1 && Counts(q.Kind) && q.Attack is { } to && s.Gates.Any(x => to.X > x.X - 3 && to.X < x.X + x.W + 3 && to.Y > x.Y - 3 && to.Y < x.Y + x.H + 3)).ToList(); float whole = MathF.Max(1, raid.Sum(q => q.Count * t[q.Kind].Cost));
            bool Raider(Unit u) => u.Team == 1 && s.Squads.Where(q => q.Team == 1 && q.Kind == u.Kind).MinBy(q => Vector2.Distance(new(q.X, q.Y), u.Start)) is { } its && raid.Contains(its);
            done = 1 - (Strength(w.Units.Where(Raider)) + w.Through.Sum(x => t[x.Kind].Cost) + raid.Where(q => q.At * World.Rate > w.Tick).Sum(q => q.Count * t[q.Kind].Cost)) / whole;
        }
        else if (s.Holds) done = w.HeldSeconds / s.HoldFor; else if (s.Squads.Any(q => q.Team == 1 && q.Target)) done = 1 - w.Units.Where(u => w.IsTarget(u.Id)).Sum(u => MathF.Max(0, u.Hp) / u.S.Hp);
        else if (s.BringHome > 0) { var ward = e.All.Values.First(u => u.Team == 0 && u.Squad >= 0 && s.Squads[u.Squad].March != null); var end = s.Squads[ward.Squad].March![^1]; done = 1 - Vector2.Distance(w.GetAny(ward.Id)!.Pos, end) / Vector2.Distance(ward.At, end); }
        else { var run = s.Squads.Where(q => q.Team == 1 && q.March != null).ToList(); float n = MathF.Max(1, run.Sum(q => q.Count)); done = (n - w.Units.Count(u => u.Team == 1 && w.IsMarching(u.Id)) - w.GotAway[1] - run.Where(q => q.At * World.Rate > w.Tick).Sum(q => q.Count)) / n; }
        return -(.3f * left + .7f * (1 - done));
    }
}
