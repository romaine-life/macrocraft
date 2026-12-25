using Godot; using Macrocraft.Sim; using System.Runtime.CompilerServices;
namespace Macrocraft.Game;

/// <summary>
/// The picture between rounds: a rival practising. Red runs their packages and blue is the player the way they think the player fights,
/// so every showing is one of the practice rounds they counted before they settled on a change.
/// </summary>
public partial class RivalStage : MenuStage
{
    readonly ConditionalWeakTable<World, RivalLeader[]> _leaders = new(); Dictionary<UnitKind, Package> _you = new(), _them = new(); bool _waits; float _tough = 1; (string, string) _words;

    public void Practise(RivalMatch m, RivalThought t)
    {
        _you = new(t.Copy); _them = new(m.Theirs); _waits = t.Waits; _tough = t.Tough; string who = m.Person.Name;
        _words = m.Played == 0 ? ($"Nobody is steering. {who} is warming up.", "Blue has the packages everybody starts with. They haven't seen you fight yet.") : ($"Nobody is steering. {who} is practising {(t.Changes.Count > 0 ? "what they just changed" : "against you")}.", "Blue is you, the way they think you fight."); Show(m.Scenario());
    }

    protected override World Make(Scenario s, int run, Tuning t)
    {
        var w = s.Build(t, (ulong)(RivalMind.CheckedFrom + run) + 1, LabFight.Shift, q => (q.Team == 0 ? _you : _them).GetValueOrDefault(q.Kind)); if (_tough != 1) foreach (var u in w.Units) if (u.Team == 0) u.Hp *= _tough; _leaders.Add(w, [new(0, s, _waits), new(1, s)]); return w;
    }
    protected override void Lead(World w, Scenario s, bool due) { if (_leaders.TryGetValue(w, out var both)) foreach (var l in both) l.Act(w); }
    protected override (string, string) Words(Scenario s) => _words;
}
