using Godot; using System.Diagnostics; using System.Runtime.InteropServices;
namespace Macrocraft.Game;

/// <summary>For scripted games: times every frame for a while and prints how long they took, before and after the fight ended, to catch hitches when work starts on the side.</summary>
public partial class FrameTimes(double seconds) : Node
{
    struct Clock { public long Seconds, Nanos; } [DllImport("libc")] static extern int clock_gettime(int which, out Clock at);
    /// <summary>Milliseconds the processor has spent on this thread so far, which draws and runs the game. On a PC that is busy with other things this says what a frame really costs. Only in scripted games and on Linux; elsewhere 0.</summary>
    public static double Work => Main.Auto != null && OperatingSystem.IsLinux() && clock_gettime(3, out var t) == 0 ? t.Seconds * 1000 + t.Nanos / 1e6 : 0;
    readonly double _worked = Work;
    readonly List<(double Ms, bool Over)> _all = new(); long _last = Stopwatch.GetTimestamp(); readonly long _from = Stopwatch.GetTimestamp(); readonly TimeSpan _paused = GC.GetTotalPauseDuration(); readonly int _gcs = GC.CollectionCount(0); int _swept = GC.CollectionCount(0); readonly List<string> _each = new();
    public override void _Process(double dt)
    {
        // How long everything stood still for each cleaning of the memory, and how much had to be carried over.
        if (GC.CollectionCount(0) is var swept && swept != _swept) { _swept = swept; var g = GC.GetGCMemoryInfo(GCKind.Any); if (_each.Count < 12) _each.Add($"{g.PauseDurations[0].TotalMilliseconds:0.0} ms (depth {g.Generation}, {g.PromotedBytes / 1e6:0} MB kept, {g.GenerationInfo[0].SizeBeforeBytes / 1e6:0} MB swept)"); }
        long now = Stopwatch.GetTimestamp(); _all.Add((Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds, AutoPlay.Battle is { } b && IsInstanceValid(b) && b.Over)); _last = now; if (Stopwatch.GetElapsedTime(_from, now).TotalSeconds < seconds) return;
        string Say(bool over) { var x = _all.Skip(1).Where(f => f.Over == over).Select(f => f.Ms).Order().ToList(); return x.Count == 0 ? "" : $" {(over ? "after" : "before")} the end: {x.Count} frames, {x.Average():0.0} ms on average, 1 in 100 over {x[(int)(x.Count * .99)]:0.0}, slowest {x[^1]:0.0}."; }
        // And how long the next one would take, whenever it comes: cleaning up what is new costs as much as has to be carried over.
        var before = GC.GetTotalPauseDuration(); double work = Work; GC.Collect(0, GCCollectionMode.Forced, true); double next = (GC.GetTotalPauseDuration() - before).TotalMilliseconds; work = Work - work;
        GD.Print($"auto: frames:{Say(false)}{Say(true)} Garbage collected {GC.CollectionCount(0) - _gcs} times, {(GC.GetTotalPauseDuration() - _paused).TotalMilliseconds:0} ms in all{(_each.Count == 0 ? "" : ": " + string.Join(", ", _each))}. Cleaning up now took {next:0.0} ms ({work:0.0} of work), with {GC.GetGCMemoryInfo(GCKind.Ephemeral).PromotedBytes / 1e6:0.0} MB carried over. The processor worked {(Work - _worked) / _all.Count:0.0} ms on each."); QueueFree();
    }
}
