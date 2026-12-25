using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

public sealed partial class Scenario
{
    /// <summary>The same fight under another reference, so that two showings of it can be told apart.</summary>
    public Scenario Copy() => (Scenario)MemberwiseClone();
}

/// <summary>The last campaign fight the player won, kept so that it can be shown to them again another evening: every order, the packages as they were then, and the numbers of the game.</summary>
public sealed class LastWin
{
    public string Id { get; set; } = ""; public DateTime At { get; set; }
    /// <summary>Which try it was, or 0 if nobody counted.</summary>
    public int Try { get; set; } /// <summary>It had been won before.</summary>
    public bool Again { get; set; }
    /// <summary>Names of the packages the squads met the enemy with, and of those that came later.</summary>
    public List<string> First { get; set; } = new(); public List<string> Later { get; set; } = new();
    /// <summary>The tick it ended on, the numbers that were not as usual, the packages, and the orders as text.</summary>
    public int End { get; set; } public string Numbers { get; set; } = "{}"; public List<string> Packages { get; set; } = new(); public string Orders { get; set; } = "";

    internal sealed record Line(int Tick, int Pack, Command Cmd);
    static readonly JsonSerializerOptions Opt = new() { IncludeFields = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Converters = { new JsonStringEnumConverter() } };

    public static LastWin Of(string id, World w, Recording rec, int tries, bool again, DateTime at)
    {
        var packs = new List<Package>(); int No(Package? p) { if (p == null) return -1; int i = packs.FindIndex(x => ReferenceEquals(x, p)); if (i < 0) { i = packs.Count; packs.Add(p); } return i; }
        var lines = w.Log.Where(l => l.Tick < w.Tick).Select(l => new Line(l.Tick, No(l.Cmd.Package), l.Cmd with { Package = null })).ToList(); var (first, later) = Used(rec);
        return new() { Id = id, At = at, Try = tries, Again = again, First = first, Later = later, End = w.Tick, Numbers = w.T.ToJson(), Packages = packs.Select(p => p.ToJson()).ToList(), Orders = JsonSerializer.Serialize(lines, Opt) };
    }

    /// <summary>Which packages the player's soldiers fought with, in order. A key pressed by mistake and taken back within a second is not worth telling.</summary>
    static (List<string>, List<string>) Used(Recording rec)
    {
        const int Step = 5; var on = new Dictionary<string, (int From, int Frames)>(); int met = rec.Frames.Count;
        for (int i = 0; i < rec.Frames.Count; i++)
        {
            var f = rec.Frames[i]; if (met > i && f.Events.Any(e => e.Kind is EvKind.Hit or EvKind.Blocked)) met = i;
            if (i % Step == 0) foreach (string n in f.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Package?.Name).OfType<string>().Distinct()) on[n] = on.TryGetValue(n, out var had) ? (had.From, had.Frames + 1) : (i, 1);
        }
        var real = on.Where(x => x.Value.Frames * Step >= World.Rate).OrderBy(x => x.Value.From).ToList(); return (real.Where(x => x.Value.From <= met).Select(x => x.Key).ToList(), real.Where(x => x.Value.From > met).Select(x => x.Key).ToList());
    }

    // ------------------------------------------------------------------ played again

    /// <summary>The fight as it was given its orders, or null if it can no longer be played: a newer version of the game may have changed the ground, the units or the enemy, and then showing it would be a lie.</summary>
    public Replay? Read(Scenario s)
    {
        try
        {
            var packs = Packages.Select(Package.FromJson).ToList(); var tuning = new Tuning(); tuning.LoadJson(Numbers);
            var log = (JsonSerializer.Deserialize<List<Line>>(Orders, Opt) ?? new()).Select(l => (l.Tick, l.Cmd with { Package = l.Pack >= 0 ? packs[l.Pack] : null })).ToList(); var r = new Replay(s, tuning, log);
            var w = r.Build(); while (w.Winner < 0 && w.Tick <= End) { r.Lead(w); w.Step(); } return w.Winner == 0 && w.Tick == End ? r : null;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or NotSupportedException or NullReferenceException) { return null; }
    }
    /// <summary>Hands the orders out again, each at its moment. One of these can lead several worlds.</summary>
    public sealed class Replay(Scenario s, Tuning tuning, IReadOnlyList<(int Tick, Command Cmd)> log)
    {
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<World, int[]> _at = new();
        public World Build() { var w = s.Build(tuning.Clone()); _at.Add(w, [0]); return w; }
        /// <summary>To be called before every step. More than once does no harm.</summary>
        public void Lead(World w) { if (_at.TryGetValue(w, out var at)) for (; at[0] < log.Count && log[at[0]].Tick <= w.Tick; at[0]++) w.Issue(log[at[0]].Cmd); }
    }

    // ------------------------------------------------------------------ told again

    /// <summary>"On Tuesday you won Change of plan on your fourth try, with Kite and then Press."</summary>
    /// <param name="names">Without them it only says how many packages there were, for when the names are too long.</param>
    public string Says(string title, DateTime now, bool names = true) => $"{Day(At, now)} you won {title}{(Again ? " again" : Try > 0 ? $" on your {Nth(Try)} try" : "")}, {With(names)}.";
    string With(bool names)
    {
        int n = First.Count + Later.Count; if (n == 0) return "by hand"; if (!names || n > 3) return n == 1 ? "with one package" : $"with {(n < Few.Length ? Few[n] : n)} packages";
        if (First.Count == 0) return $"by hand at first and then with {RivalWords.List(Later)}"; return $"with {RivalWords.List(First)}" + (Later.Count == 0 ? "" : $"{(First.Count > 1 ? "," : "")} and then {RivalWords.List(Later)}");
    }
    static readonly string[] Few = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"], Nths = ["", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth"];
    static string Nth(int n) => n < Nths.Length ? Nths[n] : n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    /// <summary>The day as people say it: yesterday, on Tuesday, on 3 December.</summary>
    public static string Day(DateTime at, DateTime now) => (now.Date - at.Date).Days switch { <= 0 => "Earlier today", 1 => "Yesterday", < 7 => $"On {at.DayOfWeek}", < 300 => $"On {at.Day} {Months[at.Month - 1]}", _ => $"On {at.Day} {Months[at.Month - 1]} {at.Year}" };
    static readonly string[] Months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    /// <summary>"about a minute", for a fight that takes this many seconds.</summary>
    public static string About(float seconds) => seconds < 40 ? "about half a minute" : seconds < 80 ? "about a minute" : seconds < 105 ? "about a minute and a half" : (int)MathF.Round(seconds / 60) is var m && m < Few.Length ? $"about {Few[Math.Max(2, m)]} minutes" : $"about {m} minutes";

    /// <summary>A fight to get the fingers going again: one that is won already and does not take long, the latest before the fight that is waiting, and if there is a choice not the one being shown.</summary>
    /// <param name="won">Fights won so far by their place, with how long each takes.</param>
    public static int? WarmUp(IReadOnlyList<(int At, float Seconds)> won, int waiting, int shown)
    {
        if (won.Count == 0) return null; var some = won.Where(f => f.Seconds <= 100).ToList(); if (some.Count == 0) return won.MinBy(f => f.Seconds).At;
        return some.OrderBy(f => f.At == shown).ThenBy(f => f.At > waiting).ThenByDescending(f => f.At).First().At;
    }
}
