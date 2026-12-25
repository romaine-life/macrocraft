using System.Numerics; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

/// <summary>So many units of one kind.</summary>
public sealed record Troop(UnitKind Kind, int Count)
{
    public override string ToString() => $"{Count} {(Count == 1 ? RuleText.TypeNoun(Kind) : RuleText.TypeNames(Kind))}";
    public static string List(IEnumerable<Troop> all) { var x = all.Select(a => a.ToString()).ToList(); return x.Count < 2 ? string.Concat(x) : string.Join(", ", x[..^1]) + " and " + x[^1]; }
}

/// <summary>
/// One army against round after round of enemies, kept in the save. The dead stay dead, survivors are patched up, and a few units join after each round.
/// The rounds come in the same order every time, so whatever a lost run taught still counts in the next one. The flags their captains carry are chance, so no package answers a round for good.
/// </summary>
public sealed class EndlessRun
{
    public const int MaxTries = 3, Relief = 5;
    public int Round { get; set; } = 1; public int Tries { get; set; } = MaxTries;
    public List<Troop> Army { get; set; } = new();
    /// <summary>The last round was won and nobody has been picked to join yet.</summary>
    public bool Owed { get; set; }
    /// <summary>The last round was won without a single enemy horn blown, so more can join. This is what reading the flags pays.</summary>
    public bool Quiet { get; set; }
    /// <summary>What the flags of this run are drawn from, and how many fights it has begun. A flag stays the same until the clock starts, and the next try draws again.</summary>
    public int Seed { get; set; } public int Fought { get; set; }
    /// <summary>From this round on every group draws its own flag. Before that they all carry the same one.</summary>
    public const int Mixed = 4;
    /// <summary>From this round on every second group has a captain who changes his flag.</summary>
    public const int Changing = 7;
    /// <summary>Losing the round now being fought, or walking out of it, ends the run.</summary>
    [JsonIgnore] public bool Over => Tries <= 0;
    [JsonIgnore] public int Beaten => Round - 1;

    public static readonly (string Name, string Help, Troop[] Army)[] Starts =
    [
        ("The line", "Guns behind shields. Good at keeping people away, slow to go anywhere.", [new(UnitKind.Rifle, 10), new(UnitKind.Shieldbearer, 3)]),
        ("The pack", "Everybody up close. Quick to surround, helpless against anyone who won't stand still.", [new(UnitKind.Brawler, 11), new(UnitKind.Runner, 5), new(UnitKind.Medic, 3)]),
        ("The battery", "Shells from far off and hooks for whoever gets away. Falls apart when they get in among it.", [new(UnitKind.Rifle, 9), new(UnitKind.Lobber, 4), new(UnitKind.Harpooner, 2)]),
    ];
    public static EndlessRun New(int start, int seed = 0) => new() { Army = Starts[start].Army.ToList(), Seed = seed };

    /// <summary>A try is spent when the fight starts, not when it is lost, so leaving halfway is no way out. Winning gives it back.</summary>
    public void Begin() { Tries--; Fought++; }
    public void Win(World w)
    {
        Army = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g => new Troop(g.Key, g.Count())).ToList();
        Tries = Math.Min(MaxTries, Tries + (Round % Relief == 0 ? 2 : 1)); Round++; Owed = true; Quiet = w.NoHornBlown(1);
    }
    public void Take(int offer, Tuning t)
    {
        if (!Owed) return; Owed = false; var offers = Offers(t); Quiet = false;
        foreach (var o in offers[offer]) { int i = Army.FindIndex(a => a.Kind == o.Kind); if (i < 0) Army.Add(o); else Army[i] = o with { Count = Army[i].Count + o.Count }; }
    }

    static readonly UnitKind[][] Guns = [[UnitKind.Rifle], [UnitKind.Rifle, UnitKind.Lobber], [UnitKind.Rifle, UnitKind.Harpooner], [UnitKind.Lobber]];
    static readonly UnitKind[][] Bulk = [[UnitKind.Brawler], [UnitKind.Shieldbearer], [UnitKind.Brawler, UnitKind.Medic], [UnitKind.Shieldbearer, UnitKind.Medic], [UnitKind.Brawler]];
    static readonly UnitKind[][] Odd = [[UnitKind.Keg], [UnitKind.Runner], [UnitKind.Harpooner], [UnitKind.Runner, UnitKind.Jammer], [UnitKind.Keg], [UnitKind.Medic]];
    /// <summary>Who would join now: some guns, some muscle, or something odd. Worth about the same.</summary>
    public List<Troop[]> Offers(Tuning t)
    {
        int n = Math.Max(0, Round - 2); float worth = t.EndlessHelp + t.EndlessHelpGrowth * n + (Quiet ? t.EndlessQuiet : 0);
        Troop[] Of(UnitKind[] k) { if (k.Length == 1) return [new(k[0], Many(k[0], worth))]; int second = 1 + (int)(worth / 450); return [new(k[0], Many(k[0], worth - second * t[k[1]].Cost)), new(k[1], second)]; }
        int Many(UnitKind k, float money) => Math.Max(1, (int)MathF.Round(money / t[k].Cost));
        return [Of(Guns[n % Guns.Length]), Of(Bulk[n % Bulk.Length]), Of(Odd[n % Odd.Length])];
    }

    /// <summary>Everybody who fights on foot follows a captain. The odd ones, shells and hooks have none.</summary>
    void RaiseFlags(Scenario s)
    {
        var r = new Random(unchecked(Seed * 7919 + Fought * 104729 + Round * 31)); Flag Draw() => r.Next(2) == 0 ? Flag.Hound : Flag.Ram; var all = Draw();
        // Whoever turns up together follows one captain, so they all charge at once.
        int band = 0; float last = -99; foreach (int i in Enumerable.Range(0, s.Squads.Count).Where(i => s.Squads[i] is { Team: 1, Count: >= 3, Kind: UnitKind.Brawler or UnitKind.Shieldbearer or UnitKind.Rifle or UnitKind.Runner }).OrderBy(i => s.Squads[i].At).ToList())
        {
            var q = s.Squads[i]; bool first = q.At > last + 3; if (first) { band++; last = q.At; } s.Squads[i] = q with { Band = band, Captain = first ? Round < Mixed ? all : Draw() : Flag.None, Turns = first && Round >= Changing && band % 2 == 1 };
        }
    }

    /// <summary>The order the army stands in, from the front. Kinds in one row stand side by side.</summary>
    static readonly UnitKind[][] Ranks = [[UnitKind.Shieldbearer], [UnitKind.Brawler, UnitKind.Keg], [UnitKind.Rifle], [UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer, UnitKind.Decoy], [UnitKind.Lobber]];
    /// <summary>Every kind is one squad with the same number in every round, so fingers can learn it.</summary>
    public static int Number(UnitKind k) => k switch { UnitKind.Rifle => 1, UnitKind.Brawler => 2, UnitKind.Shieldbearer => 3, UnitKind.Lobber => 4, UnitKind.Runner => 5, UnitKind.Harpooner => 6, UnitKind.Medic => 7, UnitKind.Keg => 8, _ => 9 };

    /// <summary>The round about to be fought, with the army as it stands.</summary>
    public Scenario Fight(Tuning t)
    {
        var s = EndlessRounds.Make(Round, t); RaiseFlags(s); var (x, y) = s.Muster; int Have(UnitKind k) => Army.Where(a => a.Kind == k).Sum(a => a.Count); float Step(UnitKind k) => t[k].Radius * 2 + .25f;
        // The bigger the army, the wider it stands, so that it never needs more ground behind it than there is. It stops at the last width that still fits between the edges.
        float widest = 0; var line = new List<Squad>();
        for (float wide = 1; ; wide += .25f)
        {
            float front = x, reach = 0, longest = 0; var squads = new List<Squad>();
            foreach (var rank in Ranks)
            {
                var here = rank.Select(k => (Kind: k, Count: Have(k))).Where(a => a.Count > 0).Select(a => (a.Kind, a.Count, Row: Math.Clamp((int)(EndlessRounds.PerRow(a.Count) * wide), 1, a.Count))).ToList(); if (here.Count == 0) continue;
                float deep = here.Max(a => (a.Count + a.Row - 1) / a.Row * Step(a.Kind)), all = here.Sum(a => a.Row * Step(a.Kind)) + (here.Count - 1) * .8f, side = Math.Clamp(y - all / 2, 1.5f, Math.Max(1.5f, s.Height - 1.5f - all)); reach = Math.Max(reach, side + all - y); longest = Math.Max(longest, all);
                foreach (var a in here) { float w = a.Row * Step(a.Kind); squads.Add(new(0, a.Kind, a.Count, front - deep / 2, side + w / 2) { Group = Number(a.Kind), PerRow = a.Row }); side += w + .8f; }
                front -= deep + .4f;
            }
            if (longest > s.Height - 3 && line.Count > 0) break;
            line = squads; widest = reach; if (x - front <= 10 || wide >= 3) break;
        }
        s.Squads.AddRange(line);
        int fast = Army.Where(a => a.Kind == UnitKind.Runner).Sum(a => a.Count); if (fast > 0) s.Squads.Add(new(0, UnitKind.Runner, fast, x - 4, Math.Min(s.Height - 3, y + Math.Max(8, widest + 2.5f))) { Group = Number(UnitKind.Runner), PerRow = 4 });
        return s;
    }
}

public sealed partial class Scenario
{
    /// <summary>Where the front of an army that carries over lines up.</summary>
    public (float X, float Y) Muster;
}

public sealed partial class World
{
    /// <summary>This side had captains and none of them ever got to blow.</summary>
    public bool NoHornBlown(int team) => Horns.Any(h => h.Team == team) && Horns.All(h => h.Team != team || h.Blown == 0);
}

public sealed partial class Tuning
{
    /// <summary>What the enemy may spend in round 1, how much more each round, and how much that grows by itself. Then what joins the player after a round, and how much more when no enemy horn was blown.</summary>
    public float EndlessStart = 700, EndlessMore = 60, EndlessFaster = 8, EndlessHelp = 170, EndlessHelpGrowth = 10, EndlessQuiet = 150;
    public float EndlessBudget(int round) { float n = round - 1; return EndlessStart + EndlessMore * n + EndlessFaster * n * n; }
}

/// <summary>The rounds of the endless mode: ten kinds of trouble in a fixed order, each on its own ground, that come back bigger and with company.</summary>
public static class EndlessRounds
{
    public const int Kinds = 10;
    public static int PerRow(int n) => Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(n * 2.2f)), 3, 10);

    public static Scenario Make(int round, Tuning t)
    {
        float money = t.EndlessBudget(round); int again = (round - 1) / Kinds; var s = new Scenario { Id = "endless", Table = (TableTop)((round - 1) % 4), CanEdit = true, Width = 60, Height = 36, Muster = (18, 18), TimeLimit = 240, Given = { Packages.Kite(), Packages.HoldTheLine(), Packages.Bulwark(), Packages.Encircle() } };
        void Send(UnitKind k, float share, float x, float y, Vector2? to = null, float at = 0, Package? p = null, float delay = 1.5f)
        {
            int n = Math.Max(1, (int)MathF.Round(money * share / t[k].Cost)); s.Squads.Add(new(1, k, n, x, y) { At = at, Attack = to, Delay = delay, Package = p ?? Packages.Usual(k, true), PerRow = PerRow(n) });
        }
        var home = new Vector2(12, 18);
        switch ((round - 1) % Kinds)
        {
            case 0:
                Say("Straight at you", "Brawlers, straight at you.", "Nothing clever. They only have to reach you."); s.Walls = [new(28, 5, 4, 6), new(28, 25, 4, 6)];
                Send(UnitKind.Brawler, .6f, 48, 14, home); Send(UnitKind.Brawler, .4f, 48, 24, home); break;
            case 1:
                Say("Both ends", "Runners, round one end of the wall and then round the other.", "They tear up whoever backs away from them."); s.Walls = [new(27, 9, 3, 18)];
                Send(UnitKind.Runner, .5f, 50, 4, home); Send(UnitKind.Runner, .5f, 50, 32, home, 7); break;
            case 2:
                Say("Hold the ring", "Rifles and brawlers, one lot after another. Hold the ring while they come.", "The ring moves. Only the ring counts."); s.Walls = [new(26, 16, 4, 4)]; s.Muster = (18, 10);
                s.Spots = [new(15, 10), new(15, 26)]; s.SpotEvery = 18; s.HoldFor = 32; s.TimeLimit = 70;
                Send(UnitKind.Brawler, .3f, 50, 10, new(15, 10)); Send(UnitKind.Rifle, .3f, 55, 26, new(15, 26), 10); Send(UnitKind.Brawler, .4f, 55, 14, new(15, 10), 26); break;
            case 3:
                Say("Behind the shields", "Rifles behind a row of shieldbearers, through the gap.", "Shots at the front of a shield do next to nothing."); s.Walls = [new(28, 0, 3, 12), new(28, 24, 3, 12)];
                Send(UnitKind.Shieldbearer, .45f, 46, 18, home); Send(UnitKind.Rifle, .55f, 51, 18, home); break;
            case 4:
                Say("Rolling in", "Kegs, and brawlers right behind them.", "A keg goes off when it touches somebody, or when it's shot."); s.Walls = [new(26, 14, 3, 8)];
                Send(UnitKind.Keg, .22f, 44, 11, home); Send(UnitKind.Keg, .22f, 44, 25, home); Send(UnitKind.Brawler, .56f, 52, 18, home, 0, null, 3); break;
            case 5:
                Say("Nobody in", "They want the gate behind you and don't care about you.", "They come down three roads, one lot after another."); s.Height = 40; s.Walls = [new(22, 9, 22, 5), new(22, 26, 22, 5)]; s.Muster = (17, 20); s.Gates = [new(2, 12, 4, 16)]; s.LetPast = 2 + 2 * again;
                var gate = new Vector2(4, 20); Send(UnitKind.Runner, .25f, 56, 20, gate, 0, Challenges.SlipPast()); Send(UnitKind.Brawler, .3f, 56, 5, gate, 5, Challenges.SlipPast()); Send(UnitKind.Runner, .2f, 56, 35, gate, 14, Challenges.SlipPast()); Send(UnitKind.Brawler, .25f, 56, 20, gate, 22, Challenges.SlipPast()); break;
            case 6:
                Say("Dug in", "Lobbers and harpooners behind walls, with brawlers to guard them. They'll wait for you.", "You have to go to them. Waiting won't help."); s.Walls = [new(36, 8, 3, 7), new(36, 21, 3, 7), new(22, 16, 3, 4)]; s.Muster = (15, 18);
                Send(UnitKind.Lobber, .4f, 48, 18, null, 0, Challenges.Nest()); Send(UnitKind.Harpooner, .25f, 43, 11); Send(UnitKind.Brawler, .35f, 44, 24); break;
            case 7:
                Say("Dead air", "Brawlers around a jammer. Inside its field your packages do nothing.", "It breaks easily, if somebody gets to it. Orders still work in there."); s.Walls = [new(27, 7, 3, 5), new(27, 24, 3, 5)];
                { int jam = 1 + again + (int)(money / 2500); s.Squads.Add(new(1, UnitKind.Jammer, jam, 46, 18) { Attack = home, Delay = 1.5f, Package = Packages.Smother(), PerRow = 1 }); money -= jam * t[UnitKind.Jammer].Cost; } Send(UnitKind.Brawler, 1, 48, 18, home); break;
            case 8:
                Say("The slow walk", "Runners and rifles, all after the porter. Get it to the marked ring.", "The porter won't hurry and won't stop for anyone."); s.Width = 64; s.Walls = [new(24, 0, 8, 10), new(24, 26, 8, 10), new(42, 14, 3, 8)]; s.Muster = (19, 18); s.BringHome = 1;
                s.Squads.Add(new(0, UnitKind.Worker, 1, 9, 18) { March = [new(38, 18), new(43.5f, 26), new(56, 18)], Porter = true }); var road = new Vector2(20, 18);
                Send(UnitKind.Runner, .2f, 28, 13, road, 4, Challenges.Robber()); Send(UnitKind.Rifle, .3f, 59, 10, new(40, 18), 8); Send(UnitKind.Runner, .25f, 50, 33, new(42, 24), 20, Challenges.Robber()); Send(UnitKind.Brawler, .25f, 60, 20, new(46, 22), 26, Challenges.Robber()); break;
            default:
                Say("Everybody", "Everything they have, from three sides.", "If you get past this one, it all comes back bigger."); s.Width = 64; s.Height = 40; s.Walls = [new(8, 5, 12, 7), new(8, 28, 12, 7), new(44, 5, 12, 7), new(44, 28, 12, 7)]; s.Muster = (34, 20); var mid = new Vector2(31, 20);
                Send(UnitKind.Brawler, .25f, 59, 20, mid); Send(UnitKind.Rifle, .2f, 32, 3.5f, mid); Send(UnitKind.Runner, .15f, 32, 37, mid); Send(UnitKind.Shieldbearer, .15f, 4, 20, mid, 6); Send(UnitKind.Lobber, .25f, 61, 20, mid, 6); break;
        }
        // Whoever comes back brings company: medics, then a jammer as well.
        if (again > 0) { s.Squads.Add(new(1, UnitKind.Medic, 1 + again, s.Width - 4, s.Height / 2) { Attack = new(s.Muster.X, s.Muster.Y), Delay = 3, Package = Packages.Usual(UnitKind.Medic, true), PerRow = 2 }); if (again > 1 && (round - 1) % Kinds != 7) s.Squads.Add(new(1, UnitKind.Jammer, again - 1, s.Width - 6, s.Height / 2 - 3) { Attack = new(s.Muster.X, s.Muster.Y), Delay = 2, Package = Packages.Smother() }); }
        return s;
        void Say(string title, string brief, string hint) { s.Title = $"Round {round}: {title}"; s.Brief = brief; s.Hint = hint; }
    }

    /// <summary>Everyone who will come, added up by kind.</summary>
    public static List<Troop> Enemies(Scenario s) => s.Squads.Where(q => q.Team == 1).GroupBy(q => q.Kind).Select(g => new Troop(g.Key, g.Sum(q => q.Count))).OrderByDescending(x => x.Count).ToList();
}
