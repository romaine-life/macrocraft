namespace Macrocraft.Sim;

/// <summary>How a campaign fight that has not been won stands.</summary>
public sealed class Unwon
{
    /// <summary>How often it was started, and how often it was fought to the end and lost.</summary>
    public int Tries { get; set; } public int Lost { get; set; }
    /// <summary>The player went on to a later one and can come back to this.</summary>
    public bool Left { get; set; }
    /// <summary>Other campaign fights won since it was last lost.</summary>
    public int WonSince { get; set; }
    /// <summary>The player's own packages when it was last lost, as lines of text.</summary>
    public List<string> Packages { get; set; } = new();
}

/// <summary>
/// The way through the campaign: which fights can be gone into, and which one comes next. A win opens the next one. So do three losses, because one idea that
/// does not click tonight should not be the end of the game. The last fight still needs all the others won.
/// </summary>
public sealed class Progress(IReadOnlyList<string> ids, IReadOnlySet<string> won, IReadOnlyDictionary<string, Unwon> tried, bool everything = false)
{
    /// <summary>Lost this often, a fight can be left for now.</summary>
    public const int Enough = 3;
    int Last => ids.Count - 1;
    public bool Won(int i) => won.Contains(ids[i]);
    public int Lost(int i) => tried.TryGetValue(ids[i], out var t) ? t.Lost : 0;
    public bool Open(int i) => i == 0 || everything || Won(i) || (i == Last ? Enumerable.Range(0, Last).All(Won) : Won(i - 1) || Lost(i - 1) >= Enough && Open(i - 1));
    /// <summary>Waiting for the player to come back to it.</summary>
    public bool Left(int i) => !Won(i) && Open(i) && tried.TryGetValue(ids[i], out var t) && t.Left;
    bool ToDo(int i) => Open(i) && !Won(i);

    /// <summary>The fight to go on with: the first one open that was not left for later, or else the first of those that were.</summary>
    public int Next { get { for (int i = 0; i <= Last; i++) if (ToDo(i) && !Left(i)) return i; for (int i = 0; i <= Last; i++) if (ToDo(i)) return i; return Last; } }
    /// <summary>Where the way leads after a win: on to the next one not won yet, then back to any that was left, and with everything won simply to the one after it. Nothing after the last.</summary>
    public int? After(int i)
    {
        for (int j = i + 1; j <= Last; j++) if (ToDo(j) && !Left(j)) return j;
        for (int j = 0; j <= Last; j++) if (j != i && ToDo(j)) return j; return i < Last && Open(i + 1) ? i + 1 : null;
    }
    /// <summary>What to do instead of a fight that has been lost often enough: the next one to try, or else an earlier one to go back to. Null while it is too early for that, or when there is nothing else.</summary>
    public int? Instead(int i)
    {
        if (Won(i) || Lost(i) < Enough) return null; for (int j = i + 1; j <= Last; j++) if (ToDo(j) && !Left(j)) return j;
        for (int j = 0; j <= Last; j++) if (j != i && ToDo(j)) return j; return null;
    }
    /// <summary>A fight that was left and is worth bringing up again, because another one has been won since.</summary>
    public int? Waiting { get { for (int i = 0; i <= Last; i++) if (Left(i) && tried[ids[i]].WonSince > 0) return i; return null; } }

    // ------------------------------------------------------------------ what the player has changed meanwhile

    /// <summary>How many rules differ between the packages the player had then and those they have now. Every package is held against the one it is most like, so a new name or a copy of one that comes with the game counts only for what was changed in it.</summary>
    /// <param name="shipped">Packages that come with the game, which a new one may have been made from.</param>
    public static int RulesChanged(IEnumerable<string> then, IEnumerable<Package> now, IEnumerable<Package> shipped)
    {
        // Everything is read back from text, because that rounds numbers a little, and rounding is no change.
        static Package? Read(string s) => ShareText.Read(s).Package; var from = then.OfType<string>().Concat(shipped.Select(ShareText.Write)).Select(Read).OfType<Package>().ToList(); int all = 0;
        foreach (var p in now.Select(p => Read(ShareText.Write(p)) ?? p)) { int best = Enum.GetValues<Part>().Sum(part => p[part].Count); foreach (var q in from) best = Math.Min(best, Differ(q, p)); all += best; }
        return all;
    }
    /// <summary>Rules that are in one and not in the other. One traded for another counts once. "Left alone, the same as Attack" is one line with one number in it.</summary>
    public static int Differ(Package a, Package b)
    {
        // Where only one of them has Left alone rules of its own, the other is held against them written out.
        bool alike = a.AloneLikeAttack && b.AloneLikeAttack; if (!alike) (a, b) = (a.Clone().AloneByItself(), b.Clone().AloneByItself());
        int n = alike && a.AloneWithin != b.AloneWithin ? 1 : 0; foreach (var part in Enum.GetValues<Part>()) { var left = a[part].Select(Say).ToList(); int more = 0; foreach (string s in b[part].Select(Say)) if (!left.Remove(s)) more++; n += Math.Max(more, left.Count); } return n;
        static string Say(Rule r) => $"{r.On} {r.For:0.##} {RuleText.Describe(r)}";
    }

    /// <summary>"You have changed two rules since." With none changed there is nothing to say.</summary>
    public static string Changed(int rules) => rules <= 0 ? "" : rules == 1 ? "You have changed a rule since." : $"You have changed {(rules < Few.Length ? Few[rules] : rules)} rules since.";
    /// <summary>The sentence that brings a fight up again.</summary>
    public static string StillOpen(string title, int rules) => $"{title} is still open. {Changed(rules)}".TrimEnd();
    static readonly string[] Few = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"];
}
