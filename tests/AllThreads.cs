using System.Runtime.CompilerServices; using Macrocraft.Sim;
/// <summary>The game keeps threads free for drawing and does its thinking on the quiet. Tests have nothing to draw, so everything that can work side by side uses all the threads this run may have.</summary>
static class AllThreads
{
    // The rivals think side by side, nine matches at a time, so each of them gets by on half.
    [ModuleInitializer] internal static void Use() { Batch.Threads = Environment.ProcessorCount; SideWork.Threads = Math.Max(1, Environment.ProcessorCount / 2); SideWork.Polite = false; }
}
