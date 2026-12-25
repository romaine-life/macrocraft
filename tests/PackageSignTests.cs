using Macrocraft.Sim; using Xunit;

/// <summary>A package's sign says what its rules do, whatever it is called.</summary>
public class PackageSignTests
{
    static Rule R(Act a, float v = 0, params Condition[] c) => new(a, c) { Value = v };
    static Condition C(Cond k, float v = 0) => new(k, v);
    static Package P(params Rule[] r) => new() { Attack = r.ToList() };
    static PackageSign Of(params Rule[] r) => PackageSign.Of(P(r));

    /// <summary>What it is about, how far it steps back, how near it goes in, and the rest in letters: a apart, r reflex, b behind, p place.</summary>
    static string Say(PackageSign s) => $"{s.Main} {s.Back} {s.In} " + (s.Apart ? "a" : "") + (s.Reflex ? "r" : "") + (s.Behind ? "b" : "") + (s.Place > 0 ? "p" + s.Place : "");

    [Fact] public void EveryPackageThePlayerIsGivenSaysWhatItDoes()
    {
        var want = new Dictionary<string, string>
        {
            ["Kite"] = "Back 2 0 ", ["Press"] = "In 1 2 ", ["Hold the line"] = "In 0 2 a", ["Fire as you go"] = "Back 2 0 r", ["Encircle"] = "Around 0 0 ", ["Sidestep"] = "In 0 1 r", ["Bombard"] = "Back 3 0 ", ["Headhunter"] = "In 0 2 ", ["Bulwark"] = "Stands 0 0 ",
            ["Loose order"] = "Back 2 0 ar", ["Roll in"] = "Keg 0 0 a", ["Hook and haul"] = "Hook 0 0 ", ["Patch up"] = "Beam 1 0 ", ["Blackout"] = "Field 1 1 ", ["Stand guard"] = "Place 0 0 p1", ["Not falling for it"] = "Place 0 0 p1", ["Catch your breath"] = "Back 2 0 ",
            ["Second wave"] = "Around 0 0 b", ["Bodyguard"] = "Back 2 0 ", ["Share them out"] = "Back 3 0 ", ["Guard"] = "Place 1 2 p1", ["Long leash"] = "Place 1 2 p2", ["Loose kite"] = "Back 1 0 ",
        };
        foreach (var p in Packages.Starter().Append(Packages.Guard()).Append(Packages.LongLeash()).Append(Packages.TimidKite())) { Assert.True(want.ContainsKey(p.Name), p.Name + " is new: write down what its flag should show"); Assert.Equal(p.Name + ": " + want[p.Name], p.Name + ": " + Say(PackageSign.Of(p))); }
    }

    [Fact] public void TheNameNeverMatters() { var p = Packages.Kite(); p.Name = "Press"; p.Note = "Closes in."; Assert.Equal(PackageSign.Of(Packages.Kite()), PackageSign.Of(p)); Assert.False(PackageSign.Of(p).Own); }

    [Fact] public void StepsBackInThreeGrades()
    {
        int Back(float v) => PackageSign.Of(Packages.Kite(v)).Back; Assert.Equal([1, 1, 2, 2, 2, 3, 3], new[] { 1.5f, 2.5f, 2.75f, 4.5f, 5, 5.25f, 12 }.Select(Back));
        int In(float v) => Of(R(Act.Chase, v, C(Cond.Reloading)), R(Act.Shoot)).In; Assert.Equal([3, 2, 2, 1], new[] { 0, 1.5f, 2.5f, 4 }.Select(In));
        // A rule that lets go as soon as nobody is within 2 never gets to 6, unless it is kept up.
        Assert.Equal(1, Of(R(Act.BackAway, 6, C(Cond.EnemyWithin, 2)), R(Act.Shoot)).Back); Assert.Equal(3, Of(new Rule(Act.BackAway, C(Cond.EnemyWithin, 2)) { Value = 6, For = 3 }, R(Act.Shoot)).Back);
    }

    [Fact] public void OnlyRulesThatAreOnAndReachedCount()
    {
        var p = Packages.Kite(); p.Attack[1].On = false; Assert.Equal(Sign.Stands, PackageSign.Of(p).Main); Assert.True(PackageSign.Of(p).Stands);
        Assert.Equal(Sign.Stands, Of(R(Act.Shoot), R(Act.BackAway, 4)).Main); Assert.False(Of(R(Act.Shoot), R(Act.LightFuse)).Keg);
    }

    [Fact] public void WhatItDoesNowAndThenDoesNotHideWhatItAlwaysDoes()
    {
        var press = Packages.Press(); press.Attack.Insert(1, R(Act.BackAway, 8, C(Cond.HealthBelow, 35))); Assert.Equal((Sign.In, 1), (PackageSign.Of(press).Main, PackageSign.Of(press).Back));
        // With nothing else to tell, that is what it is about.
        Assert.Equal((Sign.Back, 3), (Of(R(Act.BackAway, 8, C(Cond.HealthBelow, 35)), R(Act.Shoot)).Main, Of(R(Act.BackAway, 8, C(Cond.HealthBelow, 35)), R(Act.Shoot)).Back));
    }

    [Fact] public void NoPackageAndNoRulesAreTwoThings()
    {
        Assert.Equal(default, PackageSign.Of(null)); Assert.Equal(Sign.Manual, PackageSign.Of(null).Main); Assert.Equal(Sign.Nothing, PackageSign.Of(new()).Main); Assert.False(PackageSign.Of(new()).Stands); Assert.Equal(Sign.Nothing, Of(R(Act.AimWeakest)).Main);
        Assert.Equal(Sign.Back, PackageSign.Of(new() { LeftAlone = { R(Act.BackAway, 4) } }).Main); Assert.True(PackageSign.Of(new() { Reflexes = { R(Act.Dodge, 0, C(Cond.ShellComing)) } }) is { Main: Sign.Stands, Reflex: true });
    }

    [Fact] public void ChangingOneNumberMakesItThePlayersOwn()
    {
        foreach (var p in Packages.Starter()) Assert.False(PackageSign.Of(p).Own, p.Name); foreach (var s in Campaign.All.Concat(Challenges.All)) foreach (var p in s.Given.Concat(s.Squads.Select(q => q.Package).OfType<Package>())) Assert.False(PackageSign.Of(p).Own, $"{p.Name} in {s.Title}");
        var mine = Packages.Kite(); mine.Attack[1].Value = 3.5f; Assert.True(PackageSign.Of(mine).Own); mine.Attack[1].Value = 4.5f; Assert.False(PackageSign.Of(mine).Own); mine.Attack[0].On = false; Assert.True(PackageSign.Of(mine).Own);
    }
}
