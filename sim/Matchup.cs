using System.Numerics; using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

public enum Ground { Open, Choke, Pillars, Small }

/// <summary>A fight the player sets up for themselves in the lab.</summary>
public sealed class Matchup
{
    public sealed class Entry { public UnitKind Kind { get; set; } public int Count { get; set; } = 6; public Package? Package { get; set; } }
    public List<Entry> Ours { get; set; } = new(); public List<Entry> Theirs { get; set; } = new();
    public Ground Ground { get; set; } public LabOrder OurOrder { get; set; } public LabOrder TheirOrder { get; set; }
    /// <summary>The flag each side's captain flies, if it has one. The whole side follows him.</summary>
    public Flag OurFlag { get; set; } public Flag TheirFlag { get; set; }
    public const int MaxSquads = 3, MaxCount = 20; public const string Id = "own-matchup";

    public static Matchup Default() => new() { Ours = { new() { Kind = UnitKind.Rifle, Count = 8, Package = Packages.Kite() } }, Theirs = { new() { Kind = UnitKind.Brawler, Count = 6, Package = Packages.Chaser() } } };

    public static string GroundName(Ground g) => g switch { Ground.Open => "Open field", Ground.Choke => "Narrow gap", Ground.Pillars => "Pillars", _ => "Small arena" };
    public static (float W, float H, Wall[] Walls) Layout(Ground g) => g switch
    {
        Ground.Choke => (48, 32, [new(23, 0, 2, 13.5f), new(23, 18.5f, 2, 13.5f)]),
        Ground.Pillars => (48, 32, [new(16, 7, 3, 3), new(29, 7, 3, 3), new(16, 22, 3, 3), new(29, 22, 3, 3), new(22.5f, 14.5f, 3, 3)]),
        Ground.Small => (28, 18, []), _ => (48, 32, []),
    };
    // Fighters stand in front, shooters behind them.
    static int Depth(UnitKind k) => k switch { UnitKind.Shieldbearer => 0, UnitKind.Brawler or UnitKind.Runner or UnitKind.Decoy or UnitKind.Keg or UnitKind.Harpooner => 1, UnitKind.Rifle => 2, _ => 3 };

    public LabFight Build()
    {
        var (w, h, walls) = Layout(Ground); float front = Ground == Ground.Small ? 9 : 13; var s = new Scenario { Id = Id, Title = "Your own matchup", Width = w, Height = h, Walls = walls, CanEdit = true, TimeLimit = 120 };
        foreach (int team in new[] { 0, 1 })
        {
            float x = front; int group = 1; int most = Ground == Ground.Small ? 6 : 8;
            foreach (var e in (team == 0 ? Ours : Theirs).OrderBy(e => Depth(e.Kind)))
            {
                int rows = (e.Count + most - 1) / most; float deep = rows * 1.2f; x -= deep / 2;
                s.Squads.Add(new(team, e.Kind, e.Count, team == 0 ? x : w - x, h / 2) { Package = e.Package, PerRow = most, Group = team == 0 ? group++ : 0, Attack = team == 1 && TheirOrder == LabOrder.Attack ? new Vector2(front - 3, h / 2) : null });
                x -= deep / 2 + 0.8f;
            }
        }
        // He walks with the biggest squad.
        foreach (var (team, flag) in new[] { (0, OurFlag), (1, TheirFlag) })
        {
            if (flag == Flag.None) continue; int with = s.Squads.IndexOf(s.Squads.Where(q => q.Team == team).MaxBy(q => q.Count)!); for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i].Team == team) s.Squads[i] = s.Squads[i] with { Band = 1, Captain = i == with ? flag : Flag.None };
        }
        return new(s, null, OurOrder) { Across = new(w - front + 3, h / 2) };
    }
    /// <summary>
    /// Takes over what the lab has made of this matchup: who runs which package by now, and what our side is told. So setting it up again goes on from there, and not from where it began.
    /// </summary>
    /// <returns>False if that is another fight. Then nothing changes.</returns>
    public bool Take(LabFight f)
    {
        var all = Ours.OrderBy(e => Depth(e.Kind)).Concat(Theirs.OrderBy(e => Depth(e.Kind))).ToList(); if (f.Scenario.Id != Id || !f.Scenario.Squads.Select(q => (q.Kind, q.Count)).SequenceEqual(all.Select(e => (e.Kind, e.Count)))) return false;
        for (int i = 0; i < all.Count; i++) all[i].Package = f.Packages[i]; if (f.Order != LabOrder.AsPlayed) OurOrder = f.Order; return true;
    }
    /// <summary>A package of the player's has changed, so copies of it here change along, just as <see cref="FightMaker.Follow"/> does it for a fight.</summary>
    public bool Follow(string was, Package now) { bool any = false; foreach (var e in Ours.Concat(Theirs)) if (e.Package is { } p && ShareText.Write(p) == was) { e.Package = now.Clone(); any = true; } return any; }
    static readonly JsonSerializerOptions Opt = new() { Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    public static Matchup FromJson(string s) { try { var m = JsonSerializer.Deserialize<Matchup>(s, Opt); return m == null || m.Ours.Count == 0 || m.Theirs.Count == 0 ? Default() : m; } catch (JsonException) { return Default(); } }
}
