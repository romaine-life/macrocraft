using System.Numerics;
namespace Macrocraft.Sim;

// Runs a side's build plan, and keeps track of what that side has seen.
public sealed partial class World
{
    /// <summary>Remembers who has been seen and whether the base is in danger.</summary>
    void Notice(int team)
    {
        int dead = Bases[0].SoldiersLost + Bases[1].SoldiersLost; if (dead != _dead) { _dead = dead; LastBlood = Tick; }
        var s = Bases[team]; foreach (var e in _seen[team]) if (e.Alive) Meet(s, e);
        float near = 11; foreach (var b in Units)
        {
            // A worker who is out looking, or far from home for any other reason, is not the base.
            if (b.Team != team || (!b.S.Building && (b.Kind != UnitKind.Worker || b.Scouting || !NearHome(b)))) continue; float reach = b.S.Building ? 11 : 5;
            foreach (var e in _seen[team]) if (e.Alive && e.Fights && (e.Kind != UnitKind.Worker || Strikes(e))) { float d = Gap(b, e); if (d < reach && d < near) { near = d; s.DangerTick = Tick; s.Danger = e.Pos; } }
        }
        for (int i = 0; i < s.LookedAt.Length; i++) foreach (var u in Units) if (u.Team == team && Vector2.DistanceSquared(u.Pos, BaseSites[i]) < 64) { s.LookedAt[i] = Tick; break; }
    }
    void Meet(Side s, Unit e) { if (!s.Met.ContainsKey(e.Id)) s.MetKinds[e.Looks] = s.MetKinds.GetValueOrDefault(e.Looks) + 1; s.Met[e.Id] = Tick; s.MetAt[e.Id] = e.Pos; }
    bool NearHome(Unit w) { foreach (var b in Units) if (b.Team == w.Team && b.S.Building && Vector2.DistanceSquared(b.Pos, w.Pos) < 14 * 14) return true; return false; }
    public bool UnderAttack(int team) => Tick - Bases[team].DangerTick < 5 * Rate;
    /// <summary>The half minute after an attack on the base has ended.</summary>
    public bool BeatenOff(int team) => !UnderAttack(team) && Tick - Bases[team].DangerTick < 35 * Rate;
    bool KnownNear(int team, Vector2 p, float within) { foreach (var u in Units) if (u.Team != team && u.S.Building && Bases[team].Met.ContainsKey(u.Id) && Vector2.Distance(u.Pos, p) < within) return true; return false; }
    /// <summary>Whether a side knows this building is there, even if nobody is looking at it now.</summary>
    public bool Knows(int team, Unit building) => building.S.Building && Bases[team].Met.ContainsKey(building.Id);

    bool Holds(int team, PlanLine l)
    {
        foreach (var w in l.When)
        {
            var s = Bases[team]; bool ok = w.Kind switch
            {
                PlanCond.Minerals => Minerals[team] >= w.Value, PlanCond.After => Time >= w.Value, PlanCond.Before => Time < w.Value,
                PlanCond.Have => Finished(team, w.Type) >= w.Value, PlanCond.HaveFewer => Finished(team, w.Type) < w.Value,
                PlanCond.Seen => (w.Type is { } k ? s.MetKinds.GetValueOrDefault(k) : s.MetKinds.Sum(x => x.Key.IsSoldier() ? x.Value : 0)) >= w.Value,
                PlanCond.UnderAttack => UnderAttack(team), PlanCond.Quiet => !UnderAttack(team), PlanCond.Mobbed => Mobbed(team),
                PlanCond.Waiting => Units.Count(u => u.Team == team && u.Squad == l.Squad && u.Mission == null) >= w.Value,
                PlanCond.FewLeft => Units.Count(u => u.Team == team && u.Squad == l.Squad && u.Mission != null) < w.Value,
                PlanCond.Stronger => Balance(team) is { } b && b >= w.Value, PlanCond.Outnumbered => Balance(team) is { } b && b * w.Value <= 1, PlanCond.Dry => OreNear(team) * 100 < w.Value, PlanCond.BeatenOff => BeatenOff(team), PlanCond.Crowded => Room(team) - People(team) < w.Value, _ => true,
            };
            if (!ok) return false;
        }
        return true;
    }
    float OreNear(int team)
    {
        if (NodeSize <= 0) return 1; float have = 0, all = 0; for (int i = 0; i < MineralNodes.Count; i++) foreach (var b in Units) if (b.Team == team && b.Kind == UnitKind.Depot && Vector2.Distance(b.Pos, MineralNodes[i]) < 10) { have += NodeLeft[i]; all += NodeSize; break; }
        return all <= 0 ? 0 : have / all;
    }
    int Finished(int team, UnitKind? k) { int n = 0; foreach (var u in Units) if (u.Team == team && u.Ready && (k == null ? u.Kind.IsSoldier() : u.Kind == k)) n++; return n; }
    /// <summary>Our army against what we have seen of theirs in the last minute, or nothing if nobody has looked.</summary>
    float? Balance(int team)
    {
        float us = 0, them = 0; var met = Bases[team].Met; foreach (var u in Units) if (u.Kind.IsSoldier()) { if (u.Team == team) us += u.S.Cost * u.HpShare; else if (met.TryGetValue(u.Id, out int t) && Tick - t < 60 * Rate) them += u.S.Cost; }
        return them <= 0 ? null : us / them;
    }
    PlanLine? Joins(int team, UnitKind k)
    {
        var s = Bases[team]; if (s.Plan == null || !s.PlanOn) return null;
        foreach (var l in s.Plan.Lines) if (l.On && l.Do == PlanAct.SendNew && l.Make == k && Holds(team, l)) return l; return null;
    }

    /// <summary>Reads the plan from the top. The first line that is due gets the money, or holds on to it until there is enough.</summary>
    void RunPlan(int team)
    {
        var s = Bases[team]; if (s.Plan == null || !s.PlanOn) { if (Tick % 45 == 0) ComeBack(team); return; } if (s.States.Length != s.Plan.Lines.Count) s.States = new LineState[s.Plan.Lines.Count];
        bool spent = false; int ordered = 0;
        for (int i = 0; i < s.Plan.Lines.Count; i++)
        {
            var l = s.Plan.Lines[i]; s.States[i] = !l.On ? LineState.Off : !Holds(team, l) ? LineState.NotYet : LineState.Active; if (s.States[i] != LineState.Active) continue;
            switch (l.Do)
            {
                case PlanAct.Train: case PlanAct.Build: case PlanAct.Learn:
                {
                    s.States[i] = Buy(team, l, spent, out bool holds); spent |= holds; break;
                }
                case PlanAct.HideWorkers: Hide(team); break;
                case PlanAct.HitBack: HitBack(team); break;
                case PlanAct.GiveUp: s.GaveUp |= Beaten(team); break;
                case PlanAct.Scout: s.States[i] = Scout(team, i); break;
                case PlanAct.Overtime: if (Tick - s.OvertimeTick >= l.UpTo * Rate) { s.OvertimeTick = Tick; foreach (var b in Units) if (b.Team == team && b.S.Building && (b.Making.Count > 0 || b.Kind == UnitKind.Depot)) Overtime(b); } break;
                case PlanAct.AllOut: ordered = ~0; s.States[i] = AllOut(team); break;
                case PlanAct.March: case PlanAct.Raid: case PlanAct.BringHome: if ((ordered & 1 << l.Squad) == 0) { ordered |= 1 << l.Squad; SendSquad(team, l); } break;
            }
        }
        if (Tick % 45 == 0) ComeBack(team); if (!FullBase) return;
        // Someone has to finish what a dead or distracted worker left behind.
        if (Tick % 30 == 0) foreach (var b in Units) if (b.Team == team && b.S.Building && !b.Ready && !Units.Any(w => w.Site == b.Id && w.Job == 5) && ForBuilding(team, b.Kind, b.Pos) is { } spare) { spare.Order = default; spare.Hiding = false; spare.Site = b.Id; spare.Job = 5; spare.ByHand = false; break; }
        AnswerTogether(team); if (Tick % 45 == 0) { KeepMarching(team); StandReady(team); }
    }

    /// <summary>Whether workers are fighting for the base. They only do so when they win, so meanwhile nobody else has to run.</summary>
    bool HitsBack(int team) => Units.Exists(u => u.Team == team && u.Fending);
    /// <summary>Workers who ran away go back to their minerals once it is quiet there, whether or not a plan still runs.</summary>
    void ComeBack(int team) { bool held = HitsBack(team); foreach (var u in Units) if (u.Team == team && u.Hiding && (held || Danger(u, 11) == null && (u.Node < 0 || !_seen[team].Any(e => e.Kind.IsSoldier() && Vector2.Distance(e.Pos, MineralNodes[u.Node]) < 9)))) { u.Hiding = false; u.Order = default; u.Job = 1; } }

    /// <summary>In front of the only depot, or between all of them, a little toward the enemy.</summary>
    Vector2 Post(int team)
    {
        Vector2 mid = default; int n = 0; foreach (var d in Units) if (d.Team == team && d.Kind == UnitKind.Depot) { mid += d.Pos; n++; } if (n < 2) return Bases[team].Front;
        mid /= n; return Map.PushOut(mid + Dir(new Vector2(Map.Width, Map.Height) / 2 - mid) * 9, 1);
    }
    /// <summary>A side whose plan leads its army keeps it in front of all its depots, so whichever one is attacked is not far away.</summary>
    void StandReady(int team)
    {
        if (UnderAttack(team) || !Bases[team].Plan!.Lines.Any(l => l.On && l.Do == PlanAct.March)) return; var at = Post(team);
        var go = Units.Where(u => u.Team == team && u.Squad > 0 && u.Mission == null && u.Order.Kind == OrderKind.Idle && Vector2.Distance(u.Pos, at) > 9).Select(u => u.Id).ToArray(); if (go.Length > 0) Apply(new(team, OrderKind.Attack, go, at));
    }

    /// <summary>The soldiers at home of a side whose plan leads them go for an intruder together. Left alone, each of them went once somebody came close to him, and three rifles beat four, one after the other.</summary>
    void AnswerTogether(int team)
    {
        if (!Bases[team].Plan!.Lines.Any(l => l.On && l.Do == PlanAct.March)) return; var home = Units.FindAll(u => u.Team == team && u.Squad > 0 && u.Mission == null && u.Order.Kind == OrderKind.Idle); if (home.Count < 2) return;
        Unit? foe = null; float near = 9; foreach (var e in _seen[team]) if (e.Alive && e.Fights && !e.S.Building && (e.Kind != UnitKind.Worker || Strikes(e))) foreach (var u in home) if (Gap(u, e) is var d && d < near) { near = d; foe = e; }
        if (foe != null) Apply(new(team, OrderKind.Attack, home.Select(u => u.Id).ToArray(), foe.Pos));
    }

    LineState Buy(int team, PlanLine l, bool spent, out bool holds)
    {
        holds = false; float cost;
        if (l.Do == PlanAct.Learn)
        {
            if (Knows(team) != null) return LineState.Done; if (!Has(UnitKind.Workshop, team)) return LineState.NoBuilding; if (spent) return LineState.Waiting;
            if (Minerals[team] < T.DoctrineCost) { holds = true; return LineState.Saving; }
            foreach (var b in Units) if (b.Team == team && Learn(b, l.Doctrine)) { holds = true; return LineState.Active; } return LineState.Busy;
        }
        if (CountOf(l.Make, team) >= l.UpTo) return LineState.Done; cost = T[l.Make].Cost;
        if (l.Do == PlanAct.Train)
        {
            // Keep queues short, so money is not locked up in units that are minutes away.
            bool any = false, free = false; foreach (var b in Units) if (b.Team == team && b.Ready && b.S.Building && MadeBy(b.Kind).Contains(l.Make)) { any = true; free |= b.Making.Count < 2 && b.Learning == null; }
            if (!any) return LineState.NoBuilding; if (People(team) >= Room(team)) return LineState.Full; if (!free) return LineState.Busy; if (spent) return LineState.Waiting; if (Minerals[team] < cost) { holds = true; return LineState.Saving; }
            holds = TrainAt(Units.Where(u => u.Team == team && u.Making.Count < 2), l.Make); return holds ? LineState.Active : LineState.Busy;
        }
        if (l.Make == UnitKind.Workshop && !Has(UnitKind.Barracks, team)) return LineState.NoBuilding; if (spent) return LineState.Waiting;
        // A place first and the money second, or the bank would be kept shut for a building that can go nowhere.
        if (FindSpot(l.Make, team, l.Where, new(l.X, l.Y)) is not { } at) return LineState.NoPlace; if (Minerals[team] < cost) { holds = true; return LineState.Saving; }
        if (ForBuilding(team, l.Make, at) is not { } w) return LineState.NoWorker; holds = StartPlot(w, l.Make, at); return holds ? LineState.Active : LineState.NoPlace;
    }

    /// <summary>One worker walks to the edge of the enemy's base, along it, and home again.</summary>
    LineState Scout(int team, int line)
    {
        var s = Bases[team]; if (s.Scouted.Contains(line)) return LineState.Done; if (Tick - s.ScoutLeft < 90 * Rate) { s.Scouted.Add(line); return LineState.Done; } if (SpareWorker(team, s.Front) is not { } w) return LineState.NoWorker;
        var them = Bases[1 - team].Home; var out_ = Dir(new Vector2(Map.Width, Map.Height) / 2 - them); s.Scouted.Add(line); s.ScoutLeft = Tick; Drop(w); w.Job = 0; bool first = true;
        // To the edge of the main base first, since a rush shows there, then past the place where a second depot would go.
        var next = BaseSites.Where(p => Vector2.Distance(p, them) > 5).OrderBy(p => Walk(them, p)).FirstOrDefault(them);
        foreach (var p in new[] { them + out_ * 9, them + Rotate(out_, .9f) * 9, them + out_ * 9, next + Dir(new Vector2(Map.Width, Map.Height) / 2 - next) * 6, s.Home + Dir(s.Front - s.Home) * 3 }) { Apply(new(team, OrderKind.Move, [w.Id], Map.PushOut(p, w.S.Radius), Queue: !first)); first = false; }
        w.Scouting = true; return LineState.Active;
    }

    /// <summary>The nearest enemy a worker should run from. Another worker is none, even if he stands in front of the soldiers.</summary>
    Unit? Danger(Unit w, float within) { Unit? best = null; foreach (var e in _seen[w.Team]) if (e.Alive && e.Kind != UnitKind.Worker && e.S.Threat >= .3f && Gap(w, e) is var d && d < within) { within = d; best = e; } return best; }
    /// <summary>What saves a base that has nobody to fight for it: a tower, or somewhere to train the first rifle.</summary>
    bool SavesTheBase(int team, UnitKind? k) => k == UnitKind.Tower || k == UnitKind.Barracks && !Has(UnitKind.Barracks, team);
    /// <summary>Somebody to put this up. Against a few, that can be one of those who ran, if it saves the others.</summary>
    Unit? ForBuilding(int team, UnitKind k, Vector2 at) => SpareWorker(team, at) ?? (SavesTheBase(team, k) && OnlyAFew(team) ? Units.Where(u => u.Team == team && u.Hiding && u.Job < 4).MinBy(u => Vector2.Distance(u.Pos, at)) : null);
    /// <summary>Whether one to three soldiers have come. Then a tower turns the fight, so it is worth a worker or two.</summary>
    bool OnlyAFew(int team) { int n = 0; foreach (var e in _seen[team]) if (e.Alive && e.Kind.IsSoldier() && Units.Exists(b => b.Team == team && b.S.Building && Gap(b, e) < 14)) n++; return n is > 0 and < 4; }
    /// <summary>
    /// Workers with an enemy close by drop everything and run: to another depot, to a tower if only a few have come, or to the farthest corner of home, and on from there if somebody comes after them.
    /// Against a few, whoever puts up a tower or the first barracks stays at it, because that is what saves the others.
    /// </summary>
    void Hide(int team)
    {
        if (HitsBack(team)) return; bool few = OnlyAFew(team);
        foreach (var w in Units)
        {
            if (w.Team != team || w.Kind != UnitKind.Worker || w.Mission != null || (w.Order.Kind != OrderKind.Idle && !w.Hiding) || (w.Job >= 4 && (w.ByHand || few && SavesTheBase(team, w.Plot?.Kind ?? Get(w.Site)?.Kind)))) continue; if (Danger(w, 7) is not { } foe) continue;
            Unit? safe = null; foreach (var d in Units) if (d.Team == team && d.Kind == UnitKind.Depot && d.Ready && Vector2.Distance(d.Pos, foe.Pos) > 14 && (safe == null || Vector2.Distance(d.Pos, w.Pos) < Vector2.Distance(safe.Pos, w.Pos))) safe = d;
            var tower = !few || safe != null ? null : Units.Where(t => t.Team == team && t.Kind == UnitKind.Tower && t.Ready).MinBy(t => Vector2.Distance(t.Pos, w.Pos));
            var to = safe?.Pos ?? (tower != null ? tower.Pos + Dir(tower.Pos - foe.Pos) * (tower.S.Radius + 1.2f) : w.Pos + Away(w) * 9); if (w.Job >= 4) Drop(w); w.Job = 0; w.Hiding = true; w.Order = new() { Kind = OrderKind.Move, Point = Map.PushOut(to, w.S.Radius) };
        }
    }

    // ---------------------------------------------------------------- squads, for a side without hands

    void SendSquad(int team, PlanLine l)
    {
        var us = new List<int>(); var s = Bases[team];
        if (l.Do == PlanAct.BringHome)
        {
            // Called back to defend, anyone nearer to the enemy's base than to home carries on: turning back would help nobody.
            bool needed = UnderAttack(team); var at = needed ? s.Danger : Post(team); var there = MarchSpot(team, at);
            foreach (var u in Units) if (u.Team == team && u.Squad == l.Squad && ((u.Mission != null && (!needed || Vector2.Distance(u.Pos, at) < Vector2.Distance(u.Pos, there))) || (u.Mission == null && u.Order.Kind == OrderKind.Idle && (needed || Vector2.Distance(u.Pos, at) > 9)))) { u.Mission = null; us.Add(u.Id); }
            if (us.Count > 0) Apply(new(team, OrderKind.Attack, us.ToArray(), at)); return;
        }
        Vector2 mid = default; foreach (var u in Units) if (u.Team == team && u.Squad == l.Squad && u.Mission == null) { u.Mission = l.Do; us.Add(u.Id); mid += u.Pos; }
        if (us.Count == 0) return; var goal = l.Do == PlanAct.Raid ? RaidSpot(team, mid / us.Count) : MarchSpot(team, mid / us.Count); Apply(new(team, OrderKind.Attack, us.ToArray(), goal)); if (l.Do == PlanAct.March && Led(team, l.Squad)) RaiseFlag(team, us, goal);
    }
    bool Led(int team, int squad) { foreach (var l in Bases[team].Plan!.Lines) if (l.On && l.Do == PlanAct.Captain && l.Squad == squad && Holds(team, l)) return true; return false; }
    /// <summary>One of those marching, near the back, takes a flag and a horn, and the rest follow him. Nobody can tell which flag it will be until it comes into view.</summary>
    void RaiseFlag(int team, List<int> ids, Vector2 goal)
    {
        var men = ids.Select(Get).OfType<Unit>().Where(u => u.Horn == null || Get(u.Horn.Captain) == null).ToList(); if (men.Count < 6) return;
        var h = new Horn { Team = team, Flag = Rand() < .5f ? Flag.Hound : Flag.Ram }; h.Captain = men.OrderBy(u => u.Kind == UnitKind.Rifle ? 0 : 1).ThenByDescending(u => Vector2.Distance(u.Pos, goal)).ThenBy(u => u.Id).First().Id;
        foreach (var u in men) { u.Horn?.Men.Remove(u); u.Horn = h; h.Men.Add(u); } Horns.RemoveAll(x => x.Men.Count == 0); Horns.Add(h);
    }

    /// <summary>Squads that are out keep going: wait for the slow ones on the way, and find the next thing to break once there.</summary>
    void KeepMarching(int team)
    {
        foreach (var g in Units.Where(u => u.Team == team && u.Mission != null).GroupBy(u => (u.Squad, u.Mission, u.Wave)).ToList())
        {
            var all = g.ToList(); var mid = all.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / all.Count; var to = g.Key.Mission == PlanAct.Raid ? RaidSpot(team, mid) : MarchSpot(team, mid);
            bool busy = all.Any(u => NearestSeen(u, 9) != null); float far = 0; foreach (var u in all) far = MathF.Max(far, Vector2.Distance(u.Pos, mid));
            foreach (var u in all) { float d = Vector2.Distance(u.Pos, to); if (d < u.Closest - 1 || Vector2.Distance(u.ClosestTo, to) > 3) { u.Closest = d; u.ClosestTo = to; u.CloserAt = Tick; } }
            if (!busy && far > 5 + MathF.Sqrt(all.Count) && all.Where(u => Tick - u.CloserAt < 12 * Rate).OrderByDescending(u => Vector2.Distance(u.Pos, to)).ThenBy(u => u.Id).FirstOrDefault() is { } slow) { var ahead = all.Where(u => Vector2.Distance(u.Pos, to) < Vector2.Distance(slow.Pos, to) - 6).ToList(); if (ahead.Count > 0) { foreach (var u in ahead) { u.Order = default; u.Queue.Clear(); } all = all.Except(ahead).ToList(); } }
            var go = all.Where(u => u.Order.Kind == OrderKind.Idle ? NearestSeen(u, 7) == null || busy && u.Fire == null : Vector2.Distance(u.Order.Point, to) > 6 && !busy).Select(u => u.Id).ToArray(); if (go.Length > 0) Apply(new(team, OrderKind.Attack, go, to));
        }
    }

    Vector2 MarchSpot(int team, Vector2 from)
    {
        Unit? best = null; float bd = float.MaxValue; foreach (var b in Units) if (b.Team != team && Knows(team, b)) { float d = Vector2.Distance(b.Pos, from) + (b.Kind == UnitKind.Depot ? 0 : 6); if (d < bd) { bd = d; best = b; } }
        if (best != null) return best.Pos; var s = Bases[team];
        // Nothing known is left: look where they started, then wherever nobody has looked for longest.
        int at = -1; float bs = float.MaxValue; for (int i = 0; i < BaseSites.Count; i++) { float v = s.LookedAt[i] / (float)Rate + Vector2.Distance(BaseSites[i], Bases[1 - team].Home) * .5f; if (v < bs) { bs = v; at = i; } }
        return at < 0 ? Bases[1 - team].Home : BaseSites[at];
    }

    /// <summary>The mineral line farthest from where their soldiers were last seen.</summary>
    Vector2 RaidSpot(int team, Vector2 from)
    {
        var bases = Units.Where(b => b.Team != team && b.Kind == UnitKind.Depot && Knows(team, b)).Select(b => b.Pos).ToList(); if (bases.Count == 0) bases.Add(Bases[1 - team].Home);
        Vector2 Ore(Vector2 b) { Vector2 m = default; int n = 0; foreach (var p in MineralNodes) if (Vector2.Distance(p, b) < 10) { m += p; n++; } return n == 0 ? b : Exact.Between(b, m / n, .7f); }
        float Guard(Vector2 b) { int n = 0; foreach (var e in Units) if (e.Team != team && (e.Kind.IsSoldier() || e.Kind == UnitKind.Tower) && Bases[team].Met.TryGetValue(e.Id, out int t) && Tick - t < 20 * Rate && Vector2.Distance(Bases[team].MetAt[e.Id], b) < 14) n++; return n * 6 + Vector2.Distance(from, b) * .3f; }
        return Map.PushOut(Ore(bases.OrderBy(Guard).First()), .6f);
    }
}
