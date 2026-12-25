using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit;
namespace Macrocraft.Tests;

/// <summary>What the field guide says has to stay true: who beats whom is played again, and every page has its words, its numbers and packages that exist.</summary>
public class GuideTests
{
    const string Again = "Measure them again from the top folder of the game: dotnet run -c Release --project tools/balance -- guide";

    [Fact] public void What_the_guide_says_about_who_beats_whom_is_still_true()
    {
        var stale = Strengths.Stale(new Tuning()); Assert.True(stale.Count == 0, $"The field guide's numbers no longer match the game.\n{string.Join("\n", stale)}\n{Again}");
    }

    [Fact] public void Every_two_kinds_of_soldier_have_a_result_and_both_sides_of_it_agree()
    {
        foreach (var (a, b) in Strengths.Pairs()) { Assert.True(Strengths.Of(a, b) != null && Strengths.Of(b, a) != null, $"{a} against {b} isn't measured. {Again}"); var x = Strengths.Of(a, b)!.Value.All; var y = Strengths.Of(b, a)!.Value.All; Assert.Equal(100, x.Wins + y.Wins); Assert.Equal(x.Margin, -y.Margin); }
        foreach (var f in Strengths.TwoFlags) foreach (var p in Strengths.TwoStances) Assert.True(Strengths.Of(f, p.Name) != null, $"{p.Name} against a {f} isn't measured. {Again}");
    }

    [Fact] public async Task A_package_played_on_the_spot_agrees_with_what_was_measured_beforehand()
    {
        var t = new Tuning(); var run = new StrengthRun(UnitKind.Rifle, Packages.Kite(), t); await run.Work.WaitAsync(TimeSpan.FromMinutes(1)); Assert.True(run.Finished); Assert.Null(run.Wins(UnitKind.Rifle));
        foreach (var k in Strengths.Kinds.Where(k => k != UnitKind.Rifle)) Assert.Equal(Strengths.Play(UnitKind.Rifle, k, t, StrengthRun.Runs).Wins, run.Wins(k));
        var stopped = new StrengthRun(UnitKind.Rifle, Packages.Press(), t); stopped.Cancel(); Assert.ThrowsAny<Exception>(() => stopped.Work.Wait(60000)); Assert.False(stopped.Finished); // A run that goes on regardless is through long before that, and then nothing is thrown.
    }

    [Fact] public void Every_table_about_the_ground_can_be_won_by_hand()
    {
        foreach (var x in GroundGuide.All) { int won = Enumerable.Range(1, 4).Count(seed => GroundGuide.Play(x.Fight, new Tuning(), (ulong)seed, true).Winner == 0); Assert.True(won >= 3, $"\"{x.Fight.Title}\" in the field guide says \"Play it yourself\", but the plan in GroundGuide.ByHand won it only {won} times out of 4. Give the player a little more, or the enemy a little less."); }
    }

    [Fact] public void A_players_own_packages_stand_on_the_pages_they_belong_to()
    {
        static Package Copy(Package p, string name) { var c = p.Clone(); c.Name = name; return c; } var mine = new List<Package> { Copy(Packages.Kite(), "Kite 2"), Copy(Packages.Usual(UnitKind.Medic, false)!, "Patch up 2"), Copy(Packages.Encircle(), "Round them"), new() { Name = "Nothing yet" } };
        Assert.Contains(mine[0], UnitGuide.Yours(UnitKind.Rifle, mine)); Assert.Equal([mine[1]], UnitGuide.Yours(UnitKind.Medic, mine)); Assert.Single(Strengths.Kinds, k => UnitGuide.Yours(k, mine).Contains(mine[2])); Assert.DoesNotContain(Strengths.Kinds, k => UnitGuide.Yours(k, mine).Contains(mine[3]));
    }

    [Fact] public void Every_soldier_has_a_page_with_words_and_packages_that_exist()
    {
        var t = new Tuning(); foreach (var k in Strengths.Kinds)
        {
            var p = UnitGuide.Of(k, t); foreach (var s in p.Hand.Append(p.Role).Append(p.Trick).Append(p.What)) { Assert.False(string.IsNullOrWhiteSpace(s), $"{k} has a line without words"); Assert.DoesNotContain("NaN", s); }
            Assert.NotEmpty(p.Hand); var packs = UnitGuide.Packs(k).Select(x => x.Name).ToList(); Assert.NotEmpty(packs); foreach (var n in p.Packs) Assert.Contains(n, packs); Assert.All(UnitGuide.Packs(k), x => Assert.False(string.IsNullOrWhiteSpace(x.Note)));
        }
        Assert.Equal(Enum.GetValues<UnitKind>().Where(k => k.IsSoldier()).Order(), Strengths.Kinds.Order());
    }

    /// <summary>A number in the words has to come from the tuning, or it lies as soon as somebody changes it.</summary>
    [Fact] public void Numbers_in_the_words_follow_the_tuning()
    {
        static Tuning With(Action<Tuning> change) { var t = new Tuning(); change(t); return t; } static string All(UnitKind k, Tuning t) { var p = UnitGuide.Of(k, t); return string.Join(" ", p.Hand.Append(p.What).Append(p.Role)); } var plain = new Tuning();
        foreach (var (k, change) in new (UnitKind, Action<Tuning>)[] { (UnitKind.Rifle, t => t[UnitKind.Rifle].PlantedReload = .3f), (UnitKind.Brawler, t => t[UnitKind.Brawler].SurroundBonus = .2f), (UnitKind.Lobber, t => t[UnitKind.Lobber].Splash = 2.2f), (UnitKind.Runner, t => t[UnitKind.Runner].ChaseBonus = 1), (UnitKind.Shieldbearer, t => t[UnitKind.Shieldbearer].FrontBlock = .5f), (UnitKind.Keg, t => t[UnitKind.Keg].Splash = 3), (UnitKind.Harpooner, t => t[UnitKind.Harpooner].Rest = 9), (UnitKind.Medic, t => t.MendFast = 11), (UnitKind.Jammer, t => t[UnitKind.Jammer].Hp = 77) })
            Assert.NotEqual(All(k, plain), All(k, With(change)));
    }

    [Theory, InlineData("Gate"), InlineData("Ring"), InlineData("Walls"), InlineData("Fog")]
    public void The_tables_about_the_ground_show_what_they_are_about(string name)
    {
        var x = GroundGuide.All.Single(a => a.Name == name); var t = new Tuning(); var w = GroundGuide.Build(x.Fight, t); bool hidden = false, found = false, over = false; float held = 0;
        for (int i = 0; i < 90 * 30 && w.Winner < 0; i++)
        {
            if (w.Tick % 45 == 0) GroundGuide.Lead(w, x.Fight); w.Step(); held = MathF.Max(held, w.HeldSeconds); foreach (var e in w.Units.Where(u => u.Team == 1)) { if (w.Sees(0, e)) found = true; else hidden = true; }
            foreach (var s in w.Shells) if (s.Team == 0 && !w.Map.Clear(s.Src, s.Impact, 0)) over = true;
        }
        switch (name) { case "Gate": Assert.NotEmpty(w.Through); break; case "Ring": Assert.InRange(held, 8, 999); break; case "Walls": Assert.True(over, "No shell flew over the wall"); break; default: Assert.True(hidden && found, "Nobody was hidden and then found"); break; }
    }

    [Fact] public void Words_on_screen_stay_plain()
    {
        var t = new Tuning(); var all = Strengths.Kinds.Select(k => UnitGuide.Of(k, t)).SelectMany(p => p.Hand.Append(p.Role).Append(p.Trick).Append(p.What)).Concat(GroundGuide.All.SelectMany(x => x.Works(t).Concat(x.Hand).Concat(x.Marks).Append(x.Rule).Append(x.Short))).ToList();
        foreach (var s in all) { Assert.DoesNotMatch(new Regex("AI|DPS|HP|\\bbuff|\\bnerf|\\bstats?\\b|—|;"), s); Assert.InRange(s.Length, 3, 150); }
    }
}
