using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What one squad did with its fight. Shares are of the time its units had an enemy close enough to matter.</summary>
public sealed class SquadStory
{
    public int Tag, Size, Left, Shots, Thrown, Caught; public UnitKind Kind; public string Name = "";
    /// <summary>What it ran for most of its fight, or nothing if that was no package. What it carried on the way there doesn't count.</summary>
    public string Package = "";
    public float Dealt, Taken, Fighting, Moving, Backing, Waiting, Engaged;
    /// <summary>It carried the same package from start to finish.</summary>
    public bool OnePackage;
    /// <summary>"Kite, then Press at 0:15", and shorter ways to say it for where there is less room. See <see cref="PackageRuns"/>.</summary>
    public string[] Ran = []; /// <summary>The first of them by name, empty for none.</summary>
    public string Began = "";
}

/// <summary>
/// The story of a fight, read from its recording: how each squad did, how it ended and when it turned. It gives no reasons.
/// A reason has to be proven first, which takes playing the fight again: see <see cref="Inquest"/>.
/// </summary>
public sealed class Story
{
    public List<string> Lines = new(); public List<SquadStory> Squads = new(); public int TurnedAt, Lost, Killed; public bool Won;
    /// <summary>What decided the fight, once it has been proven. Null when nothing was.</summary>
    public Cause? Cause;
    /// <summary>After a loss, the line of a package that the proven cause comes down to. Null where no line was to blame. See <see cref="Inquest"/>.</summary>
    public FollowedLine? Line;
    /// <summary>What to try next. Only there when it answers a proven mistake.</summary>
    public string? Advice;
    /// <summary>When two mistakes together lost the fight and none is told as the reason: the one of them that the advice is about, tried like any cause.</summary>
    public Cause? Half;
    /// <summary>What to say at the moment it turned.</summary>
    public string AtTurn = "";
    /// <summary>How the fight ended, when that was not simply by everybody dying.</summary>
    internal string? Status;
    /// <summary>What became of the hooks that were thrown, when most of them caught nobody.</summary>
    internal string? Hooks;
    /// <summary>What to say about a fight that had long stopped when the time ran out.</summary>
    internal string? Quiet;
    /// <summary>Gunners who watch were put to rest. So the player knows the trick, and needs to hear what to do with it, not a push towards it.</summary>
    public bool Fooled;
    /// <summary>Whether half of them rest, or more. Fooling them with the last few men is too late to count.</summary>
    internal static bool Shut(int watch, int rest, int ours, int most) => watch > 0 && rest * 2 >= watch && ours * 2 >= most;

    sealed class Track
    {
        public int Tag; public UnitKind Kind; public int LastHit = -999, LastFire = -999; public int Engaged, Fighting, Backing, Moving, Waiting; public UnitFrame Last; public bool Dead;
    }
    sealed class Tally { public float Taken, Dealt; public int Shots; public readonly Dictionary<string, int> Used = new(), /* with an enemy around, and nothing for no package */ Fought = new(); /* it hit somebody or was hit while carrying nothing */ public bool Bare; public int Thrown, Caught, Turned; }

    public static Story Of(Recording rec, Tuning t, int winner, int protect = 0)
    {
        var s = new Story { Won = winner == 0 }; var frames = rec.Frames; if (frames.Count < 2) return s;
        var mine = new Dictionary<int, Track>(); var tally = new Dictionary<int, Tally>(); var foes = new HashSet<int>(); int shells = 0, shellsHit = 0, lastHit = -1, most = 0; bool dodged = false;
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i]; int now = f.Tick, ours = 0, watch = 0, rest = 0;
            foreach (var u in f.Units)
            {
                if (u.Team == 1) { foes.Add(u.Id); dodged |= Doing(u) == Act.Sidestep; if (u.Watches) { watch++; if (u.WornOut > 0) rest++; } continue; }
                if (!u.Kind.IsSoldier()) continue; ours++;
                if (!mine.TryGetValue(u.Id, out var m)) { m = mine[u.Id] = new() { Tag = u.Tag, Kind = u.Kind }; if (!tally.ContainsKey(u.Tag)) tally[u.Tag] = new(); }
                m.Last = u;
            }
            most = Math.Max(most, ours); s.Fooled |= Shut(watch, rest, ours, most);
            foreach (var e in f.Events)
            {
                if (e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired) { if (e.Kind == EvKind.ShellFired && foes.Contains(e.Unit)) shells++; if (mine.TryGetValue(e.Unit, out var m)) { m.LastFire = now; tally[m.Tag].Shots++; } }
                else if (e.Kind == EvKind.ShellLanded && foes.Contains(e.Unit)) { if (f.Events.Any(h => h.Kind == EvKind.Hit && h.Other == e.Unit && mine.ContainsKey(h.Unit))) shellsHit++; }
                else if (e.Kind == EvKind.HookThrown) { if (mine.TryGetValue(e.Unit, out var by)) tally[by.Tag].Thrown++; }
                else if (e.Kind == EvKind.Hooked) { if (mine.TryGetValue(e.Other, out var by)) tally[by.Tag].Caught++; }
                else if (e.Kind is EvKind.Hit or EvKind.Blocked) { lastHit = i; if (mine.TryGetValue(e.Unit, out var v)) { tally[v.Tag].Taken += e.Value; tally[v.Tag].Bare |= v.Last.Package == null; v.LastHit = now; } else if (foes.Contains(e.Unit) && mine.TryGetValue(e.Other, out var by)) { tally[by.Tag].Dealt += e.Value; tally[by.Tag].Bare |= by.Last.Package == null;; if (e.Kind == EvKind.Blocked && by.Kind == UnitKind.Harpooner && e.Value <= 0) tally[by.Tag].Turned++; } }
                else if (e.Kind == EvKind.Death) { if (mine.TryGetValue(e.Unit, out var m)) { m.Dead = true; s.Lost++; } else if (foes.Contains(e.Unit)) s.Killed++; }
            }
            // What everyone with an enemy around is doing right now.
            foreach (var u in f.Units)
            {
                if (u.Team != 0 || !mine.TryGetValue(u.Id, out var m)) continue; var st = t[u.Kind]; if (u.Package != null) Count(tally[m.Tag].Used, u.Package.Name);
                float near = st.Range + 3; bool close = now - m.LastHit < World.Rate; if (!close) foreach (var e in f.Units) if (e.Team == 1 && Vector2.Distance(e.Pos, u.Pos) - e.Radius - u.Radius < near) { close = true; break; }
                if (!close) continue; m.Engaged++; Count(tally[m.Tag].Fought, u.Package?.Name ?? "");
                if (Doing(u) == Act.BackAway) m.Backing++; else if (u.Phase != Phase.Ready || (u.Vel.LengthSquared() < .3f && now - m.LastFire < st.Cooldown / Math.Max(.1f, st.PlantedReload) * World.Rate * 1.2f)) m.Fighting++; else if (u.Vel.LengthSquared() >= .3f) m.Moving++; else m.Waiting++;
            }
        }

        bool one = tally.Count(x => x.Key > 0) + (tally.ContainsKey(0) ? 1 : 0) == 1;
        foreach (var (tag, a) in tally.OrderBy(x => Place(rec, x.Key)))
        {
            var us = mine.Values.Where(m => m.Tag == tag).ToList(); float all = Math.Max(1, us.Sum(m => m.Engaged));
            s.Squads.Add(new() { Tag = tag, Size = us.Count, Left = us.Count(m => !m.Dead), Shots = a.Shots, Kind = us.GroupBy(m => m.Kind).MaxBy(g => g.Count())!.Key, Name = one ? "Your squad" : Called(rec, tag), Package = Most(a.Fought) ?? Most(a.Used) ?? "", OnePackage = a.Used.Count == 1 && !a.Bare, Dealt = a.Dealt, Taken = a.Taken, Thrown = a.Thrown, Caught = a.Caught, Engaged = us.Sum(m => m.Engaged) * World.Dt, Ran = PackageRuns.Words(rec, tag, out string began), Began = began, Fighting = us.Sum(m => m.Fighting) / all, Moving = us.Sum(m => m.Moving) / all, Backing = us.Sum(m => m.Backing) / all, Waiting = us.Sum(m => m.Waiting) / all });
        }
        static void Count(Dictionary<string, int> all, string what) => all[what] = all.GetValueOrDefault(what) + 1; static string? Most(Dictionary<string, int> all) => all.Count == 0 ? null : all.MaxBy(x => x.Value).Key;
        s.TurnedAt = rec.TurningPoint(s.Won ? 1 : 0);
        // Hooks that caught hardly anybody, where the squad that threw them was a good part of the army.
        if (!s.Won) foreach (var q in s.Squads) if (q.Thrown >= 4 && q.Caught < .4f * q.Thrown && q.Size / (float)Math.Max(1, mine.Count) * (.9f - q.Caught / (float)q.Thrown) >= .22f)
        {
            int turned = tally[q.Tag].Turned; s.Hooks = $"{q.Name} threw {q.Thrown} hooks and caught {(q.Caught == 0 ? "nobody" : q.Caught == 1 ? "one enemy" : $"{q.Caught} enemies")}. {(turned * 2 >= q.Thrown - q.Caught ? $"Shields turned {(turned == q.Thrown ? "every one" : turned.ToString())} of them aside." : dodged ? "They step out of a hook's way, but not inside a jammer's field." : "A hook takes up to a second to arrive, so throw ahead of anyone who is walking.")}"; break;
        }
        // Or hooks that nobody threw, though they were near enough to somebody for a while.
        if (!s.Won) foreach (var q in s.Squads) if (q is { Thrown: 0, Kind: UnitKind.Harpooner } && q.Engaged >= 2 * q.Size && q.Size >= .22f * mine.Count) { s.Hooks ??= $"{q.Name} never threw a hook."; break; }
        if (s.Won) { s.TellWin(shells, shellsHit, s.Killed == foes.Count); s.AtTurn = s.Lines[0]; return s; }

        var end = frames[^1]; int left = end.Units.Count(u => u.Team == 1);
        if (protect != 0 && end.Units.All(u => u.Id != protect)) s.Status = "Your depot was destroyed.";
        else if (!end.Units.Any(u => u.Kind.IsSoldier() && !World.CannotWin(u.Kind))) s.Status = "The last of both sides fell at the same moment. That counts as a loss.";
        else if (end.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList() is { Count: > 0 } last && last.All(u => World.CannotWin(u.Kind)))
            s.Status = $"Only your {string.Join(" and ", last.GroupBy(u => u.Kind).Select(k => k.Count() == 1 ? RuleText.TypeNoun(k.Key) : RuleText.TypeNames(k.Key)))} {(last.Count == 1 ? "was left, and it" : "were left, and they")} can't win a fight.";
        else if (left > 0 && end.Units.Any(u => u.Team == 0 && u.Kind.IsSoldier())) s.Status = $"Time ran out with {left} {(left == 1 ? "enemy" : "enemies")} still standing.{(lastHit < 0 ? " The two sides never met." : "")}";
        if (s.Status != null) s.Lines.Add(s.Status); if (lastHit < 0) return s;
        if (s.Status != null && end.Units.Any(u => u.Id == protect || protect == 0) && frames.Count - lastHit > 20 * World.Rate) s.Lines.Add(s.Quiet = $"Nobody was hit after {Clock(lastHit)}.");
        else if (s.Hooks != null) s.Lines.Add(s.Hooks);
        else s.Lines.Add($"It turned at {Clock(s.TurnedAt)}, with {Heads(frames[s.TurnedAt])}.");
        s.AtTurn = Heads(frames[s.TurnedAt]) + "."; return s;
    }
    internal static string Heads(Frame f) => $"{f.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier())} of yours left against {f.Units.Count(u => u.Team == 1 && u.Kind.IsSoldier())} of theirs";

    /// <summary>What went well, in one line. This only counts. What won the fight has to be proven, and <see cref="WonBy"/> does that.</summary>
    /// <param name="everyone">None of theirs who were ever there is left.</param>
    void TellWin(int shells, int shellsHit, bool everyone)
    {
        var found = new List<(float Weight, string Text)>(); float all = Math.Max(1, Squads.Sum(q => q.Dealt));
        foreach (var q in Squads)
        {
            int lost = q.Size - q.Left; string pkg = q.OnePackage ? q.Package : "";
            if (q.Dealt / all > .55f && Squads.Count > 1) found.Add((q.Dealt / all, $"{q.Name} did {Pct(q.Dealt / all)} of the damage{(pkg == "" ? "" : " with " + pkg)} and lost {(lost == 0 ? "nobody" : $"{lost} of {q.Size}")}."));
            if (q.Thrown >= 3 && q.Caught >= .6f * q.Thrown) found.Add((.55f, $"{q.Name} threw {q.Thrown} hooks, and {(q.Caught == q.Thrown ? "every one" : q.Caught.ToString())} of them caught somebody."));
            if (q.Backing > .25f && q.Dealt > q.Taken * 1.3f) found.Add((.5f, $"{(pkg == "" ? q.Name : Squads.Count == 1 ? pkg : $"{Owned(q.Name)} {pkg}")} kept its distance: {q.Dealt:0} damage dealt for {q.Taken:0} taken."));
        }
        if (shells >= 4 && shellsHit < shells * .55f) found.Add((.6f, $"{(shellsHit == 0 ? "None" : $"Only {shellsHit}")} of the {shells} shells they fired hit anybody."));
        Lines.AddRange(found.OrderByDescending(x => x.Weight).Take(1).Select(x => x.Text)); if (Lines.Count > 0) return;
        // A fight can be won by the clock, with some of them, or all, still standing.
        Lines.Add(Lost > 0 ? $"You lost {Lost} and took down {(Killed == 0 ? "nobody" : Killed)}." : Killed == 0 ? "Nobody fell on either side." : $"You took down {(everyone ? "all " : "")}{Killed} without losing anybody.");
    }

    static Act? Doing(in UnitFrame u) => u.Package is { } p && u.Rule >= 0 && u.Rule < p[u.Part].Count ? p[u.Part][u.Rule].Do : null;
    /// <summary>To the nearest five, but never 0% or 100% unless it is exactly that.</summary>
    internal static string Pct(float x) => x <= 0 ? "0%" : x >= .9999f ? "100%" : $"{Math.Clamp(MathF.Round(x * 20) * 5, 5, 95):0}%";
    internal static string Clock(int frame) => $"{frame / World.Rate / 60}:{frame / World.Rate % 60:00}";
    internal static string Secs(float s) => s < 1.95f ? $"{s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} seconds" : $"{s:0} seconds";
    /// <summary>Its place in a list of squads: by the number on the player's key, then the ones that are on no key, and new units last.</summary>
    public static int Place(Recording rec, int tag) => tag == 0 ? 99 : rec.Names?.GetValueOrDefault(tag) is not { } name ? tag : name.StartsWith("Squad ") ? (int.Parse(name[6..]) + 9) % 10 + 1 /* key 0 comes after 9 */ : 50 + tag;
    /// <summary>Soldiers carry the number of the barracks that trained them. On the player's keys that number is the barracks, so nobody calls them "squad 4".</summary>
    public static string Called(Recording rec, int tag) => rec.Names?.GetValueOrDefault(tag) is { } name ? name : tag == 0 ? "New units" : rec.Frames[0].Units.Any(u => u.Team == 0 && u.Tag == tag && u.Kind.IsBuilding()) ? "New squad" : "Squad " + tag;
    internal static string Owned(string name) => name.EndsWith('s') ? name + "'" : name + "'s";
    public static string Lower(string name) => name.StartsWith("Your") || name.StartsWith("New") ? char.ToLowerInvariant(name[0]) + name[1..] : name.ToLowerInvariant();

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
