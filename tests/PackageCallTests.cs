using Macrocraft.Sim; using Xunit;

/// <summary>The call of a package says what the package does, and no two that share a fight sound alike. How it sounds is measured by tools/sfxcheck.</summary>
public class PackageCallTests
{
    static PackageCall Of(Package? p) => PackageCall.Of(p);
    static List<Package> Given => [.. Packages.Starter(), Packages.Guard(), Packages.LongLeash(), Packages.TimidKite()];
    static IEnumerable<Package> Everybody => Given.Concat(Campaign.All.Concat(Challenges.All).SelectMany(s => s.Given.Concat(s.Squads.Select(q => q.Package).OfType<Package>())));

    [Fact] public void FallingStepsBackRisingClosesInTurningGoesRoundAndOneNoteStands()
    {
        foreach (var p in Everybody)
        {
            var s = PackageSign.Of(p); var n = Of(p).Notes; if (Of(p).Broken) { Assert.Equal(Sign.Nothing, s.Main); continue; }
            if (s.Main == Sign.Back) Assert.True(n[^1] < n[0], p.Name + " steps back but does not fall"); if (s.Main == Sign.In) Assert.True(n[^1] > n[0], p.Name + " closes in but does not rise");
            if (s.Main == Sign.Around) Assert.True(n[0] == n[2] && n[1] != n[0], p.Name + " goes round but does not turn"); if (s.Main == Sign.Stands) Assert.Single(n.Distinct()); Assert.Equal(s.Place > 0, Of(p).Place > 0);
        }
        Assert.Equal([81, 74], Of(Packages.Kite()).Notes); Assert.Equal([77], Of(Packages.Bulwark()).Notes);
    }

    [Fact] public void TheFartherItGoesTheWiderTheLeap()
    {
        int Leap(float v) => Of(Packages.Kite(v)).Notes is var n ? n[0] - n[^1] : 0; Assert.True(Leap(1.5f) < Leap(4.5f) && Leap(4.5f) < Leap(7)); Assert.Equal(12, Leap(7));
        int Rise(float v) => Of(new() { Attack = { new Rule(Act.Chase, new Condition(Cond.Reloading)) { Value = v }, new Rule(Act.Shoot) } }).Notes is var n ? n[^1] - n[0] : 0; Assert.True(Rise(4) < Rise(2) && Rise(2) < Rise(.5f));
    }

    [Fact] public void TheInstrumentTellsTheJobBeforeTheFirstNoteIsOver()
    {
        foreach (var p in Everybody)
        {
            var s = PackageSign.Of(p); if (s.Main == Sign.Nothing || Of(p).Broken) continue;
            var on = s.Main switch { Sign.In => Pipe.Bugle, Sign.Stands or Sign.Place => Pipe.Reed, Sign.Back or Sign.Around => Pipe.Horn, _ => Pipe.Whistle }; Assert.True(Of(p).On == on, $"{p.Name} ({s.Main}) is blown on the {Of(p).On}");
        }
        Assert.True(Given.Select(p => Of(p).On).Distinct().Count() >= 3, "what the player starts with is blown on fewer than three instruments"); Assert.NotEqual(Of(Packages.Press()).On, Of(Packages.Guard()).On);
    }

    [Fact] public void ManualBreaksOffAndNothingElseDoes()
    {
        var m = Of(null); Assert.True(m.Broken); Assert.True(m.Beats[^1].At + m.Beats[^1].Len < .2f); Assert.True(Of(new()).Broken); foreach (var p in Given) Assert.False(Of(p).Broken, p.Name);
    }

    [Fact] public void EveryCallIsShortAndInTheKeyOfTheMusic()
    {
        foreach (var c in Everybody.Select(Of).Append(Of(null)))
        {
            Assert.InRange(c.Notes.Length, 1, 3); Assert.Equal(c.Notes.Length, c.Beats.Length); foreach (int n in c.Notes) { Assert.Contains(n % 12, new[] { 0, 2, 4, 5, 7, 9, 10 }); Assert.InRange(n, 62, 86); }
            Assert.Equal(PackageCall.First, c.Beats[0].At); Assert.All(c.Beats, b => Assert.True(b.Len >= .04f)); if (!c.Broken) Assert.Equal(PackageCall.Ends, c.Beats[^1].At + c.Beats[^1].Len, 3); Assert.True(c.Beats[^1].At <= .25f, "the last note comes too late to be held");
        }
    }

    [Fact] public void NoTwoPackagesOfThePlayerSoundTheSame()
    {
        var all = Given.Select(p => (p.Name, C: Of(p))).Append((Name: "Manual", C: Of(null))).ToList();
        for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) Assert.True(PackageCall.Unlike(all[i].C, all[j].C) >= .1f, $"{all[i].Name} and {all[j].Name} sound alike: {all[i].C.Key}, {all[j].C.Key}");
    }

    /// <summary>One whole note and the start of another: that much has to be different when two packages are on the keys together.</summary>
    [Fact] public void OnTheKeysOfOneFightTheyDifferByMoreThanANote()
    {
        foreach (var f in Campaign.All.Concat(Challenges.All)) { var keys = f.Given.Select(p => (p.Name, C: Of(p))).Append((Name: "Manual", C: Of(null))).ToList(); for (int i = 0; i < keys.Count; i++) for (int j = i + 1; j < keys.Count; j++) Assert.True(PackageCall.Unlike(keys[i].C, keys[j].C) >= .14f, $"{keys[i].Name} and {keys[j].Name} in {f.Title}"); }
    }

    [Fact] public void ANameChangesNothingAndARuleDoes()
    {
        var p = Packages.Kite(); p.Name = "Mine"; Assert.Equal(Of(Packages.Kite()).Key, Of(p).Key); p.Attack[1].Value = 1.5f; Assert.NotEqual(Of(Packages.Kite()).Key, Of(p).Key); p.Attack.RemoveAt(1); Assert.Equal([77], Of(p).Notes);
    }
}
