using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// With a single squad there is only one thing to look at, so the view goes along with it by itself until the player moves it. From then on it is theirs, as in StarCraft, and the number of the squad hands it back.
// A squad on Kite walks out of any picture that stands still, and whoever leaves the walking to a package does not think of the camera.
public partial class BattleScreen
{
    /// <summary>The player has moved the view, and has not asked for the squad since.</summary>
    bool _ownView; V2? _along;
    /// <summary>One squad for the whole fight, and no base that wants looking after.</summary>
    bool OneSquad => _one ??= !Sc.Economy && Sc.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).Select(q => q.Group).Distinct().Count() == 1; bool? _one;
    /// <summary>What the panels leave free of the picture in a fight: under the lines at the top, over the squads, and beside the rules if those are open.</summary>
    Rect2 FreeRoom { get { var v = GetViewport().GetVisibleRect().Size; float top = TopLines; return new(40, top, v.X - 80, v.Y - Grid.Shelf - Grid.TabTall - 10 - top); } }
    /// <summary>How far down the balance of strength and the lines under it reach.</summary>
    float TopLines => 60 + (World.GoalText() != "" ? 42 : 0) + (Waves is { Any: false } ? 0 : 23) /* asked before the first wave is counted, there may be one */;

    /// <summary>Whether somebody of ours has an enemy within reach, or nearly.</summary>
    bool InIt(in UnitFrame u)
    {
        if (u.Team != 0 || !u.Kind.IsSoldier()) return false; float far = MathF.Max(1.5f, World.T[u.Kind].Range) + 3; for (int i = 0; i < Now.Units.Length; i++) if (Now.Units[i].Team == 1 && (Now.Seen[i] || View.ShowsAll) && V2.DistanceSquared(Now.Units[i].Pos, u.Pos) < far * far) return true; return false;
    }
    /// <summary>Those of ours who are fighting, or everybody while nobody is.</summary>
    List<V2> Fighting() { var all = new List<V2>(); foreach (var u in Now.Units) if (InIt(u)) all.Add(u.Pos); if (all.Count == 0) foreach (var u in Now.Units) if (u.Team == 0 && u.Kind.IsSoldier()) all.Add(u.Pos); return all; }

    /// <summary>
    /// Keeps the thick of the fight in the middle part of the picture. While it is there the view stands still, so that a click lands where it was aimed, and beyond that it follows gently.
    /// A squad that is split leaves one half behind: it stays with the half it is with, until the other one has twice as many.
    /// </summary>
    void GoAlong(float dt)
    {
        if (_ownView || !Running || Over || Replaying || !OneSquad || _glide != null || _clash != null) return;
        // The ground never slips away under a hand that is aiming.
        if (_dragFrom != null || Aim != Cursor.None) return; const float near = 6; var us = Fighting(); if (us.Count == 0) return; int Round(V2 p) => us.Count(u => V2.DistanceSquared(u, p) < near * near);
        var crowds = SquadWatch.Thick(us); var to = crowds[0]; if (_along is { } was && crowds.MinBy(c => V2.DistanceSquared(c, was)) is var same && V2.Distance(same, was) < 9 && Round(same) * 2 >= Round(to)) to = same;
        _along = to = _along is { } from && V2.Distance(from, to) < 9 ? V2.Lerp(from, to, 1 - MathF.Exp(-dt * 4)) : to; var room = FreeRoom; var calm = Calm(room); var q = View.Screen(to);
        var off = new Vector2(Out(q.X, q.X, calm.Position.X, calm.End.X), Out(q.Y, q.Y, calm.Position.Y, calm.End.Y)); if (off != Vector2.Zero) View.Focus += off / View.PixelsPerUnit * new Vector2(1, 1.2f) * (1 - MathF.Exp(-dt * (room.HasPoint(q) ? 2 : 4)));
    }

    // A gate too long for one spot: whoever looks after it wants to see who comes at either end, clear of the panels. Nobody walks along the very post, so its last steps may lie under them.
    (float Top, float End) Ends(Gate g) => (View.Screen(new V2(g.X + g.W, g.Y + 2.5f), 1.2f).Y, View.Screen(new V2(g.X + g.W, g.Y + g.H - 2.5f)).Y);
    void LookAlong(Gate g, float x)
    {
        LookAt(new(x, g.Middle.Y)); for (int i = 0; i < 3; i++) { View.PlaceCamera(0); var (top, end) = Ends(g); View.Focus += new Vector2(0, ((top + end) / 2 - FreeRoom.GetCenter().Y) / View.PixelsPerUnit * 1.2f); }
    }
    /// <summary>How far away the view has to be to show all of it, as long as nobody gets too small for that.</summary>
    float FarEnough(Gate g)
    {
        const float usual = 31; if (g.W > g.H) return usual; for (float far = usual; far <= 35; far += .5f) { View.Zoom = View.ZoomTo = far; LookAlong(g, g.Middle.X + 10); if (Ends(g) is var (top, end) && end - top < FreeRoom.Size.Y - 8) return far; } return usual;
    }

    /// <summary>The part of the free picture where nobody would think of moving the view.</summary>
    static Rect2 Calm(Rect2 room) => new(room.Position + room.Size * new Vector2(.27f, .3f), room.Size * new Vector2(.38f, .34f));

    /// <summary>This squad, and nobody else, is selected.</summary>
    public bool Picked(int g) => Groups[g].Count > 0 && Sel.SetEquals(Groups[g]);
    V2? ThickOf(IReadOnlySet<int> ids) => Now.Units.Where(u => ids.Contains(u.Id)).Select(u => u.Pos).ToList() is { Count: > 0 } us ? SquadWatch.Thick(us)[0] : null;
    bool InTheMiddle(IReadOnlySet<int> ids) => ThickOf(ids) is { } p && Calm(FreeRoom).HasPoint(View.Screen(p));
    /// <summary>The player has gone to a squad out of sight by its number often enough, so the pointer at the edge need not say how any more.</summary>
    public bool KnowsTheWay => Profile.I.KeysKnown.Contains(Way); const string Way = "look at a squad"; static int _went;
    void WentTo(IReadOnlySet<int> ids) { if (ThickOf(ids) is { } p && !OnScreen(p) && ++_went == 3) Profile.I.KeysKnown.Add(Way); }

    /// <summary>For scripted games: how long our side was fighting with nobody who fights in the free part of the picture, and when that began for the first time.</summary>
    int _lostSight, _unseenAt = -1; string OutOfSight => $" out of sight={_lostSight * World.Dt:0.0}{(_unseenAt < 0 ? "" : $" from {Hud.Clock(_unseenAt * World.Dt)}")}";
    void CountUnseen()
    {
        if (Main.Auto == null || _covered) return; bool any = false; foreach (var u in Now.Units) if (InIt(u)) { any = true; if (OnScreen(u.Pos)) return; } if (any) { _lostSight++; if (_unseenAt < 0) _unseenAt = World.Tick; }
    }
}
