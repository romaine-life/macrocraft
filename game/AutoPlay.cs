using Godot; using Macrocraft.Sim; using System.Globalization;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>
/// Plays the game through its real mouse and keyboard handling, for checking it on screen.
/// Steps are separated by ';': fight ID | match KIND N,KIND N v KIND N | key K | keyup K | click X,Y | press TEXT | attack WX,WY | move WX,WY | cast WX,WY (the ability key with the mouse there) | box | lab DRILL | rival NAME [ROUNDS] (a new match, with some rounds already played) | think (waits until the rival has) | score (prints how that match stands) | round (plays the next round of a match by a plain attack) | decide N (side N wins the fight at once) | skirmish LEVEL OPENING | nth N TEXT (the Nth button with that text) | reload (forget everything but the save file) | forget (delete the save that SAVE=name keeps between runs) | unit TEAM,N (clicks the Nth unit of a side, in a fight or the lab; -1 is the last one) | size W,H | window max or window full (as a player has it, instead of a window of a given size) | side left, right, top or bottom (the mouse on the very last pixel of the window there) | close (closes the window, as the cross on it does; add SAVE=name to see what was saved) | grip N M (drags the Nth rule to the Mth) | tip TEXT (clicks what has that tooltip) | slide N SHARE (drags the Nth number in a rule) | drag X,Y X,Y | wheel X,Y N | rclick X,Y | type TEXT | mark N SECONDS, over, out or ask (in the lab) | won N (the first N fights are won) | hold X,Y (presses and keeps the button down) | twice X,Y (a double-click) | modes N (the menu as if there were N ways to play) | doors new (the menu of somebody who has never played: only the campaign is open. Without it every door is open in a script. "doors new;won 4" shows two of them opening) | doors (the doors as the save has them) | cut (fails if words do not fit where they stand, keys cover each other, or a card or key runs off the screen) | wait S | shot FILE | until | clock S (waits until the fight itself is S seconds old) | expect TEXT, or expect not TEXT (fails the run unless that is on screen, or in what say and where print) | quit | keydown K | sel WX,WY (left-click on the table) | centre WX,WY (move the camera) | map WX,WY [right] (click the small map) | seek SHARE (of a replay) | stats (nodes, memory, frames recorded, frames a second) | leave (as if the player went to another window) | frames S (times every frame for S seconds while the script goes on) | latency N (times N orders) | snappy 0/1 | mouse X,Y
/// covered: an error for everybody of theirs who can be seen before the start but stands under a panel.
/// stays TEXT|TEXT: remembers where those buttons stand. Asked again, it is an error for each that stands somewhere else now. "stays" alone forgets.
/// monkey N SEED: that many random keys, clicks and drags, over fights and menus.
/// guest on: the rival stands at the table before and after a round, which scripted games leave out otherwise. guest WHO (any of the faces, such as burr): that one comes to the table of the fight that is open. guest NAME=NUMBER ...: holds that picture still with other numbers (they are in TableGuest.K), with rise=SHARE or end=SECONDS at another moment.
/// away DAYS: opens the menu as if the last fight had been that many days ago.
/// bind ACTION KEY: gives an action another key, as in Settings (the names are in sim/KeyMap.cs).
/// </summary>
public partial class AutoPlay : Node
{
    readonly Queue<string> _steps; readonly Queue<Action> _hand = new(); int _after; double _wait; /* Set while a script pretends to go to another window; scripted games ignore the real thing. */ public bool Leaving; public static BattleScreen? Battle; int _errors, _patience; readonly Dictionary<string, Vector2> _stood = new();
    // Here and not in a static constructor: every fight touches this class, and a player's lab should get all the processors it can.
    public AutoPlay(string script) { Batch.Threads = 4; _steps = new(script.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)); ProcessPriority = 100; ProcessMode = ProcessModeEnum.Always; }

    static string? _own;
    /// <summary>
    /// Where a scripted game keeps its save. With "--save NAME" that is .play/NAME.json in the project's folder, for the next run with that name. Without, it is a folder of its own among the system's temporary files,
    /// which goes when the game ends. No name leads anywhere else, so a script never comes near the save of whoever plays on this PC.
    /// </summary>
    public static string Save(string[] args)
    {
        string? name = Array.IndexOf(args, "--save") is var at and >= 0 && at + 1 < args.Length ? string.Concat(args[at + 1].Select(c => char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '-')) : null;
        string folder = name == null ? _own = System.IO.Directory.CreateTempSubdirectory("macrocraft-").FullName : System.IO.Directory.CreateDirectory(ProjectSettings.GlobalizePath("res://.play")).FullName; return System.IO.Path.Combine(folder, (name ?? "auto") + ".json");
    }

    public override void _Process(double dt)
    {
        if (_hand.Count > 0) { _hand.Dequeue()(); return; } // The mouse moves, presses and lets go over several frames, as a hand would.
        if (_after != 0 && Battle is { } on && IsInstanceValid(on) && Array.Find(on.Now.Units, u => u.Id == _after) is { Id: > 0 } prey) Motion(on.View.Screen(prey.Pos));
        if (_wait > 0) { _wait -= dt; return; }
        if (_steps.Count == 0) return;
        var s = _steps.Dequeue(); int sp = s.IndexOf(' '); string op = sp < 0 ? s : s[..sp], arg = sp < 0 ? "" : s[(sp + 1)..].Trim();
        switch (op)
        {
            case "fight": Main.I.Fight(Campaign.All.Concat(Challenges.All).First(x => x.Id == arg)); _wait = .3; break;
            case "match": Main.I.Fight(Match(arg)); _wait = .3; break;
            case "endless": { var ab = arg.Split(' '); Main.I.Show(EndlessScreen.At(int.Parse(ab[0]), ab.Length > 1 ? int.Parse(ab[1]) : 0, ab.Length > 2)); _wait = .5; break; } // Round, and which army it started with.
            case "skirmish": { var ab = arg.Split(' '); SkirmishScreen.Go(Enum.Parse<Level>(ab[0], true), Enum.Parse<Opening>(ab[1], true)); _wait = .5; break; }
            case "own": Own(arg); break; // The player's own fights: the steps are in MakerBattle.cs.
            case "lab": Main.I.Show(arg == "" ? new LabHome() : new LabScreen(Drills.All.First(d => d.Id == arg))); _wait = .6; break;
            case "drag": { var ab = arg.Split(' '); Drag(P(ab[0]), P(ab[1])); _wait = .15; break; }
            case "wheel": { var ab = arg.Split(' '); Motion(P(ab[0])); int n = (int)F(ab[1]); for (int i = 0; i < Math.Abs(n); i++) { Btn(P(ab[0]), n > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true); Btn(P(ab[0]), n > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, false); } _wait = .5; break; }
            case "reload": RivalScreen.Forget(); Profile.Load(); Options.Read(); Main.I.ShowMenu(); _wait = .3; break; // What a restart would bring back from the save file.
            case "unit": { var ab = arg.Split(','); Click(Main.I.Current is LabScreen l ? l.UnitAt(arg) : Battle!.View.Screen(Battle.Now.Units.Where(x => x.Team == int.Parse(ab[0]) && x.Kind.IsSoldier()).ToList() is var us && int.Parse(ab[1]) is var n && n < 0 ? us[^-n].Pos : us[n - 1].Pos), MouseButton.Left); _wait = .4; break; }
            case "size": { var p = P(arg); GetWindow().Size = new((int)p.X, (int)p.Y); _wait = .5; break; }
            case "grip": { var ab = arg.Split(' '); var g = All<Control>().Where(x => x.TooltipText == "Drag to reorder").ToList(); var a = g[int.Parse(ab[0]) - 1].GetGlobalRect().GetCenter(); var b = g[int.Parse(ab[1]) - 1].GetGlobalRect().GetCenter(); Drag(a, b + new Vector2(0, Math.Sign(b.Y - a.Y) * 12)); _wait = .3; break; }
            case "window": DisplayServer.WindowSetMode(arg == "full" ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized); _wait = .8; break;
            case "side": { var z = GetWindow().Size - Vector2I.One; var p = arg switch { "left" => new Vector2(0, z.Y / 2), "right" => new(z.X, z.Y / 2), "top" => new(z.X / 2, 0), _ => new(z.X / 2, z.Y) }; Mouse = GetViewport().GetScreenTransform().AffineInverse() * p; Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p }); break; }
            case "close": { var w = GetWindow(); w.PropagateNotification((int)NotificationWMCloseRequest); w.EmitSignal(Window.SignalName.CloseRequested); _wait = 99; break; }
            case "tip": { var g = All<Control>().Where(x => x.TooltipText.Contains(arg, StringComparison.OrdinalIgnoreCase)).ToList(); if (g.Count == 0) GD.PushError("Not found: " + s); else Click(g[0].GetGlobalRect().GetCenter(), MouseButton.Left); _wait = .3; break; }
            case "nth": { int cut = arg.IndexOf(' '), n = int.Parse(arg[..cut]); var hits = All<Button>().Where(b => !b.Disabled && Says(b).Contains(arg[(cut + 1)..], StringComparison.OrdinalIgnoreCase)).ToList(); if (hits.Count < n) GD.PushError("Not found: " + s); else Click(hits[n - 1].GetGlobalRect().GetCenter(), MouseButton.Left); _wait = .2; break; }
            case "slide": { var ab = arg.Split(' '); var all = All<Control>().Where(x => x is NumberChip or HSlider).ToList(); int k = int.Parse(ab[0]); if (all.Count < k) { GD.PushError("Not found: " + s); break; } var c = all[k - 1].GetGlobalRect(); Drag(c.GetCenter(), new(c.Position.X + 5 + (c.Size.X - 10) * F(ab[1]), c.GetCenter().Y)); _wait = .2; break; }
            case "sweep": { var all = All<NumberChip>().ToList(); Click(all[int.Parse(arg) - 1].GetGlobalRect().GetCenter(), MouseButton.Right); _wait = .3; break; } // Right-clicks the Nth number.
            // mark N SECONDS drags one of the marks under the lab's timeline to another moment (by its number, which "say" prints, or a word on it); mark N over, out or ask points at it, leaves it out, or tries every moment. With "held" behind the seconds the mark stays in the hand, and with "drop" it is let go there.
            case "mark": { var ab = arg.Split(' '); var rows = All<MarkRows>()[0]; int no = int.TryParse(ab[0], out int k) ? k : rows.Marks!.All.First(m => m.Words.Contains(ab[0])).No; if (ab[1] == "over") Motion(rows.Spot(no)); else if (ab[1] == "out") { var p = rows.Spot(no); _hand.Enqueue(() => Motion(p)); _hand.Enqueue(() => Key("Delete", true)); _hand.Enqueue(() => Key("Delete", false)); } else if (ab[1] == "ask") Click(rows.Spot(no), MouseButton.Right); else if (ab.Length > 2) { Vector2 p = rows.Spot(no), q = rows.Spot(no, F(ab[1])); if (ab[2] == "drop") _hand.Enqueue(() => Btn(q, MouseButton.Left, false)); else { _hand.Enqueue(() => Motion(p)); _hand.Enqueue(() => Btn(p, MouseButton.Left, true)); for (int i = 1; i <= 12; i++) { var at = p.Lerp(q, i / 12f); _hand.Enqueue(() => Motion(at, MouseButtonMask.Left)); } } }
                else Drag(rows.Spot(no), rows.Spot(no, F(ab[1]))); _wait = .3; break; }
            case "rclick": Click(P(arg), MouseButton.Right); _wait = .1; break;
            case "type": foreach (char c in arg) { Input.ParseInputEvent(new InputEventKey { Unicode = c, Pressed = true }); Input.ParseInputEvent(new InputEventKey { Unicode = c, Pressed = false }); } _wait = .2; break;
            case "rival": { var a = arg.Split(' '); Main.I.Show(RivalScreen.Begin(a[0], a.Length > 1 ? int.Parse(a[1]) : 0)); _wait = .5; break; }
            case "war": WarPage(arg); break; // Any page of the short war. See WarPage.
            case "round": if (RivalScreen.Going) { var rest = _steps.ToArray(); _steps.Clear(); foreach (var x in "key Enter;wait .8;key Space;wait .2;attackall;until;wait 1;key Enter;wait .3;think;wait .3;score".Split(';').Concat(rest)) _steps.Enqueue(x); } break; // The next round of a match, by a plain attack.
            case "decide": { var ab = arg.Split(' '); Battle!.Decided = true; foreach (var u in Battle!.World.Units.Where(u => u.Team != int.Parse(ab[0])).Skip(ab.Length > 1 ? int.Parse(ab[1]) : 0)) u.Hp = 0; break; } // The named side wins there and then, or nearly: a second number says how many of the others stay.
            case "score": GD.Print("auto: ", RivalScreen.Report()); break;
            case "face": { var ab = arg.Split(' '); RivalPicture.Save(ab[0], ab[1]); _wait = 1.5; break; } // face NAME FILE saves a rival's picture in full size.
            case "think": if (RivalScreen.Thinking) { _steps.Enqueue("think"); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .2; } else _wait = .5; break;
            case "leave": Leaving = true; GetTree().Root.PropagateNotification((int)NotificationApplicationFocusOut); Leaving = false; _wait = .1; break;
            case "menu": Main.I.ShowMenu(); _wait = .3; break;
            case "guide": GuideScreen.Open(arg == "" ? null : arg); _wait = .6; break; // The field guide at a page: a kind of unit, Table, Captains or Ground.
            case "wait": _wait = F(arg); break;
            case "key": Key(arg, true); Key(arg, false); _wait = .05; break;
            case "keydown": Key(arg, true); break;
            case "keyup": Key(arg, false); break;
            case "click": Click(P(arg), MouseButton.Left); _wait = .1; break;
            case "press": Press(arg); _wait = .2; break;
            case "move": Click(World(arg), MouseButton.Right); _wait = .05; break;
            case "attack": Key("A", true); Key("A", false); Click(World(arg), MouseButton.Left); _wait = .05; break;
            case "cast": Motion(World(arg)); Key("F", true); Key("F", false); _wait = .05; break;
            case "attackall": foreach (var g in Battle!.World.StartGroups) { Key(g.Key.ToString(), true); Key(g.Key.ToString(), false); Key(g.Key.ToString(), true); Key(g.Key.ToString(), false); Battle.OrderAtEnemies(); } Key("F2", true); Key("F2", false); break;
            case "box": { var v = GetViewport().GetVisibleRect().Size; Drag(new(20, 120), new(v.X - 20, v.Y - 170)); _wait = .1; break; }
            // "until" waits for the result of the fight, "blow" for the blow that decides it, "until TEXT" for a button that says so and can be pressed, a minute at most.
            case "until": if (arg == "" ? Battle is { Told: false } && IsInstanceValid(Battle) : !arg.Split('|').Any(Has) && _patience++ < 300) { _steps.Enqueue(s); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .2; } else { _wait = arg == "" ? .5 : .1; _patience = 0; } break;
            case "blow": if (Battle is { Over: false } && IsInstanceValid(Battle)) { _steps.Enqueue("blow"); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .03; } else _wait = .02; break;
            case "clock": if (Battle is { Over: false } && IsInstanceValid(Battle) && Battle.World.Time < F(arg)) { _steps.Enqueue(s); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .02; } break; // Goes on once the fight's own clock shows that many seconds.
            case "sel": Click(World(arg), MouseButton.Left); _wait = .05; break;
            case "mouse": Motion(P(arg)); break;
            case "warp": Real = true; Input.WarpMouse(Px(P(arg))); _wait = .1; break; // Moves the real mouse of the invisible display. From then on fights ask where that one is, as they do for a player.
            case "centre": { var p = P(arg); Battle!.LookAt(new(p.X, p.Y)); _wait = .05; break; }
            case "map": { var ab = arg.Split(' '); var m = All<Minimap>()[0]; Click(m.GetGlobalRect().Position + m.Spot(new(P(ab[0]).X, P(ab[0]).Y)), ab.Length > 1 ? MouseButton.Right : MouseButton.Left); _wait = .05; break; }
            case "seek": Battle!.Seek((int)(F(arg) * (Battle.Rec.Frames.Count - 1))); break;
            case "snappy": BattleScreen.Snappy = arg == "1"; break;
            case "stats": { long made = GC.GetAllocatedBytesForCurrentThread(), frames = (long)Engine.GetProcessFrames(); int full = GC.CollectionCount(0); if (_madeAt.Frames > 0) GD.Print($"auto: {(made - _madeAt.Bytes) / 1024.0 / Math.Max(1, frames - _madeAt.Frames):0.0} KB of garbage a frame on the main thread over {frames - _madeAt.Frames} frames, {full - _madeAt.Swept} collections"); } GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); GD.Print($"auto: {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0} nodes, {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount):0} orphans, {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount):0} resources, {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1e6:0} MB engine, {GC.GetTotalMemory(false) / 1e6:0} MB code, {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1e6:0} MB video, {(Battle != null && IsInstanceValid(Battle) ? Battle.Rec.Frames.Count : 0)} frames recorded, {Engine.GetFramesPerSecond():0} frames a second, slowest step {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} ms"); _madeAt = (GC.GetAllocatedBytesForCurrentThread(), (long)Engine.GetProcessFrames(), GC.CollectionCount(0)); break;
            case "edges": BattleScreen.EdgesInScripts = arg != "off"; break; case "out": Battle?.Notification((int)Node.NotificationWMMouseExit); break;
            case "monkey": { var ab = arg.Split(' '); _wait = 9999; Monkey(int.Parse(ab[0]), ab.Length > 1 ? int.Parse(ab[1]) : 1); break; }
            case "bind": { var ab = arg.Split(' '); Keys.Map.Put(ab[0], ab[1]); break; }
            case "latency": _wait = 999; Time_(int.Parse(arg)); break;
            case "won": for (int i = 0; i < int.Parse(arg); i++) { var f = Campaign.All[i]; Profile.I.Won.Add(f.Id); Profile.I.Best[f.Id] = 31 + i * 37 % 90; } Main.I.ShowMenu(); _wait = .3; break;
            case "away": { var d = TimeSpan.FromDays(F(arg)); Profile.I.LastFight -= d; if (Profile.I.LastWin is { } w) w.At -= d; Main.I.ShowMenu(); _wait = .3; break; } // As if the last fight had been that many days ago.
            case "marks": { int n = int.Parse(arg); foreach (var f in Campaign.All.Concat(Challenges.All).Where(f => Profile.I.Won.Contains(f.Id))) foreach (var g in Mastery.Of(f)) if (n-- > 0) { if (!Profile.I.MarksWon.TryGetValue(f.Id, out var had)) Profile.I.MarksWon[f.Id] = had = new(); had.Add(g.Mark.ToString()); } Main.I.ShowMenu(); _wait = .3; break; }
            case "modes": { int n = int.Parse(arg); if (Mode.All.Count > n) Mode.All.RemoveRange(n, Mode.All.Count - n); for (int i = 0; Mode.All.Count < n; i++) Mode.All.Add(Mode.All[i] with { Name = "More of " + Mode.All[i].Name }); Main.I.ShowMenu(); _wait = .3; break; }
            case "open": _wait = 999; Opens(arg); break; // open TEXT or open key K: presses it and reports how long the page it opens took.
            case "costs": _costs = arg != "off"; break;
            case "cut": Look(); _wait = .001; break;
            case "covered": foreach (var u in Battle!.InSight) foreach (var x in All<PanelContainer>().Where(x => x.Modulate.A > .5f && x.GetGlobalRect().Intersects(Battle.Space(u)))) GD.PushError($"{x.GetParent().GetType().Name} covers a {(u.Kind == UnitKind.Decoy ? "canvas gun" : RuleText.TypeNoun(u.Kind))} at {u.Pos}"); break;
            case "where": GD.Print("auto: ", KeyWalk.Where()); break;
            case "stays": if (arg == "") _stood.Clear(); foreach (string t in arg.Split('|', StringSplitOptions.RemoveEmptyEntries)) if (All<Button>().Find(b => Says(b).Contains(t, StringComparison.OrdinalIgnoreCase)) is not { } it) GD.PushError($"Not there: {t}"); else if (!_stood.TryAdd(t, it.GetGlobalRect().Position) && _stood[t].DistanceTo(it.GetGlobalRect().Position) > 1) GD.PushError($"{t} went from {_stood[t]} to {it.GetGlobalRect().Position}"); break;
            // expect TEXT fails the run unless that is on screen now, or in what "say" and "where" print. expect not TEXT fails it if it is.
            case "expect": { bool no = arg.StartsWith("not "); string want = no ? arg[4..] : arg, all = Seen(); if (all.Contains(want, StringComparison.OrdinalIgnoreCase) == no) GD.PushError($"{(no ? "Should not be there" : "Not there")}: \"{want}\", in: {all}"); break; }
            case "doors": Profile.Propped = false; if (arg == "new") { Profile.I.DoorsUsed = new(); Profile.I.DoorsSeen = new(); } Main.I.ShowMenu(); _wait = .3; break;
            case "twice": { var p = P(arg); Click(p, MouseButton.Left); _hand.Enqueue(() => { var e = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true, Position = Px(p), GlobalPosition = Px(p), ButtonMask = MouseButtonMask.Left }; Input.ParseInputEvent(e); }); _hand.Enqueue(() => Btn(p, MouseButton.Left, false)); _wait = .4; break; }
            case "hold": { var p = P(arg); _hand.Enqueue(() => Motion(p)); _hand.Enqueue(() => Btn(p, MouseButton.Left, true)); _wait = .1; break; }
            case "speed": Profile.Tuning.GameSpeed = F(arg); break;
            case "frames": AddChild(new FrameTimes(F(arg))); break; // Times the frames of the next N seconds while the script goes on.
            case "set": Options.Script(arg); _wait = .3; break; // set NAME VALUE changes one of the settings, as set detail low, or set calm true.
            case "boot": Options.InScripts = true; Options.Read(); _wait = 1; break; // Puts the saved settings to work as the game does when a player starts it, window and frame rate included.
            case "shot": Shot(arg); _wait = .1; break;
            case "guest": TableGuest.Script(arg); break; // "guest on" lets the rival stand at the table in this scripted game.
            case "hear": Sfx.Record(arg); break; // "hear FILE" starts recording everything the game plays; "hear" alone stops and saves it.
            case "keys": GD.Print(arg == "all" ? Profile.KeyTable() : "keys: " + Profile.KeyLine(Battle!.Sc) + " | squads: " + string.Join(", ", Battle.World.StartGroups.Select(g => $"{g.Key} {Battle.World.GetAny(g.Value[0])?.Package?.Name ?? "Manual"}"))); break; // What is on the four keys here, or in every fight.
            case "say": GD.Print("auto: ", Report() + (arg == "view" && Battle != null && IsInstanceValid(Battle) ? $" view={Battle.View.Focus.X:0.0},{Battle.View.Focus.Y:0.0}" : "")); break;
            case "forget": SaveFile.Forget(Profile.File); SoundMarks.Forget(); break; // Drops the save of a run started with SAVE.
            case "quit": if (_own != null) { Profile.Gone = true; SaveFile.Forget(Profile.File); System.IO.Directory.Delete(_own, true); } Main.I.Quit(); _wait = 99; break;
            case "point": _after = arg == "off" ? 0 : Battle!.Now.Units.Where(x => x.Team == 1).OrderBy(x => x.Captain ? 0 : 1).ElementAt(int.Parse(arg)).Id; _wait = .15; break; // The mouse stays on one enemy until "point off". 0 is their captain.
            case "horn": if (Battle is { Over: false } b0 && b0.Now.Horns.All(h => h.Raise <= 0)) { _steps.Enqueue("horn"); for (int i = _steps.Count - 1; i > 0; i--) _steps.Enqueue(_steps.Dequeue()); _wait = .02; } break; // Until a captain raises his horn.
            default: GD.PushError("Unknown step " + s); break;
        }
    }
    static string Report() => Main.I.Current is LabScreen lab ? lab.Report() : Main.I.Current is RivalScreen ? RivalScreen.Report() : Battle != null && IsInstanceValid(Battle) ? Battle.Report() : "no battle";
    /// <summary>Which page has the keys, how things stand, and every word on the page or panel on top.</summary>
    string Seen() => string.Join(" | ", new[] { KeyWalk.Where(), Report() }.Concat(All<Label>().Select(l => l.Text)).Concat(All<Button>().Select(Says)).Where(x => x != ""));
    /// <summary>"Harpooner 3,Rifle 6 v Lobber 3 Hound": a fight on open ground, both sides with their usual packages, the enemy attacking. A flag after a squad gives its side a captain.</summary>
    static Scenario Match(string s)
    {
        var m = new Matchup(); var sides = s.Split(" v "); for (int t = 0; t < 2; t++) foreach (var q in sides[t].Split(',')) { var w = q.Trim().Split(' '); var k = Enum.Parse<UnitKind>(w[0]); (t == 0 ? m.Ours : m.Theirs).Add(new() { Kind = k, Count = int.Parse(w[1]), Package = Packages.Usual(k, t == 1) }); if (w.Length > 2) { var f = Enum.Parse<Flag>(w[2]); if (t == 0) m.OurFlag = f; else m.TheirFlag = f; } }
        return m.Build().Scenario;
    }
    /// <summary>Gives orders at odd moments and reports how long each took to be acted on and to be drawn.</summary>
    async void Time_(int n)
    {
        var took = new Dictionary<string, List<(double Act, double Draw)>> { ["keys"] = new(), ["clicks"] = new() }; var b = Battle!; var rng = new Random(5); bool q = false;
        for (int i = 0; i < n && IsInstanceValid(b) && !b.Over; i++)
        {
            // Keys and clicks are timed apart, each from the press itself. The mouse gets there a frame earlier, as a hand would.
            await ToSignal(GetTree().CreateTimer(.08 + rng.NextDouble() * .05), SceneTreeTimer.SignalName.Timeout); bool click = i % 2 == 0; var p = World($"{20 + i % 7},{12 + i % 5}"); if (click) { Motion(p); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } else q = !q;
            string key = q ? "Q" : "T"; ulong t = Godot.Time.GetTicksUsec(); if (click) Btn(p, MouseButton.Right, true); else Key(key, true);
            for (int f = 0; f < 8 && b.DrawnAt < t; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (b.DrawnAt >= t) took[click ? "clicks" : "keys"].Add(((b.ActedAt - t) / 1000.0, (b.DrawnAt - t) / 1000.0)); if (click) Btn(p, MouseButton.Right, false); else Key(key, false);
        }
        foreach (var (what, all) in took) { if (all.Count == 0) { GD.PushError($"No {what} were timed."); continue; } double Mid(Func<(double Act, double Draw), double> of, double at) { var v = all.Select(of).OrderBy(x => x).ToList(); return v[Math.Min(v.Count - 1, (int)(v.Count * at))]; } GD.Print($"auto: {all.Count} {what}, {(BattleScreen.Snappy ? "step brought forward" : "waiting for the step")}: acted on after {Mid(x => x.Act, .5):0.0} ms (9 in 10 within {Mid(x => x.Act, .9):0.0}), drawn after {Mid(x => x.Draw, .5):0.0} ms (9 in 10 within {Mid(x => x.Draw, .9):0.0}, worst {all.Max(x => x.Draw):0.0}), {Engine.GetFramesPerSecond():0} frames a second"); }
        // Only now may the script go on, or two timings would run through each other.
        _wait = .2;
    }
    /// <summary>Presses a button or a key and reports how long until what it opens is on screen, and the longest any frame took in the second after that.</summary>
    async void Opens(string what)
    {
        static Node? Page() => Modal.Top ?? (Node?)Main.I.GetChildren().OfType<CanvasLayer>().LastOrDefault(c => !c.IsQueuedForDeletion()) ?? Main.I.Current; async System.Threading.Tasks.Task Drawn() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var was = Page(); string? key = what.StartsWith("key ") ? what[4..] : null; Button? b = null; if (key == null) { b = Named(what); if (b == null) { GD.PushError($"No button says '{what}'"); _wait = .2; return; } }
        // The mouse gets there and goes down first. What counts is the moment it lets go, which is when a button acts.
        var at = b?.GetGlobalRect().GetCenter() ?? default; if (b != null) { Motion(at); await Drawn(); await Drawn(); Btn(at, MouseButton.Left, true); } await Drawn(); await Drawn();
        ulong from = Godot.Time.GetTicksUsec(), last = from, shown = 0; double worst = 0, busy = Work(), work = 0; int worstAt = 0, n = 0; if (b != null) Btn(at, MouseButton.Left, false); else Key(key!, true);
        while (n < 300)
        {
            await Drawn(); ulong now = Godot.Time.GetTicksUsec(); if (shown == 0) { if (Page() != was || n >= 6) { shown = now; work = Work() - busy; } } else { double ms = (now - last) / 1000.0; if (ms > worst) (worst, worstAt) = (ms, (int)((now - shown) / 1000)); if (now - shown > 1_000_000) break; } last = now; n++;
        }
        if (key != null) Key(key, false); GD.Print($"auto: {what}: {(Page() == was ? "no new page" : "on screen")} after {(shown - from) / 1000.0:0} ms, {work:0} of work; slowest frame in the second after it {worst:0} ms, {worstAt} ms in"); _wait = .2;
    }
    /// <summary>Set by the step "costs": says what the slow parts of opening a page take, on the clock and in work done. When other programs are busy, only the work says anything about the game.</summary>
    static bool _costs; public readonly record struct Moment(long At, double Work); public static Moment Clock => _costs ? new(System.Diagnostics.Stopwatch.GetTimestamp(), Work()) : default;
    public static void Cost(string what, Moment from) { if (!_costs || from.At == 0) return; double all = System.Diagnostics.Stopwatch.GetElapsedTime(from.At).TotalMilliseconds, work = Work() - from.Work; if (all >= 3) GD.Print($"auto:   {what}: {all:0} ms, {work:0} of work"); }
    /// <summary>How long this thread has been running on a processor, in milliseconds.</summary>
    static double Work() { try { return double.Parse(System.IO.File.ReadAllText("/proc/thread-self/schedstat").Split(' ')[0], CultureInfo.InvariantCulture) / 1e6; } catch (System.IO.IOException) { return 0; } }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static Vector2 P(string s) { var a = s.Split(','); return new(F(a[0]), F(a[1])); }
    static Vector2 World(string s) { var p = P(s); return Battle!.View.Screen(new V2(p.X, p.Y)); }
    async void Shot(string file) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(file); }

    (long Bytes, long Frames, int Swept) _madeAt;
    /// <summary>Modifier keys held down with keydown, so that clicks made meanwhile carry them.</summary>
    static bool _shift, _ctrl, _alt;
    static void Key(string k, bool down)
    {
        if (k == "Shift") _shift = down; else if (k == "Ctrl") _ctrl = down; else if (k == "Alt") _alt = down;
        bool ctrl = k.StartsWith("Ctrl+"), shift = k.StartsWith("Shift+"), alt = k.StartsWith("Alt+"); var code = OS.FindKeycodeFromString(k[(k.LastIndexOf('+') + 1)..]);
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = down, CtrlPressed = ctrl, ShiftPressed = shift, AltPressed = alt });
    }
    /// <summary>Where a script last put the mouse, in game units. The real one is somewhere else, and counts only once the script has moved it.</summary>
    public static Vector2 Mouse; public static bool Real;
    // Positions are in game units; input events arrive in window pixels.
    Vector2 Px(Vector2 p) => GetViewport().GetScreenTransform() * p;
    void Motion(Vector2 p, MouseButtonMask m = 0) { Mouse = p; Input.ParseInputEvent(new InputEventMouseMotion { Position = Px(p), GlobalPosition = Px(p), ButtonMask = m }); }
    void Btn(Vector2 p, MouseButton b, bool down) { Mouse = p; Input.ParseInputEvent(new InputEventMouseButton { Position = Px(p), GlobalPosition = Px(p), ButtonIndex = b, Pressed = down, ShiftPressed = _shift, CtrlPressed = _ctrl, AltPressed = _alt, ButtonMask = down ? (b == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right) : 0 }); }
    void Click(Vector2 p, MouseButton b) { _hand.Enqueue(() => Motion(p)); _hand.Enqueue(() => Btn(p, b, true)); _hand.Enqueue(() => Btn(p, b, false)); }
    void Drag(Vector2 a, Vector2 b)
    {
        _hand.Enqueue(() => Motion(a)); _hand.Enqueue(() => Btn(a, MouseButton.Left, true)); for (int i = 1; i <= 12; i++) { var p = a.Lerp(b, i / 12f); _hand.Enqueue(() => Motion(p, MouseButtonMask.Left)); } _hand.Enqueue(() => Btn(b, MouseButton.Left, false));
    }

    /// <summary>At the start of the next frame, when everything stands where it was drawn. What has only just been added has no right size yet.</summary>
    async void Look() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); Cut(); }
    void Cut()
    {
        static bool Away(Control l) { Node? roll = l.GetParent(); while (roll != null && roll is not ScrollContainer) roll = roll.GetParent(); return roll is Control s && (l.GetGlobalRect().Position.Y < s.GetGlobalRect().Position.Y || l.GetGlobalRect().End.Y > s.GetGlobalRect().End.Y); } // Only scrolled away.
        foreach (var l in All<Label>().Where(l => l.Text != "" && !Away(l))) { Node? p = l.GetParent(); while (p != null && p is not (Button or PanelContainer)) p = p.GetParent(); var room = (p is Control c ? c.GetGlobalRect() : GetViewport().GetVisibleRect()).Grow(2); if (l.GetVisibleLineCount() < l.GetLineCount() || !room.Encloses(l.GetGlobalRect())) GD.PushError("Cut off: " + l.Text); }
        foreach (var l in All<Label>().Where(l => l.ClipText && l.AutowrapMode == TextServer.AutowrapMode.Off && l.Text != "" && !Away(l) && MenuParts.Width(l.GetThemeFont("font"), l.Text, l.GetThemeFontSize("font_size")) > l.Size.X + 1)) GD.PushError("Ends in dots: " + l.Text);
        foreach (var l in All<Button>().Where(l => l.ClipText && l.Text != "" && !Away(l) && MenuParts.Width(l.GetThemeFont("font"), l.Text, l.GetThemeFontSize("font_size")) > l.Size.X - l.GetThemeStylebox("normal").GetMinimumSize().X + 1)) GD.PushError("A button ends in dots: " + l.Text);
        // Words over words, wherever they are: the letters themselves count, not the room a line was given.
        var ink = All<Label>().Where(l => l.Text.Trim() != "" && !Away(l)).Select(l => (l, R: Ink(l))).ToList(); foreach (var (a, x) in ink) foreach (var (b, y) in ink) if (a.GetInstanceId() < b.GetInstanceId() && x.Grow(-2).Intersects(y.Grow(-2))) GD.PushError($"Words over words: \"{a.Text}\" and \"{b.Text}\"");
        var keys = All<Control>().Where(x => (x is Button or PanelContainer) && !Away(x)).ToList(); var screen = GetViewport().GetVisibleRect().Grow(1);
        foreach (var a in keys) if (!screen.Encloses(a.GetGlobalRect())) GD.PushError($"{(a is Button x ? Says(x) : a.GetParent().GetType().Name)} runs off the screen: {a.GetGlobalRect()}");
        foreach (var a in keys) foreach (var b in keys) if (a.GetInstanceId() < b.GetInstanceId() && !a.IsAncestorOf(b) && !b.IsAncestorOf(a) && a.GetGlobalRect().Grow(-1).Intersects(b.GetGlobalRect().Grow(-1))) GD.PushError($"{(a is Button x ? Says(x) : a.Name)} and {(b is Button y ? Says(y) : b.Name)} cover each other");
    }

    static Rect2 Ink(Label l) { Rect2? all = null; int n = l.GetTotalCharacterCount(); for (int i = 0; i < n; i++) { var c = l.GetCharacterBounds(i); if (c.Size.X > 0) all = all?.Merge(c) ?? c; } var r = all ?? new(); var t = l.GetGlobalTransform(); return new(t * r.Position, t.Scale * r.Size); }

    // A card or panel that covers the screen is the only thing a player could click.
    Node TopLayer() => Modal.Top ?? (Node?)Main.I.GetChildren().OfType<CanvasLayer>().LastOrDefault(x => x.Visible && x is Sheet or TuningPanel or PackagesScreen or PlanScreen or GuideScreen && !x.IsQueuedForDeletion()) ?? GetTree().Root;
    public static string Says(Button b) => b.HasMeta("says") ? b.GetMeta("says").AsString() : b.Text;
    List<T> All<T>() where T : Control { var r = new List<T>(); void Find(Node n) { if (n is CanvasItem { Modulate.A: < .01f }) return; if (n is T t && t.IsVisibleInTree()) r.Add(t); foreach (var c in n.GetChildren()) Find(c); } Find(TopLayer()); return r; }
    bool Has(string text) { bool Find(Node n) => (n is Button b && b.IsVisibleInTree() && !b.Disabled && Says(b).Contains(text, StringComparison.OrdinalIgnoreCase)) || n.GetChildren().Any(Find); return Find(GetTree().Root); }

    /// <summary>Clicks the visible button whose label contains the text.</summary>
    void Press(string text)
    {
        // "a|b" presses whichever is there.
        if (text.Contains('|')) { text = text.Split('|').FirstOrDefault(Has) ?? text; }
        var hit = Named(text); if (hit == null) { GD.PushError($"No button says '{text}'"); return; }
        Click(hit.GetGlobalRect().GetCenter(), MouseButton.Left);
    }
    Button? Named(string text)
    {
        Button? hit = null; void Find(Node n) { if (n is Button b && b.IsVisibleInTree() && !b.Disabled && Says(b).Contains(text, StringComparison.OrdinalIgnoreCase) && (hit == null || (Says(b).Trim().Equals(text, StringComparison.OrdinalIgnoreCase) && !Says(hit).Trim().Equals(text, StringComparison.OrdinalIgnoreCase)))) hit = b; foreach (var c in n.GetChildren()) Find(c); }
        Find(TopLayer()); return hit;
    }
}
