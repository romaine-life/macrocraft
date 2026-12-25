using System.Runtime.ExceptionServices; using System.Runtime.InteropServices;
namespace Macrocraft.Sim;

/// <summary>Runs many small jobs beside the game without getting in its way: on at most half the PC's threads, all below normal priority.</summary>
public static class SideWork
{
    public static int Threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
    /// <summary>Whether it steps back for everything else on the PC. Tests switch this off: they have no game beside them, and on a busy PC they would hardly get anywhere.</summary>
    public static bool Polite = true;

    /// <summary>Does every job from 0 to count and waits for them. Once told to stop it starts no more, and throws when the last one is out.</summary>
    public static void For(int count, Action<int> work, CancellationToken stop = default)
    {
        int next = -1; Exception? wrong = null; var all = new Thread[Math.Min(Threads, count)];
        for (int n = 0; n < all.Length; n++) (all[n] = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "side work" }).Start();
        foreach (var t in all) t.Join();
        stop.ThrowIfCancellationRequested(); if (wrong != null) ExceptionDispatchInfo.Throw(wrong);
        void Work()
        {
            Lower(); try { int i; while (wrong == null && !stop.IsCancellationRequested && (i = Interlocked.Increment(ref next)) < count) work(i); } catch (Exception e) { Interlocked.CompareExchange(ref wrong, e, null); }
        }
    }

    // .NET does not pass thread priorities on to Linux, where a thread can only lower its own.
    static void Lower() { if (Polite && OperatingSystem.IsLinux()) try { Nice(10); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { } }
    [DllImport("libc", EntryPoint = "nice")] static extern int Nice(int more);
}
