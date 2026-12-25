using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// Where the mouse is, and which way it pushes the view from the edge of the screen. A fight is told when the mouse moves, but not where it
/// was before the fight began or where it went under a panel. So that is asked for, or the view slides off to a corner nobody pointed at.
/// </summary>
public sealed class EdgePush
{
    /// <summary>This many pixels from the edge is touching it. A mouse that leaves a window from as far away as Reach did so over that edge, which then counts as touched for a moment longer.</summary>
    public const float Touch = 4, Reach = 240, Linger = 1.2f;
    public Vector2 At { get; private set; } bool _moved; double _until;

    /// <summary>It turned out to be here. Where the last fight left it is no wish to look there, so before it moves in this one it pushes nothing.</summary>
    public void Found(Vector2 at) { At = at; _until = 0; }
    public void Moved(Vector2 at) { Found(at); _moved = true; }
    /// <summary>It left the window. A quick move jumps over the last few pixels, so it goes by the nearest edge.</summary>
    public void Left(Vector2 screen, double now)
    {
        float l = At.X, r = screen.X - l, t = At.Y, b = screen.Y - t, n = Math.Min(Math.Min(l, r), Math.Min(t, b)); if (n > Reach) return;
        At = n == l ? new(0, t) : n == r ? new(screen.X, t) : n == t ? new(l, 0) : new(l, screen.Y); _until = now + Linger; _moved = true;
    }

    /// <summary>Which way the view should go: minus one, zero or one along each side.</summary>
    public Vector2 Way(Vector2 screen, double now)
    {
        if (!_moved || _until > 0 && now >= _until || At.X < -Touch || At.Y < -Touch || At.X > screen.X + Touch || At.Y > screen.Y + Touch) return default;
        return new((At.X >= screen.X - Touch ? 1 : 0) - (At.X <= Touch ? 1 : 0), (At.Y >= screen.Y - Touch ? 1 : 0) - (At.Y <= Touch ? 1 : 0));
    }
}
