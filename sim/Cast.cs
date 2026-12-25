namespace Macrocraft.Sim;

// The campaign has three opponents. Each part of it is commanded by one of the rivals, who has a line before a fight and one after it.
// Who commands what, and every word they say in the campaign, is in this file. It goes by part and by what happened, never by a single fight,
// so a fight can be changed without looking here. Their characters are those of the rivals (see Rival.cs):
//   Rusk only goes forward and says so in short sentences. Fen is never in a hurry. Quill says something true that doesn't help you.
// Nobody shouts, nobody boasts twice, and nobody says anything about a fight that isn't so.

/// <summary>One of the rivals as the commander of a part of the campaign, and all they say in it.</summary>
public sealed class CastPart
{
    public string Who = "";
    /// <summary>Before the first fight of their part, before those in between, before the last, and before one you have won already.</summary>
    public string Meet = "", Final = "", Back = ""; public string[] Between = [];
    /// <summary>After you lose, whatever the reason.</summary>
    public string[] Lost = [];
    /// <summary>Only said when that is how you lost: time ran out, too many got through a gate, or they had next to nobody left.</summary>
    public string Clock = "", Gate = "", Close = "";
    /// <summary>Only said when the result names that as the reason: you did what a captain's flag was waiting for, dodged into shells aimed ahead of you, or shot at decoys.</summary>
    public string Horn = "", Led = "", Cart = "";
    /// <summary>After you win a fight for the first time, however it went.</summary>
    public string[] Won = [];
    /// <summary>Only said when it is so: won after many losses, won on the first try, won with one unit left, or without losing any.</summary>
    public string Stubborn = "", FirstTry = "", OneLeft = "", Flawless = "";
    /// <summary>You won a fight again, and quicker than ever before.</summary>
    public string Faster = "";
    /// <summary>All the fights of their part are won, and this was the last of them.</summary>
    public string Beaten = "";
    /// <summary>At the start of the match that follows, in place of what they say to a stranger.</summary>
    public string Hello = "";

    public RivalPerson Person => Rivals.Get(Who);
    /// <summary>On the button that starts a match against them.</summary>
    public string Rematch => $"{Person.Name} wants a rematch";
    public IEnumerable<string> Everything => [Meet, .. Between, Final, Back, .. Lost, Horn, Led, Cart, Clock, Gate, Close, .. Won, Stubborn, FirstTry, OneLeft, Flawless, Faster, Beaten, Hello];
}

/// <summary>What is true about a campaign fight that has just ended, as far as a commander has anything to say about it.</summary>
public readonly record struct CastFacts
{
    public bool Won { get; init; }
    /// <summary>How often this fight was lost since it was last won, not counting this time.</summary>
    public int LostBefore { get; init; }
    /// <summary>It had been won before.</summary>
    public bool Again { get; init; }
    /// <summary>It was never started before.</summary>
    public bool FirstTry { get; init; }
    /// <summary>Quicker than the best time so far.</summary>
    public bool Faster { get; init; }
    public bool Horn { get; init; } public bool Led { get; init; } public bool Cart { get; init; }
    public bool OutOfTime { get; init; } public bool ThroughGate { get; init; } public bool Close { get; init; } public bool OneLeft { get; init; } public bool Flawless { get; init; }

    /// <summary>The same, once it is known what decided the fight.</summary>
    public CastFacts Because(Cause? c) => this with { Horn = !Won && c?.Kind == Fault.Horn, Led = !Won && c?.Kind == Fault.Led, Cart = !Won && c is { Kind: Fault.Aim } && c.Text.Contains(RuleText.TypeNames(UnitKind.Decoy)) };
    /// <summary>What can be read from the field at the end. The rest is known only to the save.</summary>
    public static CastFacts Of(World w, Scenario s)
    {
        bool won = w.Winner == 0; int mine = w.GotAway[0], theirs = 0; foreach (var u in w.Units) if (u.Kind.IsSoldier()) { if (u.Team == 0) mine++; else if (u.Kind != UnitKind.Decoy) theirs++; }
        // With a base there are always new units, so nobody can say how many there were to lose.
        int Sent(int team) => s.Squads.Where(q => q.Team == team && q.Kind.IsSoldier() && q.Kind != UnitKind.Decoy && q.At <= w.Time).Sum(q => q.Count); int had = Sent(0); bool army = !s.Economy && !s.FullBase;
        bool gate = !won && s.Gates.Length > 0 && w.Through.Count(x => w.DecidedAt < 0 || x.Tick < w.DecidedAt) > s.LetPast, late = !won && !gate && w.SurviveFor <= 0 && w.DecidedAt >= 0 && w.DecidedAt * World.Dt >= w.TimeLimit - World.Dt * 2;
        return new() { Won = won, ThroughGate = gate, OutOfTime = late, Close = !won && !gate && !late && army && mine == 0 && !w.MoreComing && theirs is 1 or 2 && Sent(1) >= 5, OneLeft = won && army && mine == 1 && had >= 4, Flawless = won && army && had >= 4 && mine >= had };
    }
}

public static class Cast
{
    /// <summary>After this many losses in a row in the same fight they keep quiet until it is won.</summary>
    public const int Patience = 3;

    public static readonly CastPart[] Parts =
    [
        new()
        {
            Who = "rusk",
            Meet = "My name is Rusk. I only know one direction.",
            Between = ["Someone told me to wait for you. I'm not good at that.", "People tell me to slow down. They're usually behind me."],
            Final = "Last one. I've stopped being polite.", Back = "You again. Good.",
            Lost = ["You'll want to think about that. I won't.", "Go again. I'm still warm.", "Get up. It's more fun with two."],
            Horn = "The flag says when I charge. You picked the moment.", Led = "You ran into that one. Saved me the trouble.", Cart = "You shot a cart. It never even shot back.",
            Clock = "Time. I'd have kept going.", Gate = "I didn't come to fight you. I came to get past you.", Close = "That was closer than I like. Don't tell anyone.",
            Won = ["All right. That one's yours.", "I'd have done it faster. It still counts.", "That was all I had. It's usually enough."],
            Stubborn = "You kept coming. I'd have done the same.", FirstTry = "First try. Don't get used to it.", OneLeft = "One left. One is enough, I suppose.", Flawless = "Not one of yours fell. I'll remember that.",
            Faster = "Quicker than last time. Now you're getting it.",
            Beaten = "That was the last of mine, and you're still standing. Next time we both bring the same army. Then we'll know.",
            Hello = "You came. Same army this time, so nobody has an excuse. I'll meet you in the middle.",
        },
        new()
        {
            Who = "fen",
            Meet = "I'm Fen. You've met Rusk, so you may enjoy the quiet.",
            Between = ["Every rule has a number in it that's slightly wrong. I look for that one.", "Come closer, or don't. I've planned for both."],
            Final = "This is the last of my ground. I've had time to arrange it.", Back = "Back already? I kept your place.",
            Lost = ["There's no hurry. Change one thing and try again.", "Good rule, wrong moment. Or the other way round.", "I'll be here. The ground isn't going anywhere."],
            Horn = "That flag was a question. You answered a different one.", Led = "I aimed where you were going. You went there.", Cart = "You shot the cart. That's what it was for.",
            Clock = "You ran out of time. I've never understood how people do that.", Gate = "All I wanted was the gate. I could wait for it.", Close = "One more of yours, and I'd be the one thinking it over.",
            Won = ["That's an answer. I was hoping you'd miss it.", "I see. Don't explain it, I'd like to work it out.", "Well done. I'd like a minute."],
            Stubborn = "You took your time over that. Good.", FirstTry = "Already? I'd set aside the whole evening.", OneLeft = "One left standing. That's one more than I planned for.", Flawless = "You didn't lose anyone. That's how I like to do it.",
            Faster = "Quicker than before. I don't see the appeal, but well done.",
            Beaten = "That was all the ground I had, and you're standing on it. Play me with equal armies. There's no hurry.",
            Hello = "You came. Take your time. I've kept the evening free.",
        },
        new()
        {
            Who = "quill",
            Meet = "I'm Quill. Some of what you're about to see is real.",
            Between = ["I never take my eyes off you. Do go on.", "If it looks easy, it's one of mine."],
            Final = "I tossed a coin about this one. I'm not telling you what it said.", Back = "You know the trick already. Act surprised.",
            Lost = ["Almost everything you saw was true.", "Don't look at me. Look at what you do twice.", "You did what I'd have done. That's the trouble with it."],
            Horn = "A flag and a horn. What more do you want, a letter?", Led = "You dodged exactly where I hoped you would.", Cart = "You shot the canvas. I painted that myself.",
            Clock = "Time's up. I was only stalling.", Gate = "Somebody walked past you just now. One of mine, I think.", Close = "I had almost nothing left. I probably shouldn't say that.",
            Won = ["That was supposed to work.", "Oh, you looked. Nobody looks.", "Right. I'll need a new trick."],
            Stubborn = "You ran out of mistakes before I ran out of tricks.", FirstTry = "First go. I'd only just started enjoying myself.", OneLeft = "One left. The coin had you losing, if that helps.", Flawless = "Everyone came home. Where's the drama in that?",
            Faster = "Quicker this time. You're reading ahead.",
            Beaten = "That was the whole notebook. Come and play me on equal terms. I'll have to make it up as I go.",
            Hello = "No notebook this time. Only the coin, and whatever I think of.",
        },
    ];

    /// <summary>Who commands the enemy in a fight, and which fight of their part it is, counting from nought. Nothing for a fight outside the campaign.</summary>
    public static (CastPart Part, int At, int Of)? In(Scenario s)
    {
        var all = Campaign.All; int i = 0; while (i < all.Count && all[i].Id != s.Id) i++; if (i == all.Count) return null;
        int PartOf(int k) => k * Parts.Length / all.Count; int p = PartOf(i), from = i, to = i; while (from > 0 && PartOf(from - 1) == p) from--; while (to + 1 < all.Count && PartOf(to + 1) == p) to++;
        return (Parts[p], i - from, to - from + 1);
    }

    /// <summary>The fights one of them commands.</summary>
    public static IEnumerable<Scenario> Fights(CastPart p) => Campaign.All.Where(s => In(s)!.Value.Part == p);
    /// <summary>What a rival says at the start of a match. Somebody you have beaten in the campaign knows you.</summary>
    /// <param name="won">The ids of all fights won.</param>
    public static string Hello(RivalPerson who, ICollection<string> won) => Parts.FirstOrDefault(p => p.Who == who.Id) is { } part && Fights(part).All(s => won.Contains(s.Id)) ? part.Hello : who.Hello[0];

    /// <summary>What they say in the briefing.</summary>
    /// <param name="again">You have won this fight before.</param>
    public static string Before(CastPart p, int at, int of, bool again = false) => again ? p.Back : at == 0 ? p.Meet : at == of - 1 ? p.Final : p.Between[(at - 1) % p.Between.Length];

    /// <summary>What they say when a fight has ended, or nothing. They never repeat a line while there is another that fits.</summary>
    /// <param name="last">Every other fight of their part has been won already.</param>
    /// <param name="said">Everything they have said so far, the latest last.</param>
    public static string? After(CastPart p, CastFacts f, bool last, IReadOnlyList<string> said)
    {
        List<string> fits = [];
        if (!f.Won)
        {
            if (f.LostBefore >= Patience) return null;
            // The reason on the result first, then how it ended, then anything else.
            if (f.Horn) fits.Add(p.Horn); if (f.Led) fits.Add(p.Led); if (f.Cart) fits.Add(p.Cart); if (f.OutOfTime) fits.Add(p.Clock); if (f.ThroughGate) fits.Add(p.Gate); if (f.Close) fits.Add(p.Close); fits.AddRange(p.Lost);
        }
        else if (f.Again) return f.Faster ? p.Faster : null;
        else if (last) return p.Beaten;
        else
        {
            if (f.LostBefore > Patience) fits.Add(p.Stubborn); if (f.OneLeft) fits.Add(p.OneLeft); if (f.FirstTry) fits.Add(p.FirstTry); if (f.Flawless) fits.Add(p.Flawless); fits.AddRange(p.Won);
        }
        int When(string s) { for (int i = said.Count - 1; i >= 0; i--) if (said[i] == s) return i; return -1; }
        return fits.MinBy(When);
    }
}
