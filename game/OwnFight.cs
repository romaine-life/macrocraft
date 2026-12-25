using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A matchup from the lab, fought by the player. The squads start with the packages they had there, and the same packages are on the keys. It leaves no mark on the campaign.</summary>
public partial class OwnFight : BattleScreen
{
    /// <summary>The lab fight this one came from, to go back to, and where that lab leads.</summary>
    static LabFight? _from; static Action? _home;
    public OwnFight(Scenario s) : base(s) { }

    /// <summary>Starts the fight that is open in the lab, with the packages as they are now.</summary>
    public static void Begin(LabFight f, Action? home = null)
    {
        Profile.Forget(Matchup.Id); _from = f; _home = home; var o = f.Scenario; var s = new Scenario { Id = Matchup.Id, Title = o.Id == RivalScreen.Place ? $"{o.Title}, as practice" : o.Title, Table = o.Table, Brief = "Your squads start with the packages they had in the lab. The same packages are on your keys.", Width = o.Width, Height = o.Height, Walls = o.Walls, CanEdit = true, TimeLimit = 240, Varied = o.Varied, Squads = o.Squads.Select((q, i) => q with { Package = f.Packages[i] }).ToList() };
        Profile.Seat(s, s.Squads.Where(q => q.Team == 0).Select(q => q.Package).OfType<Package>()); Main.I.Fight(s);
    }
    public LabScreen Lab() => new(_from ?? Matchup.FromJson(Profile.I.Matchup).Build()) { Home = _home };
    /// <summary>Where that lab leads, for one opened from here.</summary>
    public static Action? Beyond => _home;
    protected override void End() { base.End(); Profile.I.Won.Remove(Sc.Id); Profile.I.LostTo.Remove(Sc.Id); Profile.I.Best.Remove(Sc.Id); Profile.Save(); }
}
