using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>The way through the campaign, and what the briefing says about the squads.</summary>
public class ProgressTests
{
    static readonly string[] Twelve = Enumerable.Range(1, 12).Select(i => "f" + i).ToArray();
    static Progress Road(int[] won, params (int Fight, int Lost, bool Left)[] tried) => new(Twelve, won.Select(i => "f" + i).ToHashSet(), tried.ToDictionary(t => "f" + t.Fight, t => new Unwon { Lost = t.Lost, Left = t.Left }));
    static int[] Open(Progress p) => Enumerable.Range(0, 12).Where(p.Open).Select(i => i + 1).ToArray();

    [Fact] public void AWinOpensTheNextOne()
    {
        Assert.Equal([1], Open(Road([]))); Assert.Equal([1, 2, 3], Open(Road([1, 2]))); Assert.Equal(2, Road([1, 2]).Next); Assert.Equal(Enumerable.Range(1, 12), Open(new(Twelve, new HashSet<string>(), new Dictionary<string, Unwon>(), true)));
    }
    [Fact] public void SoDoThreeLosses()
    {
        var two = Road([1, 2, 3, 4], (5, 2, false)); Assert.Equal([1, 2, 3, 4, 5], Open(two)); Assert.Null(two.Instead(4));
        var three = Road([1, 2, 3, 4], (5, 3, false)); Assert.Equal([1, 2, 3, 4, 5, 6], Open(three)); Assert.Equal(5, three.Instead(4)); Assert.Equal(4, three.Next); Assert.False(three.Left(4));
        // It opens one fight, not everything behind it.
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], Open(Road([1, 2, 3, 4], (5, 3, true), (6, 4, false))));
        // Losses in a fight that cannot be reached open nothing.
        Assert.Equal([1], Open(Road([], (5, 9, false))));
    }
    [Fact] public void AFightThatWasLeftIsNoLongerTheNextOne()
    {
        var p = Road([1, 2, 3, 4], (5, 3, true)); Assert.True(p.Left(4)); Assert.Equal(5, p.Next); Assert.Null(p.Waiting);
        // With everything else won it is the next one again.
        Assert.Equal(4, Road([1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12], (5, 3, true)).Next);
        Assert.False(Road([1, 2, 3, 4, 5], (5, 3, true)).Left(4));
    }
    [Fact] public void TheLastFightOpensLikeEveryOther()
    {
        Assert.False(Road([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], (11, 2, false)).Open(11)); Assert.True(Road([1, 2, 3, 4, 6, 7, 8, 9, 10, 11], (5, 3, true)).Open(11));
        // Lost often enough, the one before it offers it, even with another one still waiting. Nobody has to stop at the eleventh.
        Assert.Equal(11, Road([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], (11, 3, false)).Instead(10)); Assert.Equal(11, Road([1, 2, 3, 4, 6, 7, 8, 9, 10], (5, 3, true), (11, 3, false)).Instead(10));
        // Lost often enough itself, it offers what was left earlier, and with nothing left there is nothing to offer.
        Assert.Equal(10, Road([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], (11, 3, true), (12, 3, false)).Instead(11)); Assert.Null(Road([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11], (12, 5, false)).Instead(11));
    }
    [Fact] public void AWinLeadsOnToWhatIsNotWonYet()
    {
        Assert.Equal(5, Road([1, 2, 3, 4, 5]).After(4)); Assert.Equal(7, Road([1, 2, 3, 4, 5, 6, 7]).After(4)); Assert.Equal(6, Road([1, 2, 3, 4, 6], (5, 3, true)).After(5));
        // A win in the last one leads back to what was left.
        Assert.Equal(11, Road([1, 2, 3, 4, 6, 7, 8, 9, 10, 11], (5, 3, true)).After(10)); Assert.Equal(4, Road([1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12], (5, 3, true)).After(11));
        // With all of them won it is simply the one after it, and nothing after the last.
        var all = Road([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]); Assert.Equal(1, all.After(0)); Assert.Null(all.After(11));
    }
    [Fact] public void ALeftFightIsBroughtUpAfterALaterWin()
    {
        var tried = new Dictionary<string, Unwon> { ["f5"] = new() { Lost = 3, Left = true, WonSince = 1 } }; Assert.Equal(4, new Progress(Twelve, new HashSet<string> { "f1", "f2", "f3", "f4", "f6" }, tried).Waiting);
        Assert.Equal("Short leash is still open. You have changed two rules since.", Progress.StillOpen("Short leash", 2)); Assert.Equal("Short leash is still open. You have changed a rule since.", Progress.StillOpen("Short leash", 1)); Assert.Equal("Short leash is still open.", Progress.StillOpen("Short leash", 0));
    }

    [Fact] public void OnlyRulesThatReallyChangedAreCounted()
    {
        var kite = Packages.Kite(); var mine = Packages.Kite(); mine.Name = "My kite"; List<string> then = [ShareText.Write(mine)]; Package[] ships = [kite, Packages.Press()];
        int Now(params Package[] p) => Progress.RulesChanged(then, p, ships); Assert.Equal(0, Now(mine.Clone())); Assert.Equal(0, Now());
        // A copy or another name is no change of rules.
        var copy = Packages.Press(); copy.Name = "Something else"; Assert.Equal(0, Now(mine.Clone(), copy));
        var number = mine.Clone(); number.Attack.First(r => r.Value > 0).Value += 1; Assert.Equal(1, Now(number));
        // Left alone, the same as Attack: the distance is one more number. Written out as rules of its own it still says the same, and then each of those counts too.
        var near = mine.Clone(); near.AloneWithin += 1; Assert.Equal(1, Now(near)); Package Own() => mine.Clone().AloneByItself(); Assert.Equal(0, Now(Own()));
        var guard = Own(); guard.LeftAlone.SelectMany(r => r.When).First(c => c.Value > 0).Value += 1; Assert.Equal(1, Now(guard)); var step = Own(); step.LeftAlone.First(r => r.Value > 0).Value += 1; Assert.Equal(1, Now(step));
        var off = mine.Clone(); off.Attack[0].On = false; Assert.Equal(1, Now(off)); var less = mine.Clone(); less.Attack.RemoveAt(less.Attack.Count - 1); Assert.Equal(1, Now(less)); less.Attack.Insert(0, new(Act.HoldStill)); less.Reflexes.Add(new(Act.Dodge)); Assert.Equal(2, Now(less));
    }
    [Fact] public void EveryPackageThatShipsIsLikeItselfAfterBeingWrittenDown()
    {
        var all = Packages.Starter().Concat(Campaign.All.Concat(Challenges.All).SelectMany(s => s.Given)).DistinctBy(p => p.Name).ToList(); Assert.Equal(0, Progress.RulesChanged(all.Select(ShareText.Write), all, []));
    }

    [Fact] public void SquadsAreNamedByWhereTheyStand()
    {
        Assert.Equal(["North", "South"], Muster.Places([new(13, 14), new(13, 48)])); Assert.Equal(["South", "North", "Middle"], Muster.Places([new(14, 47), new(14, 9), new(14, 28)])); Assert.Equal(["East", "West"], Muster.Places([new(12, 16), new(4, 16)]));
        Assert.Equal(["", ""], Muster.Places([new(12, 16), new(13, 18)])); Assert.Equal([""], Muster.Places([new(12, 16)])); Assert.Equal(4, Muster.Places([new(1, 1), new(1, 20), new(1, 40), new(1, 60)]).Length);
        Assert.Equal("North, 6 rifles", Muster.Who("North", Enumerable.Repeat(UnitKind.Rifle, 6))); Assert.Equal("8 rifles and 1 medic", Muster.Who("", Enumerable.Repeat(UnitKind.Rifle, 8).Prepend(UnitKind.Medic)));
    }
    [Fact] public void TheButtonSaysWhoGoesInWithoutAPackage()
    {
        Assert.Equal("Start", Muster.Start([], 2)); Assert.Equal("Start with squad 2 on Manual", Muster.Start(["2"], 2)); Assert.Equal("Start with both squads on Manual", Muster.Start(["1", "2"], 2)); Assert.Equal("Start on Manual", Muster.Start(["1"], 1));
        Assert.Equal("Start with squads 1 and 3 on Manual", Muster.Start(["1", "3"], 3)); Assert.Equal("Start with every squad on Manual", Muster.Start(["1", "2", "3"], 3)); Assert.Equal("Press 2, then Q or W", Muster.Keys("2", ["Q", "W"])); Assert.Equal("Press Q", Muster.Keys("", ["Q"]));
    }
}
