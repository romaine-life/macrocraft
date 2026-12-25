using Godot; using System.Diagnostics; using System.Runtime.InteropServices;
namespace Macrocraft.Game;

/// <summary>For scripted games: times every frame for a while and prints how long they took, before and after the fight ended, to catch hitches when work starts on the side.</summary>
public partial class FrameTimes(double seconds) : Node
{
    struct Clock { public long Seconds, Nanos; } [DllImport("libc")] static extern int clock_gettime(int which, out Clock at);
    /// <summary>Milliseconds the processor has spent on this thread so far, which draws and runs the game. On a PC that is busy with other things this says what a frame really costs. Only in scripted games and on Linux; elsewhere 0.</summary>
    public static double Work => Main.Auto != null && OperatingSystem.IsLinux() && clock_gettime(3, out var t) == 0 ? t.Seconds * 1000 + t.Nanos / 1e6 : 0;
    readonly double _worked = Work;
    readonly List<(double Ms, bool Over)> _all = new(); long _last = Stopwatch.GetTimestamp(); readonly long _from = Stopwatch.GetTimestamp(); readonly TimeSpan _paused = GC.GetTotalPauseDuration(); readonly int _gcs = GC.CollectionCount(0);
    public override void _Process(double dt)
    {
        long now = Stopwatch.GetTimestamp(); _all.Add((Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds, AutoPlay.Battle is { } b && IsInstanceValid(b) && b.Over)); _last = now; if (Stopwatch.GetElapsedTime(_from, now).TotalSeconds < seconds) return;
        string Say(bool over) { var x = _all.Skip(1).Where(f => f.Over == over).Select(f => f.Ms).Order().ToList(); return x.Count == 0 ? "" : $" {(over ? "after" : "before")} the end: {x.Count} frames, {x.Average():0.0} ms on average, 1 in 100 over {x[(int)(x.Count * .99)]:0.0}, slowest {x[^1]:0.0}."; }
        GD.Print($"auto: frames:{Say(false)}{Say(true)} Garbage collected {GC.CollectionCount(0) - _gcs} times, {(GC.GetTotalPauseDuration() - _paused).TotalMilliseconds:0} ms in all. The processor worked {(Work - _worked) / _all.Count:0.0} ms on each."); QueueFree();
    }
}
