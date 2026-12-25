namespace Macrocraft.Sim;

/// <summary>What the field guide says about each unit. Every number is read from the tuning, so it stays true when one is changed. Keys are written as they come out of the box, and the screen puts in the ones the player has.</summary>
public static class UnitGuide
{
    /// <param name="Role">What it is for, in one sentence.</param> <param name="Trick">What sets it apart.</param> <param name="Hand">How to use it by hand.</param> <param name="Packs">Packages written for it, the usual one first.</param>
    public sealed record Page(string Role, string Trick, string What, string[] Hand, string[] Packs);
    static string N(float v) => v.ToString("0.##"); static string Share(float v) => $"{v * 100:0}%";

    public static Page Of(UnitKind k, Tuning t)
    {
        var s = t[k]; string half = s.Prepare is > .35f and < .65f ? "half a second" : $"{N(s.Prepare)} seconds";
        return k switch
        {
            UnitKind.Rifle => new("Shoots from range. Wins by keeping its distance.", "Recoil", $"If it stands still after a shot, it reloads at only {Share(s.PlantedReload)} of its speed. One step clears that.",
                ["Shoot, step, shoot. A short right-click between shots is enough.", "Step back from brawlers. Stand and shoot when runners come."], ["Kite", "Hold the line", "Press", "Sidestep", "Loose order", "Fire as you go", "Bodyguard"]),
            UnitKind.Brawler => new("Tough, up close. Wins when it gets all round its target.", "Surround", $"Hits {Share(s.SurroundBonus)} harder for every further side its target is attacked from.",
                ["Send two groups, one round each side.", "Rifles that back away wear it down. Cut off their way back first."], ["Encircle", "Second wave", "Catch your breath", "Not falling for it"]),
            UnitKind.Lobber => new("Long reach, slow shells. Breaks up crowds, and anyone who stands still.", "Shells", $"A shell hurts every enemy within {N(s.Splash)} of where it lands, and flies over walls. It can't hit anyone closer than {N(s.MinRange)}.",
                ["Put somebody tough in front of it.", "Shell enemies who are busy fighting. They won't step aside."], ["Bombard", "Share them out"]),
            UnitKind.Runner => new("Fast and fragile. Catches whoever runs away.", "Chase", $"Hits {N(1 + s.ChaseBonus)} times as hard when its target is running from it, and never slows down to swing.",
                ["Go round the front and hit the lobbers behind it.", "Leave units alone that stand and shoot."], ["Chaser", "Headhunter"]),
            UnitKind.Shieldbearer => new("Walks in front and takes the fire.", "Front shield", $"Stops {Share(s.FrontBlock)} of every shot and blow from the front, and all of a hook. Shells, and hits from the side or behind, get through.",
                ["Send it ahead, and everyone else a moment later.", "Against theirs, send half your squad round the side. It turns slowly."], ["Bulwark", "Stand guard"]),
            UnitKind.Decoy => new("Harmless bait. A package takes it for a badly hurt lobber.", "Disguise", "Packages that go for the weakest or the most dangerous enemy pick it first. A person can see what it is.",
                ["Show it at the edge of their reach, then walk it back.", "Whoever follows it has left somebody else alone."], ["Bait"]),
            UnitKind.Keg => new("A bomb on wheels, for crowds.", "Sends one keg to the mouse, to go off there", $"It goes off when it touches an enemy or is shot down, and hurts everyone within {N(s.Splash)}. Your own side too.",
                ["One press sends one. Keep the rest on Hold (H), or they all go at once.", "Shoot theirs while they are still among friends."], ["Roll in"]),
            UnitKind.Harpooner => new("Pulls one enemy out of their line and into yours.", "Throws a hook at the mouse", $"It drags back the first enemy it hits, up to {N(s.Reach)} away. Ready again after {N(s.Rest)} seconds. A shield in the way stops it.",
                ["Go for the lobbers and medics at the back.", $"A throw takes {half} to aim. Point where they will be."], ["Hook and haul"]),
            UnitKind.Medic => new("Mends one friend at a time, faster the longer it stays.", "Stays with the friend nearest the mouse", $"Mends {N(t.MendSlow)} health a second at first, and {N(t.MendFast)} after {N(t.MendWarmUp)} seconds on the same friend. Its bandages last for {N(t.MendSupply)} health, and come back while it rests.",
                ["Pick the friend they are about to hit, before he is hurt.", "Against theirs, kill the medic first, or put every shot into one unit."], ["Patch up"]),
            UnitKind.Jammer => new("Switches off every package around it, on both sides.", "Raises or lowers the field", $"The field reaches {N(s.Reach)} and takes {half} to raise. Units inside it still take your orders.",
                ["Bring units that fight well without a package, like brawlers.", $"Jammed? Click their jammer. It has only {N(s.Hp)} health."], ["Blackout"]),
            _ => new("", "", "", [], []),
        };
    }

    /// <summary>The packages on a unit's page: the one it is measured with, and the others written for it.</summary>
    public static List<Package> Packs(UnitKind k)
    {
        var usual = Packages.Usual(k, false); var all = Packages.Starter().Concat(Campaign.All.SelectMany(s => s.Given)).Prepend(usual).OfType<Package>().DistinctBy(p => p.Name).ToList(); return Of(k, new Tuning()).Packs.Prepend(usual?.Name ?? "").Distinct().Select(n => all.Find(p => p.Name == n)).OfType<Package>().ToList();
    }

    /// <summary>Which of the player's own packages belong on a unit's page: copies of those that stand there, and otherwise whatever fits this kind best.</summary>
    public static List<Package> Yours(UnitKind k, IEnumerable<Package> mine)
    {
        static bool Copy(Package p, List<Package> of) => of.Any(q => p.Name == q.Name || p.Name.StartsWith(q.Name + " ")); var pages = Strengths.Kinds.ToDictionary(x => x, x => Packs(x));
        return mine.Where(p => p.Attack.Count > 0 && (pages.Values.Any(l => Copy(p, l)) ? Copy(p, pages[k]) : AllRound.For(p) == k)).ToList();
    }
}
