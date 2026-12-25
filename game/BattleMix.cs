using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Ten seconds of the biggest battle, as a list of sounds: played by the rules themselves, without a picture. For the Listen page. It has no Godot in it.</summary>
public static class BattleMix
{
    /// <param name="At">Seconds after the start.</param>
    /// <param name="Side">-1 is the left edge of the view, 1 the right.</param>
    /// <param name="Near">It would be in the view.</param>
    public readonly record struct Moment(float At, FightSound.Cue Cue, float Side, bool Near);
    public const float Secs = 10;

    /// <summary>Plays "The big one" with everybody attacking, and takes the ten seconds in which most is heard. Takes about as long as a page needs to open, so call it on the side.</summary>
    public static List<Moment> Make()
    {
        var s = Challenges.All.First(x => x.Id == "the-big-one"); var w = s.Build(new Tuning(), 1); var heard = new List<(int Tick, FightSound.Cue Cue, System.Numerics.Vector2 At)>(); var last = new Dictionary<int, (UnitKind Kind, int Team, float Wide)>();
        for (int i = 0; i < 6; i++) if (w.StartGroups.TryGetValue(i + 1, out var ids)) w.Issue(new(0, OrderKind.Idle, ids.ToArray(), SetsPackage: true, Package: s.Given[i % s.Given.Count]));
        while (w.Winner < 0 && w.Time < 50)
        {
            if (w.Tick % 45 == 0) foreach (var g in w.Units.Where(u => u.Team == 0 && u.Alive && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag)) { var mid = g.Aggregate(System.Numerics.Vector2.Zero, (a, u) => a + u.Pos) / g.Count(); if (w.Units.Where(u => u.Team == 1).MinBy(u => System.Numerics.Vector2.Distance(u.Pos, mid)) is { } foe) w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), foe.Pos)); }
            foreach (var u in w.Units) last[u.Id] = (u.Kind, u.Team, u.S.Radius); w.Step();
            foreach (var e in w.Events) if (last.TryGetValue(e.Unit, out var by) && FightSound.Of(e.Kind, by.Kind, by.Team, last.GetValueOrDefault(e.Other).Kind, by.Wide) is { } cue) heard.Add((w.Tick, cue, e.Kind == EvKind.MendStart ? e.B : e.A));
        }
        int n = (int)(Secs * World.Rate), most = -1, from = 0; for (int t = 0; t < w.Tick; t += World.Rate / 2) { int c = heard.Count(h => h.Tick >= t && h.Tick < t + n); if (c > most) { most = c; from = t; } }
        var these = heard.Where(h => h.Tick >= from && h.Tick < from + n).ToList(); if (these.Count == 0) return []; var eye = these.Aggregate(System.Numerics.Vector2.Zero, (a, h) => a + h.At) / these.Count;
        return [.. these.Select(h => { var d = h.At - eye; return new Moment((h.Tick - from) / (float)World.Rate, h.Cue, Math.Clamp(d.X / 14, -1, 1), MathF.Abs(d.X) < 15 && MathF.Abs(d.Y) < 10); })];
    }
}
