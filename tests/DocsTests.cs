using System.Runtime.CompilerServices; using System.Text.RegularExpressions; using Xunit;
/// <summary>The written decisions and terms. Whoever keeps both sides of a conflict in them doubles whole stretches: one evening the log of decisions grew from 222 to 1158 entries that way.</summary>
public class DocsTests
{
    static string[] Lines(string name, [CallerFilePath] string here = "") { var f = Path.Combine(Path.GetDirectoryName(here)!, "..", "docs", name); return File.Exists(f) ? File.ReadAllLines(f) : []; }

    [Theory, InlineData("decisions.md", @"^\d+\. \*\*(.+?)\*\*"), InlineData("glossary.md", @"^- \*\*(.+?)\*\*")]
    public void NothingIsWrittenDownTwice(string name, string entry)
    {
        var all = Lines(name); if (all.Length == 0) return; // The tests can run without the sources beside them.
        Assert.DoesNotContain(all, l => l.StartsWith("<<<<<<<") || l.StartsWith("=======") || l.StartsWith(">>>>>>>"));
        var twice = all.Select(l => Regex.Match(l, entry)).Where(m => m.Success).GroupBy(m => m.Groups[1].Value).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.True(twice.Length == 0, $"docs/{name} has {twice.Length} entries more than once, probably from a merge that kept both sides: {string.Join(" / ", twice.Take(5))}. Take main's file (git checkout origin/main -- docs/{name}) and put your own entries in again.");
    }

    /// <summary>The page at the top of the decisions is what somebody reads instead of all of them. It stays one page, and leads to entries that still hold.</summary>
    [Fact] public void TheFirstPageOfTheDecisionsLeadsToOnesThatStillHold()
    {
        var all = Lines("decisions.md").ToList(); if (all.Count == 0) return; int from = all.IndexOf("## The twenty to know first"), to = all.IndexOf("## All of them"); Assert.True(from > 0 && to > from, "the first page is gone");
        var page = all.GetRange(from, to - from); var points = page.Where(l => l.StartsWith("- ")).ToArray(); Assert.Equal(20, points.Length); Assert.InRange(string.Join(" ", page).Split(' ').Length, 200, 600);
        var entries = all.Skip(to).Select(l => Regex.Match(l, @"^(\d+)\. (.+)$")).Where(m => m.Success).ToLookup(m => int.Parse(m.Groups[1].Value), m => m.Groups[2].Value); var named = new HashSet<int>();
        foreach (var l in points)
        {
            var m = Regex.Match(l, @" \((\d+(?:, \d+)*)\)\.$"); Assert.True(m.Success, $"No number at the end: {l}");
            foreach (int n in m.Groups[1].Value.Split(", ").Select(int.Parse)) { Assert.True(named.Add(n), $"{n} is named twice"); var e = entries[n].ToArray(); Assert.True(e.Length == 1, $"{e.Length} entries have the number {n}"); Assert.False(e[0].Contains("Overturned by:"), $"{n} no longer holds: {l}"); }
        }
    }
}
