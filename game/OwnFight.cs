using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A matchup from the lab, fought by the player. The squads start with the packages they had there, and the same packages are on the keys. It leaves no mark on the campaign.</summary>
public partial class OwnFight : BattleScreen
{
    /// <summary>The lab fight this one came from, to go back to.</summary>
    static LabFight? _from;
    public OwnFight(Scenario s) : base(s) { }

    /// <summary>Starts the fight that is open in the lab, with the packages as they are now.</summary>
    public static void Begin(LabFight f)
    {
        _from = f; var o = f.Scenario; var s = new Scenario { Id = o.Id, Title = o.Title, Brief = "Your squads start with the packages they had in the lab. The same packages are on your keys.", Width = o.Width, Height = o.Height, Walls = o.Walls, CanEdit = true, TimeLimit = 240, Squads = o.Squads.Select((q, i) => q with { Package = f.Packages[i] }).ToList() };
        var ours = s.Squads.Where(q => q.Team == 0 && q.Package != null).Select(q => q.Package!).DistinctBy(p => p.Name).ToList(); for (int i = 0; i < 4; i++) Profile.SetSlot(s, i, ours.ElementAtOrDefault(i)); Main.I.Fight(s);
    }
    public LabScreen Lab() => _from != null ? new(_from) : new(Matchup.FromJson(Profile.I.Matchup).Build());
    protected override void End() { base.End(); Profile.I.Won.Remove(Sc.Id); Profile.I.LostTo.Remove(Sc.Id); Profile.I.Best.Remove(Sc.Id); Profile.Save(); }
}
