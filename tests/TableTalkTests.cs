using Macrocraft.Sim; using Xunit;
namespace Macrocraft.Tests;

public class TableTalkTests
{
    static RivalMatch After(string who, params int[] winners) { var m = RivalMatch.Start(who, 7); foreach (int w in winners) m.Finish(w, new()); return m; }

    [Fact]
    public void TheyGreetYouBeforeTheFirstRound() { foreach (var r in Rivals.All) Assert.Equal(r.Hello[0], TableTalk.Before(After(r.Id), "")); }

    [Fact]
    public void TheyNeverSayTheSameThingTwiceInARow()
    {
        foreach (var r in Rivals.All) foreach (int w in new[] { 0, 1 }) foreach (string said in w == 1 ? r.OnWin : r.OnLoss) for (int seed = 1; seed < 6; seed++)
        {
            var m = RivalMatch.Start(r.Id, seed); m.Finish(w, new()); string now = TableTalk.Before(m, said); Assert.NotEqual(said, now); Assert.Contains(now, w == 1 ? r.OnWin : r.OnLoss); Assert.DoesNotContain("Let me think", now);
        }
    }

    [Fact]
    public void WithOneRoundToGoTheySaySo()
    {
        foreach (var r in Rivals.All)
        {
            Assert.Equal(r.OneMore, TableTalk.Before(After(r.Id, 1, 1, 1, 1), "")); Assert.Equal(r.OneLeft, TableTalk.Before(After(r.Id, 0, 0, 0, 0), ""));
            // They lead, but you won the last one: then it is about that.
            Assert.Contains(TableTalk.Before(After(r.Id, 1, 1, 1, 1, 0), ""), r.OnLoss); Assert.Equal(r.OnLevel[0], TableTalk.Before(After(r.Id, -1), ""));
        }
    }

    [Fact]
    public void WhenTheyAreBoredOrStuckTheySayThatInstead() { foreach (var r in Rivals.All) { Assert.Equal(r.Stuck[0], TableTalk.Before(After(r.Id, 0), r.Stuck[0])); Assert.Equal(r.Dull[0], TableTalk.Before(After(r.Id, 1, 1), r.Dull[0])); } }
}
