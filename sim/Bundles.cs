namespace Macrocraft.Sim;

public sealed partial class LabFight
{
    /// <summary>
    /// Which places are one thing to whoever sets this fight up, so that they stand on one button and get their package together. A squad of ours and the part of it that comes later are one: they answer to
    /// the same number, and a package that only the first half got looked like one that does not work. Enemies who come at the same moment, look alike and run the same package are one as well, and so are a
    /// gun and a gun made of canvas, because telling those apart is what the player's eyes are for. The first place of each speaks for the others, and where canvas is among them that is a real gun.
    /// </summary>
    /// <param name="drawn">Somebody put this fight together squad by squad, so each squad is its own.</param>
    public int[][] Bundles(bool drawn = false)
    {
        string Key(int i)
        {
            var q = i < Scenario.Squads.Count && !drawn ? Scenario.Squads[i] : null; if (q == null || !q.Kind.IsSoldier() || q is { Team: 0, Group: 0 }) return $"{i}";
            if (q is { Team: 1, Kind: UnitKind.Decoy } && Scenario.Squads.FindIndex(x => x.Team == 1 && x.Kind == UnitKind.Lobber && x.At == q.At) is >= 0 and var real) return Key(real);
            return $"{q.Team} {q.Group} {q.Kind} {(q.Team == 0 ? 0 : q.At)} {q.Captain} {(Packages[i] is { } p ? p.Name + ShareText.Write(p) : "")}";
        }
        return Enumerable.Range(0, Packages.Length).GroupBy(Key).Select(g => g.OrderBy(i => i < Scenario.Squads.Count && Scenario.Squads[i].Kind == UnitKind.Decoy).ThenBy(i => i).ToArray()).ToArray();
    }
}
