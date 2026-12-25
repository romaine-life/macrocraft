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
        var awake = Packages.Kite(); awake.AloneWithin += 1; Assert.True(PackageSign.Of(awake).Own); // How near an enemy wakes it is a rule as well.
    }
}

/// <summary>The painted flags, looked at as pixels at the sizes they have on screen.</summary>
public class FlagPaintTests
{
    static readonly PackageSign[] Signs = [.. Packages.Starter().Append(Packages.Guard()).Append(Packages.LongLeash()).Append(Packages.TimidKite()).Append(Packages.Bait()).Append(Packages.Wall()).Append(Packages.SoundTheCharge()).Append(new Package()).Append(null).Select(PackageSign.Of).Distinct()];
    static (byte R, byte G, byte B, byte A)[] Pixels(PackageSign s, float k, FlagLook look = FlagLook.Ours) { var p = FlagPaint.Paint(s, 0x56cdb9, k, look); var (w, h) = FlagPaint.Size(k); Assert.Equal(w * h * 4, p.Length); return Enumerable.Range(0, w * h).Select(i => (p[i * 4], p[i * 4 + 1], p[i * 4 + 2], p[i * 4 + 3])).ToArray(); }

    /// <summary>
    /// At 46 by 30 pixels, and still at 28 by 18, which is what a squad's tab has left in a small window. What a flag has no room for is not in its words either,
    /// so two flags look the same exactly when the same is said about them.
    /// </summary>
    [Theory, InlineData(1f, 14), InlineData(.62f, 6)] public void TwoFlagsLookAlikeOnlyWhenTheyMeanTheSame(float k, int least)
    {
        var all = Signs.Select(s => (Says: string.Join(" ", FlagPaint.Reads(s)), P: Pixels(s, k))).ToList(); Assert.True(all.Select(a => a.Says).Distinct().Count() >= 16);
        for (int i = 0; i < all.Count; i++) for (int j = 0; j < i; j++) { int differ = all[i].P.Zip(all[j].P).Count(q => Math.Abs(q.First.R - q.Second.R) + Math.Abs(q.First.G - q.Second.G) + Math.Abs(q.First.B - q.Second.B) + Math.Abs(q.First.A - q.Second.A) > 180); Assert.True(all[i].Says == all[j].Says ? differ == 0 : differ >= least, $"\"{all[i].Says}\" and \"{all[j].Says}\" differ in {differ} pixels"); }
    }

    [Fact] public void OursIsBlueAndTheEnemyIsRed()
    {
        foreach (var s in Signs)
        {
            var p = Pixels(s, 1); int blue = p.Count(c => c.A > 200 && c.B > c.R + 60), red = p.Count(c => c.A > 200 && c.R > 220 && c.B < 90), theirs = Pixels(s, 1, FlagLook.Theirs).Count(c => c.A > 200 && c.R > c.B + 60);
            if (s.Main == Sign.Manual) { Assert.Equal(0, blue + red); Assert.InRange(p.Count(c => c.A > 200), 60, 200); continue; } // Nothing but the pole.
            Assert.True(blue > 420, $"{s}: {blue} blue pixels"); Assert.True(theirs > 420, $"{s}: {theirs} of theirs"); if (s.Main is Sign.Beam or Sign.Nothing) Assert.Equal(0, red); else Assert.InRange(red, 14, 40);
        }
    }

    [Fact] public void AShorterDistanceTakesOneArrowheadAway()
    {
        int Heads(float v) { var p = Packages.Kite(); p.Attack[1].Value = v; return FlagPaint.Arrows(PackageSign.Of(p)).Count(a => a.Way < 0); } Assert.Equal((2, 1, 3), (Heads(4.5f), Heads(1.5f), Heads(7)));
        // One that does both shows the other way as one small arrowhead, next to the pole or next to the enemy.
        var press = FlagPaint.Arrows(PackageSign.Of(Packages.Press())); Assert.Equal([1, 1, -1], press.Select(a => a.Way)); Assert.True(press[2].H < press[0].H * .8f && press[2].X > press[1].X);
    }

    /// <summary>On a rival's page the dot is blue and is the player, and in one colour setting it is orange. So the sentences name no colour and no owner.</summary>
    [Fact] public void TheWordsAreTrueOnTheirFlagsToo() { foreach (var s in Signs) foreach (string x in FlagPaint.Reads(s with { Own = false })) Assert.DoesNotMatch(@"\b(red|blue|you|your)\b", x); }

    [Fact] public void EveryMarkIsExplained() { foreach (var s in Signs) { var l = FlagPaint.Reads(s); Assert.NotEmpty(l); Assert.All(l, x => Assert.True(x.EndsWith('.') && !x.Contains('{') && char.IsUpper(x[0]))); Assert.Equal(1 + (s.Main is Sign.Back && s.In > 0 && s.Back < 3 || s.Main is Sign.In && s.Back > 0 && s.In < 3 ? 1 : 0) + (s.Apart && s.Main != Sign.Stands ? 1 : 0) + (s.Reflex ? 1 : 0) + (s.Own ? 1 : 0), l.Count); } }
}
