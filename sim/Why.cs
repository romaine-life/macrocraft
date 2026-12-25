using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What became of one rule at one instant.</summary>
public enum Verdict { Off, Unread, NotMet, NothingToDo, TargetTaken, Picked, Followed, NotReached }
/// <summary>Whether a condition held, and the live value behind it in words.</summary>
public sealed record CondTruth(bool Holds, string Now);
/// <param name="Conds">One for each condition the player wrote, then one for each thing the action itself needs (<see cref="RuleText.Needs"/>).</param>
public sealed record RuleTruth(Verdict Verdict, CondTruth[] Conds, string Why);

/// <summary>Everything a unit weighed up at one instant: which rules were read, which conditions held, and what it settled on.</summary>
public sealed class Thinking
{
    public int Unit, Team, Target; public UnitKind Kind; public Package? Package;
    /// <summary>The part read below the reflexes, or null when only the player's order or the built-in behaviour counts.</summary>
    public Part? Reading; public Part FollowPart; public int Follow = -1;
    /// <summary>Left alone with a package that then does the same as Attack: how close an enemy has to be. Zero otherwise.</summary>
    public float AloneWithin;
    /// <summary>One plain sentence: what the unit is doing and why.</summary>
    public string Doing = "", TargetIs = "";
    public readonly RuleTruth[][] Rules = [[], [], []];
    public RuleTruth[] this[Part p] => Rules[(int)p];
}

public sealed partial class World
{
    /// <summary>Called for each unit just before it makes up its mind. Used to explain a replay; it must not change anything.</summary>
    public Action<Unit, Unit?>? Watching;
    /// <summary>A distance, with one decimal. Rounding never takes it across the limit it is held against, so what is said cannot contradict the rule.</summary>
    internal static string D(float v, float limit = -1)
    {
        v = MathF.Max(0, v); float r = MathF.Round(v, 1); if (limit >= 0 && (v < limit ? r >= limit : v > limit && r <= limit)) r = v < limit ? MathF.Ceiling(limit * 10 - .001f) / 10 - .1f : MathF.Floor(limit * 10 + .001f) / 10 + .1f;
        return MathF.Max(0, r).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }
    static string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Works out what a unit would do this instant with a package, its own or another, and leaves the unit exactly as it was.</summary>
    public Thinking Think(Unit u, Unit? near, Package? p)
    {
        var (order, target, moveTo, fire, aim, away, awayTick) = (u.Order, u.Target, u.MoveTo, u.Fire, u.Aim, u.AwayDir, u.AwayTick); var queue = u.Queue.ToArray(); var (pack, ruleAt, aimAt) = (u.Package, u.RuleIndex, u.AimIndex); var feet = u.Feet;
        var (hookAim, hookDir, phase, mend, mendFor, field, fuse, events) = (u.HookAim, u.HookDir, u.Phase, u.MendId, u.MendFor, u.FieldWanted, u.Fuse, Events.Count);
        var (keep, keepReflex, wasPart, roused, horn) = (u.Keep, u.KeepReflex, u.RulePart, u.Roused, u.Horn?.Raise ?? 0);
        var w = new Thinking { Unit = u.Id, Team = u.Team, Kind = u.Kind, Package = p }; bool aiming = u.Phase == Phase.Windup, own = ReferenceEquals(p, u.Package);
        try
        {
            if (!own) { u.Package = p; u.Roused = !LikeAttack(u) || SomebodyNear(u, p!, false); }
            if (u.Helpless) { w.Doing = u.HookAim > 0 ? "Aiming its hook. Only a new order from you calls it off." : u.Rope != null ? "Holding on to its hook." : u.HookedBy != 0 ? "Caught by a hook and being dragged in." : "Dazed after being dragged. It can't do anything yet."; Skip(w, p); return w; }
            if (u.Jammed && p != null) { w.Doing = "Its package is switched off by a jammer's field, so it just shoots what comes near."; Skip(w, p); return w; }
            if (p == null) { w.Doing = near == null ? "No package. It does what it's told." : "No package. Besides your orders, " + Plain(u.Kind); return w; }
            bool settled = Weigh(w, u, p, Part.Reflexes, true, aiming);
            if (!settled && aiming) { w.Doing = "In the middle of a shot. Only a dodge can interrupt it."; if (own && u.RuleIndex >= 0) { w.FollowPart = u.RulePart; w.Follow = u.RuleIndex; } settled = true; }
            if (!settled && own && StillAt(u)) { settled = true; w.FollowPart = u.RulePart; w.Follow = u.RuleIndex; if (Get(u.Target) is { } prey && (AboutTarget(p[w.FollowPart][w.Follow].Do) || u.Fire != null)) Note(w, u, prey); }
            Part? part = null; bool far = near == null;
            if (u.Order.Kind is OrderKind.Attack or OrderKind.AttackUnit)
            {
                if (near != null && !settled && u.Order.Kind == OrderKind.AttackUnit && Get(u.Order.Target) == null) { Finish(u); if (!ReferenceEquals(u.Package, pack)) { w.Doing = "Its target is gone, so it switches to the package you had waiting."; Skip(w, p); return w; } }
                if (u.Order.Kind is OrderKind.Attack or OrderKind.AttackUnit) part = Part.Attack; // otherwise a move or a stop was waiting behind that target
            }
            else if (u.Order.Kind == OrderKind.Idle && u.Job == 0)
            {
                part = Part.LeftAlone; if (p.AloneLikeAttack) { part = Part.Attack; w.AloneWithin = p.AloneWithin; }
                far |= !u.Roused;
            }
            if (far && part is { } z && SeesFar(p[z])) { }
            else if (far || (part is { } q && p[q].Count == 0)) { if (!settled) w.Doing = far ? Waits(u, near, p) : part == Part.Attack ? "The Attack part is empty, so it walks up and fights." : "The Left alone part is empty, so it fights whoever comes close."; part = null; }
            // Whatever a kept rule was read from is what the unit is still busy with, even if its orders have run out since.
            if (own && w.FollowPart != Part.Reflexes && u.Keep.Is(w.FollowPart, w.Follow)) part = w.FollowPart;
            w.Reading = part;
            foreach (var x in new[] { Part.Attack, Part.LeftAlone }) settled |= Weigh(w, u, p, x, part == x && !settled, false, settled && part == x, far);
            if (w.Doing != "") return w;
            if (own && KeptAs(u, w.FollowPart, w.Follow) is { Rule: { } k } up) w.Doing = $"Keeping at rule {w.Follow + 1} of {RuleGuide.PartTitle(w.FollowPart)} for {MathF.Max(.1f, up.Left):0.0} more seconds: {RuleText.DescribeAct(new(k.Do) { Value = k.Value, Type = k.Type })}.";
            else if (w.Follow < 0 && far && u.Order.Kind is not (OrderKind.Move or OrderKind.Hold)) w.Doing = Waits(u, near, p);
            else if (w.Follow >= 0) w.Doing = $"Following rule {w.Follow + 1} of {RuleGuide.PartTitle(w.FollowPart)}: {RuleText.DescribeAct(p[w.FollowPart][w.Follow])}.";
            else w.Doing = u.Order.Kind switch { OrderKind.Move => "Moving because it was told to. Only reflexes can interrupt that.", OrderKind.Hold => "Holding its ground because it was told to.", OrderKind.Idle when u.Job == 0 && u.Fights && Handy(u) == null => "Everyone is too far from the spot it guards, so it lets them go.", _ => "No rule fits, so " + Plain(u.Kind) };
            return w;
        }
        finally { u.Feet = feet; if (u.Horn is { } his) his.Raise = horn; (u.Order, u.Target, u.MoveTo, u.Fire, u.Aim, u.AwayDir, u.AwayTick) = (order, target, moveTo, fire, aim, away, awayTick); u.Queue.Clear(); u.Queue.AddRange(queue); (u.Package, u.RuleIndex, u.AimIndex, u.RulePart, u.Keep, u.KeepReflex, u.Roused) = (pack, ruleAt, aimAt, wasPart, keep, keepReflex, roused); (u.HookAim, u.HookDir, u.Phase, u.MendId, u.MendFor, u.FieldWanted, u.Fuse) = (hookAim, hookDir, phase, mend, mendFor, field, fuse); Events.RemoveRange(events, Events.Count - events); }
    }
    /// <summary>For a unit that finished an order in the very step being explained, with a change of package waiting behind it.</summary>
    internal static Thinking Switched(Unit u) { var w = new Thinking { Unit = u.Id, Team = u.Team, Kind = u.Kind, Package = u.Package, Doing = $"That order is done, so it switches to {(u.Package == null ? "no package, as you asked" : "the package you had waiting")}." }; Skip(w, u.Package); return w; }
    /// <summary>Why a unit with a package does nothing with it for now: nobody is in sight, or nobody is close enough while it is left alone.</summary>
    string Waits(Unit u, Unit? near, Package p) => near != null ? $"Left alone, and nobody is within {N(p.AloneWithin)} yet: the nearest is {D(Gap(u, near))} away. So it {(u.GoingBack ? "walks back to where it stopped" : "waits")}."
        : "No enemy in sight, so it " + (u.GoingBack ? "walks back to where it stopped." : u.Order.Kind == OrderKind.Idle ? "stays where it is." : "just follows its orders.");
    static Upkeep KeptAs(Unit u, Part part, int index) => u.KeepReflex.Is(part, index) ? u.KeepReflex : u.Keep.Is(part, index) ? u.Keep : default;
    static void Skip(Thinking w, Package? p) { if (p != null) foreach (var x in Enum.GetValues<Part>()) w.Rules[(int)x] = p[x].Select(r => new RuleTruth(r.On ? Verdict.Unread : Verdict.Off, [], r.On ? "" : "Turned off.")).ToArray(); }

    /// <summary>The same walk down the list as <see cref="Run"/>, keeping notes. True if a rule was followed.</summary>
    bool Weigh(Thinking w, Unit u, Package p, Part part, bool read, bool aiming, bool late = false, bool far = false)
    {
        var up = !ReferenceEquals(p, u.Package) ? default : part == Part.Reflexes ? u.KeepReflex : u.Keep; var kept = up.Rule; var busy = late && ReferenceEquals(p, u.Package) ? KeptAs(u, w.FollowPart, w.Follow) : default; var rules = p[part]; var notes = w.Rules[(int)part] = new RuleTruth[rules.Count]; bool told = u.Order.Kind == OrderKind.AttackUnit && Get(u.Order.Target) != null; Unit? target = told ? Get(u.Order.Target) : null; bool aimed = told, done = false;
        target ??= Handy(u);
        if (read && target != null) Note(w, u, target);
        for (int i = 0; i < rules.Count; i++)
        {
            var r = rules[i]; if (!r.On) { notes[i] = new(Verdict.Off, [], "Turned off."); continue; }
            bool stays = ReferenceEquals(r, kept) && (part != Part.Reflexes || (!done && w.Follow < 0));
            if (!read && !late && !stays) { notes[i] = new(Verdict.Unread, [], ""); continue; }
            var needs = RuleText.Needs(r); var conds = new CondTruth[r.When.Count + needs.Length]; bool ok = true, able = true; for (int c = 0; c < r.When.Count; c++) { bool h = Holds(u, r.When[c], target, rules, i); ok &= h; conds[c] = new(h, Now(u, r.When[c], target, rules, i)); }
            for (int c = 0; c < needs.Length; c++) { var x = Able(u, r, needs[c], target); able &= x.Holds; conds[r.When.Count + c] = x; }
            RuleTruth Say(Verdict v, string why) => new(v, conds, why); string left = $"{MathF.Max(.1f, up.Left):0.0} more seconds";
            if (stays && !aiming)
            {
                // Its conditions no longer matter: it goes on until the time is up.
                if (part == Part.Reflexes) { if (target != null) u.Target = target.Id; if (Do(u, r, target)) { done = true; w.FollowPart = part; w.Follow = i; } }
                notes[i] = w.Follow == i && w.FollowPart == part ? Say(Verdict.Followed, $"Keeping at it for {left}. Only a reflex, a new order or a new package stops it sooner{(AboutTarget(r.Do) ? ", or losing its target" : "")}.") : Say(Verdict.NothingToDo, $"Still on for {left}, " + (w.Follow >= 0 ? "but a reflex goes first." : "with nothing to do right now.")); continue;
            }
            if (late && busy.Rule != null) { notes[i] = Say(Verdict.NotReached, $"Not read: it's keeping at rule {busy.Index + 1}{(busy.Part == part ? "" : " of " + RuleGuide.PartTitle(busy.Part))} for {MathF.Max(.1f, busy.Left):0.0} more seconds."); continue; }
            if (far && !done && !late && !SeesFar(r)) { notes[i] = new(Verdict.Unread, [], w.AloneWithin > 0 && _seen[u.Team].Count > 0 ? "Nobody is close enough yet, so this one waits." : "Nobody is in sight, so this one waits."); continue; }
            if (done || late) { notes[i] = Say(Verdict.NotReached, late ? "Not reached: something more urgent came first." : "Not reached: a rule above was followed first."); continue; }
            if (aiming && r.Do is not (Act.Dodge or Act.Sidestep)) { notes[i] = Say(Verdict.NotReached, "In the middle of a shot. Only a dodge can interrupt it."); continue; }
            if (r.IsAim && aimed) { notes[i] = Say(Verdict.TargetTaken, told ? "Not needed: you told it who to attack." : "Not needed: an Aim rule above already picked a target."); continue; }
            if (!ok) { notes[i] = Say(Verdict.NotMet, ""); continue; }
            if (r.IsAim) { var t = PickAim(u, r); if (t == null) notes[i] = Say(able ? Verdict.NothingToDo : Verdict.NotMet, able ? "Nobody fits, so the next Aim rule is tried." : ""); else { target = t; aimed = true; far = false; Note(w, u, t); notes[i] = Say(Verdict.Picked, $"Picked the {w.TargetIs}."); } continue; }
            if (target != null) u.Target = target.Id;
            if (Do(u, r, target)) { done = true; w.FollowPart = part; w.Follow = i; notes[i] = Say(Verdict.Followed, "This is what it's doing."); } else notes[i] = able ? Say(Verdict.NothingToDo, "It fits, but " + Idle(r.Do, u, target) + ", so the next rule is tried.") : Say(Verdict.NotMet, "");
        }
        return done;
    }
    static void Note(Thinking w, Unit u, Unit t) { w.Target = t.Id; w.TargetIs = $"{t.Looks.ToString().ToLowerInvariant()} {D(Gap(u, t))} away"; }

    static string Plain(UnitKind k) => k switch { UnitKind.Medic => "it mends whoever is hurt nearby.", UnitKind.Jammer => "it stays with its orders.", UnitKind.Keg => "it runs at the nearest enemy.", _ => "it does the obvious: walks up and fights." };
    /// <summary>Why an action did nothing although everything its sentence asks for was true.</summary>
    static string Idle(Act a, Unit u, Unit? t) => a switch
    {
        Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.Chase or Act.Surround or Act.Flank when t == null && u.Posted => "everyone is too far from the spot it guards",
        Act.BackAway => "whoever is near can do no harm, or there's nowhere left to go", Act.Spread => "there is no room to move", Act.Dodge => "the shell won't reach it where it stands, or there's no way out", Act.LightFuse => "only kegs have a fuse", Act.Surround => "it doesn't fight up close",
        Act.ThrowHook or Act.ThrowHookAhead => u.Kind != UnitKind.Harpooner ? "it has no hook" : "it can't throw right now", Act.MendWorst or Act.MendNearest or Act.MendType or Act.MendSame => u.Kind != UnitKind.Medic ? "only medics can mend" : "it can't mend right now",
        Act.RaiseField or Act.LowerField => "only jammers have a field", Act.Shoot or Act.ShootAhead or Act.ShootStraight => "it has nobody to attack", Act.ShootInRange => "it can't shoot", Act.BackToSpot => "a friend is standing in its place", Act.GetInFront => "it's already in the way", Act.BlowHorn => "its captain can't blow right now", _ => "there's nothing to do",
    };

    /// <summary>Whether something an action needs is true right now, and the live value behind it. Kept in step with <see cref="Do"/> by a test.</summary>
    CondTruth Able(Unit u, Rule r, RuleText.Need need, Unit? t)
    {
        string Away(Unit x, float limit = -1) => $"{D(Gap(u, x), limit)} away"; bool can;
        switch (r.Do)
        {
            case Act.AimType: { var e = PickAim(u, r); return new(e != null, e == null ? NearestSeen(u, 99, r.Type) is { } x && TooFar(u, x) ? OffLeash(u, x) ? "too far from the spot it guards" : "too far away" : "none in sight" : $"the nearest is {Away(e)}"); }
            case Act.AimWithSquad: { var e = PickAim(u, r); return new(e != null, e == null ? "nobody is yet" : $"most are on the {e.Looks.ToString().ToLowerInvariant()} {Away(e)}"); }
            case Act.AimFarthest: { var e = PickAim(u, r); return new(e != null, e == null ? NearestSeen(u, 99) is { } n ? $"the nearest is {Away(n)}" : "none in sight" : $"the farthest is {Away(e)}"); }
            case Act.AimFinishable: { var e = PickAim(u, r); return new(e != null, e == null ? _seen[u.Team].Exists(x => x.Alive && !x.S.Building && !TooFar(u, x) && x.LooksHp <= u.S.Damage && Gap(u, x) <= AimReach(u)) ? "a shield covers whoever is that hurt" : "nobody in range is that hurt" : $"the {e.Looks.ToString().ToLowerInvariant()} has {MathF.Ceiling(e.LooksHp):0} health left"); }
            case Act.Chase: return t == null ? new(false, "it has no target") : new(Gap(u, t) > MathF.Max(0.05f, r.Value), $"it's {Away(t, MathF.Max(0.05f, r.Value))}");
            case Act.BackAway: { var e = NearestSeen(u, 99, null, true); return new(e != null && Gap(u, e) <= r.Value, e == null ? "none in sight" : $"the nearest is {Away(e, r.Value)}"); }
            case Act.BackToSquad:
            {
                Vector2 m = default; int n = 0; foreach (var o in Units) if (o != u && o.Team == u.Team && !o.S.Building && Gap(u, o) < 14) { m += o.Pos; n++; }
                if (n == 0) return new(false, "there is nobody left to go to"); m /= n; var e = NearestSeen(u, 14); if (e != null) m += Dir(m - e.Pos) * 2.5f; float d = Vector2.Distance(m, u.Pos); return new(d >= 0.7f, d < 0.7f ? "it's right there" : $"it's {D(d)} away");
            }
            case Act.BackToStart: { float d = Vector2.Distance(u.Pos, u.Start); return new(d >= 0.7f, d < 0.7f ? "it's there" : $"it's {D(d)} away"); }
            case Act.Dodge: can = u.Shell is { } s && UnderShell(u, s); return new(can, can ? $"it lands in {MathF.Max(0, (u.Shell!.Lands - Tick) * Dt):0.0} seconds" : u.Shell != null ? "it will miss" : "none right now");
            case Act.Regroup:
            {
                int n = 1; float far = 0; foreach (var o in Units) if (o != u && o.Team == u.Team && !o.S.Building && o.Kind != UnitKind.Worker && Gap(u, o) < 14) { n++; far = MathF.Max(far, Gap(u, o)); }
                float room = 1.2f + 0.8f * MathF.Sqrt(n); return n < 2 ? new(false, "there is nobody to wait for") : new(far >= room, $"the farthest friend is {D(far, room)} away, and up to {N(MathF.Round(room, 1))} is close enough");
            }
            case Act.Spread: { Unit? c = null; float bd = float.MaxValue; foreach (var o in Units) if (o != u && o.Team == u.Team) { float d = Gap(u, o); if (d < bd) { bd = d; c = o; } } return new(c != null && bd < r.Value, c == null ? "there is nobody else" : $"the nearest is {Away(c, r.Value)}"); }
            case Act.Flank: { if (t == null) return new(false, "it has no target"); can = Vector2.Dot(new(MathF.Cos(t.Facing), MathF.Sin(t.Facing)), Dir(u.Pos - t.Pos)) >= -0.25f; return new(can, can ? "it's in front or beside it" : "it's behind it now"); }
            case Act.Continue: can = u.Order.Kind is not (OrderKind.Idle or OrderKind.Hold); return new(can, can ? "it does" : u.Order.Kind == OrderKind.Hold ? "it was told to hold" : "it has none");
            case Act.Sidestep: can = HookAtMe(u, out _, out _); return new(can, can ? "it would be hit where it stands" : "none right now");
            case Act.ThrowHook: case Act.ThrowHookAhead:
                if (need.Said == Cond.AbilityReady) return new(u.Kind == UnitKind.Harpooner && u.AbilityLeft <= 0, u.Kind != UnitKind.Harpooner ? "it has no hook" : u.AbilityLeft > 0 ? $"ready in {u.AbilityLeft:0.0} seconds" : "it's ready");
                return t == null ? new(false, "it has no target") : new(Gap(u, t) <= u.S.Reach - 0.3f, $"it's {Away(t, u.S.Reach - 0.3f)}, and the hook reaches {N(MathF.Max(0, u.S.Reach - 0.3f))}");
            case Act.MendWorst: case Act.MendNearest: case Act.MendType:
            { if (u.Kind != UnitKind.Medic) return new(false, "only medics can mend"); if (u.Out) return new(false, "its bandages are used up"); var f = Patient(u, MendSearch, r.Do != Act.MendNearest, r.Do == Act.MendType ? r.Type : null); return new(f != null, f == null ? "nobody is" : $"a {f.Kind.ToString().ToLowerInvariant()} is at {f.HpShare * 100:0}%"); }
            case Act.MendSame: { var f = Get(u.MendId); can = u.Kind == UnitKind.Medic && CanMend(u, f); return new(can, can ? $"it's at {f!.HpShare * 100:0}%" : u.Out ? "its bandages are used up" : "it isn't mending anyone who needs it"); }
            case Act.RaiseField: can = u.Kind == UnitKind.Jammer && u.Field < 1; return new(can, u.Kind != UnitKind.Jammer ? "it has no field" : can ? $"it's {u.Field * 100:0}% up" : "it's up");
            case Act.ShootInRange:
                if (need.Said == Cond.WeaponReady) return new(u.Reload <= 0, u.Reload > 0 ? $"ready in {MathF.Max(.1f, u.Reload):0.0} seconds" : "it's ready");
                { var e = InReach(u, t); return new(e != null, e != null ? $"the {e.Looks.ToString().ToLowerInvariant()} {Away(e)} is" : NearestSeen(u, 99) is { } n ? $"the nearest is {Away(n)}" : "none in sight"); }
            case Act.BackToSpot: { float d = Vector2.Distance(u.Pos, u.Place); return new(d >= 0.7f, d < 0.7f ? "it's there" : $"it's {D(d)} away"); }
            case Act.GetInFront: return t == null ? new(false, "it has no target") : new(t.Vel.LengthSquared() >= 1, t.Vel.LengthSquared() >= 1 ? "it is" : "it isn't going anywhere");
            case Act.AimAttackers: { var e = PickAim(u, r); return new(e != null, e == null ? "nobody is" : $"by the {e.Looks.ToString().ToLowerInvariant()} {Away(e)}"); }
            case Act.AimShared: { var e = PickAim(u, r); return new(e != null, e == null ? NearestSeen(u, 99) is { } x && TooFar(u, x) ? OffLeash(u, x) ? "everyone is too far from the spot it guards" : "everyone is too far away" : "nobody in sight is free" : $"the nearest is {Away(e)}, with {Aiming(u)[e.Id]} of the others on it"); }
            case Act.AimNearBase: return new(HasBase(u.Team), HasBase(u.Team) ? "we do" : "we don't here");
            case Act.LowerField: can = u.Kind == UnitKind.Jammer && u.FieldWanted; return new(can, can ? "it is" : u.Kind != UnitKind.Jammer ? "it has no field" : "it's down already");
            case Act.BlowHorn: return AbleHorn(u);
        }
        return new(true, "");
    }

    /// <summary>The live value a condition looks at.</summary>
    string Now(Unit u, Condition c, Unit? t, List<Rule>? rules = null, int at = 0)
    {
        string Row(int n) => n == 0 ? "none so far" : $"{n} in a row so far"; string Away(Unit x, float limit = -1) => $"{D(Gap(u, x), limit)} away";
        switch (c.Kind)
        {
            case Cond.WeaponReady: case Cond.Reloading: return u.Reload <= 0 ? "ready to fire" : $"{MathF.Max(.1f, u.Reload):0.0} seconds of reloading left";
            case Cond.MovedSinceShot: return u.MovedSinceShot > 50 ? "hasn't fired yet" : $"moved {D(u.MovedSinceShot, T.RecoilClearDistance)}, needs {N(T.RecoilClearDistance)}";
            case Cond.HealthBelow: case Cond.HealthAbove: return $"it's at {u.HpShare * 100:0}%";
            case Cond.TargetedBy: return $"{u.AttackersNow} now";
            case Cond.EnemyWithin: case Cond.NoEnemyWithin: return NearestSeen(u, 99, c.Type) is { } e ? $"the nearest is {Away(e, c.Value)}" : "none in sight";
        }
        if (t == null && c.Kind is Cond.TargetWithin or Cond.TargetBeyond or Cond.TargetIs or Cond.TargetHealthBelow or Cond.TargetComingAtMe or Cond.SurroundedOn or Cond.TargetClear or Cond.TargetCrowd) return "it has no target";
        switch (c.Kind)
        {
            case Cond.TargetWithin: case Cond.TargetBeyond: return $"it's {Away(t!, c.Value)}";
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
            case Cond.WeOutnumber: case Cond.TheyOutnumber: { float r = Ratio(u, c.Within); return r >= 99 ? "no enemies that near" : c.Kind == Cond.WeOutnumber ? $"we are {D(r, c.Value)} times as strong" : r <= .01f ? "we have nothing that near" : $"they are {D(1 / r, c.Value)} times as strong"; }
            case Cond.ShellComing: return u.Shell is { } s ? $"it lands in {MathF.Max(0, (s.Lands - Tick) * Dt):0.0} seconds" : "none right now";
            case Cond.EnemyDodgedInARow: return Row(Mem[u.Team].Dodged); case Cond.EnemyHeldInARow: return Row(Mem[u.Team].Held); case Cond.EnemyLedInARow: return Row(Mem[u.Team].Led); case Cond.EnemyAimedStraightInARow: return Row(Mem[u.Team].Straight);
            case Cond.Chance: return $"it rolled {Flip(u, rules, at) * 100:0.#}, and needs less than {N(c.Value)}";
            case Cond.FightingFor: return $"{u.EngagedFor:0.0} seconds so far";
            case Cond.NearWall: return NearestSeen(u, 14) == null ? "no enemy to back away from" : Holds(u, c, t) ? "there is one" : "it's clear behind";
        }
        if (c.Kind is Cond.EnemyCharging or Cond.TargetWorn) return NowHorns(u, c, t);
        return NowWords(u, c, t);
    }
}
