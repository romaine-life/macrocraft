using Godot; using Macrocraft.Sim; using System.Globalization;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>
/// Plays the game through its real mouse and keyboard handling, for checking it on screen.
/// Steps are separated by ';': fight ID | key K | keyup K | click X,Y | press TEXT | attack WX,WY | move WX,WY | box | wait S | shot FILE | until | quit
/// </summary>
public partial class AutoPlay : Node
{
    readonly Queue<string> _steps; double _wait; public static BattleScreen? Battle; int _errors;
    public AutoPlay(string script) { _steps = new(script.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)); ProcessPriority = 100; ProcessMode = ProcessModeEnum.Always; }

    public override void _Process(double dt)
    {
        if (_wait > 0) { _wait -= dt; return; }
        if (_steps.Count == 0) return;
        var s = _steps.Dequeue(); int sp = s.IndexOf(' '); string op = sp < 0 ? s : s[..sp], arg = sp < 0 ? "" : s[(sp + 1)..].Trim();
        switch (op)
        {
            case "fight": Main.I.Fight(Campaign.All.First(x => x.Id == arg)); _wait = .3; break;
            case "menu": Main.I.ShowMenu(); _wait = .3; break;
            case "wait": _wait = F(arg); break;
            case "key": Key(arg, true); Key(arg, false); _wait = .05; break;
            case "keydown": Key(arg, true); break;
            case "keyup": Key(arg, false); break;
            case "click": Click(P(arg), MouseButton.Left); _wait = .1; break;
            case "press": Press(arg); _wait = .2; break;
            case "move": Click(World(arg), MouseButton.Right); _wait = .05; break;
            case "attack": Key("A", true); Key("A", false); Click(World(arg), MouseButton.Left); _wait = .05; break;
            case "box": { var v = GetViewport().GetVisibleRect().Size; Drag(new(20, 120), new(v.X - 20, v.Y - 170)); _wait = .1; break; }
            case "until": if (Battle is { Over: false } && IsInstanceValid(Battle)) { _steps.Enqueue("until"); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .2; } else _wait = .5; break;
            case "speed": Profile.Tuning.GameSpeed = F(arg); break;
            case "shot": Shot(arg); _wait = .1; break;
            case "say": GD.Print("auto: ", Battle != null && IsInstanceValid(Battle) ? Battle.Report() : "no battle"); break;
            case "quit": if (FileAccess.FileExists(Profile.Path)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Profile.Path)); GetTree().Quit(); break;
            default: GD.PushError("Unknown step " + s); break;
        }
    }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static Vector2 P(string s) { var a = s.Split(','); return new(F(a[0]), F(a[1])); }
    static Vector2 World(string s) { var p = P(s); return Battle!.View.Screen(new V2(p.X, p.Y)); }
    async void Shot(string file) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(file); }

    static void Key(string k, bool down)
    {
        bool ctrl = k.StartsWith("Ctrl+"), shift = k.StartsWith("Shift+"); var code = OS.FindKeycodeFromString(k[(k.LastIndexOf('+') + 1)..]);
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down, CtrlPressed = ctrl, ShiftPressed = shift });
    }
    // Positions are in game units; input events arrive in window pixels.
    Vector2 Px(Vector2 p) => GetViewport().GetScreenTransform() * p;
    void Motion(Vector2 p, MouseButtonMask m = 0) => Input.ParseInputEvent(new InputEventMouseMotion { Position = Px(p), GlobalPosition = Px(p), ButtonMask = m });
    void Btn(Vector2 p, MouseButton b, bool down) => Input.ParseInputEvent(new InputEventMouseButton { Position = Px(p), GlobalPosition = Px(p), ButtonIndex = b, Pressed = down, ButtonMask = down ? (b == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right) : 0 });
    void Click(Vector2 p, MouseButton b) { Motion(p); Btn(p, b, true); Btn(p, b, false); }
    void Drag(Vector2 a, Vector2 b) { Motion(a); Btn(a, MouseButton.Left, true); Motion((a + b) / 2, MouseButtonMask.Left); Motion(b, MouseButtonMask.Left); Btn(b, MouseButton.Left, false); }

    /// <summary>Clicks the visible button whose label contains the text.</summary>
    void Press(string text)
    {
        Button? hit = null; void Find(Node n) { if (n is Button b && b.IsVisibleInTree() && !b.Disabled && b.Text.Contains(text, StringComparison.OrdinalIgnoreCase) && (hit == null || (b.Text.Trim().Equals(text, StringComparison.OrdinalIgnoreCase) && !hit.Text.Trim().Equals(text, StringComparison.OrdinalIgnoreCase)))) hit = b; foreach (var c in n.GetChildren()) Find(c); }
        Find(GetTree().Root); if (hit == null) { GD.PushError($"No button says '{text}'"); return; }
        Click(hit.GetGlobalRect().GetCenter(), MouseButton.Left);
    }
}
