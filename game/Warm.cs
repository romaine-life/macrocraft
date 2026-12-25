using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Plays a few campaign fights to themselves on the side while the menu is up, so the code a fight needs is already compiled
/// when the player starts one. Without it the first seconds of the first fight stutter.
/// </summary>
public static class Warm
{
    public static void Up()
    {
        bool quit = false; System.Threading.Thread? work = null; var t = Profile.Tuning.Clone();
        // The game may be closed at any moment. Nothing of ours may still be running while the engine is taken apart.
        ((SceneTree)Engine.GetMainLoop()).Root.TreeExiting += () => { System.Threading.Volatile.Write(ref quit, true); work?.Join(1000); };
        work = new System.Threading.Thread(() =>
        {
            try
            {
                foreach (var s in Campaign.All)
                {
                    var w = s.Build(t, 1); w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(s.Width / 2, s.Height / 2)));
                    for (int i = 0; i < 300 && w.Winner < 0; i++) { if (System.Threading.Volatile.Read(ref quit)) return; w.Step(); Frame.Of(w); }
                }
            }
            catch (Exception e) { GD.PushError($"Warming up: {e}"); }
        }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest, Name = "warm-up" }; work.Start();
    }
}
