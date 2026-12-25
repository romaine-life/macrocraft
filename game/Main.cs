using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public partial class Main : Node
{
    public static Main I = null!; public static AutoPlay? Auto; Node? _screen;

    public override void _Ready()
    {
        I = this; var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--play");
        if (at >= 0 && at + 1 < args.Length) Profile.Path = $"user://auto-{OS.GetProcessId()}.json";
        Profile.Load(); if (at >= 0 && !args.Contains("--fresh")) foreach (var s in Campaign.All.Where(s => s.HandsFirst)) Profile.I.LostTo.Add(s.Id); Sfx.Init(this); GetWindow().MinSize = new(1100, 640);
        if (at >= 0 && at + 1 < args.Length) AddChild(Auto = new AutoPlay(args[at + 1]));
        ShowMenu();
    }
    public void Show(Node n) { if (_screen != null) { RemoveChild(_screen); _screen.QueueFree(); } GetTree().Paused = false; AddChild(_screen = n); }
    public void ShowMenu() => Show(new MenuScreen());
    public void Fight(Scenario s) => Show(new BattleScreen(s));
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest) Profile.Save(); }
}
