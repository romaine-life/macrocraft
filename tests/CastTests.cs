using System.Numerics; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit;

/// <summary>The commanders of the campaign: who commands what, how they speak, and that they never say anything about a fight that isn't so.</summary>
public class CastTests
{
    static readonly CastPart Rusk = Cast.Parts[0];

    [Fact] public void EveryFightOfTheCampaignHasACommanderAndEachPartHasItsOwn()
    {
        var who = Campaign.All.Select(s => Cast.In(s)).ToList(); Assert.All(who, x => Assert.NotNull(x));
        Assert.Equal(Cast.Parts.Select(p => p.Who), who.Select(x => x!.Value.Part.Who).Distinct()); Assert.Equal(Cast.Parts.Length, Cast.Parts.Select(p => p.Who).Distinct().Count());
        foreach (var part in who.GroupBy(x => x!.Value.Part)) { Assert.Equal(Enumerable.Range(0, part.Count()), part.Select(x => x!.Value.At)); Assert.All(part, x => Assert.Equal(part.Count(), x!.Value.Of)); }
        Assert.Null(Cast.In(new Scenario { Id = "somewhere else" })); Assert.All(Challenges.All, s => Assert.Null(Cast.In(s)));
    }

    [Fact] public void TheyMeetYouFirstAndTheLastFightHasItsOwnLine()
    {
        foreach (var p in Cast.Parts) { var said = Enumerable.Range(0, 4).Select(i => Cast.Before(p, i, 4)).ToList(); Assert.Equal(p.Meet, said[0]); Assert.Equal(p.Final, said[3]); Assert.Equal(4, said.Distinct().Count()); Assert.Contains(p.Person.Name, p.Meet); Assert.Equal(p.Back, Cast.Before(p, 0, 4, true)); }
    }

    [Fact] public void WhoeverYouBeatInTheCampaignKnowsYouInAMatch()
    {
        foreach (var p in Cast.Parts) { var won = Cast.Fights(p).Select(s => s.Id).ToHashSet(); Assert.Equal(p.Hello, Cast.Hello(p.Person, won)); won.Remove(won.First()); Assert.Equal(p.Person.Hello[0], Cast.Hello(p.Person, won)); }
        Assert.Equal(Campaign.All, Cast.Parts.SelectMany(Cast.Fights));
    }

    [Fact] public void TheySpeakLikeGrownUps()
    {
        var all = Cast.Parts.SelectMany(p => p.Everything).ToList(); Assert.Equal(all.Count, all.Distinct().Count()); var rival = Rivals.All.SelectMany(r => r.Hello.Concat(r.OnWin).Concat(r.OnLoss).Concat(r.OnLevel).Concat(r.Stuck).Concat(r.Dull).Append(r.OneMore).Append(r.OneLeft).Append(r.WonMatch).Append(r.LostMatch)).ToHashSet();
        foreach (var s in all)
        {
            Assert.True(s.Length > 0 && Regex.IsMatch(s, @"^[A-Z].*[.?]$"), $"Not a sentence: {s}"); Assert.DoesNotMatch("[!\";—–]|\\.\\.\\.", s); Assert.DoesNotContain(s, rival); // Their lines in a match stay special.
            Assert.True(s.Length <= (Cast.Parts.Any(p => p.Beaten == s) ? 125 : Cast.Parts.Any(p => p.Hello == s) ? 95 : 78), $"Too long for its plate: {s}");
        }
        Assert.All(Cast.Parts, p => { Assert.InRange(p.Lost.Length, 2, 3); Assert.InRange(p.Won.Length, 2, 3); Assert.NotEmpty(p.Between); });
    }

    [Fact] public void ThreeLossesGiveThreeLinesAndThenTheyKeepQuiet()
    {
        foreach (var p in Cast.Parts)
        {
            var said = new List<string>(); for (int i = 0; i < Cast.Patience; i++) said.Add(Cast.After(p, new() { LostBefore = i, OutOfTime = i > 0 }, false, said)!);
            Assert.Equal(Cast.Patience, said.Distinct().Count()); Assert.Contains(p.Clock, said); Assert.Null(Cast.After(p, new() { LostBefore = Cast.Patience, OutOfTime = true }, false, said)); Assert.Equal(p.Stubborn, Cast.After(p, new() { Won = true, LostBefore = 5 }, false, said));
        }
    }

    [Fact] public void ALineAboutHowItWentIsOnlySaidWhenItWentThatWay()
    {
        var rng = new Random(5); bool B() => rng.Next(2) == 0;
        foreach (var p in Cast.Parts)
        {
            var said = new List<string>();
            for (int i = 0; i < 4000; i++)
            {
                var f = new CastFacts { Won = B(), LostBefore = rng.Next(7), Again = B(), FirstTry = B(), Faster = B(), Horn = B(), Led = B(), Cart = B(), OutOfTime = B(), ThroughGate = B(), Close = B(), OneLeft = B(), Flawless = B() }; bool last = rng.Next(4) == 0; string? s = Cast.After(p, f, last, said);
                if (s == null) { Assert.True(f.Won ? f.Again && !f.Faster : f.LostBefore >= Cast.Patience); continue; }
                Assert.True(p.Won.Contains(s) ? f.Won : p.Lost.Contains(s) ? !f.Won : s == p.Horn ? !f.Won && f.Horn : s == p.Led ? !f.Won && f.Led : s == p.Cart ? !f.Won && f.Cart : s == p.Clock ? !f.Won && f.OutOfTime : s == p.Gate ? !f.Won && f.ThroughGate : s == p.Close ? !f.Won && f.Close : f.Won && (s == p.Stubborn ? f.LostBefore > Cast.Patience : s == p.FirstTry ? f.FirstTry : s == p.OneLeft ? f.OneLeft : s == p.Flawless ? f.Flawless : s == p.Faster ? f.Again && f.Faster : s == p.Beaten && last && !f.Again), s);
                said.Remove(s); said.Add(s);
            }
            Assert.Equal(p.Everything.Except([p.Meet, p.Final, p.Back, p.Hello, .. p.Between]).Order(), said.Order()); // Everything they could say was heard.
        }
    }

    [Fact] public void NobodyRepeatsALineWhileAnotherFits()
    {
        var said = new List<string>(); for (int i = 0; i < 9; i++) { string s = Cast.After(Rusk, new() { Won = true }, false, said)!; Assert.DoesNotContain(s, said.TakeLast(Rusk.Won.Length - 1)); said.Remove(s); said.Add(s); }
    }

    [Fact] public void TheyTalkAboutTheReasonOnTheResult()
    {
        Cause C(Fault k, string says = "") => new(k, 1, 0, "Kite", says, .5f); var lost = new CastFacts { OutOfTime = true };
        foreach (var p in Cast.Parts)
        {
            Assert.Equal(p.Horn, Cast.After(p, lost.Because(C(Fault.Horn)), false, [])); Assert.Equal(p.Led, Cast.After(p, lost.Because(C(Fault.Led)), false, [])); Assert.Equal(p.Cart, Cast.After(p, lost.Because(C(Fault.Aim, "Squad 1, with Kite, put 40% of its hits into decoys.")), false, []));
            Assert.Equal(p.Clock, Cast.After(p, lost.Because(C(Fault.Aim, "Squad 1, with Kite, put 40% of its hits into brawlers.")), false, [])); Assert.Equal(p.Clock, Cast.After(p, lost.Because(null), false, [])); Assert.Equal(p.Clock, Cast.After(p, lost.Because(C(Fault.Horn)), false, [p.Horn]));
        }
        Assert.Equal(new CastFacts { Won = true }, new CastFacts { Won = true }.Because(C(Fault.Horn)));
    }

    // ---- what they can tell from the field

    static (World W, Scenario S) Field(float limit, Gate[] gates, params Squad[] squads) { var s = new Scenario { Width = 50, Height = 30, Gates = gates, TimeLimit = limit }; s.Squads.AddRange(squads); return (s.Build(new Tuning()), s); }
    static CastFacts End(World w, Scenario s, float seconds = 40) { for (int i = 0; i < seconds * World.Rate && w.Winner < 0; i++) w.Step(); Assert.True(w.Winner >= 0); w.Step(); return CastFacts.Of(w, s); }
    static void Kill(World w, int team, int but) { foreach (var u in w.Units.Where(u => u.Team == team).Skip(but).ToList()) u.Hp = 0; }

    [Fact] public void TheyKnowWhenTheClockBeatYou() { var (w, s) = Field(2, [], new(0, UnitKind.Rifle, 6, 5, 15), new(1, UnitKind.Rifle, 6, 45, 15)); var f = End(w, s); Assert.True(f is { Won: false, OutOfTime: true, ThroughGate: false, Close: false }); }

    [Fact] public void TheyKnowWhenSomebodyGotThroughTheGate()
    {
        var (w, s) = Field(60, [new(0, 10, 2, 10)], new Squad(0, UnitKind.Rifle, 4, 45, 3), new Squad(1, UnitKind.Runner, 1, 14, 15) { Attack = new(1, 15), Package = Packages.Raider() }); var f = End(w, s); Assert.True(f is { Won: false, ThroughGate: true, OutOfTime: false });
        // Beaten first, and only then does somebody stroll through: that isn't how it was lost.
        (w, s) = Field(60, [new(0, 10, 2, 10)], new Squad(0, UnitKind.Rifle, 4, 45, 3), new Squad(1, UnitKind.Runner, 1, 14, 15) { Attack = new(1, 15), Package = Packages.Raider() }); w.Step(); Kill(w, 0, 0); for (int i = 0; i < 8 * World.Rate; i++) w.Step(); Assert.NotEmpty(w.Through); Assert.False(CastFacts.Of(w, s).ThroughGate);
    }

    [Fact] public void TheyKnowHowCloseItWas()
    {
        (World, Scenario) Two() => Field(60, [], new(0, UnitKind.Rifle, 6, 5, 15), new(1, UnitKind.Rifle, 6, 45, 15));
        var (w, s) = Two(); w.Step(); Kill(w, 1, 2); Kill(w, 0, 0); Assert.True(End(w, s) is { Won: false, Close: true }); (w, s) = Two(); w.Step(); Kill(w, 1, 3); Kill(w, 0, 0); Assert.False(End(w, s).Close);
        (w, s) = Two(); w.Step(); Kill(w, 1, 0); Assert.True(End(w, s) is { Won: true, Flawless: true, OneLeft: false }); (w, s) = Two(); w.Step(); Kill(w, 0, 1); Kill(w, 1, 0); Assert.True(End(w, s) is { Won: true, Flawless: false, OneLeft: true });
        (w, s) = Two(); w.Step(); Kill(w, 0, 5); Kill(w, 1, 0); Assert.True(End(w, s) is { Won: true, Flawless: false, OneLeft: false });
    }
}
