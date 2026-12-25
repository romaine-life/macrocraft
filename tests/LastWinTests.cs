using System.Text.Json; using Macrocraft.Sim; using Xunit;
/// <summary>The player's last win: kept with every order, played again another evening, and told in one true sentence.</summary>
public class LastWinTests
{
    /// <summary>A whole fight with a change of package in the middle, played the way the game does it.</summary>
    static (World W, Recording Rec) Play(Scenario s, Package first, Package? later = null, int at = 240)
    {
        var w = s.Build(new Tuning()); var rec = new Recording(); int[] Mine() => w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(); w.Issue(new(0, OrderKind.Idle, Mine(), SetsPackage: true, Package: first)); w.Flush(); rec.Add(w);
        while (w.Winner < 0) { if (w.Tick == at && later != null) w.Issue(new(0, OrderKind.Idle, Mine(), SetsPackage: true, Package: later)); if (w.Tick % 60 == 0 && w.Units.FirstOrDefault(u => u.Team == 1) is { } foe) w.Issue(new(0, OrderKind.Attack, Mine(), foe.Pos)); w.Step(); rec.Add(w); } return (w, rec);
    }
    static readonly DateTime Now = new(2026, 12, 24, 19, 0, 0);
    static LastWin Kept(LastWin w) => JsonSerializer.Deserialize<LastWin>(JsonSerializer.Serialize(w))!;

    [Fact] public void AWinComesOutTheSameAfterBeingSaved()
    {
        var s = Campaign.All[0]; var (w, rec) = Play(s, Packages.Kite(), Packages.Press()); var win = Kept(LastWin.Of(s.Id, w, rec, 4, false, Now)); Assert.Equal(["Kite"], win.First); Assert.Equal(["Press"], win.Later); Assert.Equal(w.Tick, win.End);
        // Only a win is ever shown.
        if (w.Winner != 0) Assert.Null(win.Read(s));
        (w, rec) = Play(s, Packages.Kite()); Assert.Equal(0, w.Winner); win = Kept(LastWin.Of(s.Id, w, rec, 4, false, Now)); var again = win.Read(s); Assert.NotNull(again); Assert.Empty(win.Later);
        // Led twice at the same moment, as the menu does it, it still comes out the same.
        var r = again.Build(); while (r.Winner < 0) { again.Lead(r); again.Lead(r); r.Step(); } Assert.Equal(w.Tick, r.Tick); Assert.Equal(w.Units.Select(u => (u.Id, u.Pos, u.Hp)), r.Units.Select(u => (u.Id, u.Pos, u.Hp)));
        // A game that has changed since shows nothing rather than something that did not happen.
        win.End += 30; Assert.Null(win.Read(s)); win.End -= 30; win.Orders = "{"; Assert.Null(win.Read(s)); win.Orders = "null"; Assert.Null(win.Read(s));
    }
    [Fact] public void ABaseIsKeptToo()
    {
        // Whether a fight with a base can be kept word for word or not, asking must never fail.
        var s = Campaign.All[^1]; var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 16 }])); for (int i = 0; i < 300; i++) { w.Step(); rec.Add(w); } Kept(LastWin.Of(s.Id, w, rec, 1, false, Now)).Read(s);
    }

    [Fact] public void ItIsToldInOneSentence()
    {
        LastWin W(int tries, string[] first, string[] later, bool again = false) => new() { At = Now.AddDays(-2), Try = tries, Again = again, First = [.. first], Later = [.. later] }; string S(LastWin w) => w.Says("Change of plan", Now);
        Assert.Equal("On Tuesday you won Change of plan on your fourth try, with Kite and then Press.", S(W(4, ["Kite"], ["Press"]))); Assert.Equal("On Tuesday you won Change of plan on your first try, by hand.", S(W(1, [], []))); Assert.Equal("On Tuesday you won Change of plan, with Kite.", S(W(0, ["Kite"], [])));
        Assert.Equal("On Tuesday you won Change of plan again, with Kite and Guard, and then Press.", S(W(3, ["Kite", "Guard"], ["Press"], true))); Assert.Equal("On Tuesday you won Change of plan on your 21st try, with four packages.", S(W(21, ["A", "B"], ["C", "D"]))); Assert.Equal("On Tuesday you won Change of plan on your 12th try, by hand at first and then with Kite.", S(W(12, [], ["Kite"])));
        Assert.Equal("On Tuesday you won Change of plan on your fourth try, with two packages.", W(4, ["Kite"], ["Press"]).Says("Change of plan", Now, false));
    }
    [Fact] public void DaysAreSaidTheWayPeopleSayThem()
    {
        Assert.Equal("Yesterday", LastWin.Day(Now.AddDays(-1).AddHours(4), Now)); Assert.Equal("On Friday", LastWin.Day(Now.AddDays(-6), Now)); Assert.Equal("On 17 December", LastWin.Day(Now.AddDays(-7), Now)); Assert.Equal("On 3 December 2025", LastWin.Day(new(2025, 12, 3), Now));
        Assert.Equal("about half a minute", LastWin.About(28)); Assert.Equal("about a minute", LastWin.About(58)); Assert.Equal("about a minute and a half", LastWin.About(88)); Assert.Equal("about two minutes", LastWin.About(106)); Assert.Equal("about four minutes", LastWin.About(240));
    }
    [Fact] public void TheWarmUpIsShortAndWonAlready()
    {
        Assert.Equal(2, LastWin.WarmUp([(0, 40), (1, 60), (2, 55), (3, 70)], 4, 3)); Assert.Equal(0, LastWin.WarmUp([(0, 40)], 1, 0)); Assert.Null(LastWin.WarmUp([], 0, 0)); Assert.Equal(1, LastWin.WarmUp([(0, 40), (1, 60), (2, 155), (3, 170)], 4, 3)); Assert.Equal(1, LastWin.WarmUp([(0, 240), (1, 160)], 2, 0));
        // One that lies behind the fight that is waiting would lead away from it.
        Assert.Equal(1, LastWin.WarmUp([(0, 40), (1, 60), (8, 50)], 4, 0));
    }
}
