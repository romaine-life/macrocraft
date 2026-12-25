using Macrocraft.Sim; using Xunit; using V2 = System.Numerics.Vector2;
/// <summary>In a replay the player reads why a unit did what it did, moment after moment.</summary>
public class MomentTests
{
    static readonly Tuning T = new(); static readonly Package Kite = Packages.Kite(), Press = Packages.Press();
    static string Said(Dictionary<int, Thinking>? all) => all == null ? "nothing" : string.Join("\n", all.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value.Package?.Name} {x.Value.Reading} {x.Value.FollowPart} {x.Value.Follow} {x.Value.Doing} {x.Value.TargetIs} " + string.Join("; ", x.Value.Rules.SelectMany(r => r).Select(r => $"{r.Verdict} {r.Why} {string.Join(", ", r.Conds.Select(c => $"{c.Holds} {c.Now}"))}"))));
    /// <summary>Plays on by hand and records it: a package, an attack, and later something else.</summary>
    static void Play(World w, Recording rec, int until, Package first, V2 later)
    {
        var mine = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray();
        while (w.Tick < until && w.Winner < 0) { if (w.Tick == 20) w.Issue(new(0, OrderKind.Idle, mine, SetsPackage: true, Package: first)); if (w.Tick == 30) w.Issue(new(0, OrderKind.Attack, mine, new(38, 16))); if (w.Tick == 200) w.Issue(new(0, OrderKind.Move, mine, later)); w.Step(); rec.Add(w); }
    }

    [Fact] public void FollowingAReplayTellsTheSameAsStartingOver()
    {
        var sc = Campaign.All[4]; var w = sc.Build(T.Clone()); var rec = new Recording(); rec.Add(w); Play(w, rec, 400, Kite, new(6, 16)); var x = new Explainer(sc, T.Clone());
        foreach (int at in new[] { 1, 2, 3, 25, 26, 60, 150, 199, 200, 201, 202, 230, rec.Frames.Count - 1 }) { string said = Said(x.At(rec.Frames[at], w.Log)); Assert.NotEqual("nothing", said); Assert.Equal(Said(Moment.Of(sc, T.Clone(), w.Log, rec.Frames[at])), said); }
        Assert.Equal(1, x.Starts); // It never went back to the start on the way,
        Assert.Equal(Said(Moment.Of(sc, T.Clone(), w.Log, rec.Frames[150])), Said(x.At(rec.Frames[150], w.Log))); Assert.Equal(2, x.Starts); // and only does when the player does.
    }

    [Fact] public void WhoeverTakesOverIsExplainedByTheirOwnOrders()
    {
        var sc = Campaign.All[4]; var w = sc.Build(T.Clone()); var rec = new Recording(); rec.Add(w); Play(w, rec, 250, Kite, new(6, 16)); var x = new Explainer(sc, T.Clone()); Assert.NotNull(x.At(rec.Frames[120], w.Log));
        // The player goes back to the first moment and gives them another package. They stand where they stood, so only the orders tell the two apart.
        var other = sc.Build(T.Clone()); var again = new Recording(); again.Add(other); Play(other, again, 250, Press, new(20, 16)); int at = 121; string said = Said(x.At(again.Frames[at], other.Log)); Assert.Equal(Said(Moment.Of(sc, T.Clone(), other.Log, again.Frames[at])), said); Assert.Contains(Press.Name, said); Assert.Equal(2, x.Starts);
        // An order that belongs to a moment already gone by does the same.
        var late = other.Log.ToList(); late.Insert(late.Count - 1, (100, new(0, OrderKind.Idle, other.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), SetsPackage: true, Package: Kite))); x.At(again.Frames[130], late); Assert.Equal(3, x.Starts);
    }
}
