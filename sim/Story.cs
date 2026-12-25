using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What one squad did with its fight. Shares are of the time its units had an enemy close enough to matter.</summary>
public sealed class SquadStory
{
    public int Tag, Size, Left, Shots; public string Name = "", Package = ""; public UnitKind Kind;
    public float Dealt, Taken, Fighting, Moving, Backing, Waiting, Engaged, Best;
}

/// <summary>
/// Works out from a recording what decided a fight. Every sentence states something measured; when nothing stands out
/// it says when the fight turned and who lost what, and leaves the reason to the player.
/// </summary>
public sealed class Story
{
    public List<string> Lines = new(); public List<SquadStory> Squads = new(); public int TurnedAt, Lost, Killed; public bool Won;

    sealed class Track
    {
        public int Tag; public UnitKind Kind; public int LastHit = -999, LastFire = -999, StillSince, Born; public bool Shot; public float Walked;
        public int Engaged, Fighting, Backing, Moving, Waiting, Shots, Planted, Intervals; public UnitFrame Last; public bool Dead;
    }
    sealed class Tally
    {
        public float Taken, Still, Walking, Shell, Chased, Reached, Dealt; public int Hits, Blocked, Decoys, Shots, Run, BestRun; public readonly Dictionary<string, int> Used = new(); public readonly HashSet<UnitKind> Chasers = new(), Reachers = new();
    }

    public static Story Of(Recording rec, Tuning t, int winner, int protect = 0)
    {
        var s = new Story { Won = winner == 0 }; var frames = rec.Frames; if (frames.Count < 2) return s;
        var mine = new Dictionary<int, Track>(); var foes = new Dictionary<int, UnitFrame>(); var tally = new Dictionary<int, Tally>(); int shells = 0, shellsHit = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i]; int now = f.Tick;
            foreach (var u in f.Units)
            {
                if (u.Team == 1) { foes[u.Id] = u; continue; }
                if (!u.Kind.IsSoldier()) continue;
                if (!mine.TryGetValue(u.Id, out var m)) { m = mine[u.Id] = new() { Tag = u.Tag, Kind = u.Kind, Born = now, StillSince = now, Last = u }; if (!tally.ContainsKey(u.Tag)) tally[u.Tag] = new(); }
                float step = Vector2.Distance(u.Pos, m.Last.Pos); m.Walked += step; if (u.Vel.LengthSquared() > .3f) m.StillSince = now + 1;
                m.Last = u;
            }
            foreach (var e in f.Events)
            {
                if (e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired)
                {
                    if (e.Kind == EvKind.ShellFired && foes.ContainsKey(e.Unit)) shells++;
                    if (!mine.TryGetValue(e.Unit, out var m)) continue;
                    if (m.Shot) { m.Intervals++; if (m.Walked < t.RecoilClearDistance) m.Planted++; }
                    m.Shot = true; m.Walked = 0; m.Shots++; m.LastFire = now; tally[m.Tag].Shots++;
                }
                else if (e.Kind == EvKind.ShellLanded && foes.ContainsKey(e.Unit)) { if (f.Events.Any(h => h.Kind == EvKind.Hit && h.Other == e.Unit && mine.ContainsKey(h.Unit))) shellsHit++; }
                else if (e.Kind is EvKind.Hit or EvKind.Blocked)
                {
                    if (mine.TryGetValue(e.Unit, out var v))
                    {
                        var a = tally[v.Tag]; a.Taken += e.Value; v.LastHit = now; bool moving = v.Last.Vel.LengthSquared() > .3f;
                        if (Idle(v, now)) a.Still += e.Value; else if (moving && v.Last.Order == OrderKind.Move && Doing(v.Last) == null) a.Walking += e.Value;
                        if (foes.TryGetValue(e.Other, out var by))
                        {
                            var st = t[by.Kind]; if (st.ShellSpeed > 0) a.Shell += e.Value;
                            if (st.ChaseBonus > 0 && e.Value > st.Damage * 1.5f) { a.Chased += e.Value; a.Chasers.Add(by.Kind); }
                            if (st.Range < 2 && t[v.Kind].Range >= 2) { a.Reached += e.Value; a.Reachers.Add(by.Kind); }
                        }
                    }
                    else if (mine.TryGetValue(e.Other, out var by) && foes.TryGetValue(e.Unit, out var hit)) { var a = tally[by.Tag]; a.Dealt += e.Value; a.Hits++; if (e.Kind == EvKind.Blocked) a.Blocked++; if (hit.Kind == UnitKind.Decoy) a.Decoys++; }
                }
                else if (e.Kind == EvKind.Death) { if (mine.TryGetValue(e.Unit, out var m)) { m.Dead = true; s.Lost++; } else if (foes.ContainsKey(e.Unit)) s.Killed++; }
            }
            // What everyone with an enemy around is doing right now.
            foreach (var g in tally.Values) g.Run = -Math.Abs(g.Run);
            var still = new Dictionary<int, (int Idle, int All, bool Hit)>();
            foreach (var u in f.Units)
            {
                if (u.Team != 0 || !mine.TryGetValue(u.Id, out var m)) continue; var st = t[u.Kind]; bool idle = Idle(m, now); var c = still.GetValueOrDefault(m.Tag); still[m.Tag] = (c.Idle + (idle ? 1 : 0), c.All + 1, c.Hit || now - m.LastHit < World.Rate);
                if (u.Package != null) { var used = tally[m.Tag].Used; used[u.Package.Name] = used.GetValueOrDefault(u.Package.Name) + 1; }
                float near = st.Range + 3; bool close = now - m.LastHit < World.Rate; if (!close) foreach (var e in f.Units) if (e.Team == 1 && Vector2.Distance(e.Pos, u.Pos) - e.Radius - u.Radius < near) { close = true; break; }
                if (!close) continue; m.Engaged++;
                if (Doing(u) == Act.BackAway) m.Backing++; else if (u.Phase != Phase.Ready || (u.Vel.LengthSquared() < .3f && now - m.LastFire < st.Cooldown / Math.Max(.1f, st.PlantedReload) * World.Rate * 1.2f)) m.Fighting++; else if (u.Vel.LengthSquared() >= .3f) m.Moving++; else m.Waiting++;
            }
            foreach (var (tag, c) in still) { var g = tally[tag]; if (c.Hit && c.Idle * 2 >= c.All) { g.Run = Math.Abs(g.Run) + 1; g.BestRun = Math.Max(g.BestRun, g.Run); } else g.Run = 0; }
        }

        bool one = tally.Count(x => x.Key > 0) + (tally.ContainsKey(0) ? 1 : 0) == 1;
        foreach (var (tag, a) in tally.OrderBy(x => x.Key == 0 ? 99 : x.Key))
        {
            var us = mine.Values.Where(m => m.Tag == tag).ToList(); float all = Math.Max(1, us.Sum(m => m.Engaged));
            s.Squads.Add(new() { Tag = tag, Size = us.Count, Left = us.Count(m => !m.Dead), Shots = a.Shots, Kind = us.GroupBy(m => m.Kind).MaxBy(g => g.Count())!.Key, Name = one ? "Your squad" : tag == 0 ? "New units" : "Squad " + tag, Package = a.Used.Count == 0 ? "" : a.Used.MaxBy(x => x.Value).Key, Dealt = a.Dealt, Taken = a.Taken, Engaged = us.Sum(m => m.Engaged) * World.Dt, Fighting = us.Sum(m => m.Fighting) / all, Moving = us.Sum(m => m.Moving) / all, Backing = us.Sum(m => m.Backing) / all, Waiting = us.Sum(m => m.Waiting) / all });
        }
        s.TurnedAt = rec.TurningPoint(s.Won ? 1 : 0); s.Tell(tally, mine, frames, t, shells, shellsHit, protect); return s;

        bool Idle(Track m, int now) => now - m.StillSince >= World.Rate && now - Math.Max(m.LastFire, m.Born) >= World.Rate * 1.5f + t[m.Kind].Cooldown * World.Rate && m.Last.Phase == Phase.Ready;
    }

    static Act? Doing(in UnitFrame u) => u.Package is { } p && u.Rule >= 0 && u.Rule < p[u.Part].Count ? p[u.Part][u.Rule].Do : null;
    static string Pct(float x) => $"{MathF.Round(x * 20) * 5:0}%";
    static string Many(UnitKind k) => RuleText.TypeNames(k);
    static string Secs(float s) => s < 1.95f ? $"{s:0.0} seconds" : MathF.Round(s) == 1 ? "1 second" : $"{s:0} seconds";

    void Tell(Dictionary<int, Tally> tally, Dictionary<int, Track> mine, List<Frame> frames, Tuning t, int shells, int shellsHit, int protect)
    {
        // Each finding is weighed by the share of all the damage taken, or of our own fighting, that it accounts for.
        var found = new List<(float Weight, string Kind, string Text)>(); float taken = Math.Max(1, tally.Values.Sum(a => a.Taken));
        if (!Won) foreach (var q in Squads)
        {
            var a = tally[q.Tag]; float part = a.Taken / taken; string who = q.Name;
            if (a.BestRun >= 1.5f * World.Rate && a.Still > .2f * a.Taken) found.Add((a.Still / taken + .1f, "still", $"{who} stood still for {Secs(a.BestRun * World.Dt)} while being hit, without firing back."));
            if (a.Walking > .3f * a.Taken) found.Add((a.Walking / taken, "walk", $"{who} took {Pct(a.Walking / a.Taken)} of its damage while walking where you sent it, not fighting."));
            if (a.Chased > .3f * a.Taken) found.Add((a.Chased / taken + .05f, "chase", $"{who} was run down: {Pct(a.Chased / a.Taken)} of the damage came from {string.Join(" and ", a.Chasers.Select(Many))} hitting units that were moving away."));
            if (a.Shell > .4f * a.Taken && shells >= 3) found.Add((a.Shell / taken, "shell", $"Shells did {Pct(a.Shell / a.Taken)} of the damage to {Lower(who)}. {shellsHit} of the {shells} fired hit somebody."));
            var us = mine.Values.Where(m => m.Tag == q.Tag).ToList(); var st = t[q.Kind];
            float could = us.Sum(m => m.Engaged * World.Dt / (t[m.Kind].Cooldown + t[m.Kind].Windup)), used = could <= 0 ? 1 : a.Shots / could; string pkg = q.Package == "" ? who : one(q) ? q.Package : $"{q.Package} ({Lower(who)})";
            if (q.Engaged > 4 && q.Backing > .5f && used < .5f) found.Add((part * (q.Backing + .15f), "back", a.Shots == 0 ? $"{pkg} never got to shoot: it backed off {Pct(q.Backing)} of the time." : $"{pkg} spent {Pct(q.Backing)} of the fight backing off, and fired {Pct(used)} of the shots it had time for."));
            if (a.Hits >= 8 && a.Blocked > .4f * a.Hits) found.Add((part * a.Blocked / a.Hits * .9f, "shield", $"{Pct(a.Blocked / (float)a.Hits)} of {Lower(who)}'s hits landed on the front of a shield, which stops most of the damage."));
            if (a.Hits >= 8 && a.Decoys > .25f * a.Hits) found.Add((part * (a.Decoys / (float)a.Hits + .2f), "decoy", $"{who} put {Pct(a.Decoys / (float)a.Hits)} of its hits into decoys."));
            int gaps = us.Sum(m => m.Intervals), planted = us.Sum(m => m.Planted); if (st.PlantedReload < .9f && gaps >= 10 && planted > .55f * gaps) found.Add((part * planted / gaps * .6f, "planted", $"{who} fired {Pct(planted / (float)gaps)} of its shots without moving since the last one, so most of its reloads were the slow kind."));
            if (a.Reached > .6f * a.Taken) found.Add((a.Reached / taken * .55f, "reached", $"{Capital(string.Join(" and ", a.Reachers.Select(Many)))} got close enough to do {Pct(a.Reached / a.Taken)} of the damage to {Lower(who)}. {Backs(q, frames, who)}"));
            if (a.Shots == 0 && Squads.Count > 1 && Squads.Any(x => x.Shots > 0) && q.Kind != UnitKind.Decoy) found.Add((.65f, "unused", $"{who} never attacked anything."));
        }
        else foreach (var q in Squads)
        {
            var a = tally[q.Tag]; float all = Math.Max(1, tally.Values.Sum(x => x.Dealt)); int lost = q.Size - q.Left;
            if (a.Dealt / all > (Squads.Count > 1 ? .55f : .99f) && Squads.Count > 1) found.Add((a.Dealt / all, "best", $"{q.Name} did {Pct(a.Dealt / all)} of the damage{(q.Package == "" ? "" : " with " + q.Package)} and lost {(lost == 0 ? "nobody" : $"{lost} of {q.Size}")}."));
            if (q.Backing > .25f && a.Dealt > a.Taken * 1.3f) found.Add((.5f, "back", $"{(q.Package == "" ? q.Name : q.Package)} kept its distance: {a.Dealt:0} damage dealt for {a.Taken:0} taken."));
        }
        if (Won && shells >= 4 && shellsHit < shells * .55f) found.Add((.6f, "shell", $"Only {shellsHit} of the {shells} shells they fired hit anybody."));

        var end = frames[^1];
        if (!Won && protect != 0 && end.Units.All(u => u.Id != protect)) Lines.Add("Your depot was destroyed.");
        else if (!Won && end.Units.Any(u => u.Team == 0 && u.Kind.IsSoldier())) { int left = end.Units.Count(u => u.Team == 1); if (left > 0) Lines.Add($"Time ran out with {left} {(left == 1 ? "enemy" : "enemies")} still standing."); }
        foreach (var (w, _, text) in found.Where(x => x.Weight >= .22f).OrderByDescending(x => x.Weight).DistinctBy(x => x.Kind).Take(2 - Math.Min(1, Lines.Count))) Lines.Add(text);
        if (Lines.Count < 2) { if (Won) { if (Lines.Count == 0) Lines.Add(Lost == 0 ? $"You took down all {Killed} without losing anybody." : $"You lost {Lost} and took down {Killed}."); } else Lines.Add(Turn(frames)); }
        bool one(SquadStory q) => Squads.Count == 1;
    }
    static string Lower(string name) => name.StartsWith("Your") || name.StartsWith("New") ? char.ToLowerInvariant(name[0]) + name[1..] : name.ToLowerInvariant();

    static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>When this squad gives ground, read from the package it used most.</summary>
    static string Backs(SquadStory q, List<Frame> frames, string who)
    {
        if (q.Backing + q.Moving < .15f) return $"{who} hardly moved.";
        Package? p = null; if (q.Package != "") foreach (var f in frames) { foreach (var u in f.Units) if (u.Team == 0 && u.Tag == q.Tag && u.Package?.Name == q.Package) { p = u.Package; break; } if (p != null) break; }
        if (p == null) return $"It spent {Pct(q.Fighting)} of the fight shooting and {Pct(q.Moving)} moving.";
        var back = p.Attack.Concat(p.LeftAlone).Where(r => r.On && r.Do == Act.BackAway).ToList(); return back.Count == 0 ? $"{p.Name} never backs away." : $"{p.Name} lets them come within {back.Max(r => r.Value).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} before backing off.";
    }

    string Turn(List<Frame> frames)
    {
        int a = TurnedAt, b = Math.Min(frames.Count - 1, a + 6 * World.Rate); int we = 0, they = 0; var team = new Dictionary<int, int>(); foreach (var u in frames[a].Units) team[u.Id] = u.Team;
        for (int i = a + 1; i <= b; i++) foreach (var e in frames[i].Events) if (e.Kind == EvKind.Death) { if (e.Other == 0) we++; else they++; }
        float at = frames[a].Tick * World.Dt; string when = $"{(int)at / 60}:{(int)at % 60:00}";
        return we + they == 0 ? $"It turned at {when}. Before that you were still in it." : $"It turned at {when}. In the next {(b - a) * World.Dt:0} seconds you lost {we} and they lost {they}.";
    }

    /// <summary>
    /// Where the fighting is around a moment: the hit with the most other hits close by, deaths counting for more.
    /// Two fronts give one of the two, never the empty ground between them.
    /// </summary>
    public static Vector2 Action(Recording rec, int at, int before = 30, int after = 60, Vector2? near = null)
    {
        var pts = new List<(Vector2 P, float W)>(); int n = rec.Frames.Count; at = Math.Clamp(at, 0, n - 1);
        for (int i = Math.Max(0, at - before); i <= Math.Min(n - 1, at + after); i++)
            foreach (var e in rec.Frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked) pts.Add((e.A, 1)); else if (e.Kind == EvKind.Death) pts.Add((e.A, 6));
        var f = rec.Frames[at];
        if (pts.Count == 0)
        {
            // Nobody is hitting anybody yet, so look between the two units closest to each other.
            var mine = f.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); var foes = f.Units.Where(u => u.Team == 1).ToList(); if (mine.Count == 0) mine = f.Units.Where(u => u.Team == 0).ToList();
            if (mine.Count == 0 || foes.Count == 0) { var any = mine.Count > 0 ? mine : foes; return any.Count == 0 ? near ?? default : any.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / any.Count; }
            var (x, y, _) = mine.SelectMany(a => foes.Select(b => (a.Pos, b.Pos, D: Vector2.Distance(a.Pos, b.Pos)))).MinBy(p => p.D); var mid = (x + y) / 2; var d = mid - x; return x + (d.Length() > 7 ? d / d.Length() * 7 : d);
        }
        if (pts.Count > 160) { int k = pts.Count / 160 + 1; pts = pts.Where((p, i) => p.W > 1 || i % k == 0).ToList(); }
        Vector2 best = default; float bs = -1;
        foreach (var (p, _) in pts)
        {
            float s = 0; Vector2 m = default; foreach (var (q, w) in pts) if (Vector2.DistanceSquared(p, q) < 64) { s += w; m += q * w; }
            // Stay with the clash already being watched unless another is clearly bigger.
            m /= s; if (near is { } was && Vector2.Distance(was, m) < 9) s *= 1.6f; if (s > bs) { bs = s; best = m; }
        }
        return best;
    }
}
