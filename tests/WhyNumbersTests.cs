using System.Globalization; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit;
namespace Macrocraft.Tests;

/// <summary>The distances in "Why?": short enough to read, and never on the wrong side of the number in the rule.</summary>
public class WhyNumbersTests
{
    [Fact] public void ADistanceNeverContradictsItsRule()
    {
        int seen = 0, close = 0; foreach (float limit in new[] { 2f, 2.25f, 3f, 4.5f, 6f })
        {
            var p = new Package { Name = "Ruler" }; p.Attack.Add(new(Act.AimNearest)); p.Attack.Add(new(Act.BackAway, new Condition(Cond.EnemyWithin, limit), new Condition(Cond.TargetWithin, limit)) { Value = limit }); p.Attack.Add(new(Act.Chase, new Condition(Cond.NoEnemyWithin, limit), new Condition(Cond.TargetBeyond, limit)) { Value = limit });
            var m = new Matchup(); m.Ours.Add(new() { Kind = UnitKind.Rifle, Count = 6, Package = p }); m.Theirs.Add(new() { Kind = UnitKind.Brawler, Count = 5, Package = Packages.Usual(UnitKind.Brawler, true) }); var run = new LabRun(m.Build().Snapshot(), new Tuning(), 3);
            run.W.Watching = (u, near) =>
            {
                if (u.Team != 0 || run.W.Think(u, near, u.Package) is not { Package: not null } w) return; var rules = u.Package!.Attack; for (int i = 0; i < rules.Count; i++) for (int c = 0; c < w[Part.Attack][i].Conds.Length; c++)
                {
                    var (holds, now) = w[Part.Attack][i].Conds[c]; if (Regex.Match(now, @"(\d+(\.\d+)?) away$") is not { Success: true } said) continue; string number = said.Groups[1].Value; Assert.True(!number.Contains('.') || number.Length - number.IndexOf('.') == 2, $"\"{now}\" has more than one decimal.");
                    // What the rule asks for, or what its action needs: both are about the same limit.
                    float far = float.Parse(number, CultureInfo.InvariantCulture); bool within = c < rules[i].When.Count ? rules[i].When[c].Kind is Cond.EnemyWithin or Cond.TargetWithin : rules[i].Do == Act.BackAway; Assert.True(holds == (within ? far <= limit : far > limit), $"\"{now}\" for a limit of {limit}, which {(holds ? "holds" : "does not hold")}."); seen++; if (MathF.Abs(far - limit) < .15f) close++;
                }
            };
            while (!run.Over && run.W.Tick < 900) run.Step();
        }
        Assert.True(seen > 1000 && close > 30, $"Only {seen} distances were read, {close} of them close to the limit.");
    }
}
