using Macrocraft.Sim;
using Xunit;
namespace Macrocraft.Tests;

/// <summary>What the player wrote themselves is every line in which their package is not the one it was made from.</summary>
public class OwnLineTests
{
    static Package Made(Package from, Action<Package> change) { var p = from.Clone(); p.Name = "My " + from.Name.ToLowerInvariant(); p.Note = $"Made from {from.Name}."; change(p); return p; }
    static string Rules(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }

    [Fact] public void ACopyWithNothingChangedHasNoLineOfItsOwn() { foreach (var p in Shelf.Shipped()) Assert.Empty(OwnLine.Between(p, Made(p, _ => { }))); }

    [Fact] public void ANumberThatWasDraggedIsOneLineAndTheNumberStandsOut()
    {
        var was = Packages.LongLeash(); var now = Made(was, p => p.Attack.SelectMany(r => r.When).First(c => c.Kind == Cond.FarFromSpot).Value = 6); var l = Assert.Single(OwnLine.Between(was, now)); Assert.Equal(l.Rule, l.Was); Assert.Contains("more than 6 from", l.Words); Assert.Contains("more than 20 from", l.WordsThen);
        Assert.Equal(["6"], l.Marked().Where(x => x.New).Select(x => x.Text)); Assert.Equal(l.Words, string.Join(" ", l.Marked().Select(x => x.Text))); Assert.Equal(Rules(was), Rules(l.PutBack()));
    }

    [Fact] public void AWordThatWasPickedStandsOut()
    {
        var was = Packages.ShieldBreaker(); int at = was.Attack.FindIndex(r => r.Do == Act.AimType); var now = Made(was, p => p.Attack[at].Type = UnitKind.Rifle); var l = Assert.Single(OwnLine.Between(was, now)); Assert.Contains(l.Marked(), x => x.New && x.Text.Contains("rifle")); Assert.DoesNotContain(l.Marked(), x => x.New && x.Text.Contains("aim")); Assert.Equal(Rules(was), Rules(l.PutBack()));
    }

    [Fact] public void AnIfThatWasAddedIsStillThatLine()
    {
        var was = Packages.AlwaysDodge(); var now = Made(was, p => p.Reflexes[0].When.Add(new(Cond.EnemyAimedStraightInARow, 1))); var l = Assert.Single(OwnLine.Between(was, now)); Assert.Equal((Part.Reflexes, 0, 0), (l.Part, l.Rule, l.Was)); Assert.Contains(l.Marked(), x => x.New); Assert.Equal(Rules(was), Rules(l.PutBack()));
    }

    [Fact] public void ALineOfTheirOwnIsNewAndCanBeTakenOut()
    {
        var was = Packages.HoldTheLine(); var now = Made(was, p => p.Attack.Insert(1, new(Act.BackAway, new Condition(Cond.Reloading), new Condition(Cond.TargetIs, 0, UnitKind.Brawler)) { Value = 4.5f })); var l = Assert.Single(OwnLine.Between(was, now)); Assert.Equal((1, -1), (l.Rule, l.Was)); Assert.Null(l.WordsThen); Assert.False(l.Gone); Assert.Equal(Rules(was), Rules(l.PutBack()));
    }

    [Fact] public void ALineThatWasTakenOutSwitchedOffOrMovedIsFoundToo()
    {
        var was = Packages.Kite(); int at = was.Attack.FindIndex(r => r.Do == Act.BackAway); var l = Assert.Single(OwnLine.Between(was, Made(was, p => p.Attack.RemoveAt(at)))); Assert.True(l.Gone); Assert.Equal((-1, at), (l.Rule, l.Was)); Assert.Equal(Rules(was), Rules(l.PutBack()));
        l = Assert.Single(OwnLine.Between(was, Made(was, p => p.Attack[at].On = false))); Assert.True(l.Gone); Assert.Equal(Rules(was), Rules(l.PutBack()));
        var long_ = Shelf.Shipped().First(p => p.Attack.Count > 2); l = Assert.Single(OwnLine.Between(long_, Made(long_, p => { var r = p.Attack[0]; p.Attack.RemoveAt(0); p.Attack.Add(r); }))); Assert.Equal(Rules(long_), Rules(l.PutBack()));
    }

    [Fact] public void SeveralChangesAreSeveralLinesAndEachCanBePutBackByItself()
    {
        var was = Packages.Kite(); var now = Made(was, p => { p.Attack[^1].When.Add(new(Cond.EnemyWithin, 9)); p.Attack.First(r => r.Do == Act.BackAway).Value += 2; p.Reflexes.Add(new(Act.Dodge, new Condition(Cond.ShellComing))); }); var all = OwnLine.Between(was, now); Assert.Equal(3, all.Count);
        foreach (var l in all) Assert.Equal(2, OwnLine.Between(was, l.PutBack()).Count); Assert.Equal(Rules(was), Rules(OwnLine.PutBack(now, all))); foreach (var l in all) Assert.Single(OwnLine.Between(was, OwnLine.PutBack(now, all.Where(x => x != l).ToList())));
    }

    [Fact] public void HowCloseLeftAloneBeginsIsALineToo()
    {
        var was = Packages.Kite(); if (!was.AloneLikeAttack) was.Alone(6); var now = Made(was, p => p.AloneWithin = 9); var l = Assert.Single(OwnLine.Between(was, now)); Assert.True(l.Alone); Assert.Contains("9", l.Words); Assert.Equal(["9"], l.Marked().Where(x => x.New).Select(x => x.Text)); Assert.Equal(Rules(was), Rules(l.PutBack()));
    }

    [Fact] public void EveryLineOfAPackageWrittenFromNothingIsTheirs() { var p = new Package { Name = "Mine", Attack = { new(Act.AimWeakest), new(Act.Shoot) }, AloneWithin = 6 }; Assert.Equal(2, OwnLine.Between(null, p).Count); }
}

/// <summary>
/// "Your line won this", held against the fight itself by somebody who has not read how it was found. A plain player changes one, two or three things at random in a package until it wins.
/// Then the same orders are given again, once with the package as it came, and that has to lose, and once with nothing but one of the named lines put back.
/// OWN=300 plays that many instead of the usual ones, FROM=1000 other ones.
/// </summary>
public class OwnLineWinTests(Xunit.Abstractions.ITestOutputHelper log)
{
    static int Env(string name, int usual) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : usual;
    static readonly List<Scenario> Fights = Campaign.All.Concat(Challenges.All).Where(s => s is { CanEdit: true, FullBase: false, Economy: false }).ToList();

    [Fact] public void ALineOfTheirOwnOnlyWonItIfThePackageAsItCameLoses()
    {
        int from = Env("FROM", 0), n = Env("OWN", 60); var said = new string?[n]; int won = 0, told = 0, one = 0, wrong = 0, silent = 0;
        Parallel.For(0, n, new() { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var r = new Random((from + i) * 7919 + 11); var s = Fights[r.Next(Fights.Count)]; var offer = s.Given.Concat(Shelf.Shipped()).DistinctBy(p => p.Name).ToList(); var was = offer[r.Next(3) > 0 && s.Given.Count > 0 ? r.Next(s.Given.Count) : r.Next(offer.Count)]; Package own = null!; Lost g = null!;
            // Like a player, it changes something else until it wins.
            for (int k = 0; k < 24 && g?.W.Winner != 0; k++) { own = was.Clone(); own.Name = "My " + was.Name.ToLowerInvariant(); own.Note = $"Made from {was.Name}."; for (int c = 1 + r.Next(3); c > 0; c--) Change(own, r); g = Lost.Fight(s, own, from + i, r.Next(1, 3), false); } if (g.W.Winner != 0) return; Interlocked.Increment(ref won); var look = new WonBy(new(s, new Tuning(), g.W.Log, [own], g.W.Tick)) { OnlyLines = true }; var it = look.Look(default, 120); Assert.False(look.Differs);
            bool plain = Again(s, g.W, own.Name, was) != 0; if (it == null) { if (plain) Interlocked.Increment(ref silent); return; } Interlocked.Increment(ref told); if (it.Lines.Count == 1) Interlocked.Increment(ref one);
            var bad = new List<string>(); if (Again(s, g.W, own.Name, own) != 0) bad.Add("the same orders do not win"); if (!plain) bad.Add($"they win with {was.Name} as it came too"); if (!it.Proof.Contains(was.Name)) bad.Add("it names another package"); if (it.Lines.Count == 0) bad.Add("no line is shown");
            foreach (var l in it.Lines) { var list = own[l.Part]; if (l.Rule >= 0 && !l.Alone && RuleText.Describe(list, l.Rule) != l.Words) bad.Add("that is not what the package says"); if (l.Rule >= 0 && l.Was >= 0 && l.Words == l.WordsThen && !l.Moved && own[l.Part][l.Rule].On == was[l.Part][l.Was].On) bad.Add("nothing in it is theirs"); }
            // Either every one of them was needed, or they are enough by themselves.
            bool needed = it.Lines.All(l => Again(s, g.W, own.Name, l.PutBack()) != 0), enough = Again(s, g.W, own.Name, OwnLine.PutBack(own, OwnLine.Between(was, own).Where(l => !it.Lines.Contains(l) && !it.Lines.Any(x => (x.Part, x.Rule, x.Was) == (l.Part, l.Rule, l.Was))).ToList())) == 0; if (!needed && !enough) bad.Add("neither needed nor enough"); if (it.What == "Your lines won this." && !needed) bad.Add("one of them was not needed");
            if (bad.Count > 0) Interlocked.Increment(ref wrong); said[i] = $"#{from + i} {s.Id}: {it.Text}{string.Concat(it.Lines.Select(l => $"\n      {l.Words}   (was: {l.WordsThen ?? "new"})"))}{string.Concat(bad.Select(b => "\n   ** " + b))}";
        });
        foreach (var x in said) if (x != null) log.WriteLine(x); log.WriteLine($"{n} fights, {won} won, {told} by a line of their own, {one} of them by a single one, {wrong} wrongly. {silent} more are lost with the package as it came, but not for certain, and there nothing is said."); Assert.True(wrong == 0, string.Join("\n", said.Where(x => x?.Contains("**") == true))); Assert.True(told > 0, "nothing was won by a line, so nothing was checked");
    }

    /// <summary>The same orders to the same units, with this package wherever their own was.</summary>
    static int Again(Scenario s, World was, string name, Package now)
    {
        var w = s.Build(new Tuning()); int i = 0; while (w.Winner < 0) { for (; i < was.Log.Count && was.Log[i].Tick <= w.Tick; i++) { var c = was.Log[i].Cmd; w.Issue(c.SetsPackage && c.Package?.Name == name ? c with { Package = now } : c); } w.Step(); } return w.Winner;
    }

    static void Change(Package p, Random r)
    {
        var all = p.Attack; if (all.Count == 0) return; var x = all[r.Next(all.Count)]; var numbers = x.When.Where(c => c.Value > 0).ToList(); switch (r.Next(6))
        {
            case 0 or 1 when x.Value > 0: x.Value = MathF.Max(1, MathF.Round(x.Value * (.3f + 2 * r.NextSingle()) * 4) / 4); break;
            case 0 or 1 or 2 when numbers.Count > 0: { var c = numbers[r.Next(numbers.Count)]; c.Value = MathF.Max(1, MathF.Round(c.Value * (.3f + 2 * r.NextSingle()) * 4) / 4); break; }
            case 3 when x.IsAim: (x.Do, x.Type) = (new[] { Act.AimNearest, Act.AimWeakest, Act.AimMostDangerous }[r.Next(3)], null); break;
            case 4 when !x.IsAim: x.When.Add(new(Cond.TargetIs, 0, new[] { UnitKind.Rifle, UnitKind.Brawler, UnitKind.Runner }[r.Next(3)])); break;
            case 5: all.Insert(r.Next(all.Count), new(Act.BackAway, new Condition(Cond.Reloading), new Condition(Cond.EnemyWithin, 2 + r.Next(4)))); break;
            default: x.On = !x.On; break;
        }
    }
}
