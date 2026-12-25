using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>Somebody whom two rules pull to and fro is drawn standing, and everybody else exactly where he is.</summary>
public class SteadyTests(ITestOutputHelper log)
{
    /// <summary>One soldier, once as he is and once as he is drawn.</summary>
    sealed class Eye { Vector2 _at, _way; bool _any; public int Turned; readonly Queue<int> _turns = new();
        /// <summary>He turned round at least five times in the last second.</summary>
        public bool See(Vector2 at, int tick)
        {
            var step = _any ? at - _at : default; (_at, _any) = (at, true); if (step.Length() > .01f) { if (Vector2.Dot(step, _way) < 0) { _turns.Enqueue(tick); Turned++; } _way = step; }
            while (_turns.Count > 0 && _turns.Peek() <= tick - World.Rate) _turns.Dequeue(); return _turns.Count >= 5;
        } }
    sealed class Sum { public int Turned, SeenToTurn; public float Real, Drawn, Alive, Held, Far; public override string ToString() => $"they turn round {Turned} times and are seen to do it {SeenToTurn} times; of {Alive:0.0} s they tremble {Real:0.0} s, and what is drawn trembles {Drawn:0.0} s; held {Held:0.0} s, at most {Far:0.00} away from where they are"; }

    /// <summary>Plays a fight and looks at our soldiers all the time.</summary>
    static Sum Watch(Scenario s, Func<Squad, Package?>? pick, Solutions.Step[]? steps)
    {
        var all = new Dictionary<int, (Steady Feet, Eye Real, Eye Drawn, Vector2 Was, OrderKind Order, Vector2 Point)>(); var sum = new Sum();
        Solutions.Run(s, 1, 0, pick, steps, null, w =>
        {
            foreach (var u in w.Units)
            {
                if (u.Team != 0 || !u.Alive || !u.Kind.IsSoldier()) continue; if (!all.TryGetValue(u.Id, out var x)) x = (new(), new(), new(), u.Pos, u.Order.Kind, u.Order.Point); if (u.Order.Kind != x.Order || u.Order.Point != x.Point) x.Feet.Sent();
                x.Feet.See(x.Was, u.Pos, u.Facing, w.Units.Find(f => f.Id == u.Target && w.Sees(0, f))?.Pos, w.Tick); var at = x.Feet.Place(u.Pos); bool real = x.Real.See(u.Pos, w.Tick), drawn = x.Drawn.See(at, w.Tick);
                sum.Alive += World.Dt; if (real) sum.Real += World.Dt; if (drawn) sum.Drawn += World.Dt; if (x.Feet.Still > 0) sum.Held += World.Dt; sum.Far = MathF.Max(sum.Far, Vector2.Distance(at, u.Pos)); all[u.Id] = x with { Was = u.Pos, Order = u.Order.Kind, Point = u.Order.Point };
            }
        });
        sum.Turned = all.Values.Sum(x => x.Real.Turned); sum.SeenToTurn = all.Values.Sum(x => x.Drawn.Turned); return sum;
    }

    /// <summary>Fight 5 is about a leash. Its worked answer keeps nine soldiers at the end of one, where they used to be seen trembling most of the time.</summary>
    [Fact] public void SoldiersAtTheEndOfALeashAreSeenStanding()
    {
        var s = Campaign.All.First(x => x.Id == "short-leash"); var sum = Watch(s, null, Solutions.For[s.Id]); log.WriteLine(sum.ToString());
        Assert.True(sum.Turned > 1000, $"nobody trembles there any more, so this shows nothing: {sum}"); Assert.True(sum.SeenToTurn < sum.Turned * .1f && sum.Drawn < sum.Real * .2f, sum.ToString()); Assert.InRange(sum.Far, 0, Steady.Most + .01f);
    }

    /// <summary>Backing off between shots is what Kite is for, so hardly anybody who does that is ever held. Nobody who walks, turns or goes to and fro twice a second is held for a moment.</summary>
    [Fact] public void WhoeverGoesSomewhereIsDrawnWhereHeIs()
    {
        var sum = Watch(Campaign.All.First(x => x.Id == "overrun"), _ => Packages.Kite(), null); log.WriteLine(sum.ToString()); Assert.InRange(sum.Held, 0, sum.Alive * .02f); Assert.InRange(sum.Far, 0, Steady.Most + .01f);
        var feet = new Steady(); var p = new Vector2(5, 5); for (int t = 1; t < 200; t++) { var was = p; p += new Vector2(t / 12 % 2 == 0 ? .1f : -.1f, .02f); feet.See(was, p, 0, null, t); Assert.Equal(p, feet.Place(p)); Assert.Equal(0, feet.Turned(0)); }
    }

    static (Steady Feet, Vector2 At, int Tick) Trembling()
    {
        var feet = new Steady(); var p = new Vector2(5, 5); int t = 1; for (; t < 60; t++) { var was = p; p += new Vector2(t % 2 == 0 ? .1f : -.1f, 0); feet.See(was, p, t % 2 * 2, t == 30 ? p + new Vector2(0, 9) : null, t); }
        Assert.Equal(1, feet.Still); Assert.InRange(Vector2.Distance(feet.Place(p), p), 0, .11f); return (feet, p, t);
    }

    [Fact] public void WhoeverTremblesAndIsSentAwayGoesWithinATenthOfASecond()
    {
        foreach (float way in new[] { .1f, -.1f }) { var (feet, p, t) = Trembling(); feet.Sent(); float seen = feet.Place(p).X; for (int n = 1; n <= 6; n++, t++) { var was = p; p += new Vector2(way, 0); feet.See(was, p, 0, null, t); float now = feet.Place(p).X; Assert.True((now - seen) * way >= 0, "he is seen to go the wrong way"); seen = now; if (n >= 3) Assert.Equal(p.X, now); } }
    }

    /// <summary>Without an order it takes a moment to be sure that he is off. Until then he follows, never far behind.</summary>
    [Fact] public void WhoeverWalksOffByHimselfIsFollowed()
    {
        var (feet, p, t) = Trembling(); for (int n = 1; n <= Steady.Stay + 4; n++, t++) { var was = p; p += new Vector2(.1f, 0); feet.See(was, p, 0, null, t); Assert.InRange(Vector2.Distance(feet.Place(p), p), 0, Steady.Most + .01f); } Assert.Equal(p, feet.Place(p)); Assert.Equal(0, feet.Still);
    }

    /// <summary>He is pulled between home and an enemy, and he looks at the enemy, or where he last saw him.</summary>
    [Fact] public void WhoeverIsHeldLooksAtTheOneHeIsAfter()
    {
        var (feet, p, t) = Trembling(); Assert.Equal(MathF.PI / 2, feet.Turned(2), 2); var on = p + new Vector2(.1f, 0); feet.See(p, on, 1.5f, on + new Vector2(-9, 0), t); Assert.Equal(MathF.PI, MathF.Abs(feet.Turned(1.5f)), 2);
        feet.Forget(); Assert.Equal(1.5f, feet.Turned(1.5f)); Assert.Equal(p, feet.Place(p));
    }
}
