namespace Macrocraft.Sim;

/// <summary>Units of one kind that started together and were led by hand for a while.</summary>
/// <param name="Orders">How many orders they were given while they had no package.</param>
public sealed record HandSquad(int Tag, UnitKind Kind, int Count, int Orders, int Shots);

/// <summary>One rule written down from a player's hands: the sentence, and what was seen that it comes from.</summary>
public sealed record HandRule(string Says, string Seen, bool Aim = false);

/// <summary>What was seen of units while the player led them by hand. It is counted from the recording, so whatever is said about it can be checked there.</summary>
public sealed class HandFacts
{
    public UnitKind Kind; public int Count; public Habit Habit = new(); internal bool Seen;
    /// <summary>How often the player sent them away from an enemy who was near, and how often toward one. A few quick clicks in a row count once.</summary>
    public int Pulled, Pushed;
    /// <summary>How often the player sent shooters straight through the enemies they were in among, to the other side. There is no rule for that.</summary>
    public int Through;
    /// <summary>That is what the player did most, so whoever they walk away from is only somebody they have just passed.</summary>
    public bool WentThrough => Through >= MyHands.Meant && Through >= Math.Max(Pulled, Pushed);
    /// <summary>What they did that no rule can say. It is told whatever else could be written down, or the copy would pass for all of it.</summary>
    public string Unsaid => WentThrough ? $"You sent {(Count == 1 ? "it" : "them")} straight through the enemy {Through} times. I don't know how to write that down yet" : "";
    /// <summary>With shields among those near: how often the player sent them to another side of the enemy.</summary>
    public int Rounded;
    /// <summary>Of their shots or blows at somebody with a shield, the share it did not stop. -1 if there were hardly any.</summary>
    public float Past = -1;
    /// <summary>Moments between two shots: how far the nearest enemy was, and what the unit was doing.</summary>
    public readonly List<(float Gap, Going Way)> Between = new(); public enum Going { Nowhere, Away, In, Aside }
    /// <summary>Of the moments between shots with somebody closer than this, the share spent going away from them.</summary>
    public float BackWithin(float gap) => Share(m => m.Gap < gap, Going.Away);
    /// <summary>Of the moments between shots with nobody closer than this, the share spent going toward them.</summary>
    public float InBeyond(float gap) => Share(m => m.Gap >= gap, Going.In);
    /// <summary>Of all those moments, the share spent like this.</summary>
    public float Spent(Going way) => Share(_ => true, way);
    float Share(Func<(float Gap, Going Way), bool> which, Going way) { int all = 0, n = 0; foreach (var m in Between) if (which(m)) { all++; if (m.Way == way) n++; } return all == 0 ? 0 : (float)n / all; }
}

/// <summary>A player's hands written down: the package that looks most like them, and what to say about it.</summary>
public sealed class HandNotes
{
    public HandFacts Facts = new();
    /// <summary>Nothing, if there was too little to see.</summary>
    public Package? Package; public List<HandRule> Rules = new();
    /// <summary>Only the obvious was seen: walk up and shoot the nearest.</summary>
    public bool Plain;
    /// <summary>What there is to say when the package is plain or missing, and otherwise empty.</summary>
    public string Word = "";
}

/// <summary>
/// Writes down as a package what a player did by hand. It watches the way a rival does (<see cref="Spectator"/>), plays the fight again with every short package
/// that could look like it, and keeps the one that does. So it copies mistakes as faithfully as good ideas.
/// </summary>
public static class MyHands
{
    public const string Name = "My hands";
    /// <summary>How the note of a package from the player's own hands begins.</summary>
    public const string Mark = "From your own hands";
    /// <summary>Whether watching this kind shows what it is for. Kegs, medics and their like do their work without firing a shot.</summary>
    public static bool Sees(UnitKind k) => !RivalMind.Special(k);
    /// <summary>Movement between shots that takes up less than this share of the time is taken for clumsiness.</summary>
    const float Enough = .2f;
    /// <summary>Sending them the same way this many times is no accident.</summary>
    internal const int Meant = 3;
    /// <summary>Orders only count with an enemy this close. Before that they are marching.</summary>
    const float Near = 8;
    /// <summary>With the middle of both sides this close they are in among each other.</summary>
    const float Mixed = 3;
    /// <summary>With this share of them between a squad and the place it is sent to, it is sent through them and not out of a scuffle.</summary>
    const float Ahead = .75f;
    /// <summary>And so it is when it is sent across the middle of them, this straight and from at least this far beside it, even if some stand left and right of the way.</summary>
    const float Across = .6f, Beside = .4f;
    /// <summary>With fewer of their shots past the shields than this, they did not go round them.</summary>
    const float Round = .35f;
    /// <summary>Fewer shots than this say nothing about anybody. A lobber gets few in, but each takes seconds, and so does whatever it does meanwhile.</summary>
    public static int Fewest(UnitKind k, Tuning t) => t[k].ShellSpeed > 0 ? 2 : 4;

    // ---------------------------------------------------------------- watching

    /// <summary>Squads that fought without a package and were given orders meanwhile. The one with the most orders comes first.</summary>
    public static List<HandSquad> Led(Recording rec, int end, IReadOnlyList<(int Tick, Command Cmd)> log)
    {
        var n = new Dictionary<(int, UnitKind), (int Orders, int Shots, HashSet<int> Who)>(); end = Math.Min(end, rec.Frames.Count - 1); if (end < 1) return [];
        (int Orders, int Shots, HashSet<int> Who) Of(in UnitFrame u) => n.TryGetValue((u.Tag, u.Kind), out var x) ? x : (0, 0, new());
        for (int i = 1; i <= end; i++) foreach (var e in rec.Frames[i].Events)
        {
            if (e.Kind is not (EvKind.Shot or EvKind.Melee or EvKind.ShellFired)) continue; var was = rec.Frames[i - 1].Units; int at = Array.FindIndex(was, u => u.Id == e.Unit); if (at < 0 || was[at] is not { Team: 0, Package: null } by) continue;
            var x = Of(by); x.Who.Add(by.Id); n[(by.Tag, by.Kind)] = (x.Orders, x.Shots + 1, x.Who);
        }
        foreach (var (tick, c) in log)
        {
            if (c.Team != 0 || c.SetsPackage || c.Train != null || c.Build != null || c.Plan != null || c.Group > 0 || tick >= end || c.Units.Length == 0) continue; var ids = c.Units.ToHashSet();
            foreach (var g in rec.Frames[tick].Units.Where(u => u is { Team: 0, Package: null } && ids.Contains(u.Id)).GroupBy(u => (u.Tag, u.Kind))) if (n.TryGetValue(g.Key, out var x)) n[g.Key] = (x.Orders + 1, x.Shots, x.Who);
        }
        return n.Where(x => x.Key.Item2.IsSoldier() && x.Value.Orders > 0 && x.Value.Shots > 0).Select(x => new HandSquad(x.Key.Item1, x.Key.Item2, x.Value.Who.Count, x.Value.Orders, x.Value.Shots)).OrderByDescending(x => x.Orders).ThenByDescending(x => x.Shots).ToList();
    }

    /// <summary>
    /// Looks through a recording for what one squad did while it was led by hand. Moments when it had a package are left out.
    /// A rival has only the movement to go by. The player's own orders are known here, and they say what was meant, however late the click came.
    /// </summary>
    public static HandFacts Watch(Recording rec, int end, Tuning t, HandSquad who, IReadOnlyList<(int Tick, Command Cmd)> log)
    {
        var f = new HandFacts { Kind = who.Kind, Count = who.Count }; var eyes = new Spectator(0, t); var shot = new Dictionary<int, int>(); var past = new PastShields(); end = Math.Min(end, rec.Frames.Count - 1);
        for (int i = 0; i <= end; i++)
        {
            var now = rec.Frames[i]; var g = Only(Glimpse.Of(now), k => now.Units[k].Package == null && now.Units[k].Kind == who.Kind && now.Units[k].Tag == who.Tag);
            // A spectator only counts whom it saw at the start, so for a squad that comes later the start is when it comes.
            if (!f.Seen && !Ours(g)) continue; f.Seen = true; eyes.See(g); past.See(g.Units, now.Events, t);
            foreach (var b in g.Blows) shot[b.By] = g.Tick; if (i % 3 != 0) continue;
            // The same moments as the rival counts: from just after a shot until the weapon would be ready again.
            foreach (var u in g.Units)
            {
                if (u.Team != 0 || !shot.TryGetValue(u.Id, out int at) || g.Tick - at < 3 || g.Tick - at > t[u.Kind].Cooldown * World.Rate) continue;
                float near = 10; System.Numerics.Vector2 foe = default; foreach (var e in g.Units) if (e.Team != 0 && t[e.Kind].Threat >= .3f) { float d = System.Numerics.Vector2.Distance(u.Pos, e.Pos) - u.Radius - e.Radius; if (d < near) { near = d; foe = e.Pos; } } if (near >= 10) continue;
                float speed = u.Vel.Length(), toward = speed < .4f ? 0 : System.Numerics.Vector2.Dot(u.Vel / speed, System.Numerics.Vector2.Normalize(foe - u.Pos)); f.Between.Add((near, speed < .4f ? HandFacts.Going.Nowhere : toward < -.3f ? HandFacts.Going.Away : toward > .3f ? HandFacts.Going.In : HandFacts.Going.Aside));
            }
        }
        f.Habit = eyes.Habits().GetValueOrDefault(who.Kind) ?? new(); f.Past = past.Share; int last = 0, when = -99;
        foreach (var (tick, c) in log)
        {
            if (c.Team != 0 || c.SetsPackage || tick > end || c.Kind is not (OrderKind.Move or OrderKind.Attack or OrderKind.AttackUnit or OrderKind.Hold or OrderKind.Idle)) continue; var ids = c.Units.ToHashSet(); var now = rec.Frames[tick].Units;
            var us = now.Where(u => u is { Team: 0, Package: null } && u.Kind == who.Kind && u.Tag == who.Tag && ids.Contains(u.Id)).ToList(); if (us.Count == 0) continue; int way = 0;
            if (c.Kind == OrderKind.Move)
            {
                // Away from those who are near, taken together: in the thick of it the nearest one may stand on any side.
                System.Numerics.Vector2 foe = default, mid = default; int n = 0, ahead = 0; bool shields = false; foreach (var u in us) mid += u.Pos / us.Count;
                foreach (var e in now) if (e.Team != 0 && t[e.Kind].Threat >= .3f && us.Any(u => System.Numerics.Vector2.Distance(u.Pos, e.Pos) - u.Radius - e.Radius < Near)) { foe += e.Pos; n++; if (System.Numerics.Vector2.Dot(e.Pos - mid, c.Point - mid) > 0) ahead++; shields |= t[e.Kind].FrontBlock > 0; }
                static float Cos(System.Numerics.Vector2 a, System.Numerics.Vector2 b) => System.Numerics.Vector2.Dot(System.Numerics.Vector2.Normalize(a), System.Numerics.Vector2.Normalize(b));
                if (n > 0 && foe / n is var there && c.Point != mid && c.Point != there)
                {
                    float apart = System.Numerics.Vector2.Distance(there, mid), toward = apart > .3f ? Cos(c.Point - mid, there - mid) : 0; way = shields && apart > .3f && Cos(c.Point - there, mid - there) < .5f ? 2 : toward < -.3f ? -1 : toward > .3f ? 1 : 0;
                    // In the middle of a scuffle there is no side to step back to. Shooters who are sent well out of it are pulled back, whichever way that is, unless it leads across the middle of those they fight, or nearly everybody stands in it.
                    if (way != 2 && apart < Mixed && Shoots(who.Kind, t) && System.Numerics.Vector2.Distance(c.Point, there) > apart + 2) way = toward > 0 && ahead >= Ahead * n || toward > Across && apart > Beside ? 3 : -1;
                }
            }
            if (way != 0 && (way != last || tick - when > .4f * World.Rate)) { if (way == 2) f.Rounded++; else if (way == 3) f.Through++; else if (way < 0) f.Pulled++; else f.Pushed++; } (last, when) = (way, tick);
        }
        return f;
    }
    /// <summary>The package a squad had for the longest part of a fight, or null if that was none.</summary>
    public static Package? Mostly(Recording rec, int end, int tag, UnitKind kind)
    {
        int none = 0; var n = new Dictionary<Package, int>(ReferenceEqualityComparer.Instance as IEqualityComparer<Package>); for (int i = 0; i <= Math.Min(end, rec.Frames.Count - 1); i += 5) foreach (var u in rec.Frames[i].Units) if (u.Team == 0 && u.Tag == tag && u.Kind == kind) { if (u.Package is { } p) n[p] = n.GetValueOrDefault(p) + 1; else none++; }
        return n.Count == 0 || n.Values.Max() <= none ? null : n.MaxBy(x => x.Value).Key;
    }
    static bool Ours(Glimpse g) => g.Units.Any(u => u.Team == 0);
    /// <summary>Counts how many shots and blows got past the shields. Shots meant for somebody behind a shield count too: they never got there.</summary>
    sealed class PastShields
    {
        readonly HashSet<int> _shields = new(), _ours = new(); int _all, _past; public float Share => _all < 5 ? -1 : (float)_past / _all;
        public void See(Dot[] units, IEnumerable<Ev> events, Tuning t)
        {
            foreach (var u in units) if (u.Team != 0 && t[u.Kind].FrontBlock > 0) _shields.Add(u.Id); if (_shields.Count == 0) return;
            foreach (var e in events) if (e.Kind is EvKind.Hit or EvKind.Blocked && _shields.Contains(e.Unit) && _ours.Contains(e.Other)) { _all++; if (e.Kind == EvKind.Hit) _past++; }
            // Whoever fired was led by hand a moment earlier.
            _ours.Clear(); foreach (var u in units) if (u.Team == 0) _ours.Add(u.Id);
        }
    }
    /// <summary>The enemy, and of our side only those asked about. A rival knows nothing of units out of its sight, but the player was there, so all of them count.</summary>
    static Glimpse Only(Glimpse g, Func<int, bool> led) => g with { Units = g.Units.Where((u, i) => u.Team != 0 || led(i)).Select(u => u with { Spotted = true }).ToArray() };

    // ---------------------------------------------------------------- writing

    static Rule R(Act a, params Condition[] w) => new(a, w); static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Condition Reload => new(Cond.Reloading);

    /// <summary>Every short package that could look like what was seen. Nothing is on the list that was not seen at all.</summary>
    /// <param name="foes">Who they were up against.</param>
    static List<Package> Ways(HandFacts f, bool lobs, IReadOnlyCollection<UnitKind> foes, Tuning t)
    {
        var h = f.Habit;
        // Which way they mostly went. A rule for the other way might fit the numbers now and then, but it is not what was seen. Whoever sent them that way again
        // and again meant it, so then a package that only stands there is not an answer, even if most clicks came too late to look like much.
        int most = Math.Max(f.Pulled, f.Pushed); bool back = most >= Meant && f.Pulled != f.Pushed ? f.Pulled > f.Pushed : h.Back >= h.Forward; float went = back ? h.Back : h.Forward; bool meant = !f.WentThrough && (back ? f.Pulled : f.Pushed) >= Meant && went > .05f; var shoot = lobs ? Act.ShootStraight : Act.Shoot;
        var steps = new List<Rule?>(); if (!meant) steps.Add(null);
        if (meant || went > Enough && !f.WentThrough) if (back) foreach (float off in new[] { -1f, -.5f, 0, .5f, 1, 2 }) steps.Add(V(Act.BackAway, Math.Clamp(MathF.Round((h.BackTo + off) * 2) / 2, 1, 10), Reload)); else foreach (float to in new[] { 1.5f, 3 }) steps.Add(V(Act.Chase, to, Reload));
        var aims = new List<Rule[]> { new[] { R(Act.AimNearest) } }; if (h.Weakest > h.Nearest) aims.Add([R(Act.AimWeakest)]); if (h.Together >= .5f) aims.Add([R(Act.AimWithSquad), R(Act.AimNearest)]);
        // Getting shots past a shield takes going round it, so that is only on the list for somebody who did, or tried to again and again.
        var rounds = new List<Rule?>(); if (lobs || f.Rounded < Meant) rounds.Add(null); if (!lobs && (f.Rounded >= Meant || f.Past >= Round)) rounds.Add(foes.All(k => t[k].FrontBlock > 0) ? R(Act.Flank) : R(Act.Flank, new Condition(Cond.TargetIs, 0, UnitKind.Shieldbearer)));
        return (from s in steps.DistinctBy(s => (s?.Do, s?.Value)) from o in rounds from a in aims select new Package { Name = Name, Attack = Rules(a, s, o), AloneWithin = lobs ? 10 : Package.UsualAlone, Reflexes = h.Dodge > .6f ? [R(Act.Dodge, new Condition(Cond.ShellComing))] : [] }).ToList();
        List<Rule> Rules(Rule[] aim, Rule? step, Rule? round) => [.. aim.Select(r => r.Clone()), .. new[] { step, round }.OfType<Rule>().Select(r => r.Clone()), R(shoot)];
    }

    /// <summary>
    /// Finds the package whose units behave most like the ones that were watched, by playing the fight with each that could.
    /// </summary>
    /// <param name="with">The same fight with a package in the places of the squad that was watched.</param>
    /// <param name="most">Seconds after which a practice fight is broken off.</param>
    public static HandNotes Write(HandFacts seen, Func<Package, LabFight> with, Tuning t, float most = 90, CancellationToken stop = default)
    {
        var h = seen.Habit; var notes = new HandNotes { Facts = seen }; string who = RuleText.TypeNames(seen.Kind);
        if (!Sees(seen.Kind)) { notes.Word = $"What {who} do doesn't show in shots, so I can't write it down for you."; return notes; }
        if (h.Shots < Fewest(seen.Kind, t))
        {
            string blow = Shoots(seen.Kind, t) ? "shot" : "blow"; notes.Word = h.Shots == 0 ? $"Your {who} never got to {(blow == "shot" ? "shoot" : "strike")}, so there was nothing for me to write down." : $"I only saw {h.Shots} {blow}{(h.Shots == 1 ? "" : "s")}. That is too little for me to write anything down."; return notes;
        }
        var foes = with(new Package()).Scenario.Squads.Where(q => q.Team == 1 && q.Kind.IsSoldier()).Select(q => q.Kind).ToHashSet(); var ways = Ways(seen, seen.Kind == UnitKind.Lobber, foes, t); var apart = new float[ways.Count]; int best = 0;
        if (ways.Count > 1)
        {
            // One look at every way of fighting, then a second one at those that came close.
            void Look(int i, ulong seed) => Interlocked.Exchange(ref apart[i], apart[i] + Apart(seen, Practise(with(ways[i]), ways[i], seen.Kind, t, seed, most, stop)));
            SideWork.For(ways.Count, i => Look(i, 1), stop); var near = Enumerable.Range(0, ways.Count).OrderBy(i => apart[i]).Take(8).ToList(); SideWork.For(near.Count, i => Look(near[i], 2), stop); best = near.MinBy(i => apart[i]);
            // If practice never came to a shot, there is only what was seen to go by.
            if (apart[best] >= Never && ways.FindIndex(w => w.Attack.Any(r => r.Do == Act.BackAway && r.Value >= h.BackTo)) is var plain and >= 0) best = plain;
        }
        var p = notes.Package = ways[best]; for (int i = 0; i < p.Attack.Count; i++) notes.Rules.Add(new(RuleText.Describe(p.Attack, i) + ".", Evidence(p.Attack[i], seen, t), p.Attack[i].IsAim)); foreach (var r in p.Reflexes) notes.Rules.Add(new(RuleText.Describe(r) + ".", Evidence(r, seen, t)));
        notes.Plain = p.Attack.Count == 2 && p.Attack[0].Do == Act.AimNearest && p.Reflexes.Count == 0; if (notes.Plain) notes.Word = Obvious(seen, with(p).Scenario, t); return notes;
    }
    static bool Shoots(UnitKind k, Tuning t) => t[k].Range >= 2;
    const float Never = 9; static float Apart(HandFacts seen, (Habit H, float Past) x) => x.H.Shots == 0 ? Never : Habit.Apart(seen.Habit, x.H) + (seen.Past < 0 || x.Past < 0 ? 0 : MathF.Abs(seen.Past - x.Past) * 1.5f);

    static (Habit H, float Past) Practise(LabFight f, Package p, UnitKind k, Tuning t, ulong seed, float most, CancellationToken stop)
    {
        var r = new LabRun(f, t, seed); var eyes = new Spectator(0, t); var past = new PastShields(); bool here = false; void See() { var g = Only(Glimpse.Of(r.W), i => ReferenceEquals(r.W.Units[i].Package, p) && r.W.Units[i].Kind == k); if (here |= Ours(g)) { eyes.See(g); past.See(g.Units, r.W.Events, t); } } See();
        while (!r.Over && r.W.Time < most) { if ((r.W.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); r.Step(); See(); } return (eyes.Habits().GetValueOrDefault(k) ?? new(), past.Share);
    }

    // ---------------------------------------------------------------- words

    static string Pct(float share) => $"{MathF.Round(share * 100):0}%";
    /// <summary>What was seen that a rule comes from. Every number is counted from the recording.</summary>
    static string Evidence(Rule r, HandFacts f, Tuning t)
    {
        var h = f.Habit; string shots = Shoots(f.Kind, t) ? "shots" : "blows", choice = $"of the {shots} where you had a choice";
        return r.Do switch
        {
            Act.AimNearest => h.Nearest < 0 ? "you never had a choice" : $"{Pct(h.Nearest)} {choice}", Act.AimWeakest => $"{Pct(h.Weakest)} {choice}", Act.AimWithSquad => $"{Pct(h.Together)} of the time, the same one",
            Act.BackAway => f.Pulled >= Meant ? $"you pulled {(f.Count == 1 ? "it" : "them")} back {f.Pulled} times" : $"{Pct(f.BackWithin(r.Value))} of the time with one that close",
            Act.Chase => f.Pushed >= Meant ? $"you sent {(f.Count == 1 ? "it" : "them")} in {f.Pushed} times" : $"{Pct(f.InBeyond(r.Value))} of the time with nobody closer", Act.Flank => f.Rounded >= Meant ? $"you sent {(f.Count == 1 ? "it" : "them")} round {f.Rounded} times" : $"{Pct(f.Past)} of your {shots} at shields got past them", Act.Dodge => $"{Pct(h.Dodge)} of the shells", _ => $"{h.Shots} {(h.Shots == 1 ? shots[..^1] : shots)} in all",
        };
    }

    /// <summary>Why the copy is so short, and what it takes to get more.</summary>
    static string Obvious(HandFacts f, Scenario s, Tuning t)
    {
        var h = f.Habit; if (!Shoots(f.Kind, t)) return $"They went in and {(h.Nearest is >= 0 and < .9f ? "stayed there" : "hit whoever was nearest")}, so that is all I can write. Pull them back between blows, or click on one enemy, and I will see it.";
        bool one = f.Count == 1; string they = one ? "It" : "They", them = one ? "it" : "them", reload = one ? "it reloads" : "they reload";
        // "The whole time" is only said of somebody who never sent them anywhere. The shares are of the moments right after a shot, which is where a step would count.
        float stood = f.Spent(HandFacts.Going.Nowhere), aside = f.Spent(HandFacts.Going.Aside); string after = $"Right after {(one ? "its" : "their")} shots {they.ToLowerInvariant()}";
        string did = f.WentThrough ? $"{f.Unsaid}, so stand and shoot is all there is." : f.Between.Count == 0 || stood >= .95f && f.Pulled + f.Pushed + f.Rounded == 0 ? $"{they} stood and shot the whole time, so that is all I can write." : stood >= .5f || aside < .2f ? $"{after} stood still {Pct(stood)} of the time, so stand and shoot is all I can write." :
            $"{after} moved sideways {Pct(aside)} of the time. I don't know how to write that down yet, so stand and shoot is all there is.";
        if (s.Squads.Any(q => q.Team == 1 && t[q.Kind].ShellSpeed > 0) && h.Dodge <= .6f) return $"{did} Get {them} out of the way of the shells and I will see it.";
        if (s.Squads.Any(q => q.Team == 1 && t[q.Kind].FrontBlock > 0)) return $"{did} Get {them} round behind the shields and I will see it.";
        // Stepping back is only worth suggesting where it can work: from enemies who have to come close, are slower, and have nobody with a flag to send them on.
        bool back = s.Squads.Where(q => q.Team == 1 && q.Kind.IsSoldier()).All(q => !Shoots(q.Kind, t) && t[q.Kind].Speed < t[f.Kind].Speed && q.Captain == Flag.None); string when = (h.Back + h.Forward < .1f ? "while " : "every time ") + reload;
        return did + (back ? $" Step back {when} and I will see it." : $" Move {them} {when}, or click on one enemy, and I will see it.");
    }
}
