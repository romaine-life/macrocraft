using System.Numerics; using Macrocraft.Sim; using Xunit;

public class EdgePushTests
{
    static readonly Vector2 Screen = new(1600, 900), Middle = new(800, 450);
    static EdgePush At(float x, float y) { var e = new EdgePush(); e.Moved(new(x, y)); return e; }

    [Fact] public void ANewFightStaysPutUntilTheMouseMoves()
    {
        // Nobody has said where the mouse is, or it still lies where the last fight left it: in a corner, at an edge or anywhere else.
        var e = new EdgePush(); Assert.Equal(default, e.Way(Screen, 0)); foreach (var at in new[] { new Vector2(0, 0), new(1599, 300), new(800, 899), Middle }) { e.Found(at); Assert.Equal(at, e.At); Assert.Equal(default, e.Way(Screen, 1)); }
        e.Moved(new(1598, 320)); Assert.Equal(new(1, 0), e.Way(Screen, 2));
    }
    [Fact] public void EveryEdgeAndCornerPushesItsOwnWay()
    {
        foreach (var (x, y, way) in new[] { (0f, 450f, new Vector2(-1, 0)), (1600, 450, new(1, 0)), (800, 2, new(0, -1)), (800, 897, new(0, 1)), (1, 1, new(-1, -1)), (1599, 899, new(1, 1)), (800, 450, default), (6, 450, default) }) Assert.Equal(way, At(x, y).Way(Screen, 0));
        Assert.Equal(default, At(-300, 450).Way(Screen, 0)); Assert.Equal(default, At(800, 1400).Way(Screen, 0)); // on another screen
    }
    [Fact] public void AfterAPanelItGoesByWhereTheMouseIsNow()
    {
        var e = At(0, 450); Assert.NotEqual(default, e.Way(Screen, 0)); e.Found(Middle); Assert.Equal(default, e.Way(Screen, 0)); // a button in the middle of the screen closed the panel
        e = At(800, 450); e.Found(new(1599, 450)); Assert.Equal(new(1, 0), e.Way(Screen, 0));
    }
    [Fact] public void LeavingTheWindowPushesForAMoment()
    {
        var e = At(30, 450); e.Left(Screen, 10); Assert.Equal(new(-1, 0), e.Way(Screen, 10.5)); Assert.Equal(default, e.Way(Screen, 10.0 + EdgePush.Linger)); e.Moved(new(30, 450)); Assert.Equal(default, e.Way(Screen, 10.6));
        e = At(800, 450); e.Left(Screen, 10); Assert.Equal(default, e.Way(Screen, 10.1)); // out of the middle: another window came up
        e = At(1500, 450); e.Left(Screen, 10); e.Found(Middle); Assert.Equal(default, e.Way(Screen, 10.1));
    }
}
