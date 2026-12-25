using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// What the player had on screen, noted while they play or watch, so that a win can show them what they did not see. See sim/WhileAway.cs.
public partial class BattleScreen
{
    readonly Looks _looks = new(); int _reached;

    /// <summary>Notes which ground is on screen now, three times a second and whenever the camera jumps. The strip along the bottom does not count, because the map and the orders cover it.</summary>
    void NoteLooks()
    {
        if (_covered || !Started || Over && !Replaying) return; int at = Replaying ? ReplayAt : World.Tick;
        if (!Replaying) { if (at < _reached) _looks.Forget(at); _reached = at; } // The clock went back, so somebody took over from a replay.
        var mid = new V2(View.Focus.X, View.Focus.Y); if (!_looks.Due(at, mid)) return; var z = GetViewport().GetVisibleRect().Size; float low = z.Y - Grid.Edge - Grid.Tall;
        _looks.See(at, mid, View.Ground(Vector2.Zero), View.Ground(new(z.X, 0)), View.Ground(new(z.X, low)), View.Ground(new(0, low)));
    }

    /// <summary>A fight that was won with more than one squad, so there may be something the player missed.</summary>
    public bool MayHaveMissed => World.Winner == 0 && !Sc.FullBase && Groups.Keys.Count(g => Groups.Ever(g).Any(id => World.GetAny(id)?.Kind.IsSoldier() == true)) > 1 && Story is { } s && s.Squads.Any(q => q.Dealt > 0);
    public Task<Away?> FindAway(CancellationToken stop) => new WhileAway(Sc, World.T, World.Log, Rec, EndTick, Groups.Keys.Select(g => (g, (IEnumerable<int>)Groups.Ever(g))).ToList(), _looks).Start(stop);
    /// <summary>The replay from that moment, with the camera on that squad.</summary>
    public void WatchAway(Away a) { StartReplay(a.From); Follow = a.Eye; Sel.UnionWith(Now.Units.Where(u => a.Members.Contains(u.Id)).Select(u => u.Id)); LookAtAction(true); }
}
