using System.Numerics;
namespace Macrocraft.Sim;

// A whole game has to come to an end. This is how a side goes for it, and how anybody can tell that the time has come.
public sealed partial class World
{
    /// <summary>How many have to be there before the first attack of this kind, and before each one after it. Fewer would arrive one by one.</summary>
    const int FirstWave = 8, NextWave = 12;
    /// <summary>When a soldier last died, on either side.</summary>
    public int LastBlood; int _dead;
    /// <summary>Late in the game, and not one soldier has died for a minute. Somebody has to go for it, with however few.</summary>
    public bool TooQuiet => Time > Skirmish.AllOutAt && Tick - LastBlood > 60 * Rate;

    /// <summary>Everyone goes and nobody comes home to defend. Whoever is trained after that follows in groups, and a side that can train nobody else, or has tried for three minutes, sends its workers as well.</summary>
    LineState AllOut(int team)
    {
        var s = Bases[team]; bool last = Spent(team) || Time > Skirmish.WorkersOutAt; var men = new List<Unit>(); foreach (var u in Units) if (u.Team == team && u.Mission == null && (u.Kind.IsSoldier() || last && u.Kind == UnitKind.Worker)) men.Add(u);
        if (s.AllOut >= 0) s.Sent = Math.Max(s.Sent, Units.Count(u => u.Team == team && u.Mission != null));
        if (men.Count == 0 || !last && !TooQuiet && men.Count < (s.AllOut < 0 ? FirstWave : NextWave)) return LineState.Waiting; if (s.AllOut < 0) s.AllOut = Tick; Vector2 mid = default;
        foreach (var u in men) { if (u.Kind == UnitKind.Worker) { Drop(u); u.Job = 0; u.Hiding = u.Scouting = u.Fending = false; if (s.WorkersOut < 0) s.WorkersOut = Tick; } if (u.Squad == 0) u.Squad = 1; u.Mission = PlanAct.March; u.Wave = Tick; mid += u.Pos; }
        var goal = MarchSpot(team, mid / men.Count); Apply(new(team, OrderKind.Attack, men.Select(u => u.Id).ToArray(), goal)); if (Led(team, 1)) RaiseFlag(team, men.Where(u => u.Kind.IsSoldier()).Select(u => u.Id).ToList(), goal); return LineState.Active;
    }

    /// <summary>Whether a side has trained its last soldier: nothing under way, too little saved, and nothing coming in.</summary>
    public bool Spent(int team)
    {
        if (!FullBase || Minerals[team] >= T[UnitKind.Lobber].Cost) return false; bool workers = false; foreach (var u in Units) if (u.Team == team) { if (u.Making.Count > 0) return false; workers |= u.Kind == UnitKind.Worker; }
        return OreNear(team) <= 0 || !workers && Minerals[team] < T[UnitKind.Worker].Cost;
    }
    /// <summary>Nothing left to mine by any of its depots, and not enough saved for a depot somewhere else.</summary>
    public bool LastMinerals(int team) => FullBase && NodeSize > 0 && OreNear(team) <= 0 && Minerals[team] < T[UnitKind.Depot].Cost && !Bases[team].Plots.Any(p => p.Kind == UnitKind.Depot);
    /// <summary>Nobody left who can walk up to something and break it, nobody on the way, nothing to take back for a refund and no money for a worker. Whatever this side does now, nothing can come of it.</summary>
    public bool Helpless(int team)
    {
        if (!FullBase || Minerals[team] >= T[UnitKind.Worker].Cost || Bases[team].Plots.Count > 0) return false; foreach (var u in Units) if (u.Team == team && (u.S.Building ? !u.Ready || u.Making.Count > 0 || u.Learning != null : u.Fights)) return false; return true;
    }
    /// <summary>All that a side has who can fight or earn: what it cost, for the health it still has.</summary>
    public float Strength(int team) { float n = 0; foreach (var u in Units) if (u.Team == team && (!u.S.Building || u.Kind == UnitKind.Tower && u.Ready)) n += u.S.Cost * u.HpShare; return n; }
    /// <summary>Whether a side has hardly anybody left next to the other one, and has had for a while. Somebody with a handful of workers is nobody to give up to.</summary>
    bool Beaten(int team)
    {
        var s = Bases[team]; float us = Strength(team), them = Strength(1 - team); if (them < T.QuitTo || us * 100 >= them * T.QuitBelow) { s.BeatenSince = -1; return false; }
        if (s.BeatenSince < 0) s.BeatenSince = Tick; return Tick - s.BeatenSince >= T.QuitAfter * Rate;
    }
    /// <summary>What everything a side has standing would cost.</summary>
    float Worth(int team) { float sum = 0; foreach (var u in Units) if (u.Team == team) sum += u.S.Cost; return sum; }

    /// <summary>What a player needs to know about the end of a game, as soon as it is true.</summary>
    public IEnumerable<Finale> Finales()
    {
        var them = Bases[1]; if (!FullBase) yield break; if (them.WorkersOut >= 0) yield return Finale.TheirWorkers; else if (them.AllOut >= 0) yield return Finale.Everything;
        if (them.Sent > 0 && Units.Count(u => u.Team == 1 && u.Mission != null) * 4 <= them.Sent) yield return Finale.Broken; if (LastMinerals(0)) yield return Finale.OursGone;
        if (TooQuiet && Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()) >= FirstWave) yield return Finale.YourMove;
    }
}

public enum Finale { /* they come with all they have */ Everything, /* even the workers */ TheirWorkers, /* three in four of those are dead */ Broken, /* our last minerals are gone */ OursGone, /* nobody has fought for a while, and we have soldiers */ YourMove }
