using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile { /// <summary>How the player wants the game to look, sound and behave on this PC.</summary>
    public Options Set { get; set; } = new(); }

/// <summary>How the game sits on the screen.</summary>
public enum Cover { Window, Borderless, Full }

public enum Letters { Small, Normal, Large }

/// <summary>What the settings page changes. A new one of these is the way back to normal for every row.</summary>
public sealed class Options
{
    /// <summary>Null until chosen, so a save from before this page keeps its full screen.</summary>
    public Cover? Cover { get; set; } public Detail Detail { get; set; } = Detail.High; /* Frames a second at most, 0 for as many as the PC can. */ public int Cap { get; set; } public bool Sync { get; set; } = true;
    /// <summary>Less shaking, dimmer flashes, and nothing that blinks.</summary>
    public bool Calm { get; set; }
    /// <summary>How large words, buttons and everything else made of them are. Null until the first start, which picks what the screen needs.</summary>
    public Letters? Letters { get; set; } public static float Factor(Letters? w) => w switch { Game.Letters.Small => .85f, Game.Letters.Large => 1.25f, _ => 1 };
    /// <summary>On a small screen, as many laptops have, words of the normal size are hard to read in a fight.</summary>
    public static Letters Fitting => Mine && DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen()).Y is > 0 and < 900 ? Game.Letters.Large : Game.Letters.Normal;
    /// <summary>A PC without a graphics card of its own starts with low quality. "Test this PC" can raise it.</summary>
    static bool Weak => Mine && RenderingServer.GetVideoAdapterType() is RenderingDevice.DeviceType.IntegratedGpu or RenderingDevice.DeviceType.Cpu;
    /// <summary>Which set of colours.</summary>
    public Eyes Eyes { get; set; }
    public float Loud { get; set; } = 1; /* Buttons, orders and warnings. Below zero until chosen: as loud as the battle was. */ public float Desk { get; set; } = -1;
    /// <summary>The horn that says which package a squad was given. At 0 there is only the thud of the key.</summary>
    public float Calls { get; set; } = .7f;
    /// <summary>How fast the view moves, as a share of normal.</summary>
    public float Scroll { get; set; } = 1; public bool PauseAway { get; set; } = true; /* Whoever you play against stands at the table before a round and after it. */ public bool Guest { get; set; } = true;
    /// <summary>A squad's number held down for an order only lends the squad: letting go brings the old selection back. Off, a number always picks for good, as in StarCraft.</summary>
    public bool Visits { get; set; } = true;
    /// <summary>The rules over the orders are folded away to their title.</summary>
    public bool RulesFolded { get; set; }
    /// <summary>Settings that only a newer version of the game knows. They are kept in the save.</summary>
    [System.Text.Json.Serialization.JsonExtensionData] public Dictionary<string, System.Text.Json.JsonElement>? Newer { get; set; }

    /// <summary>Scripted games leave the window and the frame rate to the script, unless it asks for them.</summary>
    public static bool InScripts;
    static bool Mine => Main.Auto == null || InScripts;
    static Options Now => Profile.I.Set;
    /// <summary>From 0 to 1 and back, for whatever calls for attention. It stands still at 1 for players who asked for less flashing.</summary>
    public static float Beat(float speed) => Now.Calm ? 1 : .5f + .5f * MathF.Sin(Time.GetTicksMsec() * speed);
    /// <summary>How bright a flash is.</summary>
    public static float Flash => Now.Calm ? .4f : 1;

    /// <summary>Called once, after the save is read.</summary>
    public static void Start(Node host) { host.AddChild(new WindowKeys()); Read(); }
    /// <summary>Puts what the save says to work. Settings are worth nothing if a broken number in the save can spoil them.</summary>
    public static void Read()
    {
        var s = Now; bool first = s.Letters == null; s.Cover ??= Profile.I.FullScreen ? Game.Cover.Full : Game.Cover.Window; if (s.Desk < 0) s.Desk = Sfx.Volume; s.Scroll = Math.Clamp(s.Scroll, .4f, 2); s.Loud = Math.Clamp(s.Loud, 0, 1); s.Desk = Math.Clamp(s.Desk, 0, 1); if (s.Cap != 0) s.Cap = Math.Clamp(s.Cap, 30, 1000);
        if (!Enum.IsDefined(s.Detail)) s.Detail = Detail.High; if (!Enum.IsDefined(s.Cover.Value)) s.Cover = Game.Cover.Window; if (!Enum.IsDefined(s.Eyes)) s.Eyes = Eyes.Usual; if (s.Letters is not { } size || !Enum.IsDefined(size)) s.Letters = Fitting;
        if (first && Weak) s.Detail = Detail.Low; if (Mine) Put(s.Cover.Value); Apply();
    }
    /// <summary>Puts everything but the window to work at once. Cheap, and safe to call as often as you like.</summary>
    public static void Apply()
    {
        var s = Now; AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(MathF.Max(s.Loud, .0001f))); AudioServer.SetBusMute(0, s.Loud <= 0); Sfx.Buttons = s.Desk; Quality.Use(s.Detail); Colours.Use(s.Eyes); Main.I.GetWindow().ContentScaleFactor = Factor(s.Letters);
        if (!Mine) return; Engine.MaxFps = s.Cap; var sync = s.Sync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled; if (DisplayServer.WindowGetVsyncMode() != sync) DisplayServer.WindowSetVsyncMode(sync);
    }
    public static Cover Shown => DisplayServer.WindowGetMode() switch { DisplayServer.WindowMode.Fullscreen => Game.Cover.Borderless, DisplayServer.WindowMode.ExclusiveFullscreen => Game.Cover.Full, _ => Game.Cover.Window };
    public static void Put(Cover c) { var to = c switch { Game.Cover.Full => DisplayServer.WindowMode.ExclusiveFullscreen, Game.Cover.Borderless => DisplayServer.WindowMode.Fullscreen, _ => DisplayServer.WindowMode.Maximized }; if (c != Shown || c == Game.Cover.Window && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed && Main.Auto == null) DisplayServer.WindowSetMode(to); }
    /// <summary>For scripted games: one setting by its name, as "detail low" or "cap 60". "letters none" forgets what was chosen.</summary>
    public static void Script(string line)
    {
        var ab = line.Split(' ', 2); var p = typeof(Options).GetProperties().FirstOrDefault(p => p.Name.Equals(ab[0], StringComparison.OrdinalIgnoreCase)); if (p == null) { GD.PushError("No such setting: " + line); return; } var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType; if (p.Name is nameof(Cover) or nameof(Cap) or nameof(Sync)) InScripts = true; // Low quality alone must not take the limit off the frames.
        p.SetValue(Now, t.IsEnum ? ab[1] == "none" ? null : Enum.Parse(t, ab[1], true) : Convert.ChangeType(ab[1], t, System.Globalization.CultureInfo.InvariantCulture)); if (p.Name == nameof(Cover)) Put(Now.Cover!.Value); Apply();
    }
    /// <summary>Changes the window and remembers it.</summary>
    public static void Keep(Cover c) { Put(c); Now.Cover = c; Profile.I.FullScreen = c != Game.Cover.Window; Profile.Save(); }
}

/// <summary>Alt+Enter goes between a window and the whole screen from anywhere, which is also the way out if a screen mode goes wrong.</summary>
public partial class WindowKeys : Node
{
    public WindowKeys() => ProcessMode = ProcessModeEnum.Always;
    static Cover _whole = Cover.Borderless;
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false, AltPressed: true, Keycode: Key.Enter or Key.KpEnter }) return; GetViewport().SetInputAsHandled();
        var now = Options.Shown; if (now != Cover.Window) _whole = now; Options.Keep(now == Cover.Window ? _whole : Cover.Window);
    }
}
