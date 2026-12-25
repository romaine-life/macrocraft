namespace Macrocraft.Sim;

/// <summary>
/// Who beats whom: every kind of soldier against every other, for the same money, each with its usual package. The simulator works it out
/// (tools/balance guide) and keeps it in StrengthsData.cs, so the field guide can show it at once. A test plays part of it again and fails when the game has moved on.
/// </summary>
public static partial class Strengths
{
    /// <summary>What each side may spend, in minerals, and how many fights each pair is given. Every other fight is played with the sides swapped, because the two sides are not led quite alike.</summary>
    public const int Budget = 600, Fights = 40;
    /// <summary>How many of them the test plays again.</summary>
    public const int Again = 4;
    /// <summary>Everyone who fights, in the order they are met.</summary>
    public static readonly UnitKind[] Kinds = [.. new[] { UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Decoy, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer }.Concat(Enum.GetValues<UnitKind>()).Where(k => k.IsSoldier()).Distinct()];

    /// <summary>Who stands beside a unit that cannot win a fight by itself, and how many of the helpers come along. Null for everyone who fights alone.</summary>
    public static (UnitKind Kind, int Helpers)? Beside(UnitKind k) => k switch { UnitKind.Decoy => (UnitKind.Rifle, 2), UnitKind.Medic => (UnitKind.Brawler, 2), UnitKind.Jammer => (UnitKind.Brawler, 1), _ => null };
    /// <summary>What the money buys: how many of whom.</summary>
    public static List<(UnitKind Kind, int Count)> Army(UnitKind k, Tuning t)
    {
        int Buy(UnitKind x, float spend) => Math.Clamp((int)MathF.Round(spend / Math.Max(1, t[x].Cost)), 1, Matchup.MaxCount);
        return Beside(k) is { } b ? [(k, b.Helpers), (b.Kind, Buy(b.Kind, Budget - b.Helpers * t[k].Cost))] : [(k, Buy(k, Budget))];
    }
    /// <summary>The two armies on open ground, everyone told to attack.</summary>
    public static Matchup Setup(UnitKind ours, UnitKind theirs, Tuning t, Package? package = null)
    {
        static Matchup.Entry One((UnitKind Kind, int Count) x) => new() { Kind = x.Kind, Count = x.Count, Package = Packages.Usual(x.Kind, false) };
        var m = new Matchup(); foreach (var x in Army(ours, t)) m.Ours.Add(One(x)); foreach (var x in Army(theirs, t)) m.Theirs.Add(One(x)); if (package != null) m.Ours[0].Package = package.Clone(); return m;
    }

    /// <summary>How one pair did: wins of the first in a hundred, a fight nobody wins in time counting half, and by how much, from -100 when the first is wiped out for nothing to 100.</summary>
    public readonly record struct Score(int Wins, int Margin);
    /// <summary>Plays the first so many fights of one pair.</summary>
    public static Score Play(UnitKind a, UnitKind b, Tuning t, int fights, CancellationToken stop = default) => Play(Setup(a, b, t), Setup(b, a, t), t, fights, stop);
    /// <param name="turned">The same fight seen from the other side.</param>
    public static Score Play(Matchup one, Matchup turned, Tuning t, int fights, CancellationToken stop = default)
    {
        var ways = new[] { one.Build().Snapshot(), turned.Build().Snapshot() }; int points = 0; float margin = 0;
        for (int i = 0; i < fights; i++) { var (p, m) = PlayOne(ways[0], ways[1], t, i, stop); points += p; margin += m; }
        return new((int)MathF.Round(50f * points / fights), (int)MathF.Round(100 * margin / fights));
    }
    /// <summary>One of the fights of a pair, every other one from the other side. Two points for a win and one when nobody wins in time.</summary>
    public static (int Points, float Margin) PlayOne(LabFight one, LabFight turned, Tuning t, int i, CancellationToken stop = default)
    {
        bool swap = i % 2 == 1; var r = (swap ? turned : one).Run(t, (ulong)(i / 2) + 1, null, stop); bool nobody = !r.Won && r.Left > 0 && r.EnemyLeft > 0 || r.Left + r.EnemyLeft == 0;
        return (nobody ? 1 : r.Won != swap ? 2 : 0, ((float)r.Left / Math.Max(1, r.Started) - (float)r.EnemyLeft / Math.Max(1, r.EnemyStarted)) * (swap ? -1 : 1));
    }

    // ---------------------------------------------------------------- captains

    /// <summary>The fight that shows what a captain asks of you: rifles who back off or stand, against brawlers under either flag.</summary>
    public static Matchup Charge(Flag flag, Package package) => new() { Ours = { new() { Kind = UnitKind.Rifle, Count = 11, Package = package } }, Theirs = { new() { Kind = UnitKind.Brawler, Count = 8, Package = Packages.Chaser() } }, TheirFlag = flag };
    public static readonly Flag[] TwoFlags = [Flag.Hound, Flag.Ram];
    /// <summary>One package that gives ground, and one that stands.</summary>
    public static Package[] TwoStances => [Packages.Kite(), Packages.HoldTheLine()];
    public static Score PlayCharge(Flag flag, Package package, Tuning t, int fights, CancellationToken stop = default)
    {
        var f = Charge(flag, package).Build().Snapshot(); int won = 0; float margin = 0; for (int i = 0; i < fights; i++) { var r = f.Run(t, (ulong)i + 1, null, stop); if (r.Won) won++; margin += (float)r.Left / Math.Max(1, r.Started) - (float)r.EnemyLeft / Math.Max(1, r.EnemyStarted); }
        return new((int)MathF.Round(100f * won / fights), (int)MathF.Round(100 * margin / fights));
    }

    // ---------------------------------------------------------------- what was measured, as kept in StrengthsData.cs

    /// <param name="All">What the guide shows.</param> <param name="First">How the first few fights went, which is what the test plays again.</param>
    public readonly record struct Kept(Score All, Score First);
    static readonly Dictionary<string, Kept> Table = Read(Data); static readonly Dictionary<UnitKind, string> Armies = Data.Split('\n').Select(l => l.Trim().Split(' ', 3)).Where(l => l.Length == 3 && l[0] == "army").ToDictionary(l => Enum.Parse<UnitKind>(l[1]), l => l[2]);
    static Dictionary<string, Kept> Read(string data)
    {
        var all = new Dictionary<string, Kept>(); foreach (string line in data.Split('\n')) { var w = line.Trim().Split(' '); if (w.Length == 7 && w[0] is "pair" or "flag") { int N(int i) => int.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); all[w[1] + " " + w[2]] = new(new(N(3), N(4)), new(N(5), N(6))); } } return all;
    }
    /// <summary>How the first does against the second, or null if that was never measured.</summary>
    public static Kept? Of(UnitKind a, UnitKind b)
    {
        if (Table.TryGetValue($"{a} {b}", out var k)) return k; if (!Table.TryGetValue($"{b} {a}", out k)) return null; static Score Turn(Score s) => new(100 - s.Wins, -s.Margin); return new(Turn(k.All), Turn(k.First));
    }
    public static Kept? Of(Flag flag, string package) => Table.TryGetValue($"{flag} {package.Replace(' ', '_')}", out var k) ? k : null;
    /// <summary>The army a kind was measured with, as text.</summary>
    public static string ArmyThen(UnitKind k) => Armies.GetValueOrDefault(k, "");
    public static string ArmyNow(UnitKind k, Tuning t) => string.Join(", ", Army(k, t).Select(a => $"{a.Count} {RuleText.TypeNames(a.Kind)} on {Packages.Usual(a.Kind, false)?.Name ?? "nothing"}"));

    /// <summary>Plays everything and returns the text of StrengthsData.cs.</summary>
    public static string Measure(Tuning t, Action<string>? say = null)
    {
        var pairs = Pairs().ToList(); var lines = new string[pairs.Count + 4]; string Line(string kind, string a, string b, Score all, Score first) => $"{kind} {a} {b} {all.Wins} {all.Margin} {first.Wins} {first.Margin}";
        Parallel.For(0, lines.Length, i =>
        {
            if (i < pairs.Count) { var (a, b) = pairs[i]; lines[i] = Line("pair", a.ToString(), b.ToString(), Play(a, b, t, Fights), Play(a, b, t, Again)); }
            else { var flag = TwoFlags[(i - pairs.Count) / 2]; var p = TwoStances[(i - pairs.Count) % 2]; lines[i] = Line("flag", flag.ToString(), p.Name.Replace(' ', '_'), PlayCharge(flag, p, t, Fights), PlayCharge(flag, p, t, Again)); }
        });
        foreach (var l in lines) say?.Invoke(l); var armies = Kinds.Select(k => $"army {k} {ArmyNow(k, t)}");
        return "namespace Macrocraft.Sim;\n\n// Written by: dotnet run -c Release --project tools/balance -- guide\n// pair A B: wins of A in a hundred and by how much, then the same for the first few fights, which GuideTests plays again.\npublic static partial class Strengths\n{\n    const string Data = \"\"\"\n" + string.Join("\n", armies.Concat(lines).Select(l => "        " + l)) + "\n        \"\"\";\n}\n";
    }
    public static IEnumerable<(UnitKind A, UnitKind B)> Pairs() { for (int i = 0; i < Kinds.Length; i++) for (int j = i + 1; j < Kinds.Length; j++) yield return (Kinds[i], Kinds[j]); }

    /// <summary>Says which results are no longer true, or nothing if all is well. The first few fights of everything are played again, and where they come out differently the whole lot is. Any change to how units walk shifts an even matchup a little, so it only counts when luck can't explain it.</summary>
    public static List<string> Stale(Tuning t)
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); foreach (var k in Kinds) if (ArmyThen(k) != ArmyNow(k, t)) bad.Add($"{k}: measured with {(ArmyThen(k) is { Length: > 0 } then ? then : "nobody")}, and now it would be {ArmyNow(k, t)}.");
        void Check(string what, Kept? was, Func<int, Score> play) { if (was is not { } w) bad.Add($"{what}: never measured."); else if (play(Again) != w.First && play(Fights) is var now && Math.Abs(now.Wins - w.All.Wins) > Luck(now.Wins, w.All.Wins)) bad.Add($"{what}: the guide says {w.All.Wins} wins of 100, and now it is {now.Wins}."); }
        Parallel.ForEach(Pairs(), p => Check($"{p.A} against {p.B}", Of(p.A, p.B), n => Play(p.A, p.B, t, n)));
        foreach (var f in TwoFlags) foreach (var p in TwoStances) Check($"{p.Name} against a {f}", Of(f, p.Name), n => PlayCharge(f, p, t, n)); return bad.Order().ToList();
    }
    /// <summary>How far apart two results of the same matchup can be by luck alone, in wins of a hundred: about a third when it is even, and far less when one side nearly always wins.</summary>
    static float Luck(int a, int b) { float p = Math.Clamp((a + b) / 200f, .05f, .95f); return 300 * MathF.Sqrt(2 * p * (1 - p) / Fights); }
}
