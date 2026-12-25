using System.Globalization;
using System.Numerics;
namespace Macrocraft.Sim;

// What might have decided a fight, how to take each of those things away, and the words for them. Every number in a sentence is counted from the fight itself.
public sealed partial class Inquest
{
    bool Edits => _s.CanEdit || _lab != null;
    int Squads(Facts f) => f.Tags.Count;

    IEnumerable<Suspect> Suspects(Facts f)
    {
        var each = new List<List<Suspect>>();
        foreach (int tag in f.Tags)
        {
            var mine = new List<Suspect>(); var met = Met(f, tag); int all = Math.Max(1, f.Sum(tag, -1).Ticks); var packs = f.By.Keys.Where(k => k.Tag == tag).Select(k => k.Pack).Distinct().ToList();
            foreach (int k in met)
            {
                mine.AddRange(Common(f, tag, k)); foreach (var p in packs) if (f.Sum(tag, k, p, false).Ticks is > 0 and var ticks && ticks >= .2f * f.Sum(tag, k).Ticks) mine.AddRange(Look(f, tag, k, p));
            }
            // Something that went wrong against every band alike.
            if (met.Count > 1) { mine.AddRange(Common(f, tag, -1)); foreach (var p in packs) if (f.Sum(tag, -1, p, false).Ticks >= .6f * all) mine.AddRange(Look(f, tag, -1, p)); }
            each.Add(mine); foreach (var s in mine) yield return s; if (Idle(f, tag) is { } idle) yield return idle;
        }
        // The same trouble in every squad is one cause, not one squad's fault.
        if (each.Count > 1)
        {
            foreach (var s in Common(f, -1, -1)) if (each.All(m => m.Any(x => x.Common && x.Kind == s.Kind))) yield return s;
            foreach (var p in f.By.Keys.Select(k => k.Pack).Distinct().Where(p => f.Tags.All(t => f.Sum(t, -1, p, false).Ticks > 0)).ToList())
                foreach (var s in Look(f, -1, -1, p)) if (each.All(m => m.Any(x => !x.Common && x.Kind == s.Kind && ReferenceEquals(x.Pack, p)))) yield return s;
        }
        if (_s.HasObjective) { var goal = f.Tags.Select(t => Aside(f, t)).OfType<Suspect>().ToList(); foreach (var s in goal) yield return s; if (goal.Count > 1 && goal.Count == f.Tags.Count && Aside(f, -1) is { } nobody) yield return nobody; }
        if (Charged(f) is { } horn) yield return horn;
        if (Fooled() is { } canvas) yield return canvas;
        if (WideAwake(f) is { } eyes) yield return eyes;
        if (_s.Economy && _rec.Frames[^1].Minerals is var left && left >= 3 * _t[f.Favourite].Cost) yield return new() { Kind = Fault.Minerals, Tag = -1, Band = -1, Ways = [new(-1, -1, null, Hand.Spend)], Say = () => $"You still had {left:0} minerals to spend when it ended." };
    }
    /// <summary>The bands a squad traded blows with.</summary>
    static List<int> Met(Facts f, int tag) => f.Clash.Keys.Where(k => tag < 0 || k.Tag == tag).Select(k => k.Band).Distinct().ToList();

    /// <summary>A squad that had nothing to do while another one was dying.</summary>
    Suspect? Idle(Facts f, int tag)
    {
        if (f.Tags.Count < 2 || _t[Kind(tag)].Damage <= 0) return null; int first = f.FirstShot.GetValueOrDefault(tag, int.MaxValue); var other = f.Tags.Where(t => t != tag && f.FirstShot.ContainsKey(t)).OrderByDescending(t => f.Size[t]).FirstOrDefault(-1); if (other < 0) return null; Change[] join = [new(tag, -1, null, Hand.Join)];
        if (first == int.MaxValue) return new() { Kind = Fault.Unused, Tag = tag, Band = -1, Ways = join, Say = () => $"{Who(f, tag)} never attacked anything." };
        int left = _rec.Frames[Math.Min(first, _end)].Units.Count(u => u.Team == 0 && u.Tag == other && u.Kind.IsSoldier());
        // Whoever was trained later had not fallen by then.
        int had = _rec.Frames.Take(Math.Min(first, _end) + 1).SelectMany(x => x.Units).Where(u => u.Team == 0 && u.Tag == other && u.Kind.IsSoldier()).Select(u => u.Id).Distinct().Count(); if (had == 0 || left > .5f * had) return null;
        return new() { Kind = Fault.Late, Tag = tag, Band = -1, Ways = join, Say = () => $"{Who(f, tag)} first attacked at {Story.Clock(first)}. {Who(f, other)} was {(left == 0 ? "already gone" : $"down to {left} of {had}")} by then." };
    }

    /// <summary>A squad that was busy with something else than what the fight is about.</summary>
    Suspect? Aside(Facts f, int tag)
    {
        Func<string> say; var tags = f.Tags.Where(t => (tag < 0 || t == tag) && _t[Kind(t)].Damage > 0).ToList(); if (tags.Count == 0) return null;
        if (_s.Squads.Any(q => q.Team == 1 && (q.March != null || q.Target)))
        {
            int hits = tags.Sum(t => f.Hits.GetValueOrDefault(t)), on = tags.Sum(t => f.OnGoal.GetValueOrDefault(t)); if (on > .5f * hits) return null; bool one = _s.Squads.Any(q => q.Team == 1 && q.Target);
            string it = one ? "the " + _s.One : ("aeiou".Contains(_s.One[0]) ? "an " : "a ") + _s.One;
            say = () => on == 0 ? $"{(tag < 0 ? "Nobody ever" : Who(f, tag) + " never")} hit {it}." : $"Only {Story.Pct(on / (float)hits)} of {(tag < 0 ? "all your" : Story.Owned(Story.Lower(Who(f, tag))))} hits landed on {(one ? it : _s.Many)}.";
        }
        else if (_s.BringHome > 0 && tag >= 0 && f.Off.GetValueOrDefault(tag) is { Count: > 0 } o && o.Sum / o.Count > 6) say = () => $"{Who(f, tag)} was {o.Sum / o.Count:0} away, on average, whenever the {_s.One} was hit.";
        else if (_s.Holds && tags.Sum(t => f.Ring.GetValueOrDefault(t).In) is var there && tags.Sum(t => f.Ring.GetValueOrDefault(t).All) is > 0 and var all && there < .6f * all) say = () => $"{Who(f, tag)} {(tag < 0 ? "were" : "was")} outside the ring for {Story.Pct(1 - there / (float)all)} of the time.";
        else return OffPost(f, tag);
        return new() { Kind = Fault.Goal, Tag = tag, Band = -1, Ways = [new(tag, -1, null, Hand.Goal)], Say = say };
    }

    /// <summary>
    /// Of the causes that mattered about as much, the one that says most exactly what went wrong is told. What the player's hands left undone comes first, and a whole package
    /// last: "Kite against the rifles" is all there is to say in a fight where its rules can't be changed, but otherwise the rule itself says more.
    /// </summary>
    int Exact(Suspect s) => s.Kind switch { Fault.Goal => 7, Fault.Unused or Fault.Late or Fault.Still or Fault.Walk => 6, Fault.Horn or Fault.Awake => 5, /* hooks that brought in canvas */ Fault.Aim when s.Common => 5, Fault.Chase when !s.Common => 5, Fault.Alone => 3, Fault.Package => Edits || s.Pack == null ? 1 : 3, Fault.Rule => 2, Fault.Planted or Fault.Led when !Edits && s.Pack != null => 2, _ => 4 };

    /// <summary>What may have gone wrong between a squad and a band because of the package it carried, or for want of one.</summary>
    List<Suspect> Look(Facts f, int tag, int band, Package? p)
    {
        var all = new List<Suspect>(); var a = f.Sum(tag, band, p, false); if (a.Taken <= 0 && a.Lost == 0) return all; bool many = tag < 0; int size = f.Tags.Where(t => many || t == tag).Sum(t => f.Size[t]);
        string who = Who(f, tag), vs = band >= 0 && Met(f, tag).Count > 1 ? " against " + The(f, tag, band) : "", my = p == null && many ? "their" : "its";
        // It fought without one for only part of the time, so the sentence has to say so.
        bool mixed = a.Ticks < .97f * f.Sum(tag, band).Ticks; string pack = p != null ? Called(f, tag, p) : mixed ? "Without a package, " + Story.Lower(who) : who, low = p == null ? (mixed ? "without a package, " : "") + Story.Lower(who) : many || f.Tags.Count == 1 ? p.Name : $"{Story.Owned(Story.Lower(who))} {p.Name}";
        Change To(Func<Package?, Package?>? swap, Hand h = 0) => new(tag, band, swap, h) { From = p, Any = false };
        Suspect Add(Fault kind, Func<Facts, float>? much, Func<string> say, params Change[] ways) { var x = new Suspect { Kind = kind, Tag = tag, Band = band, Pack = p, Much = much, Say = say, Ways = ways }; all.Add(x); return x; }
        Func<Facts, float> Now(Func<Tally, float> of) => x => of(x.Sum(tag, band, p, false));

        // The package itself: would another one that was to hand, or none at all, have done better here?
        if (a.Lost >= 2 || a.Lost >= .25f * size)
        {
            string lost = $"{(many || f.Tags.Count == 1 ? "you" : "it")} lost {a.Lost} and they lost {(a.Killed == 0 ? "nobody" : a.Killed)}"; string them = band >= 0 ? The(f, tag, band) : "all of them";
            Add(Fault.Package, null, () => p == null ? $"{who} fought{(band >= 0 ? " " + them : "")} without a package: {lost}." : $"{pack} against {them}: {lost}.", _offer.Where(o => p == null || o.Name != p.Name).Select(o => To(_ => o.Clone())).Append(p == null ? null : To(_ => null)).OfType<Change>().ToArray());
        }
        if (p != null && Edits) Rules(f, tag, band, p, a, vs, pack, low, To, Add);

        // Where the hits went.
        if (a.Hits >= 8 && (Edits || p == null))
        {
            var kinds = Kinds(f, tag, band);
            foreach (var k in kinds) if (a.HitKind[(int)k] is var n && n >= (k == UnitKind.Decoy ? .25f : .4f) * a.Hits && kinds.Count > 1)
                Add(Fault.Aim, Now(x => k == UnitKind.Decoy ? x.HitKind[(int)k] / (float)Math.Max(1, x.Hits) : x.Chosen[(int)k] / (float)Math.Max(1, x.Choices)), () => $"{(vs == "" ? pack : $"A{vs[2..]}, {low}")} put {Story.Pct(n / (float)a.Hits)} of {my} hits into {(k == UnitKind.Decoy ? "canvas " : "")}{RuleText.TypeNames(k)}.", kinds.Where(o => o != k && o != UnitKind.Decoy).Select(o => To(q => AimAt(q, o), Hand.Free)).Concat(k == UnitKind.Decoy && Kind(tag) != UnitKind.Harpooner ? [To(null, Hand.Eyes)] : []).ToArray()).Into = k; // what harpooners did wrong with canvas is told by Fooled
        }

        // What the units did between shots.
        var st = _t[Kind(tag)]; if (st.PlantedReload < .9f && a.Gaps >= 10 && a.Planted > .55f * a.Gaps)
        {
            var alone = f.Sum(tag, band, p, false, (int)Part.LeftAlone); bool only = p != null && alone.Planted > .7f * a.Planted && alone.Gaps >= 10; var g = only ? alone : a; string text = $"stood still for {Story.Pct(g.Planted / (float)g.Gaps)} of {my} reloads{vs}. A {RuleText.TypeNoun(Kind(tag))} that steps after each shot reloads {(1 / st.PlantedReload).ToString("0.#", CultureInfo.InvariantCulture)} times as fast.";
            Add(Fault.Planted, Now(x => x.Planted / (float)Math.Max(1, x.Gaps)), () => only ? $"While left alone, {low} {text}" : $"{pack} {text}", To(q => Step(q, 4.5f, 0)), To(q => Step(q, 1.5f, 1.5f)));
        }
        if (p != null && a.Chased > .3f * a.Taken && Ran(p, a, Act.BackAway) > 0) Add(Fault.Chase, Now(x => x.Chased), () => $"{pack} backed away from {Hunters(f, tag, band)}, which hit harder on anyone moving away. {Story.Pct(a.Chased / a.Taken)} of the damage{vs} came that way.", To(Stand, Hand.Fight), To(q => Step(Stand(q), 0, 0), Hand.Fight));
        var fly = f.Of(band >= 0 ? [band] : Met(f, tag));
        if (a.Shell > .4f * a.Taken && fly.Fired >= 3 && !mixed && Dodges(p) && fly.Ahead >= .5f * fly.Hit) Add(Fault.Led, null, () => $"{(vs == "" ? "" : $"A{vs[2..]}, ")}{fly.Ahead} of the {fly.Hit} shells that hit were aimed ahead, at where {low} jumps to.", To(q => Edit(q, c => { foreach (var r in c.Reflexes.Concat(c.Attack).Concat(c.LeftAlone)) if (r.Do == Act.Dodge) r.On = false; })));
        if (a.Alone > .6f * a.Ticks)
        {
            // Whoever sent it somewhere did give it an order, only not one that was still going on when the enemy came.
            string share = Fight(a.Alone / (float)a.Ticks), sent = share == "the whole fight" && Sent(tag) ? many ? "had got where you sent them and " : "had got where you sent it and " : ""; Add(Fault.Alone, null, () => $"{pack} {sent}had no orders for {share}{vs}.", To(null, Hand.Join));
        }
        return all;
    }

    /// <summary>What may have gone wrong between a squad and a band whatever it carried.</summary>
    List<Suspect> Common(Facts f, int tag, int band)
    {
        var all = new List<Suspect>(); var a = f.Sum(tag, band); if (a.Taken <= 0 && a.Lost == 0) return all; bool many = tag < 0; var main = f.By.Where(x => (many || x.Key.Tag == tag) && (band < 0 || x.Key.Band == band)).GroupBy(x => x.Key.Pack).MaxBy(g => g.Sum(x => x.Value.Ticks))?.Key;
        string who = Who(f, tag), low = Story.Lower(who), its = many ? "their" : "its", vs = band >= 0 && Met(f, tag).Count > 1 ? " against " + The(f, tag, band) : "";
        Change To(Func<Package?, Package?>? swap, Hand h = 0) => new(tag, band, swap, h);
        void Add(Fault kind, Func<Facts, float>? much, Func<string> say, params Change[] ways) => all.Add(new() { Kind = kind, Tag = tag, Band = band, Pack = main, Common = true, Much = much, Say = say, Ways = ways });
        Func<Facts, float> Now(Func<Tally, float> of) => x => of(x.Sum(tag, band));

        if (a.Hits >= 8 && a.Blocked > .4f * a.Hits) Add(Fault.Shield, Now(x => x.Blocked / (float)Math.Max(1, x.Hits)), () => $"{Story.Pct(a.Blocked / (float)a.Hits)} of {Story.Owned(low)} hits{vs} landed on the front of a shield, which stops most of the damage.", To(q => Around(q, false), Hand.Free), To(q => Around(q, true), Hand.Free));
        if (a.Chased > .3f * a.Taken) Add(Fault.Chase, Now(x => x.Chased), () => $"{Story.Pct(a.Chased / a.Taken)} of the damage to {low}{vs} came from {Hunters(f, tag, band)} hitting units that were moving away, which hurts more.", To(Stand, Hand.Fight), To(q => Step(Stand(q), 0, 0), Hand.Fight));

        // Things that fly.
        var fly = f.Of(band >= 0 ? [band] : Met(f, tag));
        if (a.Shell > .4f * a.Taken && fly.Fired >= 3 && !Dodges(main)) Add(Fault.Shell, Now(x => x.Shell), () => $"Shells did {Story.Pct(a.Shell / a.Taken)} of the damage to {low}{vs}. {fly.Hit} of the {fly.Fired} fired hit somebody{(fly.Most > 2 ? $", up to {fly.Most} at once" : "")}.",
            To(q => Reflex(q, new(Act.Dodge, new Condition(Cond.ShellComing)))), To(q => Reflex(q, new(Act.Dodge, new Condition(Cond.ShellComing), new Condition(Cond.EnemyAimedStraightInARow, 1)))));
        if (a.Blast > .35f * a.Taken) Add(Fault.Blast, Now(x => x.Blast), () => $"Kegs did {Story.Pct(a.Blast / a.Taken)} of the damage to {low}{vs}.{(fly.Blast > 1 ? $" The worst blast caught {fly.Blast} at once." : "")}", To(q => AimAt(q, UnitKind.Keg, 8), Hand.Free), To(q => Step(AimAt(q, UnitKind.Keg, 8), 5, 0), Hand.Free));
        if (a.HookedDead >= 2 && a.HookedDead > .3f * a.Lost) Add(Fault.Hook, Now(x => x.HookedDead), () => $"Hooks pulled {a.Hooked} of {low} away{vs}, and {a.HookedDead} of them died within 4 seconds.", To(q => Reflex(q, new(Act.Sidestep, new Condition(Cond.HookComing)))), To(q => AimAt(q, UnitKind.Harpooner), Hand.Free));
        if (a.Jammed > .3f * a.Ticks && a.Ticks > 120) Add(Fault.Jam, Now(x => x.Jammed / (float)Math.Max(1, x.Ticks)), () => $"{who} spent {Fight(a.Jammed / (float)a.Ticks)}{vs} inside a jammer's field, where packages don't run.{(_rec.Frames[^1].Units.Any(u => u.Team == 1 && u.Kind == UnitKind.Jammer) ? " The jammer was still standing at the end" + (_t[UnitKind.Jammer].Hp <= 12 * _t[Kind(tag)].Damage ? ", and it falls to a few shots." : ".") : "")}", To(null, Hand.Unjam));

        // What the player's hands did, or left undone.
        if (a.Still > .2f * a.Taken && f.Tags.Where(t => many || t == tag).Min(t => f.Stood(t, band)) is var stood && stood >= 1.5f * World.Rate) Add(Fault.Still, Now(x => x.Still), () => $"{who} stood still for {Story.Secs(stood * World.Dt)} while being hit{vs}, without firing back.", To(null, Hand.Answer));
        if (a.Walked > .3f * a.Taken) Add(Fault.Walk, Now(x => x.Walked), () => $"{who} took {Story.Pct(a.Walked / a.Taken)} of {its} damage{vs} while walking where you sent {(many ? "them" : "it")}, not fighting.", To(null, Hand.Fight));
        return all;
    }
    bool Sent(int tag) => _rec.Frames.Any(f => f.Units.Any(u => u.Team == 0 && u.Kind.IsSoldier() && (tag < 0 || u.Tag == tag) && u.Order != OrderKind.Idle));
    static bool Dodges(Package? p) => p != null && p.Reflexes.Concat(p.Attack).Concat(p.LeftAlone).Any(r => r.On && r.Do == Act.Dodge);
    List<UnitKind> Kinds(Facts f, int tag, int band) => (band >= 0 ? [_bands[band]] : Met(f, tag).Select(k => _bands[k])).SelectMany(w => w.Kinds.Select(k => k.Kind)).Distinct().ToList();
    /// <summary>Those among them who hit harder on anyone moving away.</summary>
    string Hunters(Facts f, int tag, int band) => string.Join(" and ", Kinds(f, tag, band).Where(k => _t[k].ChaseBonus > 0).Select(k => RuleText.TypeNames(k)));

    /// <summary>The rules that really ran, each with its own part and its own number.</summary>
    void Rules(Facts f, int tag, int band, Package p, Tally a, string vs, string pack, string low, Func<Func<Package?, Package?>?, Hand, Change> to, Func<Fault, Func<Facts, float>?, Func<string>, Change[], Suspect> add)
    {
        foreach (var g in a.Ran.Where(x => x.Key.Rule < p[x.Key.Part].Count).GroupBy(x => RuleText.Describe(p[x.Key.Part][x.Key.Rule])))
        {
            int ran = g.Sum(x => x.Value); var at = g.Select(x => x.Key).ToList(); var r = p[at[0].Part][at[0].Rule]; if (r.IsAim || r.Do is Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.Continue or Act.Dodge or Act.Sidestep || ran < .03f * a.Ticks) continue;
            // With one list for both, the part does not tell whether it was attacking or left alone, so nothing is said about that.
            string part = p.AloneLikeAttack ? pack : (at.Any(x => x.Part == Part.Attack), at.Any(x => x.Part == Part.LeftAlone)) switch { (true, false) => $"While attacking, {low}", (false, true) => $"While left alone, {low}", _ => pack }, share = Fight(Math.Min(1, ran / (float)Math.Max(1, a.Ticks))); string them = band >= 0 ? The(f, tag, band) : "them";
            Change Set(float v) => to(q => Edit(q, c => { foreach (var x in at) c[x.Part][x.Rule].Value = v; }), 0); Change off = to(q => Edit(q, c => { foreach (var x in at) c[x.Part][x.Rule].On = false; }), 0);
            if (r.Do == Act.BackAway)
            {
                add(Fault.Close, null, () => $"{part} let {them} come within {Num(r.Value)} before backing off.", [Set(r.Value + 1.5f), Set(r.Value + 3)]).Lines = at;
                if (ran > .2f * a.Ticks) add(Fault.Far, null, () => $"{part} spent {share}{vs} backing away from anyone closer than {Num(r.Value)}. It fired {a.Shots} {(a.Shots == 1 ? "shot" : "shots")}.", [Set(r.Value * .5f), off]).Lines = at;
            }
            else if (r.Do == Act.Chase && ran > .08f * a.Ticks) add(Fault.Chaser, null, () => $"{part} spent {share}{vs} closing in on anyone farther than {Num(r.Value)}.", [Set(r.Value + 2.5f), off]).Lines = at;
            else if (ran > .15f * a.Ticks) add(Fault.Rule, null, () => $"{part} spent {share}{vs} on one rule: \"{RuleText.Describe(r)}\".", [off]).Lines = at;
        }
    }
    static int Ran(Package p, Tally a, Act act) => a.Ran.Where(x => x.Key.Rule < p[x.Key.Part].Count && p[x.Key.Part][x.Key.Rule].Do == act).Sum(x => x.Value);

    // ---------------------------------------------------------------- packages with one thing different

    static Package Edit(Package? p, Action<Package> f) { var c = p?.Clone() ?? new Package { Name = "" }; f(c); return c; }
    static Package Both(Package? p, Action<List<Rule>> f) => Edit(p, c => { f(c.Attack); f(c.LeftAlone); });
    static Package AimAt(Package? p, UnitKind k, float within = 0) => Both(p, l => l.Insert(0, new(Act.AimType, within > 0 ? [new Condition(Cond.EnemyWithin, within, k)] : []) { Type = k }));
    static Package Reflex(Package? p, Rule r) => Edit(p, c => c.Reflexes.Insert(0, r));
    static Package Stand(Package? p) => Edit(p, c => { foreach (var r in c.Attack.Concat(c.LeftAlone)) if (r.Do is Act.BackAway or Act.BackToSquad or Act.BackToStart) r.On = false; });
    static int FirstShot(List<Rule> l) { int i = l.FindIndex(r => r.On && r.Do is Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.Surround or Act.HoldStill); return i < 0 ? l.Count : i; }
    /// <summary>Moves between shots: back while anyone is closer than one distance, forward while its target is farther than the other.</summary>
    static Package Step(Package? p, float back, float forward) => Both(p, l =>
    {
        int i = FirstShot(l); bool shoots = i < l.Count; if (back > 0) l.Insert(i, new(Act.BackAway, new Condition(Cond.Reloading)) { Value = back }); if (forward > 0) l.Insert(i, new(Act.Chase, new Condition(Cond.Reloading)) { Value = forward });
        if (!shoots) l.Add(new(Act.Shoot, new Condition(Cond.EnemyWithin, 8)));
    });
    /// <summary>Gets round shields: everyone to a different side, or behind them.</summary>
    static Package Around(Package? p, bool behind) => Both(p, l =>
    {
        int i = FirstShot(l); if (behind) l.Insert(i, new(Act.Flank, new Condition(Cond.TargetIs, 0, UnitKind.Shieldbearer))); else { l.Insert(i, new(Act.Surround)); if (!l.Any(r => r.IsAim)) l.Insert(0, new(Act.AimWithSquad)); }
        if (!l.Any(r => r.Do == Act.Shoot)) l.Add(new(Act.Shoot, new Condition(Cond.EnemyWithin, 8)));
    });

    // ---------------------------------------------------------------- words

    /// <summary>"60% of the fight".</summary>
    static string Fight(float share) => share >= .975f ? "the whole fight" : Story.Pct(share) + " of the fight";
    static string Num(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    UnitKind Kind(int tag) => _rec.Frames.SelectMany(f => f.Units).Where(u => u.Team == 0 && u.Kind.IsSoldier() && (tag < 0 || u.Tag == tag)).Take(400).GroupBy(u => u.Kind).MaxBy(g => g.Count())?.Key ?? UnitKind.Rifle;
    static string Who(Facts f, int tag) => tag < 0 ? f.Tags.Count == 2 ? "Both squads" : f.Tags.Count == 1 ? "Your squad" : $"All {f.Tags.Count} squads" : f.Tags.Count == 1 ? "Your squad" : f.Called(tag);
    static string Called(Facts f, int tag, Package p) => tag < 0 || f.Tags.Count == 1 ? p.Name : $"{Story.Owned(Who(f, tag))} {p.Name}";
    /// <summary>"the rifles", or "the second runners" when the squad met more than one lot of them.</summary>
    string The(Facts f, int tag, int band)
    {
        string what = _bands[band].What; var same = Met(f, tag).Where(k => _bands[k].What == what).OrderBy(k => _bands[k].At).ThenBy(k => f.Clash.Where(c => c.Key.Band == k).Min(c => c.Value.From)).ToList(); if (same.Count < 2) return "the " + what;
        int n = same.IndexOf(band); return "the " + (n < Ordinals.Length ? Ordinals[n] : $"{n + 1}th") + " " + what;
    }
    static readonly string[] Ordinals = ["first", "second", "third", "fourth", "fifth", "sixth"];

    // ---------------------------------------------------------------- the card

    void Tell(Story story, Facts f, Suspect? s, Cause? cause, bool close)
    {
        story.Cause = cause; int tag = s?.Tag ?? -1, band = s?.Band ?? -1; if (cause != null) story.AtTurn = cause.Short;
        if (story.Won) { if (cause == null) return; story.Lines.Clear(); story.Lines.Add("That was close. " + cause.Text); if (Slide(f, tag, band, -1) is { } up) { story.TurnedAt = up; story.Lines.Add($"It turned your way at {Story.Clock(up)}, with {Story.Heads(_rec.Frames[up])}."); } else story.Lines.Add($"You lost {(story.Lost == 0 ? "nobody" : story.Lost)} and took down {(story.Killed == 0 ? "nobody" : story.Killed)}."); return; }
        // With nothing proven, the band that cost the most is still a fact. It is told as what happened, not as a reason.
        if (s == null && Met(f, -1) is { Count: > 0 } met) band = met.MaxBy(k => (f.Sum(-1, k).Lost, f.Sum(-1, k).Taken));
        var said = new List<string>(); if (story.Status != null) said.Add(story.Status); bool beaten = !_s.HasObjective || _rec.Frames[^1].Strength0 < .5f * _rec.Frames.Max(x => x.Strength0); string? turn, reached = null;
        string count = $"You lost {(story.Lost == 0 ? "nobody" : story.Lost)} and took down {(story.Killed == 0 ? "nobody" : story.Killed)}.";
        if (beaten && f.Clash.Count > 0) { int? slid = Slide(f, s?.Kind == Fault.Late ? -1 : tag, band); story.TurnedAt = s?.At ?? slid ?? f.Clash.Max(x => x.Value.From); turn = s?.At == null && slid is { } at ? $"It turned at {Story.Clock(at)}, with {Story.Heads(_rec.Frames[at])}." : count; reached = Reached(f, tag, band); }
        // Nobody was beaten, because the fight was about something else. It turned when the first of them got away, the walker was first hit, or the ring was held no more.
        else { story.TurnedAt = f.LastHeld > 0 && f.LastHeld < _end - 4 * World.Rate ? f.LastHeld : Math.Max(0, f.WardHit >= 0 ? f.WardHit - World.Rate : (f.FirstAway >= 0 ? f.FirstAway : _end) - 4 * World.Rate); turn = f.Clash.Count == 0 ? null : count; }
        if (cause != null) said.Add(cause.Text);
        else
        {
            story.AtTurn = beaten || story.Status == null ? Story.Heads(_rec.Frames[story.TurnedAt]) + "." : story.Status; var a = f.Sum(-1, band);
            if (beaten && Met(f, -1).Count > 1 && a.Lost > 0) said.Add(story.AtTurn = $"{Capital(The(f, -1, band))} did the most harm: you lost {a.Lost} and they lost {(a.Killed == 0 ? "nobody" : a.Killed)}.");
            // With only one band to choose from, shells are told if they did much of it, and otherwise who got to whom.
            else if (beaten && said.Count == 0 && Common(f, -1, -1).Find(x => x.Kind == Fault.Shell) is { } shells) said.Add(shells.Say());
            else if (reached != null && said.Count == 0) { said.Add(reached); reached = null; }
        }
        if (said.Count < 2 && (story.Quiet ?? story.Hooks ?? reached ?? turn) is { } more) said.Add(more); if (said.Count == 0) return; story.Lines.Clear(); story.Lines.AddRange(said);
        // The fight's own advice only helps whoever made the mistake it is about. Where it hands out a package, it is no use to somebody who already carries one.
        if (cause != null && _s.Lesson != "" && _s.Answers.Contains(cause.Kind) && (_s.LessonSquad == 0 || s!.Tag < 0 || s.Tag == _s.LessonSquad) && (Edits || s!.Pack == null || cause.Kind is Fault.Package or Fault.Alone or Fault.Unused or Fault.Late or Fault.Goal)) story.Advice = _rec.Named(_s.Lesson);
        // Two mistakes at once: putting right only one of them does not win it, so none is told as the reason. If one of them is what the advice is about, it still helps.
        // That happens where the fight is about something besides killing, and where several squads each have a part to play.
        if (cause == null && _s.Lesson != "" && _s.LessonSquad == 0 && (_s.HasObjective || f.Tags.Count > 1) && Tried.Where(x => x.Mean >= Clear / 2 && _s.Answers.Contains(x.Kind) && (!_s.HasObjective || x.Kind is Fault.Package or Fault.Alone or Fault.Unused or Fault.Late or Fault.Goal)).MaxBy(x => x.Mean) is { } half) (story.Advice, story.Half) = (_rec.Named(_s.Lesson), half.Of);
    }
    static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>When fighters who have to touch what they hit got to a squad that shoots, if that is how most of the damage was done. Of several squads, the one that lost the most to them.</summary>
    string? Reached(Facts f, int tag, int band)
    {
        if (band < 0 && Met(f, tag) is { Count: 1 } one) band = one[0]; if (band < 0) return null; if (tag < 0 && f.Tags.Count > 1) return f.Tags.OrderByDescending(t => f.Sum(t, band).Lost).Select(t => Reached(f, t, band)).FirstOrDefault(x => x != null); var a = f.Sum(tag, band); if (a.Close < .6f * a.Taken) return null;
        for (int i = 0; i <= _end; i++)
        {
            var fr = _rec.Frames[i]; foreach (var e in fr.Events)
            {
                if (e.Kind is not (EvKind.Hit or EvKind.Blocked) || f.BandAt(e.Other) != band || !fr.Units.Any(u => u.Id == e.Unit && u.Team == 0 && (tag < 0 || u.Tag == tag)) && f.TagAt(e.Unit) != (tag < 0 ? f.Tags.Min : tag)) continue; var by = f.KindAt(e.Other); if (_t[by].Range >= 2 || by is UnitKind.Keg or UnitKind.Harpooner) continue;
                int all = _bands[band].Kinds.First(k => k.Kind == by).Count, there = fr.Units.Count(u => u.Team == 1 && u.Kind == by && f.BandAt(u.Id) == band); if (all < 2) return null;
                return $"{Capital(RuleText.TypeNames(by))} reached {Story.Lower(Who(f, tag))} at {Story.Clock(i)} with {(there < all ? $"{there} of {all}" : all == 2 ? "both" : $"all {all}")} still alive.";
            }
        }
        return null;
    }

    /// <summary>
    /// The moment the clash between a squad and a band turned: the last time the squad was still nearly as far ahead as it ever was,
    /// counting what each side lost as a share of what it brought. From there it only slid.
    /// Where the squad did not lose that clash, the fight turned somewhere else, so then it is the squad's whole fight that counts, and after that everybody's.
    /// Nothing turned in a fight that stayed level to the end.
    /// </summary>
    /// <param name="side">1 for when it turned against the player, -1 for when it turned his way.</param>
    int? Slide(Facts f, int tag, int band, int side = 1) => Slid(f, tag, band, side) ?? Slid(f, tag, -1, side) ?? Slid(f, -1, -1, side);
    int? Slid(Facts f, int tag, int band, int side)
    {
        var met = f.Clash.Where(x => (tag < 0 || x.Key.Tag == tag) && (band < 0 || x.Key.Band == band)).ToList(); if (met.Count == 0) return null;
        var tags = met.Select(x => x.Key.Tag).ToHashSet(); int from = Math.Clamp(met.Min(x => x.Value.From) - 1, 0, _end), to = Math.Clamp(met.Max(x => x.Value.To), from, _end);
        var us = new float[to - from + 1]; var them = new float[us.Length];
        for (int i = 0; i < us.Length; i++) foreach (var u in _rec.Frames[from + i].Units) { float s = _t[u.Kind].Cost * Math.Max(0, u.Hp / u.MaxHp); if (u.Team == 0 && u.Kind.IsSoldier() && tags.Contains(u.Tag)) us[i] += s; else if (u.Team == 1 && f.BandAt(u.Id) is >= 0 and var k && (band < 0 || k == band)) them[i] += s; }
        float a = MathF.Max(1, us.Max()), b = MathF.Max(1, them.Max()); var lead = new float[us.Length]; for (int i = 1; i < lead.Length; i++) lead[i] = lead[i - 1] + side * (MathF.Max(0, them[i - 1] - them[i]) / b - MathF.Max(0, us[i - 1] - us[i]) / a);
        float best = lead.Max(), slid = best - lead[^1]; if (slid < .1f) return null; for (int i = lead.Length - 2; i > 0; i--) if (lead[i] >= best - .12f * slid) return from + i; return from;
    }
}
