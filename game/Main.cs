using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public partial class Main : Node
{
    public static Main I = null!; public static AutoPlay? Auto; Node? _screen, _held; public Node? Current => _screen;
    /// <summary>What lies over every page: the keyboard's marks, tips, and the fade from one page to the next. Kept apart from the panels a player opens.</summary>
    public readonly Node Shared = new() { ProcessMode = ProcessModeEnum.Always };

    public override void _Ready()
    {
        I = this; GetTree().AutoAcceptQuit = false; var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--play");
        if (at >= 0 && at + 1 < args.Length) Profile.Path = $"user://auto-{(Array.IndexOf(args, "--save") is var keep and >= 0 ? args[keep + 1] : OS.GetProcessId())}.json";
        AddChild(Shared.With(new KeyWalk(), new PageTips())); Profile.Load(); if (at >= 0 && !args.Contains("--fresh")) foreach (var s in Campaign.All.Where(s => s.HandsFirst)) Profile.I.LostTo.Add(s.Id); Sfx.Init(this); Warm.Up(); GetWindow().MinSize = new(1100, 640);
        if (at >= 0 && at + 1 < args.Length) AddChild(Auto = new AutoPlay(args[at + 1]));
        Options.Start(this); ChildEnteredTree += _ => Profile.WentTo(_screen); // Whoever gets to a page has opened its door on the main menu.
        ShowMenu(); UnitPicture.Ahead(); Callable.From(SaveCards.AtStart).CallDeferred();
    }
    public void Show(Node n) { var t = AutoPlay.Clock; (_screen as BattleScreen)?.PassOn(); if (_held != null && n is not BattleScreen { Again: true }) PageTurn.Keep(); if (_held != null) { RemoveChild(_held); _held.QueueFree(); } GetTree().Paused = false; _screen = n; AddChild(_held = n is Control page ? new Page(page) : n); AutoPlay.Cost($"{n.GetType().Name} built in", t); }
    public void ShowMenu() => Show(new MenuScreen());
    /// <summary>Back to wherever this fight was chosen.</summary>
    public void Leave() => Show(_screen is ByHand h ? h.Drill() : _screen is OwnFight o ? o.Lab() : _screen is GuideFight ? GuideFight.Back() : _screen is MakerBattle ? new MakerScreen() : _screen is EndlessBattle ? new EndlessScreen() : _screen is ShortWarBattle ? new ShortWarScreen() : ChallengesScreen.After((_screen as BattleScreen)?.Sc) is { } list ? list : new MenuScreen());
    /// <param name="again">Another go at the fight just played: no briefing, the clock runs at once.</param>
    public void Fight(Scenario s, bool again = false) => Show(s.Id == "endless" ? EndlessScreen.Battle(again) : s.Id == "shortwar" ? ShortWarScreen.Battle(again) : s.Id == "rival" ? RivalScreen.Battle(s) : s.Id == Matchup.Id ? new OwnFight(s) { Again = again } : GuideFight.Is(s) ? new GuideFight(s) { Again = again } : s.Id == FightMaker.Id ? new MakerBattle(s) { Again = true } : new BattleScreen(s) { Again = again });
    // The packages and the tuning panel open over any screen.
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top == null && e is InputEventKey { Pressed: true, Echo: false } k && !Wanted(k) && OpenPanel(k)) GetViewport().SetInputAsHandled();
    }
    /// <summary>In a fight the player's own keys come first: whoever puts an order on F1 wants the order, and the menu leads to the panels.</summary>
    bool Wanted(InputEventKey k) => _screen is BattleScreen b && Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, b.Replaying ? KeyWhen.Replay : b.Sc.Economy ? KeyWhen.Fight | KeyWhen.Base : KeyWhen.Fight).Id != null;
    /// <summary>The menu in a fight answers to these keys as well.</summary>
    public bool OpenPanel(InputEventKey k)
    {
        if (k.Keycode == Key.F1) OpenSheet(Sheet.Controls()); else if (k.Keycode == Key.F10) TuningPanel.Toggle(); else if (k.Keycode == Key.F4 && !k.AltPressed) PackagesScreen.Toggle(); else if (k.Keycode == Key.F9) GuideScreen.Toggle(); else return false; return true;
    }
    /// <summary>Shows a sheet, pausing whatever is underneath.</summary>
    public void OpenSheet(Sheet s) { s.Closed = Hold(); AddChild(s); }
    /// <summary>Stops everything behind a panel: no clock, no camera, no keys. Call what it returns when the panel closes.</summary>
    public Action Hold() { bool was = GetTree().Paused; GetTree().Paused = true; return () => GetTree().Paused = was; }
    /// <summary>A panel is open over the whole screen.</summary>
    public bool Covered => Modal.Top != null || GetChildren().Any(c => c is CanvasLayer && c != _screen && !c.IsQueuedForDeletion());
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest) Quit(); }
    bool _quitting;
    /// <summary>The one way out of the game. A portrait on its way back from the graphics card has to arrive first: handed over after our code is gone, it would crash the game.</summary>
    public async void Quit()
    {
        if (_quitting) return; _quitting = true; Profile.Save(); UnitPicture.Stop();
        for (int i = 0; i < 60 && UnitPicture.Coming; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetTree().Quit();
    }
}
