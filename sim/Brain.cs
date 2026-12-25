using System.Numerics;
namespace Macrocraft.Sim;

// How a unit decides what to do: the player's order first, then its package, then built-in behaviour.
public sealed partial class World
{
    void Decide(Unit u)
    {
        var near = NearestSeen(u, u.S.Sight + 2); StandGuard(u);
        if (near != null) { u.SinceEnemy = 0; u.EngagedFor += Dt; } else { u.SinceEnemy += Dt; if (u.SinceEnemy > 3) u.EngagedFor = 0; }
        Notice(u, near);
        Watching?.Invoke(u, near);
        if (u.Helpless) { u.RuleIndex = u.AimIndex = -1; return; }
        // Never break off a shot already being aimed, except for a dodge reflex.
        bool aiming = u.Phase == Phase.Windup; if (!aiming) u.Aim = ShotAim.Normal;
        int keepRule = u.RuleIndex, keepAim = u.AimIndex; var keepPart = u.RulePart;
        u.RuleIndex = u.AimIndex = -1;

        if (u.Package is { } p && !u.Jammed)
        {
            if (p.Reflexes.Count > 0 && Run(u, p.Reflexes, Part.Reflexes, aiming)) return;
            if (aiming) { (u.RuleIndex, u.AimIndex, u.RulePart) = (keepRule, keepAim, keepPart); return; }
            if (StillAt(u)) { StayNear(u); return; }
            if (near != null)
            {
                if (u.Order.Kind is OrderKind.Attack or OrderKind.AttackUnit)
                {
                    // If a change of package was waiting behind that target, it starts on the new one next step.
                    if (u.Order.Kind == OrderKind.AttackUnit && Get(u.Order.Target) == null) { Finish(u); if (!ReferenceEquals(u.Package, p)) return; }
                    if (u.Order.Kind is OrderKind.Attack or OrderKind.AttackUnit && Run(u, p.Attack, Part.Attack, false)) return;
                }
                else if (u.Order.Kind == OrderKind.Idle && u.Job == 0 && Alone(u, p, !u.Roused)) return;
            }
            // With nobody in sight, only the rules that look elsewhere count: at its spot, its base, its friends and the other squads.
            else if (u.Order.Kind is OrderKind.Attack or OrderKind.AttackUnit ? SeesFar(p.Attack) && Run(u, p.Attack, Part.Attack, false, true) : u.Order.Kind == OrderKind.Idle && u.Job == 0 && Alone(u, p, true)) return;
        }
        else if (aiming) return;
        if (OwnTrade(u)) return;

        switch (u.Order.Kind)
        {
            case OrderKind.Move: Walk(u); break;
            case OrderKind.Hold: { if (PickDefault(u, u.S.Range, true) is { } t) { u.Target = t.Id; u.Fire = t; } break; }
            case OrderKind.AttackUnit:
            {
                var t = Get(u.Order.Target);
                if (t == null) { Finish(u); break; }
                if (Sees(u, t)) Engage(u, t); else u.MoveTo = t.Pos;
                break;
            }
            case OrderKind.Attack:
            {
                var t = (u.AimIndex >= 0 ? Get(u.Target) : null) ?? Keep(u) ?? PickDefault(u, u.S.Sight);
                if (t != null) Engage(u, t); else Walk(u);
                break;
            }
            default:
            {
                if (u.Job != 0 || u.Kind == UnitKind.Worker) break;
                StandGuard(u); var t = u.Roused ? Keep(u) ?? PickDefault(u, MathF.Max(Stung(u) ? u.S.Sight : Notices(u), u.S.Range)) : null;
                if (t != null) Engage(u, t); else GoBack(u);
                break;
            }
        }
    }

    /// <summary>Without a package, a unit sticks to a target it can reach.</summary>
    Unit? Keep(Unit u) { var t = Get(u.Target); return t != null && t.Team != u.Team && Gap(u, t) <= u.S.Range + 1.5f && Sees(u, t) && !t.S.Building && !TooFar(u, t) ? t : null; }

    /// <param name="fromHere">Only somebody it can hit from where it stands: not behind a wall, and not too close for a lobber.</param>
    Unit? PickDefault(Unit u, float within, bool fromHere = false)
    {
        Unit? best = null; float bs = float.MaxValue; var seen = _seen[u.Team]; var gaps = Gaps(u);
        for (int i = 0; i < gaps.Length; i++)
        {
            float d = gaps[i]; if (d > within) continue; var e = seen[i]; if (!e.Alive || TooFar(u, e)) continue;
            float s = d + (e.S.Building && !e.Fights ? 30 : 0) + (e.Fights || e.Kind == UnitKind.Decoy ? 0 : 3); if (s < bs && (!fromHere || CanHit(u, e))) { bs = s; best = e; }
        }
        return best;
    }

    void Engage(Unit u, Unit t)
    {
        u.Target = t.Id;
        if (!u.Fights) { if (Gap(u, t) > 5) u.MoveTo = t.Pos; return; }
        float g = Gap(u, t);
        if (CanHit(u, t)) u.Fire = t;
        else if (g < u.S.MinRange) u.MoveTo = u.Pos + Away(u) * 2;
        else u.MoveTo = WayIn(u, t);
    }

    // ---------------------------------------------------------------- packages

    /// <summary>Runs a rule list top to bottom. Aim rules set the target; the first Do rule that can act wins.</summary>
    /// <param name="far">Nobody is in sight: skip rules that do not look elsewhere, until one that does has picked a target.</param>
    bool Run(Unit u, List<Rule> rules, Part part, bool aiming, bool far = false)
    {
        Unit? target = u.Order.Kind == OrderKind.AttackUnit ? Get(u.Order.Target) : null; var kept = KeptIn(u, part);
        bool aimed = target != null;
        target ??= Handy(u);
        for (int i = 0; i < rules.Count; i++)
        {
            var r = rules[i]; if (!r.On || (far && !SeesFar(r))) continue;
            if (r.IsAim && (aimed || aiming)) continue;
            if (aiming && r.Do is not (Act.Dodge or Act.Sidestep)) continue;
            // A reflex it is keeping up goes on, whatever its conditions say by now.
            bool ok = true; if (!ReferenceEquals(r, kept)) foreach (var c in r.When) if (!Holds(u, c, target, rules, i)) { ok = false; break; }
            if (!ok) continue;
            if (r.IsAim) { var t = PickAim(u, r); if (t != null) { target = t; aimed = true; far = false; u.AimIndex = i; } continue; }
            if (target != null) u.Target = target.Id;
            if (Do(u, r, target))
            {
                if (aiming) { u.Phase = Phase.Ready; u.Reload = 0; }
                u.RulePart = part; u.RuleIndex = i; if (r.For > 0 && !ReferenceEquals(r, kept)) KeepAt(u, r, part, i); return true;
            }
        }
        // No Do rule applied, but the choice of target still holds for whatever the unit does by itself.
        if (aimed && !aiming && u.AimIndex >= 0) u.Target = target!.Id;
        return false;
    }

    int Count(Unit u, float within, UnitKind? type, bool friends)
    {
        int n = 0;
        if (friends) { foreach (int k in Around(u, within)) if (Units[k] is var o && o != u && o.Team == u.Team && !o.S.Building && (type == null || o.Kind == type) && Gap(u, o) <= within) n++; return n; }
        var seen = _seen[u.Team]; var gaps = Gaps(u); for (int i = 0; i < gaps.Length; i++) if (gaps[i] <= within && seen[i] is var o && o.Alive && (type == null || o.Looks == type)) n++;
        return n;
    }

    float Ratio(Unit u, float within)
    {
        float us = 0, them = 0;
        foreach (int k in Around(u, within)) if (Units[k] is var o && o.Team == u.Team && !o.S.Building && o.Kind != UnitKind.Worker && Gap(u, o) <= within) us += o.S.Cost * o.HpShare;
        var seen = _seen[u.Team]; var gaps = Gaps(u); for (int i = 0; i < gaps.Length; i++) if (gaps[i] <= within && seen[i] is var o && o.Alive && !o.S.Building) them += (o.Kind == UnitKind.Decoy ? T[UnitKind.Lobber].Cost : o.S.Cost) * o.LooksHpShare;
        return them <= 0 ? 99 : us / them;
    }

    /// <summary>
    /// The coin a rule asks, from 0 to 1 and the same until the next shot. Every rule in a list flips its own: with one coin for all of them, the second of two rules with the
    /// same chance would never come up.
    /// </summary>
    static float Flip(Unit u, List<Rule>? rules, int at)
    {
        uint n = 0; for (int i = 0; rules != null && i < at; i++) if (rules[i].On && rules[i].When.Exists(c => c.Kind == Cond.Chance)) n++; if (n == 0) return u.Coin;
        uint h = BitConverter.SingleToUInt32Bits(u.Coin) + n * 0x9E3779B9u; h = (h ^ h >> 16) * 0x85EBCA6Bu; h = (h ^ h >> 13) * 0xC2B2AE35u; return ((h ^ h >> 16) >> 8) / 16777216f;
    }

    /// <param name="rules">The list that this condition is read from, and at which rule.</param>
    bool Holds(Unit u, Condition c, Unit? t, List<Rule>? rules = null, int at = 0)
    {
        float v = c.Value;
        switch (c.Kind)
        {
            case Cond.Always: return true;
            case Cond.WeaponReady: return u.Reload <= 0;
            case Cond.Reloading: return u.Reload > 0;
            case Cond.MovedSinceShot: return u.MovedSinceShot >= T.RecoilClearDistance;
            case Cond.HealthBelow: return u.HpShare * 100 < v;
            case Cond.HealthAbove: return u.HpShare * 100 > v;
            case Cond.TargetedBy: return u.AttackersNow >= v;
            case Cond.EnemyWithin: return NearestSeen(u, v, c.Type) != null;
            case Cond.NoEnemyWithin: return NearestSeen(u, v, c.Type) == null;
            case Cond.TargetWithin: return t != null && Gap(u, t) <= v;
            case Cond.TargetBeyond: return t != null && Gap(u, t) > v;
            case Cond.TargetIs: return t != null && (c.Type == null || t.Looks == c.Type);
            case Cond.TargetHealthBelow: return t != null && t.LooksHpShare * 100 < v;
            case Cond.TargetComingAtMe: return t != null && t.Vel != default && Vector2.Dot(Dir(t.Vel), Dir(u.Pos - t.Pos)) > 0.7f;
            case Cond.EnemiesSeen: return Count(u, c.Within, c.Type, false) >= v;
            case Cond.FewerEnemiesThan: return Count(u, c.Within, c.Type, false) < v;
            case Cond.AlliesNear: return Count(u, c.Within, c.Type, true) >= v;
            case Cond.FewerAlliesThan: return Count(u, c.Within, c.Type, true) < v;
            case Cond.WeOutnumber: return Ratio(u, c.Within) >= v;
            case Cond.TheyOutnumber: return Ratio(u, c.Within) <= 1 / MathF.Max(0.01f, v);
            case Cond.SurroundedOn: return t != null && Sides(t) >= v;
            case Cond.ShellComing: return u.Shell != null;
            case Cond.EnemyDodgedInARow: return Mem[u.Team].Dodged >= v;
            case Cond.EnemyHeldInARow: return Mem[u.Team].Held >= v;
            case Cond.EnemyLedInARow: return Mem[u.Team].Led >= v;
            case Cond.EnemyAimedStraightInARow: return Mem[u.Team].Straight >= v;
            case Cond.Chance: return Flip(u, rules, at) * 100 < v;
            case Cond.FightingFor: return u.EngagedFor >= v;
            case Cond.NearWall: { var e = NearestSeen(u, 14); if (e == null) return false; var p = u.Pos + Dir(u.Pos - e.Pos) * v; return Map.Blocked(p, u.S.Radius) || !Map.Clear(u.Pos, p, u.S.Radius * 0.9f); }
        }
        return HoldsMore(u, c, t) || HoldsWords(u, c, t) || HoldsHorns(u, c, t);
    }

    /// <summary>For aiming, somebody a step away counts as in range.</summary>
    static float AimReach(Unit u) => MathF.Max(u.S.Range, 1.5f) + 1f;
    Unit? PickAim(Unit u, Rule r)
    {
        if (r.Do == Act.AimCrowd) return PickCrowd(u); if (r.Do >= Act.AimAttackers) return PickMore(u, r);
        if (r.Do == Act.AimWithSquad)
        {
            Unit? top = null; int tn = 0; var those = _seen[u.Team]; var gap = Gaps(u); var hunters = Hunters(u, 10);
            for (int i = 0; i < gap.Length; i++)
            {
                if (gap[i] > u.S.Range + 2) continue; var e = those[i]; if (!e.Alive || TooFar(u, e)) continue; int n = hunters[e.Id];
                if (n > tn || (n == tn && top != null && e.Id < top.Id)) { tn = n; top = e; }
            }
            WipeHunters(u, 10); return tn > 0 ? top : null;
        }
        Unit? best = null; float bs = float.MaxValue; float reach = AimReach(u); var seen = _seen[u.Team]; var gaps = Gaps(u);
        for (int i = 0; i < gaps.Length; i++)
        {
            var e = seen[i]; if (!e.Alive || (e.S.Building && !e.Fights && r.Type != e.Kind) || TooFar(u, e)) continue; float d = gaps[i], s;
            // Prefer what can be hit now; only look farther when nothing is in reach.
            float far = d > reach ? 100 + d * 10 : 0;
            switch (r.Do)
            {
                case Act.AimNearest: s = d; break;
                case Act.AimWeakest: s = far + e.LooksHp * 0.1f + d * 0.01f; break;
                case Act.AimMostDangerous: s = far - e.S.Threat * 5 + d * 0.1f; break;
                case Act.AimType: if (r.Type != null && e.Looks != r.Type) continue; s = d; break;
                case Act.AimFarthest: if (d > reach) continue; s = -d; break;
                case Act.AimFinishable: if (d > reach || e.LooksHp > u.S.Damage || e.LooksHp > Takes(u, e)) continue; s = d; break;
                default: continue;
            }
            if (e.Id == u.Target) s -= 0.35f; // a little loyalty stops flicking between equals
            if (s < bs) { bs = s; best = e; }
        }
        return best;
    }

    bool Do(Unit u, Rule r, Unit? t)
    {
        switch (r.Do)
        {
            case Act.Shoot: case Act.ShootStraight: case Act.ShootAhead:
                if (t == null || !u.Fights) return false;
                u.Aim = r.Do != Act.ShootAhead ? ShotAim.Straight : r.Value > 0 ? ShotAim.JumpBack : ShotAim.Ahead; Engage(u, t); return true;
            case Act.Chase:
                if (t == null || Gap(u, t) <= MathF.Max(0.05f, r.Value)) return false;
                u.MoveTo = t.Pos; return true;
            case Act.BackAway:
            {
                var e = NearestSeen(u, r.Value, null, true); if (e == null) return false;
                var d = Away(u, r.Value); if (d == default) return false;
                u.MoveTo = u.Pos + d * 2; return true;
            }
            case Act.BackToSquad:
            {
                Vector2 m = default; int n = 0;
                foreach (int k in Around(u, 14)) if (Units[k] is var o && o != u && o.Team == u.Team && !o.S.Building && Gap(u, o) < 14) { m += o.Pos; n++; }
                if (n == 0) return false; m /= n;
                // Aim for the far side of the squad from the enemy.
                var e = NearestSeen(u, 14); if (e != null) m += Dir(m - e.Pos) * 2.5f;
                if (Vector2.Distance(m, u.Pos) < 0.7f) return false; u.MoveTo = Map.Clamp(m, u.S.Radius); return true;
            }
            case Act.BackToStart: if (Vector2.Distance(u.Pos, u.Start) < 0.7f) return false; u.MoveTo = u.Start; return true;
            case Act.HoldStill: return true;
            case Act.Dodge:
            {
                if (u.Shell is not { } s) return false;
                var from = u.Pos - s.VictimAt; var dir = from.Length() < 0.35f ? Dir(s.VictimAt - s.Src) : Dir(from);
                if (!UnderShell(u, s)) return false;
                // Straight out of the blast if there is room, and not into another one unless every way leads there.
                for (int k = 0; k < 16; k++)
                {
                    float a = (k % 8 + 1) / 2 * 0.6f * ((k & 1) == 0 ? 1 : -1); var dd = Rotate(dir, a); var to = u.Pos + dd * 1.8f;
                    if (Map.Blocked(to, u.S.Radius) || (k < 8 && IntoAnother(u, s, to))) continue;
                    u.MoveTo = u.Pos + dd * 2; return true;
                }
                return false;
            }
            case Act.Surround: return TakeSide(u, t);
            case Act.Regroup:
            {
                Vector2 m = u.Pos; int n = 1; float far = 0;
                foreach (var o in Units) if (o != u && o.Team == u.Team && !o.S.Building && o.Kind != UnitKind.Worker && Gap(u, o) < 14) { m += o.Pos; n++; far = MathF.Max(far, Gap(u, o)); }
                m /= n; if (n < 2 || far < 1.2f + 0.8f * MathF.Sqrt(n)) return false;
                if (Vector2.Distance(m, u.Pos) > 1.2f) u.MoveTo = m; return true;
            }
            case Act.Spread:
            {
                Unit? c = null; float bd = r.Value;
                foreach (int k in Around(u, r.Value)) if (Units[k] is var o && o != u && o.Team == u.Team) { float d = Gap(u, o); if (d < bd) { bd = d; c = o; } }
                if (c == null) return false; var dir = Dir(u.Pos - c.Pos); if (dir == default) dir = Rotate(new(1, 0), u.Id);
                if (Map.Blocked(u.Pos + dir * 0.6f, u.S.Radius)) return false;
                u.MoveTo = u.Pos + dir; return true;
            }
            case Act.Flank:
            {
                if (t == null) return false;
                var face = new Vector2(MathF.Cos(t.Facing), MathF.Sin(t.Facing)); var rel = Dir(u.Pos - t.Pos);
                if (Vector2.Dot(face, rel) < -0.25f) return false;
                u.MoveTo = Orbit(u, t, MathF.Atan2(-face.Y, -face.X)); return true;
            }
            case Act.Continue: if (u.Order.Kind is OrderKind.Idle or OrderKind.Hold) return false; if (u.Order.Kind == OrderKind.AttackUnit) u.MoveTo = Get(u.Order.Target)?.Pos; else Walk(u); return true;
        }
        return DoMore(u, r, t) || DoWords(u, r, t);
    }

    /// <summary>Whether another shell than this one is about to land there.</summary>
    static bool IntoAnother(Unit u, Shell s, Vector2 to) { foreach (var o in u.Incoming) if (o != s && Vector2.Distance(to, o.VictimAt) < o.Splash + u.S.Radius) return true; return false; }

    /// <summary>Sixteen directions all the way round.</summary>
    static readonly Vector2[] Compass = Enumerable.Range(0, 16).Select(k => Rotate(new(1, 0), k * MathF.Tau / 16)).ToArray();
    static Vector2 Rotate(Vector2 v, float a) { float c = MathF.Cos(a), s = MathF.Sin(a); return new(v.X * c - v.Y * s, v.X * s + v.Y * c); }

    /// <summary>A step around the target toward the given side of it, keeping just outside its body.</summary>
    Vector2 Orbit(Unit u, Unit t, float angle)
    {
        float now = MathF.Atan2(u.Pos.Y - t.Pos.Y, u.Pos.X - t.Pos.X), d = Wrap(angle - now), ring = u.S.Radius + t.S.Radius + MathF.Max(u.S.Range * 0.6f, 0.15f);
        float dist = Vector2.Distance(u.Pos, t.Pos);
        if (dist > ring + 4) return t.Pos + Rotate(new(1, 0), angle) * ring;
        if (MathF.Abs(d) > 0.5f) { ring += 0.7f; // clear of those who already stand and fight
            now += Math.Clamp(d, -0.6f, 0.6f); } else now = angle;
        return Map.Clamp(t.Pos + new Vector2(MathF.Cos(now), MathF.Sin(now)) * ring + t.Vel * 0.2f, u.S.Radius);
    }

    readonly List<(float Gap, Unit U)> _mates = new();
    /// <summary>
    /// The sides of the target are shared out evenly among everyone who goes for it. Whoever is closest keeps its place, and the others, nearest first,
    /// take the free side that is the shortest way round. A side once chosen is kept, or two units would swap theirs for ever as they pass each other.
    /// </summary>
    bool TakeSide(Unit u, Unit? t)
    {
        if (t == null) return false;
        var mates = _mates; mates.Clear();
        foreach (var o in Units) if (o.Team == u.Team && o.S.Range < 2 && (o == u || o.Target == t.Id) && Gap(o, t) is var g && g < 7) mates.Add((g, o));
        mates.Sort((x, y) => x.Gap != y.Gap ? x.Gap.CompareTo(y.Gap) : x.U.Id.CompareTo(y.U.Id)); int me = mates.FindIndex(m => m.U == u); if (me < 0) return false;
        // No more than six fit round a target. The rest go for whoever else is near instead of pushing from behind.
        float body = 0; foreach (var m in mates) body += m.U.S.Radius / mates.Count; int fit = Math.Clamp((int)(MathF.PI / MathF.Asin(MathF.Min(1, (body + 0.02f) / (body + t.S.Radius + u.S.Range * 0.5f)))), 1, 6);
        if (me >= fit)
        {
            Unit? other = null; float og = 6; var seen = _seen[u.Team]; var gaps = Gaps(u); for (int i = 0; i < gaps.Length; i++) if (gaps[i] < og && seen[i] is var e && e != t && e.Alive && e.S.Threat >= 0.3f) { og = gaps[i]; other = e; }
            if (other == null) return false; Engage(u, other); return true;
        }
        int n = Math.Min(mates.Count, fit), taken = 0; float first = SideOf(t, mates[0].U), want = first;
        for (int k = 0; k <= me; k++)
        {
            var m = mates[k].U; float at = SideOf(t, m), best = 99; int side = 0; bool chose = m.Feet.WayTo == t.Id && Tick - m.Feet.WayTick < 10;
            for (int i = 0; i < n; i++)
            {
                if ((taken >> i & 1) != 0) continue; float a = first + i * MathF.Tau / n, cost = MathF.Abs(Wrap(a - at)) - (chose && MathF.Abs(Wrap(a - m.Feet.Way)) < 0.5f ? 1.2f : 0);
                if (cost < best - 1e-4f) { best = cost; side = i; }
            }
            taken |= 1 << side; want = first + side * MathF.Tau / n;
        }
        u.Feet.Way = want; u.Feet.WayTo = t.Id; u.Feet.WayTick = Tick;
        float off = MathF.Abs(Wrap(want - SideOf(t, u)));
        if (off < 0.45f || (CanHit(u, t) && u.Reload <= 0 && off < 0.9f)) { Engage(u, t); return true; }
        u.MoveTo = Orbit(u, t, want); return true;
    }

    /// <summary>The best way out: away from the enemies nearby, but not into a wall or a corner.</summary>
    Vector2 Away(Unit u, float room = 0)
    {
        if (Tick - u.AwayTick < 4) return u.AwayDir;
        Span<Vector2> foes = stackalloc Vector2[8]; int n = 0;
        Span<float> gaps = stackalloc float[8]; room = MathF.Max(9, room);
        // Only the nearest eight matter, wherever they are in the list.
        var seen = _seen[u.Team]; var all = Gaps(u);
        for (int i = 0; i < all.Length; i++)
        {
            float g = all[i]; if (g > room || (n == 8 && g >= gaps[7]) || seen[i] is not { Alive: true } e || e.S.Threat < 0.3f) continue;
            int at = n < 8 ? n++ : 7; for (; at > 0 && gaps[at - 1] > g; at--) { gaps[at] = gaps[at - 1]; foes[at] = foes[at - 1]; } gaps[at] = g; foes[at] = e.Pos + e.Vel * 0.3f;
        }
        if (n == 0) return default;
        // Go the way the squad goes, unless something is already at this unit's throat.
        var together = SquadWay(u, foes[..n]) * (1.7f * Math.Clamp(gaps[0] / 1.2f, 0.25f, 1));
        Vector2 best = default; float bs = float.MinValue, step = MathF.Max(1.2f, u.S.Speed * 0.6f);
        for (int k = 0; k < 16; k++)
        {
            var dir = Compass[k]; var p = u.Pos + dir * step;
            if (Map.Blocked(p, u.S.Radius) || !Map.Clear(u.Pos, p, u.S.Radius * 0.9f)) continue;
            float near = float.MaxValue, sum = 0; for (int i = 0; i < n; i++) { float d = Vector2.Distance(p, foes[i]); near = MathF.Min(near, d); sum += d; }
            float s = near + sum / n * 0.4f + Vector2.Dot(dir, u.AwayDir) * 0.35f + Vector2.Dot(dir, together);
            if (Map.Blocked(u.Pos + dir * step * 2.5f, u.S.Radius)) s -= 0.9f;
            if (s > bs) { bs = s; best = dir; }
        }
        u.AwayTick = Tick; return u.AwayDir = best;
    }
}
