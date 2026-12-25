using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// One line of a package that a squad was following when things went wrong. It is what happened and never advice: what to make of the line is up to the player.
/// </summary>
/// <param name="Package">The package as it was in that fight.</param>
/// <param name="Squad">The squad's number, or minus one for all of them.</param>
/// <param name="Who">"Your rifles were", or "Squad 2 was" where there is more than one.</param>
/// <param name="At">A frame in which they can be seen following it.</param>
public sealed record FollowedLine(Package Package, Part Part, int Rule, int Squad, string Who, int At)
{
    /// <summary>The line, word for word as it stands in the package.</summary>
    public string Words { get; } = RuleText.Describe(Package[Part], Rule);

    /// <summary>Where the line stands in the package as it is now: in its old place, or wherever it has moved to. A line that was changed since is still that line. Null if it is gone.</summary>
    public (Part Part, int Rule)? In(Package now)
    {
        static string Says(Rule r) => new Package { Attack = { r } }.ToJson(); var was = Package[Part][Rule]; string says = Says(was); var list = now[Part]; bool Same(int i) => i < list.Count && Says(list[i]) == says;
        if (Same(Rule)) return (Part, Rule); int at = Enumerable.Range(0, list.Count).FirstOrDefault(Same, -1); if (at >= 0) return (Part, at); bool Like(int i) => i < list.Count && list[i].Do == was.Do;
        return Like(Rule) ? (Part, Rule) : Enumerable.Range(0, list.Count).FirstOrDefault(Like, -1) is var i and >= 0 ? (Part, i) : null;
    }
}

// From a proven cause to the line of the package behind it. It is read from the recording: whoever was hit, or went away, or hit the wrong ones, was following some line at that very moment.
// Only when most of it happened under one and the same line, and when that line can do such a thing at all, is it shown. A missing line, the player's own hands and a jammer leave nothing to show.
public sealed partial class Inquest
{
    /// <summary>How much of what went wrong has to have happened under one line.</summary>
    const float Mostly = .6f;
    /// <summary>The causes that made it to the last round of testing, with how much better the fight went without each, and whether that was proven.</summary>
    readonly List<(Suspect S, float Gain, bool Ok)> _tested = new();

    static bool GivesGround(Act a) => a is Act.BackAway or Act.BackToSquad or Act.BackToStart or Act.BackToSpot or Act.Dodge or Act.Sidestep or Act.Regroup or Act.Spread or Act.Continue;
    static bool Moves(Act a) => GivesGround(a) || a is Act.Chase or Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.Surround or Act.Flank or Act.GetInFront;
    static bool Stays(Act a) => a is Act.HoldStill or Act.BackToSpot or Act.BackToStart;

    /// <summary>Who followed what: every soldier who did what the cause is about has a voice, and those who followed no line of a package count against all of them.</summary>
    sealed class Voices
    {
        readonly Dictionary<(string Package, Part Part, int Rule), (float N, Package P, HashSet<int> Squads)> _for = new(); public float All { get; private set; }
        /// <param name="rule">The line, or minus one for none.</param> <param name="fits">Whether that sort of line can have done it.</param>
        public void Add(in UnitFrame u, Part part, int rule, Func<Act, bool> fits, float weight = 1)
        {
            All += weight; if (u.Package is not { } p || rule < 0 || rule >= p[part].Count || !fits(p[part][rule].Do)) return;
            var k = (p.Name, part, rule); var x = _for.TryGetValue(k, out var had) ? had : (0, p, new()); x.Squads.Add(u.Tag); _for[k] = (x.N + weight, x.P, x.Squads);
        }
        public (Package P, Part Part, int Rule, HashSet<int> Squads)? Most(float share, float least)
        {
            if (_for.Count == 0) return null; var (k, x) = _for.OrderByDescending(v => v.Value.N).ThenBy(v => v.Key).First(); return x.N >= least && x.N >= share * All ? (x.P, k.Part, k.Rule, x.Squads) : null;
        }
    }

    /// <summary>The line of a package that a proven cause comes down to, or null where no line was to blame or it can't be told which.</summary>
    FollowedLine? Followed(Facts f, Suspect s, int turned)
    {
        if (!Edits || s.Pack == null && s.Kind is not Fault.Horn && !s.Strayed) return null; var frames = _rec.Frames; var v = new Voices(); float share = Mostly, least = 3; int from = 0, to = _end, near = s.At ?? turned;
        bool Ours(in UnitFrame u) => u.Team == 0 && u.Kind.IsSoldier() && (s.Tag < 0 || u.Tag == s.Tag) && (s.Common || s.Pack == null || u.Package?.Name == s.Pack.Name); bool Band(int id) => s.Band < 0 || f.BandAt(id) == s.Band;
        // An Aim rule that no Do rule came after leaves the part open. Then it is the one that the order asks for.
        static Part Aiming(in UnitFrame u) => u.Rule >= 0 ? u.Part : u.Order == OrderKind.Idle && u.Package is { AloneLikeAttack: false } ? Part.LeftAlone : Part.Attack; static bool Aims(Act a) => new Rule(a).IsAim;

        switch (s.Kind)
        {
            // The rule itself was tried with another number, or without it. If several say the same, it is the one they followed most.
            case Fault.Close: case Fault.Far: case Fault.Chaser: case Fault.Rule:
                share = .5f; least = 10; for (int i = 0; i <= _end; i += 3) foreach (var u in frames[i].Units) if (Ours(u) && s.Lines.Contains((u.Part, u.Rule))) v.Add(u, u.Part, u.Rule, _ => true); break;

            // The hits that went into the wrong ones, by the line that chose the target.
            case Fault.Aim when s.Into is { } kind && !s.Common: Hits((u, foe, e) => foe.Kind == kind); break;
            case Fault.Shield: Hits((u, foe, e) => e.Kind == EvKind.Blocked); break;

            // Damage taken on the way back.
            case Fault.Chase:
                Hurt((u, by, e, _) => { var st = _t[by.Kind]; if (st.ChaseBonus > 0 && e.Value > st.Damage * (1 + st.SurroundBonus * Math.Max(0, u.Sides - 1)) * (1 + st.ChaseBonus / 2)) v.Add(u, u.Part, u.Rule, GivesGround, e.Value); }); break;

            // Shells that hit somebody who had just jumped.
            case Fault.Led:
                share = .5f; Hurt((u, by, e, i) =>
                {
                    if (_t[by.Kind].ShellSpeed <= 0) return; for (int j = i; j >= Math.Max(0, i - World.Rate); j--) if (Find(j, u.Id) is { Rule: >= 0, Package: { } p } was && was.Rule < p[was.Part].Count && p[was.Part][was.Rule].Do == Act.Dodge) { v.Add(was, was.Part, was.Rule, _ => true); return; }
                    v.Add(u, u.Part, -1, _ => false);
                }); break;

            // Standing there on purpose, while being hit or while reloading.
            case Fault.Still: { var hit = new Dictionary<int, int>(); for (int i = 0; i <= _end; i++) { foreach (var e in frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked) hit[e.Unit] = i; if (i % 3 == 0) foreach (var u in frames[i].Units) if (Ours(u) && u.Phase == Phase.Ready && u.Vel.LengthSquared() < .05f && hit.TryGetValue(u.Id, out int at) && i - at < World.Rate) v.Add(u, u.Part, u.Rule, Stays); } least = 10; break; }
            case Fault.Planted: least = 10; for (int i = 0; i <= _end; i += 3) foreach (var u in frames[i].Units) if (Ours(u) && u.Reload > 0 && u.Phase == Phase.Ready && u.Vel.LengthSquared() < .05f) v.Add(u, u.Part, u.Rule, Stays); break;

            // Gone from where they had to be: whatever they followed on the way out, unless they were sent. If they had got to the end of a leash that was too long, it is the leash.
            case Fault.Goal when s.Strayed:
            {
                var home = frames[0].Units.Where(u => u.Team == 0 && u.Tag == s.Tag && u.Kind.IsSoldier()).Select(u => u.Pos).ToList(); if (home.Count == 0) return null; var post = home.Aggregate(Vector2.Zero, (a, p) => a + p) / home.Count; to = near = Math.Min(f.FirstAway, _end); least = 10;
                if (TooLong(s.Tag, to) is { } leash) { v = leash; share = 0; break; }
                for (int i = 0; i <= to; i += 3) foreach (var u in frames[i].Units) if (Ours(u) && Vector2.Distance(u.Pos, post) is var d && d > 2 && u.Vel.LengthSquared() > .3f && Vector2.Dot(u.Vel, u.Pos - post) > 0) v.Add(u, u.Part, u.Order is OrderKind.Idle || u.Order == OrderKind.Attack && Vector2.Distance(u.OrderPoint, post) <= Leash ? u.Rule : -1, Moves);
                break;
            }

            // What his captain was waiting for.
            case Fault.Horn when s.At is { } at:
                from = Math.Max(0, at - (int)((_t.HornPatience + _t.GroundMemory) * World.Rate)); to = Math.Min(_end, at + World.Rate / 2);
                for (int i = from; i <= to; i++) if (Array.Find(frames[i].Units, u => u is { Team: 1, Captain: true } && Band(u.Id)) is { Id: > 0 } captain) foreach (var u in frames[i].Units)
                {
                    if (!Ours(u) || Vector2.Distance(u.Pos, captain.Pos) > _t.HornReach + 2) continue; bool back = u.Vel.LengthSquared() > .3f && Vector2.Dot(u.Vel, u.Pos - captain.Pos) > 0;
                    if (captain.Flag == Flag.Hound ? back : u.Vel.LengthSquared() < .05f) v.Add(u, u.Part, u.Rule, captain.Flag == Flag.Hound ? GivesGround : Stays);
                }
                least = 5; break;

            // The whole package did badly. A line of it is only shown if changing nothing but that line was a clear help too.
            case Fault.Package: return _tested.Where(x => x.S.Kind is Fault.Close or Fault.Far or Fault.Chaser or Fault.Rule or Fault.Aim or Fault.Led or Fault.Chase && !x.S.Common && ReferenceEquals(x.S.Pack, s.Pack) && (x.S.Tag == s.Tag || x.S.Tag < 0 || s.Tag < 0) && (x.S.Band == s.Band || x.S.Band < 0 || s.Band < 0) && x.Ok).OrderByDescending(x => x.Gain).Select(x => Followed(f, x.S, turned)).FirstOrDefault(x => x != null && WorthChanging(x));
            default: return null;
        }
        if (v.Most(share, least) is not { } got) return null; var (pack, part, rule, squads) = got; if (!pack[part][rule].On) return null; bool aim = pack[part][rule].IsAim;

        // The moment where most of them can be seen at it, as close as can be to the one the card tells of.
        int best = -1, most = 0; for (int i = from; i <= to; i++)
        {
            int n = 0; foreach (var u in frames[i].Units) if (u.Team == 0 && squads.Contains(u.Tag) && u.Package?.Name == pack.Name && (aim ? Aiming(u) == part && u.Aim == rule : u.Part == part && u.Rule == rule)) n++;
            if (n > most || n == most && n > 0 && Math.Abs(i - near) < Math.Abs(best - near)) (best, most) = (i, n);
        }
        if (best < 0) return null; int tag = squads.Count == 1 ? squads.First() : -1; return new(pack, part, rule, tag, Whose(f, tag, squads), best);

        void Hits(Func<UnitFrame, UnitFrame, Ev, bool> which) { for (int i = 0; i <= _end; i++) foreach (var e in frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked && Band(e.Unit) && Find(i, e.Unit) is { Team: 1 } foe && Find(i, e.Other) is { Id: > 0 } u && Ours(u) && which(u, foe, e)) v.Add(u, Aiming(u), u.Aim, Aims); }
        void Hurt(Action<UnitFrame, UnitFrame, Ev, int> look) { for (int i = 0; i <= _end; i++) foreach (var e in frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked && Band(e.Other) && Find(i, e.Unit) is { Id: > 0 } u && Ours(u) && Find(i, e.Other) is { Team: 1 } by) look(u, by, e, i); }
        // Whoever died is gone from the frame that tells of it, so look in the one before as well.
        UnitFrame Find(int i, int id) { for (int k = i; k >= 0 && k >= i - 1; k--) foreach (var u in frames[k].Units) if (u.Id == id) return u; return new() { Team = -1 }; }
    }

    /// <summary>
    /// The rule that calls a squad back once it has strayed, for a squad that had left its gate: whoever was seen following it had got to the end of it. It was too long only if the same orders go clearly
    /// better with nothing changed but its number, also when everybody starts a small step from where they stood.
    /// </summary>
    Voices? TooLong(int tag, int to)
    {
        static bool Leashes(Rule r) => r.On && r.When.Exists(c => c.Kind == Cond.FarFromSpot && c.Value > Leash); var v = new Voices();
        for (int i = 0; i <= to; i += 3) foreach (var u in _rec.Frames[i].Units) if (u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier() && u.Package is { } p && u.Rule >= 0 && u.Rule < p[u.Part].Count && Leashes(p[u.Part][u.Rule])) v.Add(u, u.Part, u.Rule, _ => true);
        if (v.Most(0, 10) is not { } got || Shorter(got.P) is null) return null; string name = got.P.Name; var tied = new Change(tag, -1, p => p?.Name == name ? Shorter(p) ?? p : p); var gain = new float[Copies + 1];
        SideWork.For(gain.Length, c => gain[c] = Play(c, tied).Score - Play(c, null).Score, _stop); return gain.Average() >= Clear && gain.Count(g => g > .03f) >= gain.Length * 3 / 4 ? v : null;
    }

    /// <summary>
    /// Whether the same orders go clearly better once nothing but this line is changed. The causes are tested on one squad or against one kind of enemy, but a line that is changed is changed for everybody who has the package,
    /// so it is tried here the way the player would do it: another number, another target, or without it.
    /// </summary>
    bool WorthChanging(FollowedLine l)
    {
        var foes = _s.Squads.Where(q => q.Team == 1 && !q.Kind.IsBuilding()).Select(q => q.Kind).Distinct(); var line = l.Package[l.Part][l.Rule]; var ways = new List<Change>(); string name = l.Package.Name;
        void Try(Action<Rule> change) { var c = l.Package.Clone(); change(c[l.Part][l.Rule]); ways.Add(new(-1, -1, p => p?.Name == name ? c : p)); }
        Try(r => r.On = false); foreach (float k in new[] { .5f, 2 }) { if (line.Value > 0) Try(r => r.Value *= k); for (int i = 0; i < line.When.Count; i++) if (line.When[i].Value > 0) { int at = i; Try(r => r.When[at].Value *= k); } }
        if (line.IsAim) { foreach (var a in new[] { Act.AimNearest, Act.AimWeakest, Act.AimMostDangerous }) if (a != line.Do) Try(r => (r.Do, r.Type) = (a, null)); foreach (var k in foes) if (line.Do != Act.AimType || line.Type != k) Try(r => (r.Do, r.Type) = (Act.AimType, k)); }
        float was = Play(0, null).Score; var first = new float[ways.Count]; SideWork.For(first.Length, i => first[i] = Play(0, ways[i]).Score - was, _stop); int best = Array.IndexOf(first, first.Max()); if (first[best] < Clear * .6f) return false;
        var gain = new float[Copies]; SideWork.For(Copies, c => gain[c] = Play(c + 1, ways[best]).Score - Play(c + 1, null).Score, _stop); return gain.Average() >= Clear && gain.Count(g => g > .03f) >= Copies * 3 / 4;
    }

    /// <summary>"Your rifles were", or "Squad 2 was".</summary>
    string Whose(Facts f, int tag, HashSet<int> squads)
    {
        if (f.Tags.Count > 1) return tag < 0 ? squads.Count == f.Tags.Count ? $"{Who(f, -1)} were" : "Your soldiers were" : f.Called(tag) is var name && name == "New units" ? $"{name} were" : $"{name} was";
        var kinds = _rec.Frames[0].Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => (u.Kind, u.Id)).Distinct().GroupBy(x => x.Kind).ToList(); return kinds.Count != 1 ? "Your soldiers were" : kinds[0].Count() == 1 ? $"Your {RuleText.TypeNoun(kinds[0].Key)} was" : $"Your {RuleText.TypeNames(kinds[0].Key)} were";
    }
}
