using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What became of one rule at one instant.</summary>
public enum Verdict { Off, Unread, NotMet, NothingToDo, TargetTaken, Picked, Followed, NotReached }
/// <summary>Whether a condition held, and the live value behind it in words.</summary>
public sealed record CondTruth(bool Holds, string Now);
public sealed record RuleTruth(Verdict Verdict, CondTruth[] Conds, string Why);

/// <summary>Everything a unit weighed up at one instant: which rules were read, which conditions held, and what it settled on.</summary>
public sealed class Thinking
{
    public int Unit, Team, Target; public UnitKind Kind; public Package? Package;
    /// <summary>The part read below the reflexes, or null when only the player's order or the built-in behaviour counts.</summary>
    public Part? Reading; public Part FollowPart; public int Follow = -1;
    /// <summary>One plain sentence: what the unit is doing and why.</summary>
    public string Doing = "", TargetIs = "";
    public readonly RuleTruth[][] Rules = [[], [], []];
    public RuleTruth[] this[Part p] => Rules[(int)p];
}

public sealed partial class World
{
    /// <summary>Called for each unit just before it makes up its mind. Used to explain a replay; it must not change anything.</summary>
    public Action<Unit, Unit?>? Watching;
    static string D(float v) => MathF.Max(0, v).ToString(v < 3 ? "0.##" : "0.#", System.Globalization.CultureInfo.InvariantCulture);
    static string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Works out what a unit would do this instant with a package, its own or another, and leaves the unit exactly as it was.</summary>
    public Thinking Think(Unit u, Unit? near, Package? p)
    {
        var (order, target, moveTo, fire, aim, away, awayTick) = (u.Order, u.Target, u.MoveTo, u.Fire, u.Aim, u.AwayDir, u.AwayTick); var queue = u.Queue.ToArray(); var (pack, ruleAt, aimAt) = (u.Package, u.RuleIndex, u.AimIndex);
        var (hookAim, hookDir, phase, mend, mendFor, field, fuse, events) = (u.HookAim, u.HookDir, u.Phase, u.MendId, u.MendFor, u.FieldWanted, u.Fuse, Events.Count);
        var (keeping, wasPart) = (u.Keeping, u.RulePart);
        var w = new Thinking { Unit = u.Id, Team = u.Team, Kind = u.Kind, Package = p }; bool aiming = u.Phase == Phase.Windup, own = ReferenceEquals(p, u.Package);
        try
        {
            if (u.Helpless) { w.Doing = u.HookAim > 0 ? "Aiming its hook. Only a new order from you calls it off." : u.Rope != null ? "Holding on to its hook." : u.HookedBy != 0 ? "Caught by a hook and being dragged in." : "Dazed after being dragged. It can't do anything yet."; Skip(w, p); return w; }
            if (u.Jammed && p != null) { w.Doing = "Its package is switched off by a jammer's field, so it just shoots what comes near."; Skip(w, p); return w; }
            if (p == null) { w.Doing = near == null ? "No package. It does what it's told." : "No package. Besides your orders, " + Plain(u.Kind); return w; }
            bool settled = Weigh(w, u, p, Part.Reflexes, true, aiming);
            if (!settled && aiming) { w.Doing = "In the middle of a shot. Only a dodge can interrupt it."; if (own && u.RuleIndex >= 0) { w.FollowPart = u.RulePart; w.Follow = u.RuleIndex; } settled = true; }
            if (!settled && own && u.Keeping != null && StillAt(u)) { settled = true; w.FollowPart = u.KeepPart; w.Follow = u.KeepIndex; if (Get(u.Target) is { } prey && (AboutTarget(u.Keeping!.Do) || u.Fire != null)) Note(w, u, prey); }
            Part? part = null; bool far = near == null;
            if (u.Order.Kind is OrderKind.Attack or OrderKind.AttackUnit)
            {
                if (near != null && !settled && u.Order.Kind == OrderKind.AttackUnit && Get(u.Order.Target) == null) { Finish(u); if (!ReferenceEquals(u.Package, pack)) { w.Doing = "Its target is gone, so it switches to the package you had waiting."; Skip(w, p); return w; } }
                if (u.Order.Kind != OrderKind.Idle) part = Part.Attack;
            }
            else if (u.Order.Kind == OrderKind.Idle && u.Job == 0) part = Part.LeftAlone;
            if (near == null && part is { } z && SeesFar(p[z])) { }
            else if (near == null || (part is { } q && p[q].Count == 0)) { if (!settled) w.Doing = near == null ? "No enemy in sight, so it just follows its orders." : part == Part.Attack ? "The Attack part is empty, so it walks up and fights." : "The Left alone part is empty, so it fights whoever comes close."; part = null; }
            // Whatever a kept rule was read from is what the unit is still busy with, even if its orders have run out since.
            if (w.Follow >= 0 && own && u.Keeping != null && w.Follow == u.KeepIndex && w.FollowPart == u.KeepPart && u.KeepPart != Part.Reflexes) part = u.KeepPart;
            w.Reading = part;
            foreach (var x in new[] { Part.Attack, Part.LeftAlone }) settled |= Weigh(w, u, p, x, part == x && !settled, false, settled && part == x, far);
            if (w.Doing != "") return w;
            if (own && u.Keeping is { } k && w.Follow == u.KeepIndex && w.FollowPart == u.KeepPart) w.Doing = $"Keeping at rule {w.Follow + 1} of {RuleGuide.PartTitle(w.FollowPart)} for {MathF.Max(.1f, u.KeepLeft):0.0} more seconds: {RuleText.DescribeAct(new(k.Do) { Value = k.Value, Type = k.Type })}.";
            else if (w.Follow < 0 && far && u.Order.Kind is not (OrderKind.Move or OrderKind.Hold)) w.Doing = "No enemy in sight, so it just follows its orders.";
            else if (w.Follow >= 0) w.Doing = $"Following rule {w.Follow + 1} of {RuleGuide.PartTitle(w.FollowPart)}: {RuleText.DescribeAct(p[w.FollowPart][w.Follow])}.";
            else w.Doing = u.Order.Kind switch { OrderKind.Move => "Moving because it was told to. Only reflexes can interrupt that.", OrderKind.Hold => "Holding its ground because it was told to.", _ => "No rule fits, so " + Plain(u.Kind) };
            return w;
        }
        finally { (u.Order, u.Target, u.MoveTo, u.Fire, u.Aim, u.AwayDir, u.AwayTick) = (order, target, moveTo, fire, aim, away, awayTick); u.Queue.Clear(); u.Queue.AddRange(queue); (u.Package, u.RuleIndex, u.AimIndex, u.RulePart, u.Keeping) = (pack, ruleAt, aimAt, wasPart, keeping); (u.HookAim, u.HookDir, u.Phase, u.MendId, u.MendFor, u.FieldWanted, u.Fuse) = (hookAim, hookDir, phase, mend, mendFor, field, fuse); Events.RemoveRange(events, Events.Count - events); }
    }
    static void Skip(Thinking w, Package? p) { if (p != null) foreach (var x in Enum.GetValues<Part>()) w.Rules[(int)x] = p[x].Select(r => new RuleTruth(r.On ? Verdict.Unread : Verdict.Off, [], r.On ? "" : "Turned off.")).ToArray(); }

    /// <summary>The same walk down the list as <see cref="Run"/>, keeping notes. True if a rule was followed.</summary>
    bool Weigh(Thinking w, Unit u, Package p, Part part, bool read, bool aiming, bool late = false, bool far = false)
    {
        var kept = ReferenceEquals(p, u.Package) ? u.Keeping : null; var rules = p[part]; var notes = w.Rules[(int)part] = new RuleTruth[rules.Count]; bool told = u.Order.Kind == OrderKind.AttackUnit && Get(u.Order.Target) != null; Unit? target = told ? Get(u.Order.Target) : null; bool aimed = told, done = false;
        target ??= Get(u.Target) is { } k && k.Team != u.Team && Sees(u, k) && Gap(u, k) < u.S.Sight + 2 ? k : NearestSeen(u, 99, null, true) ?? NearestSeen(u, 99);
        if (read && target != null) Note(w, u, target);
        for (int i = 0; i < rules.Count; i++)
        {
            var r = rules[i]; if (!r.On) { notes[i] = new(Verdict.Off, [], "Turned off."); continue; }
            bool stays = ReferenceEquals(r, kept) && (part != Part.Reflexes || (!done && w.Follow < 0));
            if (!read && !late && !stays) { notes[i] = new(Verdict.Unread, [], ""); continue; }
            var conds = new CondTruth[r.When.Count]; bool ok = true; for (int c = 0; c < conds.Length; c++) { bool h = Holds(u, r.When[c], target); ok &= h; conds[c] = new(h, Now(u, r.When[c], target)); }
            RuleTruth Say(Verdict v, string why) => new(v, conds, why); string left = $"{MathF.Max(.1f, u.KeepLeft):0.0} more seconds";
            if (stays && !aiming)
            {
                // Its conditions no longer matter: it goes on until the time is up.
                if (part == Part.Reflexes) { if (target != null) u.Target = target.Id; if (Do(u, r, target)) { done = true; w.FollowPart = part; w.Follow = i; } }
                notes[i] = w.Follow == i && w.FollowPart == part ? Say(Verdict.Followed, $"Keeping at it for {left}. Only a reflex, a new order or a new package stops it sooner{(AboutTarget(r.Do) ? ", or losing its target" : "")}.") : Say(Verdict.NothingToDo, $"Still on for {left}, " + (w.Follow >= 0 ? "but a reflex goes first." : "with nothing to do right now.")); continue;
            }
            if (late && kept != null && w.Follow == u.KeepIndex && w.FollowPart == u.KeepPart) { notes[i] = Say(Verdict.NotReached, $"Not read: it's keeping at rule {u.KeepIndex + 1}{(u.KeepPart == part ? "" : " of " + RuleGuide.PartTitle(u.KeepPart))} for {left}."); continue; }
            if (far && !done && !late && !SeesFar(r)) { notes[i] = new(Verdict.Unread, [], "Nobody is in sight, so this one waits."); continue; }
            if (done || late) { notes[i] = Say(Verdict.NotReached, late ? "Not reached: something more urgent came first." : "Not reached: a rule above was followed first."); continue; }
            if (aiming && r.Do is not (Act.Dodge or Act.Sidestep)) { notes[i] = Say(Verdict.NotReached, "In the middle of a shot. Only a dodge can interrupt it."); continue; }
            if (r.IsAim && aimed) { notes[i] = Say(Verdict.TargetTaken, told ? "Not needed: you told it who to attack." : "Not needed: an Aim rule above already picked a target."); continue; }
            if (!ok) { notes[i] = Say(Verdict.NotMet, ""); continue; }
            if (r.IsAim) { var t = PickAim(u, r); if (t == null) notes[i] = Say(Verdict.NothingToDo, "Nobody fits, so the next Aim rule is tried."); else { target = t; aimed = true; far = false; Note(w, u, t); notes[i] = Say(Verdict.Picked, $"Picked the {w.TargetIs}."); } continue; }
            if (target != null) u.Target = target.Id;
            if (Do(u, r, target)) { done = true; w.FollowPart = part; w.Follow = i; notes[i] = Say(Verdict.Followed, "This is what it's doing."); } else notes[i] = Say(Verdict.NothingToDo, "It fits, but " + Idle(r.Do, u, target) + ", so the next rule is tried.");
        }
        return done;
    }
    static void Note(Thinking w, Unit u, Unit t) { w.Target = t.Id; w.TargetIs = $"{t.Looks.ToString().ToLowerInvariant()} {D(Gap(u, t))} away"; }

    static string Plain(UnitKind k) => k switch { UnitKind.Medic => "it mends whoever is hurt nearby.", UnitKind.Jammer => "it stays with its orders.", UnitKind.Keg => "it runs at the nearest enemy.", _ => "it does the obvious: walks up and fights." };
    static string Idle(Act a, Unit u, Unit? t) => a switch
    {
        Act.Chase => "it's already that close", Act.BackAway => "nothing dangerous is that near", Act.Dodge => "no shell is about to land on it", Act.BackToSquad => "it's already with its squad", Act.BackToStart => "it's already there",
        Act.Regroup => "everyone is already close together", Act.Spread => "it already has room, or no space to move", Act.Flank => "it's already behind the target", Act.ThrowHook or Act.ThrowHookAhead => u.Kind != UnitKind.Harpooner ? "it has no hook" : u.AbilityLeft > 0 ? $"its hook is ready in {u.AbilityLeft:0.0} seconds" : t == null ? "it has no target" : $"the target is out of the hook's reach of {N(u.S.Reach)}",
        Act.Sidestep => "no hook is coming at it", Act.LightFuse => "only kegs have a fuse", Act.MendWorst or Act.MendNearest => u.Kind == UnitKind.Medic ? "no hurt friend is near" : "only medics can mend", Act.MendType => u.Kind == UnitKind.Medic ? "no hurt friend of that kind is near" : "only medics can mend", Act.MendSame => u.Kind == UnitKind.Medic ? "it isn't mending anyone who still needs it" : "only medics can mend", Act.RaiseField => u.Kind == UnitKind.Jammer ? "its field is already up" : "only jammers have a field", Act.LowerField => u.Kind == UnitKind.Jammer ? "its field is already down" : "only jammers have a field",
        Act.Continue => "it has nowhere it was told to go", Act.Shoot or Act.ShootAhead or Act.ShootStraight => "it has nobody to shoot", Act.ShootInRange => !u.Fights ? "it can't shoot" : u.Reload > 0 ? $"its weapon needs {MathF.Max(.1f, u.Reload):0.0} more seconds" : "nobody is in range", Act.BackToSpot => "it's already there", _ => "there's nothing to do",
    };

    /// <summary>The live value a condition looks at.</summary>
    string Now(Unit u, Condition c, Unit? t)
    {
        string Row(int n) => n == 0 ? "none so far" : $"{n} in a row so far"; string Away(Unit x) => $"{D(Gap(u, x))} away";
        switch (c.Kind)
        {
            case Cond.WeaponReady: case Cond.Reloading: return u.Reload <= 0 ? "ready to fire" : $"{MathF.Max(.1f, u.Reload):0.0} seconds of reloading left";
            case Cond.MovedSinceShot: return u.MovedSinceShot > 50 ? "hasn't fired yet" : $"moved {N(u.MovedSinceShot)}, needs {N(T.RecoilClearDistance)}";
            case Cond.HealthBelow: case Cond.HealthAbove: return $"it's at {u.HpShare * 100:0}%";
            case Cond.TargetedBy: return $"{u.AttackersNow} now";
            case Cond.EnemyWithin: case Cond.NoEnemyWithin: return NearestSeen(u, 99, c.Type) is { } e ? $"the nearest is {Away(e)}" : "none in sight";
        }
        if (t == null && c.Kind is Cond.TargetWithin or Cond.TargetBeyond or Cond.TargetIs or Cond.TargetHealthBelow or Cond.TargetComingAtMe or Cond.SurroundedOn or Cond.TargetClear or Cond.TargetCrowd) return "it has no target";
        switch (c.Kind)
        {
            case Cond.TargetWithin: case Cond.TargetBeyond: return $"it's {Away(t!)}";
            case Cond.AbilityReady: return u.AbilityLeft > 0 ? $"ready in {u.AbilityLeft:0.0} seconds" : "it's ready";
            case Cond.TargetClear: return Holds(u, c, t) ? "the way is clear" : "something is in the way";
            case Cond.TargetCrowd: return $"{Crowd(u.Team, t!, c.Within)} now";
            case Cond.HookComing: return Holds(u, c, t) ? "it would be hit where it stands" : "none right now";
            case Cond.HooksSpent: { int all = _seen[u.Team].Count(e => e.Kind == UnitKind.Harpooner), set = _seen[u.Team].Count(e => e.Kind == UnitKind.Harpooner && e.AbilityLeft <= 0); return all == 0 ? "no harpooners in sight" : $"{set} of {all} could throw now"; }
            case Cond.FriendHurt: { var f = Patient(u, c.Within, true); return f == null ? "nobody hurt that near" : $"the worst off is at {f.HpShare * 100:0}%"; }
            case Cond.MendingAbove: return u.Mending && Get(u.MendId) is { } m ? $"it's at {m.HpShare * 100:0}%" : "it isn't mending anyone";
            case Cond.TargetIs: return $"it's {RuleText.TypeName(t!.Looks)}";
            case Cond.TargetHealthBelow: return $"it's at {t!.LooksHpShare * 100:0}%";
            case Cond.TargetComingAtMe: { if (t!.Vel == default) return "it's standing still"; float d = Vector2.Dot(Dir(t.Vel), Dir(u.Pos - t.Pos)); return d > .7f ? "it's coming closer" : d < -.3f ? "it's moving away" : "it's moving sideways"; }
            case Cond.SurroundedOn: { int n = Sides(t!); return n == 1 ? "from 1 side or none" : $"from {n} sides"; }
            case Cond.EnemiesSeen: case Cond.FewerEnemiesThan: return $"{Count(u, c.Within, c.Type, false)} now";
            case Cond.AlliesNear: case Cond.FewerAlliesThan: return $"{Count(u, c.Within, c.Type, true)} now";
            case Cond.WeOutnumber: case Cond.TheyOutnumber: { float r = Ratio(u, c.Within); return r >= 99 ? "no enemies that near" : c.Kind == Cond.WeOutnumber ? $"we are {N(r)} times as strong" : r <= .01f ? "we have nothing that near" : $"they are {N(1 / r)} times as strong"; }
            case Cond.ShellComing: return u.Shell is { } s ? $"it lands in {MathF.Max(0, (s.Lands - Tick) * Dt):0.0} seconds" : "none right now";
            case Cond.EnemyDodgedInARow: return Row(Mem[u.Team].Dodged); case Cond.EnemyHeldInARow: return Row(Mem[u.Team].Held); case Cond.EnemyLedInARow: return Row(Mem[u.Team].Led); case Cond.EnemyAimedStraightInARow: return Row(Mem[u.Team].Straight);
            case Cond.Chance: return $"it rolled {u.Coin * 100:0.#}, and needs less than {N(c.Value)}";
            case Cond.FightingFor: return $"{u.EngagedFor:0.0} seconds so far";
            case Cond.NearWall: return NearestSeen(u, 14) == null ? "no enemy to back away from" : Holds(u, c, t) ? "there is one" : "it's clear behind";
        }
        if (c.Kind is Cond.EnemyCharging or Cond.TargetWorn) return NowHorns(u, c, t);
        return NowWords(u, c, t);
    }
}
