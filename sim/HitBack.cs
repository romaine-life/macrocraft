using System.Numerics;
namespace Macrocraft.Sim;

// Six workers sent across the map in the first second used to beat every opponent by themselves, because nobody's workers ever hit back.
// One brawler and five workers beat whoever grew first, for the same reason.
public sealed partial class Unit
{
    /// <summary>Called away from the minerals to fight for the base.</summary>
    public bool Fending;
}

public sealed partial class World
{
    /// <summary>For how long workers who came to fight are taken for just that after their last blow, and for how long three who walk in are before their first.</summary>
    const int Alarmed = 6 * Rate;
    /// <summary>Somebody who has just struck.</summary>
    bool Strikes(Unit e) => e.StruckAt > 0 && Tick - e.StruckAt < Alarmed;
    /// <summary>Everybody of theirs who fights in the base. Soldiers count once they strike or stand among the workers: they come by themselves, and whoever walks toward them does not mine. One or two workers have to strike first. Three or more mean trouble as soon as they are there, but only until it turns out that they just run about, so nobody can keep a mineral line busy that way.</summary>
    List<Unit> Intruders(int team)
    {
        var s = Bases[team]; var here = _seen[team].Where(e => e.Alive && e.Fights && !e.S.Building && Units.Exists(b => b.Team == team && b.S.Building && Gap(b, e) < 11)).ToList(); bool crowd = here.Count(e => e.Kind == UnitKind.Worker) >= 3;
        if (crowd) { if (Tick - s.CrowdAt > 20 * Rate) s.CrowdCame = Tick; s.CrowdAt = Tick; } if (!crowd || Tick - s.CrowdCame > Alarmed && !here.Exists(e => e.Kind == UnitKind.Worker && Strikes(e))) here.RemoveAll(e => e.Kind == UnitKind.Worker && !Strikes(e));
        here.RemoveAll(e => e.Kind != UnitKind.Worker && !Strikes(e) && !Units.Exists(u => u.Team == team && u.Kind == UnitKind.Worker && Gap(u, e) < 6)); return here;
    }
    /// <summary>Whether nobody but workers attacks the base.</summary>
    bool Mobbed(int team) => FullBase && Intruders(team) is { Count: > 0 } all && all.TrueForAll(e => e.Kind == UnitKind.Worker);

    /// <summary>What a crowd is good for in a brawl. Twice as many are twice as strong, whatever they are.</summary>
    static float Might(IEnumerable<Unit> us) { float hp = 0, blows = 0; foreach (var u in us) { hp += u.Hp * (1 + u.S.FrontBlock); blows += u.S.Damage / u.S.Cooldown; } return MathF.Sqrt(hp * blows); }

    /// <summary>
    /// Workers fight for the base when soldiers alone can't and there are enough of them to win: against others of their kind always, since nobody can run from those. As many go as it takes, all for the same few.
    /// Never after somebody who shoots: whoever steps back between shots is never caught. One rifle shot twenty-three of them that way and was not even scratched.
    /// Whoever is putting something up stays at it, unless a whole crowd has come. Afterwards everybody goes back to the minerals.
    /// </summary>
    void HitBack(int team)
    {
        var foes = Intruders(team); if (foes.Exists(e => e.S.Range > 1.5f)) foes.RemoveAll(e => e.Kind != UnitKind.Worker); var go = new List<Unit>(); Unit Prey(Unit u) => foes.MinBy(e => Vector2.Distance(e.Pos, u.Pos) + e.Hp / 12)!;
        if (foes.Count > 0)
        {
            float them = Might(foes); bool mob = foes.TrueForAll(e => e.Kind == UnitKind.Worker); var guard = Units.FindAll(u => u.Team == team && u.Ready && u.Fights && u.Kind != UnitKind.Worker && foes.Exists(e => Gap(u, e) < 9));
            var able = Units.Where(u => u.Team == team && u.Kind == UnitKind.Worker && u.Mission == null && !u.Scouting && (u.Fending || u.Hiding || (u.Job < (foes.Count < 5 ? 4 : 6) && u.Order.Kind == OrderKind.Idle)) && NearHome(u)).OrderBy(u => u.Fending ? 0 : 1).ThenBy(u => Vector2.DistanceSquared(Prey(u).Pos, u.Pos)).ToList();
            // Nobody can run from other workers. Soldiers are worth it only while the workers win easily, and then more go, so that it is over before many have died.
            float enough = mob ? T.MilitiaEnough : T.MilitiaEnough * 1.6f; bool already = able.Exists(u => u.Fending); if (Might(guard) < them * T.MilitiaEnough && (mob || Might(guard.Concat(able)) >= them * (already ? 1 : T.MilitiaOdds))) foreach (var u in able) { if (Might(guard.Concat(go)) >= them * enough) break; go.Add(u); }
        }
        foreach (var u in Units) if (u.Team == team && u.Fending && !go.Contains(u)) { u.Fending = false; u.Order = default; u.Job = 1; }
        foreach (var u in go) { var now = u.Order.Kind == OrderKind.AttackUnit ? foes.Find(e => e.Id == u.Order.Target) : null; if (now == null || Gap(u, now) > 1.5f) { var prey = Prey(u); if (prey != now) Apply(new(team, OrderKind.AttackUnit, [u.Id], prey.Pos, prey.Id)); } u.Fending = true; }
    }
}
