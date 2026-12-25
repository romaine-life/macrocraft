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
    /// <summary>What to try next. The result card says it, and the next try repeats it beside the fight.</summary>
    public string? Advice;

    sealed class Track
    {
        public int Tag; public UnitKind Kind; public int LastHit = -999, LastFire = -999, StillSince, Born; public bool Shot; public float Walked;
        public int Engaged, Fighting, Backing, Moving, Waiting, Shots, Planted, Intervals, Jammed, HookedAt = -999; public UnitFrame Last; public bool Dead;
    }
    sealed class Tally
    {
        public float Taken, Still, Walking, Shell, Blast, Chased, Reached, Dealt; public int Hits, Blocked, Decoys, Shots, Run, BestRun, ReachedAt = -1, Hooked, HookedDead, Thrown, Caught, Turned; public readonly Dictionary<string, int> Used = new(); public readonly HashSet<UnitKind> Chasers = new(), Reachers = new();
        /// <summary>Several squads as one. Standing still only counts for as long as all of them did.</summary>
        public static Tally Sum(IEnumerable<Tally> all)
        {
            var s = new Tally { BestRun = int.MaxValue };
            foreach (var a in all)
            {
                s.Taken += a.Taken; s.Still += a.Still; s.Walking += a.Walking; s.Shell += a.Shell; s.Blast += a.Blast; s.Chased += a.Chased; s.Reached += a.Reached; s.Dealt += a.Dealt; s.Hits += a.Hits; s.Blocked += a.Blocked; s.Decoys += a.Decoys; s.Shots += a.Shots; s.Hooked += a.Hooked; s.HookedDead += a.HookedDead; s.Thrown += a.Thrown; s.Caught += a.Caught; s.Turned += a.Turned;
                s.BestRun = Math.Min(s.BestRun, a.BestRun); if (a.ReachedAt >= 0) s.ReachedAt = s.ReachedAt < 0 ? a.ReachedAt : Math.Min(s.ReachedAt, a.ReachedAt); s.Chasers.UnionWith(a.Chasers); s.Reachers.UnionWith(a.Reachers);
            }
            return s;
        }
    }
    /// <summary>What the whole fight saw, for all squads alike.</summary>
    sealed class Field { public int Shells, ShellsHit, ShellMost, BlastMost, LastHit = -1; public bool Dodged; public readonly Dictionary<int, UnitFrame> Foes = new(); public readonly Dictionary<int, int> Born = new(); }

    public static Story Of(Recording rec, Tuning t, int winner, int protect = 0)
    {
        var s = new Story { Won = winner == 0 }; var frames = rec.Frames; if (frames.Count < 2) return s;
        var mine = new Dictionary<int, Track>(); var tally = new Dictionary<int, Tally>(); var field = new Field(); var foes = field.Foes;
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i]; int now = f.Tick;
            foreach (var u in f.Units)
            {
                if (u.Team == 1) { foes[u.Id] = u; field.Dodged |= Doing(u) == Act.Sidestep; field.Born.TryAdd(u.Id, i); continue; }
                if (!u.Kind.IsSoldier()) continue;
                if (!mine.TryGetValue(u.Id, out var m)) { m = mine[u.Id] = new() { Tag = u.Tag, Kind = u.Kind, Born = now, StillSince = now, Last = u }; if (!tally.ContainsKey(u.Tag)) tally[u.Tag] = new(); }
                float step = Vector2.Distance(u.Pos, m.Last.Pos); m.Walked += step; if (u.Vel.LengthSquared() > .3f) m.StillSince = now + 1;
                m.Last = u;
            }
            foreach (var e in f.Events)
            {
                if (e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired)
                {
                    if (e.Kind == EvKind.ShellFired && foes.ContainsKey(e.Unit)) field.Shells++;
                    if (!mine.TryGetValue(e.Unit, out var m)) continue;
                    if (m.Shot) { m.Intervals++; if (m.Walked < t.RecoilClearDistance) m.Planted++; }
                    m.Shot = true; m.Walked = 0; m.Shots++; m.LastFire = now; tally[m.Tag].Shots++;
                }
                else if (e.Kind is EvKind.ShellLanded or EvKind.Blast && foes.ContainsKey(e.Unit))
                {
                    int caught = f.Events.Count(h => h.Kind == EvKind.Hit && h.Other == e.Unit && mine.ContainsKey(h.Unit)); if (e.Kind == EvKind.Blast) { field.BlastMost = Math.Max(field.BlastMost, caught); continue; }
                    if (caught > 0) field.ShellsHit++; field.ShellMost = Math.Max(field.ShellMost, caught);
                }
                else if (e.Kind == EvKind.HookThrown) { if (mine.TryGetValue(e.Unit, out var by)) tally[by.Tag].Thrown++; }
                else if (e.Kind == EvKind.Hooked && mine.TryGetValue(e.Other, out var with)) tally[with.Tag].Caught++;
                else if (e.Kind == EvKind.Hooked && mine.TryGetValue(e.Unit, out var pulled)) { pulled.HookedAt = now; tally[pulled.Tag].Hooked++; }
                else if (e.Kind is EvKind.Hit or EvKind.Blocked)
                {
                    field.LastHit = i;
                    if (mine.TryGetValue(e.Unit, out var v))
                    {
                        var a = tally[v.Tag]; a.Taken += e.Value; v.LastHit = now; bool moving = v.Last.Vel.LengthSquared() > .3f;
                        if (Idle(v, now)) a.Still += e.Value; else if (moving && v.Last.Order == OrderKind.Move && Doing(v.Last) == null) a.Walking += e.Value;
                        if (foes.TryGetValue(e.Other, out var by))
                        {
                            var st = t[by.Kind]; if (st.ShellSpeed > 0) a.Shell += e.Value; else if (by.Kind == UnitKind.Keg) { a.Blast += e.Value; continue; }
                            if (st.ChaseBonus > 0 && e.Value > st.Damage * 1.5f) { a.Chased += e.Value; a.Chasers.Add(by.Kind); }
                            if (st.Range < 2 && t[v.Kind].Range >= 2) { a.Reached += e.Value; a.Reachers.Add(by.Kind); if (a.ReachedAt < 0) a.ReachedAt = i; }
                        }
                    }
                    else if (mine.TryGetValue(e.Other, out var by) && foes.TryGetValue(e.Unit, out var hit)) { var a = tally[by.Tag]; a.Dealt += e.Value; if (e.Kind == EvKind.Blocked && by.Kind == UnitKind.Harpooner && e.Value <= 0) { a.Turned++; continue; } a.Hits++; if (e.Kind == EvKind.Blocked) a.Blocked++; if (hit.Kind == UnitKind.Decoy) a.Decoys++; }
                }
                else if (e.Kind == EvKind.Death) { if (mine.TryGetValue(e.Unit, out var m)) { m.Dead = true; s.Lost++; if (now - m.HookedAt < 4 * World.Rate) tally[m.Tag].HookedDead++; } else if (foes.ContainsKey(e.Unit)) s.Killed++; }
            }
            // What everyone with an enemy around is doing right now.
            foreach (var g in tally.Values) g.Run = -Math.Abs(g.Run);
            var still = new Dictionary<int, (int Idle, int All, bool Hit)>();
            foreach (var u in f.Units)
            {
                if (u.Team != 0 || !mine.TryGetValue(u.Id, out var m)) continue; var st = t[u.Kind]; bool idle = Idle(m, now); var c = still.GetValueOrDefault(m.Tag); still[m.Tag] = (c.Idle + (idle ? 1 : 0), c.All + 1, c.Hit || now - m.LastHit < World.Rate);
                if (u.Package != null) { var used = tally[m.Tag].Used; used[u.Package.Name] = used.GetValueOrDefault(u.Package.Name) + 1; }
                float near = st.Range + 3; bool close = now - m.LastHit < World.Rate; if (!close) foreach (var e in f.Units) if (e.Team == 1 && Vector2.Distance(e.Pos, u.Pos) - e.Radius - u.Radius < near) { close = true; break; }
                if (!close) continue; m.Engaged++; if (u.Jammed && u.Package != null) m.Jammed++;
                if (Doing(u) == Act.BackAway) m.Backing++; else if (u.Phase != Phase.Ready || (u.Vel.LengthSquared() < .3f && now - m.LastFire < st.Cooldown / Math.Max(.1f, st.PlantedReload) * World.Rate * 1.2f)) m.Fighting++; else if (u.Vel.LengthSquared() >= .3f) m.Moving++; else m.Waiting++;
            }
            foreach (var (tag, c) in still) { var g = tally[tag]; if (c.Hit && c.Idle * 2 >= c.All) { g.Run = Math.Abs(g.Run) + 1; g.BestRun = Math.Max(g.BestRun, g.Run); } else g.Run = 0; }
        }

        bool one = tally.Count(x => x.Key > 0) + (tally.ContainsKey(0) ? 1 : 0) == 1;
        foreach (var (tag, a) in tally.OrderBy(x => x.Key == 0 ? 99 : x.Key))
        {
            var us = mine.Values.Where(m => m.Tag == tag).ToList();
            s.Squads.Add(Sum(us, a, tag, one ? "Your squad" : tag == 0 ? "New units" : "Squad " + tag, a.Used.Count == 0 ? "" : a.Used.MaxBy(x => x.Value).Key));
        }
        s.TurnedAt = rec.TurningPoint(s.Won ? 1 : 0); s.Tell(tally, mine, frames, t, field, protect); return s;

        bool Idle(Track m, int now) => now - m.StillSince >= World.Rate && now - Math.Max(m.LastFire, m.Born) >= World.Rate * 1.5f + t[m.Kind].Cooldown * World.Rate && m.Last.Phase == Phase.Ready;
    }

    static SquadStory Sum(List<Track> us, Tally a, int tag, string name, string package)
    {
        float all = Math.Max(1, us.Sum(m => m.Engaged));
        return new() { Tag = tag, Size = us.Count, Left = us.Count(m => !m.Dead), Shots = a.Shots, Kind = us.GroupBy(m => m.Kind).MaxBy(g => g.Count())!.Key, Name = name, Package = package, Dealt = a.Dealt, Taken = a.Taken, Engaged = us.Sum(m => m.Engaged) * World.Dt, Fighting = us.Sum(m => m.Fighting) / all, Moving = us.Sum(m => m.Moving) / all, Backing = us.Sum(m => m.Backing) / all, Waiting = us.Sum(m => m.Waiting) / all };
    }
    static Act? Doing(in UnitFrame u) => u.Package is { } p && u.Rule >= 0 && u.Rule < p[u.Part].Count ? p[u.Part][u.Rule].Do : null;
    static string Pct(float x) => $"{MathF.Round(x * 20) * 5:0}%";
    static string Many(UnitKind k) => RuleText.TypeNames(k);
    static string Clock(int frame) => $"{frame / World.Rate / 60}:{frame / World.Rate % 60:00}";
    static string Secs(float s) => s < 1.95f ? $"{s:0.0} seconds" : MathF.Round(s) == 1 ? "1 second" : $"{s:0} seconds";

    void Tell(Dictionary<int, Tally> tally, Dictionary<int, Track> mine, List<Frame> frames, Tuning t, Field field, int protect)
    {
        // Each finding is weighed by the share of all the damage taken, or of our own fighting, that it accounts for.
        var found = new List<(float Weight, string Kind, string Text)>(); float taken = Math.Max(1, tally.Values.Sum(a => a.Taken));
        if (!Won)
        {
            var each = Squads.Select(q => Check(q, tally[q.Tag], mine.Values.Where(m => m.Tag == q.Tag).ToList(), false).ToList()).ToList(); List<(float Weight, string Kind, string Text)>? both = null;
            foreach (string kind in each.SelectMany(x => x).Select(f => f.Kind).Distinct().ToList())
            {
                // The same thing happening to every squad is one finding, not one squad's fault.
                if (Squads.Count > 1 && each.All(x => x.Any(f => f.Kind == kind)))
                {
                    if (both == null) { var a = Tally.Sum(tally.Values); string pkg = Squads.Select(q => q.Package).Distinct().Count() == 1 ? Squads[0].Package : ""; both = Check(Sum(mine.Values.ToList(), a, -1, Squads.Count == 2 ? "Both squads" : $"All {Squads.Count} squads", pkg), a, mine.Values.ToList(), true).ToList(); }
                    if (both.FirstOrDefault(f => f.Kind == kind) is { Text: not null } f) { found.Add(f); continue; }
                }
                found.AddRange(each.SelectMany(x => x).Where(f => f.Kind == kind));
            }
        }
        else foreach (var q in Squads)
        {
            var a = tally[q.Tag]; float all = Math.Max(1, tally.Values.Sum(x => x.Dealt)); int lost = q.Size - q.Left;
            if (a.Dealt / all > .55f && Squads.Count > 1) found.Add((a.Dealt / all, "best", $"{q.Name} did {Pct(a.Dealt / all)} of the damage{(q.Package == "" ? "" : " with " + q.Package)} and lost {(lost == 0 ? "nobody" : $"{lost} of {q.Size}")}."));
            if (a.Thrown >= 3 && a.Caught >= .6f * a.Thrown) found.Add((.55f, "hooks", $"{q.Name} threw {a.Thrown} hooks, and {(a.Caught == a.Thrown ? "every one" : a.Caught.ToString())} of them caught somebody."));
            if (q.Backing > .25f && a.Dealt > a.Taken * 1.3f) found.Add((.5f, "back", $"{(q.Package == "" ? q.Name : q.Package)} kept its distance: {a.Dealt:0} damage dealt for {a.Taken:0} taken."));
        }
        if (Won && field.Shells >= 4 && field.ShellsHit < field.Shells * .55f) found.Add((.6f, "shell", $"Only {field.ShellsHit} of the {field.Shells} shells they fired hit anybody."));

        var end = frames[^1]; bool late = false;
        if (!Won && protect != 0 && end.Units.All(u => u.Id != protect)) Lines.Add("Your depot was destroyed.");
        else if (!Won && end.Units.Any(u => u.Team == 0 && u.Kind.IsSoldier()) && end.Units.Count(u => u.Team == 1) is var left and > 0)
        {
            late = true; string foes = $"{left} {(left == 1 ? "enemy" : "enemies")} still standing";
            if (field.LastHit < 0) { Lines.Add($"Time ran out with {foes}. The two sides never met."); return; }
            Lines.Add($"Time ran out with {foes}."); if (frames.Count - field.LastHit > 20 * World.Rate) found.Add((.5f, "quiet", $"Nobody was hit after {Clock(field.LastHit)}."));
        }
        foreach (var (w, _, text) in found.Where(x => x.Weight >= .22f).OrderByDescending(x => x.Weight).DistinctBy(x => x.Kind).Take(2 - Math.Min(1, Lines.Count)).ToList()) Lines.Add(text);
        if (Lines.Count < 2) { if (Won) { if (Lines.Count == 0) Lines.Add(Lost == 0 ? $"You took down all {Killed} without losing anybody." : $"You lost {Lost} and took down {Killed}."); } else if (!late) Lines.Add(Turn(frames)); }

        // Everything that can be said about one squad, or about all of them when it is true of each.
        IEnumerable<(float Weight, string Kind, string Text)> Check(SquadStory q, Tally a, List<Track> us, bool many)
        {
            float part = a.Taken / taken; string who = q.Name, low = Lower(who), it = many ? "they" : "it", its = many ? "their" : "its", them = many ? "them" : "it"; var st = t[q.Kind];
            if (a.BestRun >= 1.5f * World.Rate && a.Still > .2f * a.Taken) yield return (a.Still / taken + .1f, "still", $"{who} stood still for {Secs(a.BestRun * World.Dt)} while being hit, without firing back.");
            if (a.Walking > .3f * a.Taken) yield return (a.Walking / taken, "walk", $"{who} took {Pct(a.Walking / a.Taken)} of {its} damage while walking where you sent {them}, not fighting.");
            if (a.Chased > .3f * a.Taken) yield return (a.Chased / taken + .05f, "chase", $"{who} {(many ? "were" : "was")} run down: {Pct(a.Chased / a.Taken)} of the damage came from {string.Join(" and ", a.Chasers.Select(Many))} hitting units that were moving away.");
            if (a.Shell > .4f * a.Taken && field.Shells >= 3) yield return (a.Shell / taken, "shell", $"Shells did {Pct(a.Shell / a.Taken)} of the damage to {low}. {field.ShellsHit} of the {field.Shells} fired hit somebody{(field.ShellMost > 2 ? $", up to {field.ShellMost} at once" : "")}.");
            if (a.Blast > .35f * a.Taken) yield return (a.Blast / taken, "blast", $"Kegs did {Pct(a.Blast / a.Taken)} of the damage to {low}.{(field.BlastMost > 1 ? $" The worst blast caught {field.BlastMost} at once." : "")}");
            if (a.HookedDead >= 2 && a.HookedDead > .3f * Lost) yield return (a.HookedDead / (float)Lost, "hook", $"Hooks pulled {a.Hooked} of {low} away, and {a.HookedDead} of them died within 4 seconds.");
            if (a.Thrown >= 4 && a.Caught < .4f * a.Thrown) yield return (us.Count / (float)Math.Max(1, mine.Count) * (.9f - a.Caught / (float)a.Thrown), "hooks", $"{who} threw {a.Thrown} hooks and caught {(a.Caught == 0 ? "nobody" : a.Caught == 1 ? "one enemy" : $"{a.Caught} enemies")}. {(a.Turned * 2 >= a.Thrown - a.Caught ? $"Shields turned {(a.Turned == a.Thrown ? "every one" : a.Turned.ToString())} of them aside." : field.Dodged ? "They step out of a hook's way, but not inside a jammer's field." : "A hook takes up to a second to arrive, so throw ahead of anyone who is walking.")}");
            int near = us.Sum(m => m.Engaged), jam = us.Sum(m => m.Jammed); if (near > 60 && jam > .3f * near) yield return (part * (jam / (float)near + .2f), "jam", $"{who} spent {Pct(jam / (float)near)} of the fight inside a jammer's field, where packages don't run.{(frames[^1].Units.Any(u => u.Team == 1 && u.Kind == UnitKind.Jammer) ? " The jammer was still standing at the end, and it falls to a few shots." : "")}");
            float could = us.Sum(m => m.Engaged * World.Dt / (t[m.Kind].Cooldown + t[m.Kind].Windup)), used = could <= 0 ? 1 : a.Shots / could; string pkg = q.Package == "" ? who : many || Squads.Count == 1 ? q.Package : $"{q.Package} ({low})"; if (q.Package != "") it = "it";
            if (q.Engaged > 4 && q.Backing > .5f && used < .5f) yield return (part * (q.Backing + .15f), "back", a.Shots == 0 ? $"{pkg} never got to shoot: {it} backed off {Pct(q.Backing)} of the time." : $"{pkg} spent {Pct(q.Backing)} of the fight backing off, and fired {Pct(used)} of the shots {it} had time for.");
            if (a.Hits >= 8 && a.Blocked > .4f * a.Hits) yield return (part * a.Blocked / a.Hits * .9f, "shield", $"{Pct(a.Blocked / (float)a.Hits)} of {Owned(low)} hits landed on the front of a shield, which stops most of the damage.");
            if (a.Hits >= 8 && a.Decoys > .25f * a.Hits) yield return (part * (a.Decoys / (float)a.Hits + .2f), "decoy", $"{who} put {Pct(a.Decoys / (float)a.Hits)} of {its} hits into decoys.");
            // Stepping between shots is poor advice against anything that runs people down.
            int gaps = us.Sum(m => m.Intervals), planted = us.Sum(m => m.Planted); bool hunted = field.Foes.Values.Count(f => t[f.Kind].ChaseBonus > 0) * 4 >= field.Foes.Count;
            if (st.PlantedReload < .9f && gaps >= 10 && planted > .55f * gaps && !hunted) yield return (part * planted / gaps * .6f, "planted", $"{who} stood still for {Pct(planted / (float)gaps)} of {its} reloads. A {RuleText.TypeNoun(q.Kind)} that steps after each shot reloads {(1 / st.PlantedReload).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} times as fast.");
            if (a.Reached > .6f * a.Taken && a.ReachedAt >= 0)
            {
                int there = frames[a.ReachedAt].Units.Count(u => u.Team == 1 && a.Reachers.Contains(u.Kind)), ever = field.Foes.Values.Count(u => a.Reachers.Contains(u.Kind) && field.Born[u.Id] <= a.ReachedAt); float share = a.Reached / a.Taken; string kinds = Capital(string.Join(" and ", a.Reachers.Select(Many)));
                // First contact only says something if most of them were in it. Against waves it is just the first wave.
                bool main = ever >= .6f * field.Foes.Values.Count(u => a.Reachers.Contains(u.Kind)); string alive = there < ever ? $"{there} of {ever}" : ever == 2 ? "both" : $"all {ever}";
                yield return (a.Reached / taken * .55f, "reached", $"{kinds} {(!main ? $"got close enough to do {Pct(share)} of the damage to {low}" : $"reached {low} at {Clock(a.ReachedAt)}{(ever > 1 ? $" with {alive} still alive" : "")}{(share < .95f ? $", and did {Pct(share)} of the damage" : "")}")}. {Backs(q, frames, many)}");
            }
            if (a.Shots == 0 && a.Dealt == 0 && !many && Squads.Count > 1 && Squads.Any(x => x.Shots > 0) && q.Kind != UnitKind.Decoy && t[q.Kind].Damage > 0) yield return (.65f, "unused", $"{who} never attacked anything.");
        }
    }
    static string Owned(string name) => name.EndsWith('s') ? name + "'" : name + "'s";
    static string Lower(string name) => name.StartsWith("Your") || name.StartsWith("New") ? char.ToLowerInvariant(name[0]) + name[1..] : name.ToLowerInvariant();

    static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>When this squad gives ground, read from the package it used most.</summary>
    static string Backs(SquadStory q, List<Frame> frames, bool many)
    {
        if (q.Backing + q.Moving < .15f) return $"{q.Name} hardly moved.";
        Package? p = null; if (q.Package != "") foreach (var f in frames) { foreach (var u in f.Units) if (u.Team == 0 && (many || u.Tag == q.Tag) && u.Package?.Name == q.Package) { p = u.Package; break; } if (p != null) break; }
        if (p == null) return $"{(many ? "They" : "It")} spent {Pct(q.Fighting)} of the fight shooting and {Pct(q.Moving)} moving.";
        var back = p.Attack.Concat(p.LeftAlone).Where(r => r.On && r.Do == Act.BackAway).ToList(); return back.Count == 0 ? $"{p.Name} never backs away." : $"{p.Name} lets them come within {back.Max(r => r.Value).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} before backing off.";
    }

    /// <summary>
    /// The slide from the turning point on, in the same measure the turning point is found by: how much of its army each
    /// side lost. When the end came too quickly for a slide, how things stood just before it.
    /// </summary>
    string Turn(List<Frame> frames)
    {
        float top0 = 1, top1 = 1, us = 0, them = 0; foreach (var f in frames) { top0 = MathF.Max(top0, f.Strength0); top1 = MathF.Max(top1, f.Strength1); }
        int a = TurnedAt, b = a;
        while (b < frames.Count - 1 && b - a < 12 * World.Rate && (b - a < 3 * World.Rate || us - them < .2f)) { b++; us += MathF.Max(0, frames[b - 1].Strength0 - frames[b].Strength0) / top0; them += MathF.Max(0, frames[b - 1].Strength1 - frames[b].Strength1) / top1; }
        int we = frames[a].Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()), they = frames[a].Units.Count(u => u.Team == 1 && u.Kind.IsSoldier());
        if (b - a < 3 * World.Rate || us - them < .1f) return (frames[a].Strength0 >= .8f * frames[a].Strength1 ? $"You were still in it at {Clock(a)}, with" : $"At {Clock(a)} it was") + $" {we} of yours against {they} of theirs.";
        return $"It turned at {Clock(a)}. In the next {MathF.Round((b - a) * World.Dt):0} seconds you lost {Pct(us)} of your army and they lost {(them < .025f ? "none" : Pct(them))} of theirs.";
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
