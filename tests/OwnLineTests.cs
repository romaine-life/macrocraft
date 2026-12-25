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
        foreach (var l in all) Assert.Equal(2, OwnLine.Between(was, l.PutBack()).Count);
    }

    [Fact] public void EveryLineOfAPackageWrittenFromNothingIsTheirs() { var p = new Package { Name = "Mine", Attack = { new(Act.AimWeakest), new(Act.Shoot) }, AloneWithin = 6 }; Assert.Equal(2, OwnLine.Between(null, p).Count); }
}
