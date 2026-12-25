using System.Runtime.CompilerServices; using Macrocraft.Sim;
/// <summary>The game keeps threads free for drawing and does its thinking on the quiet. Tests have nothing to draw, so everything that can work side by side uses all the threads this run may have.</summary>
static class AllThreads
{
    [ModuleInitializer] internal static void Use() { Batch.Threads = SideWork.Threads = Math.Max(1, Environment.ProcessorCount); SideWork.Polite = false; }
}
