using System.Runtime.CompilerServices; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit;
public class KindTests
{
    /// <summary>New units sit after the buildings in the enum, so comparing kinds with less-than would leave them out of the army.</summary>
    [Fact] public void NobodySortsKindsByTheirOrder() => Check();
    static void Check([CallerFilePath] string here = "")
    {
        var root = Path.Combine(Path.GetDirectoryName(here)!, ".."); var bad = new List<string>();
        foreach (var dir in new[] { "sim", "game", "tools" }) foreach (var f in Directory.EnumerateFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
            if (!f.Contains("/obj/") && Regex.IsMatch(File.ReadAllText(f), @"[<>]=? *UnitKind\.")) bad.Add(Path.GetFileName(f));
        Assert.True(bad.Count == 0, "Use IsSoldier() or IsBuilding() instead of < or > in " + string.Join(", ", bad));
    }
    [Fact] public void KindsAreSorted() { Assert.True(UnitKind.Decoy.IsSoldier()); Assert.False(UnitKind.Worker.IsSoldier()); Assert.False(UnitKind.Worker.IsBuilding()); Assert.True(UnitKind.Barracks.IsBuilding()); }
}
