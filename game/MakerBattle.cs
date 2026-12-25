using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

public partial class BattleScreen
{
    /// <summary>What the button on the result card says that leaves the fight.</summary>
    public virtual string LeaveSays => "Leave (Esc)";
    protected void HudSays(string s, float secs) => _hud.Say(s, secs);
    /// <summary>A card of the base is open and closes on this key.</summary>
    protected bool BaseTakes(InputEventKey k) => _base?.Press(k) == true;
}

/// <summary>A fight the player made, being tried out. It starts at once, Escape goes back to the drawing, and it leaves no mark on the campaign.</summary>
public partial class MakerBattle : BattleScreen
{
    /// <summary>Always the fight as it left the desk. If a package has changed since, the one on the desk has followed it, and the one that was being played has not.</summary>
    public MakerBattle(Scenario s) : base(MakerScreen.Out ?? s) { }
    public static void Begin(Scenario s) { Deal(s); Main.I.Show(new MakerBattle(s) { Again = true }); }
    /// <summary>What this fight hands out goes on its keys, instead of what the last one had there.</summary>
    public static void Deal(Scenario s) => Profile.FreshKeys(s);
    public override void _Ready() { base._Ready(); HudSays("Press Escape to go back to the drawing", 4); }
    public override bool Remembers => false; public override string LeaveSays => "Back to the drawing (Esc)";
    public override void Retry() => Main.I.Show(new MakerBattle(Sc) { Again = true });
    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } k && Modal.Top == null && Aim == Cursor.None) { GetViewport().SetInputAsHandled(); if (Replaying || !BaseTakes(k)) Main.I.Show(new MakerScreen()); return; }
        base._UnhandledInput(e);
    }
    protected override void End() { base.End(); Profile.I.Won.Remove(Sc.Id); Profile.I.LostTo.Remove(Sc.Id); Profile.I.Best.Remove(Sc.Id); Profile.Save(); }
}

public partial class AutoPlay
{
    /// <summary>
    /// The player's own fights. On its own it opens them. Points are places on the table: put KIND SIDE X,Y (out of the tray, by hand) | put Wall X,Y | at X,Y (a click) | twice X,Y (a double click) | over X,Y (only the mouse) | pull X,Y X,Y (a drag) | lift X,Y X,Y (a drag that is not let go) | drop X,Y | off X,Y (dragged back into the tray) | from FIGHT (starts from one of the game's) | say | judged (waits until it has been judged)
    /// </summary>
    void Own(string arg)
    {
        var a = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (a.Length == 0) { MakerScreen.Open(() => new LabHome()); _wait = .8; return; } if (Main.I.Current is not MakerScreen m) { GD.PushError("Your own fights are not open"); return; } Vector2 T(string s) { var p = P(s); return m.On(new V2(p.X, p.Y)); } _wait = .5;
        switch (a[0])
        {
            case "put": { bool unit = a.Length == 4; string says = unit ? $"{(a[2] == "0" ? "Your" : "Their")} {RuleText.TypeNames(Enum.Parse<UnitKind>(a[1]))}" : a[1]; var b = All<Button>().First(x => Says(x) == says); Drag(b.GetGlobalRect().GetCenter(), T(a[^1])); break; }
            case "at": Click(T(a[1]), MouseButton.Left); break; case "pull": Drag(T(a[1]), T(a[2])); break; case "off": Drag(T(a[1]), new(90, 500)); break;
            case "lift": { var from = T(a[1]); var to = T(a[2]); _hand.Enqueue(() => Motion(from)); _hand.Enqueue(() => Btn(from, MouseButton.Left, true)); for (int i = 1; i <= 8; i++) { var p = from.Lerp(to, i / 8f); _hand.Enqueue(() => Motion(p, MouseButtonMask.Left)); } break; }
            case "twice": { var p = T(a[1]); Click(p, MouseButton.Left); _hand.Enqueue(() => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true, Position = Px(p), GlobalPosition = Px(p), ButtonMask = MouseButtonMask.Left })); _hand.Enqueue(() => Btn(p, MouseButton.Left, false)); break; }
            case "over": Motion(T(a[1])); break; case "drop": Btn(T(a[1]), MouseButton.Left, false); break;
            case "from": MakerScreen.Add(FightMaker.From(Campaign.All.Concat(Challenges.All).First(s => s.Id == a[1]))); m.Again(); break;
            case "say": GD.Print("auto: ", m.Report()); break;
            case "judged": if (MakerScreen.D.Said == null) { _steps.Enqueue("own judged"); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .2; } break;
            default: GD.PushError("Unknown step own " + arg); break;
        }
    }
}
