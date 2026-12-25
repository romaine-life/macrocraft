namespace Macrocraft.Sim;

/// <summary>A reason to play a won fight again. Each asks for a skill the others do not: fast hands, few rules, switching at the right moment, rules that need nobody, care, and nerve.</summary>
public enum Mark { ByHand, Lean, QuickKeys, HandsOff, Clean, Swift }

/// <summary>One mark of one fight.</summary>
/// <param name="Bar">Lean: the most rules, in all packages used. Quick keys: how many different packages have to take somebody down. Clean: the most soldiers that may fall. Swift: the last second on the clock that still counts. The other two ask for the same in every fight.</param>
public readonly record struct MarkGoal(Mark Mark, int Bar = 0);

/// <summary>What a player has done in a fight, as far as marks go. It looks at the battle after every step, so it can also say halfway which marks are still open.</summary>
public sealed class Deeds
{
    /// <summary>Soldiers who fell. A keg is there to go off, so it never counts.</summary>
    public int Lost;
    /// <summary>Orders and package keys given after the first few seconds.</summary>
    public int Late;
    /// <summary>Whether a build plan has run the base for a moment.</summary>
    public bool Planned;
    /// <summary>Rules in all the packages that soldiers have carried. The same package on two squads counts once, and a rule that is turned off not at all.</summary>
    public int Rules; readonly HashSet<Package> _met = new(ReferenceEqualityComparer.Instance); readonly HashSet<string> _kinds = new();
    /// <summary>How many different packages have taken an enemy soldier down. The one who hit last counts, with the package he carries when they fall.</summary>
    public int Felled => _felled.Count; readonly HashSet<string> _felled = new();
    /// <summary>Whether this package has had its kill.</summary>
    public bool Had(Package p) => _felled.Contains(Mastery.Spell(p));
    /// <summary>The game ran slower than it is meant to for a while.</summary>
    public bool Slowed;
    public float Time; long _men, _packed; int _read;
    /// <summary>Share of the time that soldiers spent with a package.</summary>
    public float Packed => _men == 0 ? 0 : (float)_packed / _men;

    /// <summary>Call after every step of the battle.</summary>
    public void See(World w)
    {
        Time = w.Time; if (w.T.GameSpeed < .99f) Slowed = true;
        for (; _read < w.Log.Count; _read++) { var (tick, c) = w.Log[_read]; if (Mastery.IsOrder(c) && tick >= (Mastery.HandsOnFor + 1) * World.Rate) Late++; }
        foreach (var e in w.Events) if (e.Kind == EvKind.Death && w.GetAny(e.Unit) is { } gone && Mastery.Counts(gone.Kind)) { if (gone.Team == 0) Lost++; else if (w.GetAny(gone.HitBy) is { Team: 0, Package: { } tool }) _felled.Add(Mastery.Spell(tool)); }
        foreach (var u in w.Units) if (u.Team == 0 && u.Kind.IsSoldier()) { _men++; if (u.Package is not { } p) continue; _packed++; if (_met.Add(p) && _kinds.Add(Mastery.Spell(p))) Rules += Mastery.Size(p); }
        if (w.Bases[0] is { PlanOn: true, Plan.Lines.Count: > 0 }) Planned = true;
    }

    /// <summary>Whether this mark can still be earned. Most are there from the first second and can only be lost; Quick keys has to be worked for, so it stays open to the end.</summary>
    public bool Open(MarkGoal g) => g.Mark == Mark.QuickKeys || Met(g);
    /// <summary>Whether a win at this moment earns it.</summary>
    public bool Met(MarkGoal g) => g.Mark switch
    {
        Mark.ByHand => _packed == 0 && !Planned, Mark.Lean => Rules <= g.Bar, Mark.QuickKeys => Felled >= g.Bar, Mark.HandsOff => Late == 0, Mark.Clean => Lost <= g.Bar, _ => (int)Time <= g.Bar,
    };
    /// <summary>How far a won fight was from a mark: 0 is there, and 1 is nowhere near.</summary>
    public float Short(MarkGoal g, int army) => Met(g) ? 0 : Math.Clamp(g.Mark switch
    {
        Mark.ByHand => .25f + .75f * Packed, Mark.Lean => 1 - g.Bar / (float)Math.Max(1, Rules), Mark.QuickKeys => 1 - Felled / (float)Math.Max(1, g.Bar), Mark.HandsOff => 1 - 1 / (1 + Late / 4f),
        Mark.Clean => (Lost - g.Bar) / (float)Math.Max(1, army - g.Bar), _ => (Time - g.Bar) / Math.Max(1, g.Bar),
    }, .01f, 1);
}

/// <summary>The marks of every fight. Which ones a fight has, and how high the bar is, was found by playing it thousands of times: `tools/balance -- marks` (see MasteryTable.cs).</summary>
public static partial class Mastery
{
    /// <summary>For "Hands off" orders may be given until the clock has shown this many seconds.</summary>
    public const int HandsOnFor = 5;
    /// <summary>None for a fight nobody has proved yet, and none for one that has changed since: a mark that may have become impossible is worse than none.</summary>
    public static IReadOnlyList<MarkGoal> Of(Scenario s) => Table.TryGetValue(s.Id, out var had) && had.Fight == Prints.GetOrAdd(s, x => Print(x, new())) ? had.Goals : [];
    static readonly System.Collections.Concurrent.ConcurrentDictionary<Scenario, uint> Prints = new(ReferenceEqualityComparer.Instance as IEqualityComparer<Scenario>);
    /// <summary>A number that changes with everything about a fight and with every number of the game. The same on every PC, also where people write 2,5.</summary>
    public static uint Print(Scenario s, Tuning t)
    {
        static string P(Package? p) => p == null ? "-" : Spell(p); var here = System.Globalization.CultureInfo.CurrentCulture; System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            var said = new List<object?> { s.Width, s.Height, s.CanEdit, s.HandsFirst, s.Economy, s.SurviveFor, s.TimeLimit, s.StartMinerals, s.LetPast, s.HoldFor, s.SpotSize, s.SpotEvery, s.SpotShare, s.BringHome, s.Rally }; said.AddRange(s.Walls.Cast<object>()); said.AddRange(s.Gates.Cast<object>()); said.AddRange(s.Spots.Cast<object>()); said.AddRange(s.Minerals.Cast<object>()); said.AddRange(s.Given.Select(P));
            foreach (var q in s.Squads) said.Add($"{q.Team} {q.Kind} {q.Count} {q.X} {q.Y} {q.At} {q.Attack} {q.Delay} {q.PerRow} {q.Facing} {q.Group} {q.Protect} {q.Porter} {q.Target} {q.Captain} {q.Band} {string.Join(",", q.March ?? [])} {P(q.Package)}"); said.AddRange(t.Entries().Where(e => e.Group is not ("Endless" or "Rival")).Select(e => (object)e.Get()));
            return Hash(string.Join("|", said));
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = here; }
    }
    public static uint Hash(string s, uint h = 2166136261) { foreach (char c in s) h = (h ^ c) * 16777619; return h; }

    /// <summary>How many rules a package has that are on, counted the way the lab counts them.</summary>
    public static int Size(Package p) => Enum.GetValues<Part>().Sum(x => p[x].Count(r => r.On));
    /// <summary>Two packages with the same rules are the same package, whatever they are called.</summary>
    public static string Spell(Package p) => string.Join("|", Enum.GetValues<Part>().Select(x => string.Join(";", p[x].Where(r => r.On).Select(RuleText.Describe))));
    /// <summary>Numbering a squad is not an order.</summary>
    public static bool IsOrder(Command c) => c.Team == 0 && c.Group == 0;
    public static bool Counts(UnitKind k) => k.IsSoldier() && k != UnitKind.Keg;
    /// <summary>How many soldiers a fight starts with.</summary>
    public static int Army(Scenario s) => s.Squads.Where(q => q.Team == 0 && Counts(q.Kind)).Sum(q => q.Count);

    public static string Name(Mark m) => m switch { Mark.ByHand => "By hand", Mark.Lean => "Lean", Mark.QuickKeys => "Quick keys", Mark.HandsOff => "Hands off", Mark.Clean => "Clean", _ => "Swift" };
    /// <summary>What a mark asks for, in a few words.</summary>
    public static string Asks(MarkGoal g, Scenario s) => g.Mark switch
    {
        Mark.ByHand => s.Economy ? "No packages and no build plan" : "No packages at all", Mark.Lean => $"Use {(g.Bar == 1 ? "one rule" : $"{g.Bar} rules")} at most", Mark.QuickKeys => $"A kill with each of {g.Bar} packages", Mark.HandsOff => $"No orders after {PlanText.Clock(HandsOnFor)}",
        Mark.Clean => g.Bar == 0 ? "Lose nobody" : $"Lose {g.Bar} at most", _ => $"Win within {PlanText.Clock(g.Bar)}",
    };
    /// <summary>What stood between a won fight and a mark, in one short sentence.</summary>
    public static string Missing(MarkGoal g, Deeds d) => g.Mark switch
    {
        Mark.ByHand => d.Packed > 0 ? "Win it without a package." : "Run your base without a build plan.",
        Mark.Lean => $"You used {d.Rules} rules. Use {(g.Bar == 1 ? "one" : g.Bar)} at most.",
        Mark.QuickKeys => d.Felled == 0 ? $"None of your packages had a kill. It takes {g.Bar}." : $"{(d.Felled == 1 ? "One package" : $"{d.Felled} packages")} had a kill. It takes {g.Bar}.",
        Mark.HandsOff => $"You gave {(d.Late == 1 ? "one order" : $"{d.Late} orders")} after {PlanText.Clock(HandsOnFor)}.",
        Mark.Clean => $"You lost {d.Lost}. {(g.Bar == 0 ? "Lose nobody." : $"Lose {g.Bar} at most.")}",
        _ => $"Win it {(int)d.Time - g.Bar} second{((int)d.Time - g.Bar == 1 ? "" : "s")} sooner.",
    };
}
