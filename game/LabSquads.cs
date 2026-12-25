using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// The buttons of the squads in the lab, and which of them stand for more than one of the scenario's squads.
public partial class LabScreen
{
    int[][] _bundles = []; int _editsOf = -1; int[] _edits = [], _nears = [];
    /// <summary>Finds out who belongs together, once and for all, and gives them one and the same package object, so that a change reaches them all.</summary>
    void Bundle()
    {
        _bundles = _fight.Bundles(Sc.Id is Matchup.Id or FightMaker.Id); foreach (var b in _bundles) foreach (int i in b) if (At(i).Kind == At(b[0]).Kind) _fight.Packages[i] = _fight.Packages[b[0]];
    }
    /// <summary>Everybody who shares the button of this place. The first speaks for them.</summary>
    int[] Together(int place) => Array.Find(_bundles, b => b.Contains(place)) ?? [place];
    int Lead(int place) => Together(place)[0];
    /// <summary>Those of them who run the same package. Canvas beside a real gun does not.</summary>
    int[] Mates(int place) => Together(place) is var all && At(all[0]) is var first ? all.Where(i => At(i).Kind == first.Kind && ReferenceEquals(_fight.Packages[i], _fight.Packages[all[0]])).ToArray() : [];
    static string Called(Squad s) => Called(s.Count, s.Kind); static string Called(int n, UnitKind k) => $"{n} {Kinds(n, k)}"; static string Kinds(int n, UnitKind k) => n == 1 ? k.ToString().ToLowerInvariant() : RuleText.TypeNames(k);
    /// <summary>Whom a package goes to when it is given to this place: "10 brawlers", "3 real guns".</summary>
    string Everybody(int place)
    {
        if (_fight.Seats[place].Trained || !At(place).Kind.IsSoldier()) return CalledAt(place); var mates = Mates(place); int n = mates.Sum(i => At(i).Count); return mates.Length < Together(place).Length ? $"{n} real {(n == 1 ? "gun" : "guns")}" : Called(n, At(place).Kind);
    }
    /// <summary>"5 brawlers, 5 more at 0:08", "7 more brawlers at 2:19", "10 guns, 3 of them real".</summary>
    string Who(int place)
    {
        var all = Together(place).Select(At).ToList(); var s = all[0]; string words = ""; static string When(float t) => $"{(int)t / 60}:{(int)t % 60:00}"; int real = all.Where(q => q.Kind == s.Kind).Sum(q => q.Count), sum = all.Sum(q => q.Count);
        if (real < sum) return $"{sum} {(s.At > 0 ? $"more guns at {When(s.At)}" : "guns")}, {real} of them real";
        foreach (var g in all.GroupBy(q => q.At).OrderBy(g => g.Key)) { int n = g.Sum(q => q.Count); words += words != "" ? $", {n} more at {When(g.Key)}" : g.Key > 0 ? $"{n} more {Kinds(n, s.Kind)} at {When(g.Key)}" : Called(n, s.Kind); } return words;
    }
    void Squads()
    {
        // Ours first, each squad followed by whatever it was switched to later.
        _squads.Clear(); var trained = _fight.Trained.Select(x => x.Place).ToHashSet(); int groups = Enumerable.Range(0, Sc.Squads.Count).Where(i => Sc.Squads[i] is { Team: 0 } s && s.Kind.IsSoldier()).Select(Lead).Distinct().Count(), halls = Sc.Squads.Count(s => s.Team == 0 && s.Kind == UnitKind.Barracks), hallNo = 0;
        foreach (int k in Enumerable.Range(0, _fight.Packages.Length).Where(i => Lead(i) == i).OrderBy(i => (At(i).Team, _fight.Seats[i].Squad, i)))
        {
            var s = At(k); var seat = _fight.Seats[k]; bool ours = s.Team == 0, on = k == _sel, known = ours || Known, fresh = seat.Trained, later = k >= Sc.Squads.Count && !fresh, hall = s.Kind == UnitKind.Barracks && ours && !fresh; if (_fight.Never(k) && later) continue; if (fresh ? !trained.Contains(k) : !s.Kind.IsSoldier() && !hall && !later || later && !_fight.FollowsPlayer) continue;
            string pkg = !known ? "unknown" : _fight.Never(k) ? "no package" : _fight.Packages[k]?.Name ?? "no package", num = ours && groups > 1 && s.Group > 0 && !hall ? $"{s.Group}.  " : "", who = fresh ? char.ToUpperInvariant(CalledAt(k)[0]) + CalledAt(k)[1..] : later ? $"{(s.Kind.IsSoldier() ? num : "New units ")}from {(int)seat.From / 60}:{(int)seat.From % 60:00}" : num + (hall ? halls > 1 ? $"New units {++hallNo}" : "New units" : Who(k));
            var b = Ui.Btn($"{who}: {pkg}", () => { if (known) Pick(k); else Unknown(); }, 17, ours ? later ? "The package this squad was switched to" : "Show this squad's package" : "Read this enemy's package"); if (known && !_fight.Never(k) && _fight.Packages[k] != null) b.Icon = PackageFlag.Icon(_fight.Packages[k], 22, null, ours ? FlagLook.Ours : FlagLook.Theirs);
            var c = ours ? Ui.Mine : Ui.Theirs; b.AddThemeStyleboxOverride("normal", Ui.Box(on ? c.Darkened(.35f) : c.Darkened(.75f), 7, 5, on ? Colors.White : c with { A = .6f })); _squads.AddChild(b);
        }
        _squads.AddChild(Ui.Btn("Change package", ChoosePackage, 17)); if (_fight.Packages[_sel] != null && At(_sel).Team == 0) _squads.AddChild(Ui.Btn("Against everyone", () => { if (_fight.Packages[_sel] is { } p) AllRoundCard.Open(this, p, KindAt(_sel)); }, 17, "Shows which enemies this package is good and bad against")); if (_drill == null && _fight.Packages[_sel] != null && At(_sel).Team == 0 && EveryFightCard.Any) _squads.AddChild(Ui.Btn("Every fight", () => { EveryFightCard.On = true; PackagesScreen.Toggle(); }, 17, "Shows how many of your fights this package wins with nobody steering"));
        int same = _fight.Packages[_sel] == null ? 0 : Enumerable.Range(0, _fight.Packages.Length).Where(i => ReferenceEquals(_fight.Packages[i], _fight.Packages[_sel])).Select(Lead).Distinct().Count(); _shared.Visible = same > 1 && _drill == null; _shared.Text = $"{same} squads use this package, so a change reaches all of them. Make a copy to change only this squad.";
    }
}
