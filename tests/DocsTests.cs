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
}
