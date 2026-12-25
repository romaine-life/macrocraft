using Godot; using Macrocraft.Sim; using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>The last chance in one lost fight, and how the player's tries at it went.</summary>
public sealed class LostFight(LastChance search, Package?[] slots, CancellationToken stop)
{
    public readonly LastChance Search = search; /// <summary>The keys as they were in that fight. The promise is about these.</summary>
    public readonly Package?[] Slots = slots; readonly Task<Chance?> _looking = Start(search, stop);
    // The game may be closed at any moment, and nothing of ours may still be running while the engine is taken apart. By then the search has been told to stop.
    static Task? _last; static LostFight() => ((SceneTree)Engine.GetMainLoop()).Root.TreeExiting += () => { if (_last is { } t) Task.WaitAny([t], 1000); };
    static Task<Chance?> Start(LastChance search, CancellationToken stop) { var t = Task.Run(() => search.Look(stop), stop); _last = t; return t; }
    public bool Looking => !_looking.IsCompleted; public void Wait() { try { _looking.Wait(20000); } catch (AggregateException) { } }
    public Chance? Found => _looking.IsCompletedSuccessfully ? _looking.Result : null; public bool None => _looking.IsCompletedSuccessfully && _looking.Result == null; public Exception? Wrong => _looking.Exception?.GetBaseException();
    /// <summary>How often the player has gone back to it, and whether the answer has been given away.</summary>
    public int Tries; public bool Shown;
    /// <summary>What was pressed in tries that did not win, in the words of <see cref="BattleScreen.TriedWith"/>. Only the tries with one key in time and nothing else: those have shown that it is not this one.</summary>
    public readonly List<string> Tried = new();
}

// After a loss the game looks for the last moment that a single press of a package key would still have won. The result says when that was,
// and the player can go back to just before it and look for the press. The orders they gave after that come again by themselves; see sim/Echo.cs.
public partial class BattleScreen
{
    public LostFight? Lost; Echo? _echo; CancellationTokenSource? _stopLooking; readonly List<(Command Cmd, string Words, int Tick)> _mine = new(); double _held;
    /// <summary>This is a try at the last chance of a fight that was lost.</summary>
    public bool Trying => _echo != null; /// <summary>The game is showing the press itself.</summary>
    public bool Showing { get; private set; }
    /// <summary>What has been ordered in this try, in words that fit the moment it was ordered.</summary>
    public IReadOnlyList<(Command Cmd, string Words, int Tick)> TriedWith => _mine; void Took(Command c)
    {
        if (_echo == null) return; if (!_showing) Showing = false; // The player steps in, so from here on it is their try.
        _echo.Took(c); Groups.Back(World.Tick); _mine.Add((c, c.SetsPackage ? InWords(c) : c.Kind switch { OrderKind.Move => "Move", OrderKind.Hold => "Hold", OrderKind.Idle => "Stop", OrderKind.Ability => "Ability", _ => "Attack" }, World.Tick));
    }
    /// <summary>The game waits for the one key: it is a try, there is still time, and nothing has been pressed.</summary>
    public bool Asks => Trying && !Over && !Replaying && !Showing && _mine.Count == 0 && Lost?.Found is { } c && World.Tick <= c.Last;
    /// <summary>What is asked, and what everybody else does meanwhile. The squad that gets the key gets none of its old moves and keys any more if that would spoil it, so nothing is promised about that one.</summary>
    public string WhatIsAsked { get { bool off = Lost?.Found is { HandsOff: true }; int squads = Groups.Keys.Count(g => Groups[g].Count > 0); return $"One key press here{(off ? ", then hands off," : "")} wins it. " + (squads > 1 ? "Your other squads do what they did." : off ? "Which one?" : "After it, your old orders come as they did."); } }
    /// <summary>The presses that are out of the running, in one line, or null.</summary>
    public string? TriedSoFar => Lost is { Tried: { Count: > 0 } all } ? "Tried: " + string.Join(", ", all.Count > 4 ? all.TakeLast(3).Append($"and {all.Count - 3} more") : all) : null;
    /// <summary>Whether this package has been tried for exactly those who are selected.</summary>
    public bool HasTried(Package? p) => Asks && Lost!.Tried.Count > 0 && OwnKind() is { Length: > 0 } ids && Lost.Tried.Contains(InWords(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p)));
    bool _showing;
    /// <summary>On the result of a try, Enter goes back for another one.</summary>
    public bool EnterTries => Trying && Over && (World.Winner != 0 || Showing);

    /// <summary>A scripted run ended this fight by itself, so playing it again would end otherwise.</summary>
    public bool Decided;
    /// <summary>Called when a fight ends. Not after a win, not when there was no key to press, and not where there is a base to run: what was built decides as much there as which package ran, so "change a rule" could be the wrong advice, and there are minutes of fighting to search.</summary>
    void LookForChance()
    {
        if (Trying) { if (World.Winner != 0 && !Showing && Lost is { Found: { } c } x && _mine is [{ Cmd.SetsPackage: true } one] && one.Tick <= c.Last && !x.Tried.Contains(one.Words)) x.Tried.Add(one.Words); return; } StopLooking(); Lost = null; LookWhatWon(); if (World.Winner != 1 || Sc.Economy || Handed || Decided || Slots.All(p => p == null)) return;
        var book = new OrderBook(Sc, World.T, World.Log, Slots, _endAt, Groups.Past); Lost = new(new(book), Slots.ToArray(), (_stopLooking = new()).Token);
    }
    void StopLooking() { _stopLooking?.Cancel(); _stopLooking = null; }

    /// <summary>The last chance of the fight on screen, if it was lost. A try that was won is another fight: its replay has nothing left to turn around.</summary>
    Chance? LastOne => World.Winner == 0 ? null : Lost?.Found;
    /// <summary>The last chance in one sentence, or null if there was none or nobody knows yet. The result and the replay say it in the same words.</summary>
    public string? ChanceWords => LastOne is { } c ? $"Last chance: {Hud.Clock(c.Last * World.Dt)}. {ChanceStill}" : null;
    public string ChanceStill => $"One key press there{(Lost?.Found is { HandsOff: true } ? ", then hands off," : "")} still wins.";
    /// <summary>The replay starts this long before it, so that there is time to see what is coming.</summary>
    const int Before = 90; bool _going; /// <summary>The replay is in the seconds before it.</summary>
    public bool NearChance => LastOne is { } c && ReplayAt >= c.Last - Before && ReplayAt <= c.Last;
    /// <summary>Taking over at the last chance is always a try at it, from the replay just as from the result.</summary>
    bool BackToChance() { if (_going) return false; if (NearChance) { TryChance(); return true; } StopLooking(); Lost = null; return false; }

    /// <summary>Back to just before the last chance, with the clock standing still.</summary>
    /// <param name="show">The game presses the key this time.</param>
    public void TryChance(bool show = false)
    {
        if (Lost is not { Found: { } c } x || (Trying && !Over && !show && World.Tick == c.From)) return;
        Replaying = _going = true; ReplayAt = c.From; Follow = 0; LookAtAction(true); TakeOver(); _going = false; Slots = x.Slots.ToArray(); _echo = new(x.Search.Book, c.From, c.HandsOff); _echo.Give(World); World.Flush(); Now = _prev = _older = Rec.Frames[^1] = Frame.Of(World); _mine.Clear(); PickWhoIsInView();
        Showing = show; _held = 0; if (show) { x.Shown = true; Paused = false; } else x.Tries++; _hud.Say("", 0); _hud.Refresh(); if (_hud.GetNodeOrNull("ChanceBar") == null) _hud.AddChild(new ChanceBar(this) { Name = "ChanceBar" });
    }

    /// <summary>The squad the camera is on, so what is picked is what is seen. That says nothing about who needs the key: the camera goes to the fighting.</summary>
    void PickWhoIsInView()
    {
        var at = new V2(View.Focus.X, View.Focus.Y - View.Zoom * .06f); var near = Groups.Keys.Select(g => Now.Units.Where(u => u.Team == 0 && Groups[g].Contains(u.Id)).ToList()).Where(us => us.Count > 0).OrderBy(us => us.Min(u => V2.Distance(u.Pos, at))).FirstOrDefault();
        if (near != null) { Sel.Clear(); Sel.UnionWith(near.Select(u => u.Id)); Kind = null; }
    }

    /// <summary>After every step: the old orders for the next one, and the press if the game is showing it.</summary>
    void EchoStep()
    {
        if (_echo == null) return; _echo.Give(World); if (Groups.Show(World.Tick)) LookBack(World.Tick); if (!Showing || Lost?.Found is not { } c || World.Tick != c.Last || Lost.Search.Answer(World, c) is not { } press) return;
        Sel.Clear(); Sel.UnionWith(press.Units); Kind = null; _acc = 0; _held = 1.8; _showing = true; Give(press); _showing = false; Calls.Blow(press.Package, SideOf(press.Units));
    }
    /// <summary>The clock stands still for a moment at the press that is being shown, so that it can be seen.</summary>
    bool Held => _held > 0; public void HoldStill(double dt) { if (Held) _held -= dt; }

    /// <summary>For scripted runs, which do not wait for the result card.</summary>
    string ChanceReport()
    {
        if (Lost is not { } x) return WonReport(); x.Wait(); return " last chance: " + (x.Wrong?.Message ?? (x.Found is { } c ? $"{Hud.Clock(c.Last * World.Dt)} (tick {c.Last}, from {c.From}) {c.Package?.Name ?? "Manual"} for {c.Squad?.ToString() ?? "everyone"}{(c.HandsOff ? " hands off" : "")}" : "none")) + $", tries {x.Tries}, now {(Trying ? "trying" : "not trying")}, ordered {string.Join(" + ", _mine.Select(m => m.Words))}";
    }

    /// <summary>"E (Press) for squad 1": a key press in words.</summary>
    string InWords(Command press)
    {
        string key = KeyFor(press.Package); var ids = press.Units.Where(id => World.GetAny(id)?.Kind.IsSoldier() == true).ToHashSet();
        var squads = Groups.Keys.Where(g => Groups.Ever(g).Any(ids.Contains)).ToList(); bool all = Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).All(u => ids.Contains(u.Id));
        string who = squads.Count == 1 && !(all && Groups.Keys.Count() > 1) ? Groups.Keys.Count() > 1 ? $" for squad {squads[0]}" : "" : all ? " for everyone" : squads.Count > 1 ? $" for squads {string.Join(" and ", squads)}" : ""; string name = press.Package?.Name ?? "Manual"; return (key == "" ? name : $"{key} ({name})") + who;
    }
}

/// <summary>During a try at the last chance: how long there is left to find the press.</summary>
public partial class ChanceBar : Drawn
{
    public ChanceBar(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetTop = PausePlate.Top; OffsetBottom = PausePlate.Top + 82; MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; }
    public override void _Process(double d) { base._Process(d); B.HoldStill(d); /* The plate of a pause stands in the same place. */ float top = PausePlate.Top + (B.Frozen ? PausePlate.Tall + 8 : 0); if (OffsetTop != top) (OffsetTop, OffsetBottom) = (top, top + 82); }
    /// <summary>Enter goes straight back to the beginning of the try.</summary>
    public override void _UnhandledKeyInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter } && Modal.Top == null && B.Trying && !B.Over && !B.Replaying) { B.TryChance(); GetViewport().SetInputAsHandled(); } }
    public override void _Draw()
    {
        if (!B.Trying || B.Over || B.Replaying || B.Planning || B.Lost?.Found is not { } c) return; int now = B.World.Tick; float left = (c.Last - now) * World.Dt; var did = B.TriedWith; bool open = did.Count == 0 && left >= 0;
        // Going back is always one key away, so a guess costs a few seconds and no more.
        string line = did.Count > 0 ? did.Count == 1 ? did[0].Words : $"{did.Count} orders" : B.Showing ? "Watch this" : open ? $"One key press here{(c.HandsOff ? ", then hands off," : "")} wins it. Which one?" : "Too late now";
        string? more = B.Showing ? null : open ? B.TriedSoFar : "Enter goes back";
        float w = Math.Max(Wide(line, 22), more == null ? 0 : Wide(more, 16)) + 44, x = Size.X / 2 - w / 2, h = more == null ? 42 : 66; Back(new(x, 0, w, h)); Text(new(Size.X / 2, 29), line, 22, open || B.Showing && did.Count > 0 ? Ui.Accent : Ui.Text, -1, HorizontalAlignment.Center); if (more != null) Text(new(Size.X / 2, 53), more, 16, Ui.Dim, -1, HorizontalAlignment.Center);
        if (open) { float k = Math.Clamp(left / Math.Max(World.Dt, (c.Last - c.From) * World.Dt), 0, 1); DrawRect(new(x + 1, h - 4, (w - 2) * k, 3), Ui.Accent); }
    }
}

/// <summary>One line on the result: when the last chance was, with a button to go back to it. Says nothing until it knows.</summary>
public partial class ChanceLine : VBoxContainer
{
    readonly BattleScreen _b; bool _done; public ChanceLine(BattleScreen b) { _b = b; CustomMinimumSize = new(0, 46); AddThemeConstantOverride("separation", 8); }
    public override void _Ready() => Tell();
    public override void _Process(double d) { if (!_done && _b.Lost is { Looking: false }) { Tell(); Modulate = Colors.Transparent; CreateTween().TweenProperty(this, "modulate:a", 1f, .25f); } }

    void Tell()
    {
        if (_b.Lost is not { } x) { Visible = false; _done = true; return; } if (x.Looking) return; _done = true;
        if (x.Wrong is { } e) { if (e is not System.OperationCanceledException) GD.PushError(e.ToString()); Visible = false; return; }
        // Before there is an editor there are no rules to change, and no rule can read a captain's flag or tell canvas from a gun, gunners who watch are fooled by where you walk, and no rule knows which guns fire at its own squad. Then it is up to the hands after all.
        bool hands = !_b.Sc.CanEdit || _b.Sc.Squads.Any(q => q.Team == 1 && (q.Captain != Flag.None || q.Kind == UnitKind.Decoy || World.Watches(q.Package) || HumanBot.Guesses(q.Package)));
        if (x.Found is not { } c) { Say(LastChance.None, Ui.Text, hands ? "It takes more than one." : _b.Sc.HasObjective || _b.Sc.SurviveFor > 0 ? "Change where you fight, or change a rule." : "Try changing a rule.", 19); return; }
        string at = Hud.Clock(c.Last * World.Dt);
        if (!_b.Trying) { Say($"Last chance: {at}.", Ui.Accent, _b.ChanceStill); Do("Take over there", () => _b.TryChance()); return; }
        if (_b.World.Winner == 0)
        {
            string first = _b.TriedWith is [var f, ..] ? f.Words : ""; if (_b.Showing) { Say($"{first} at {at}.", Ui.Good, "Now it's your turn."); Do("Try it (Enter)", () => _b.TryChance()); return; }
            Say(_b.TriedWith is [{ Cmd.SetsPackage: true }] ? $"{(x.Shown ? "That's it" : "You found it")}: {first}." : "You turned it around.", Ui.Good, "Now win it from the start."); return;
        }
        // It names what was pressed, so that nobody has to keep a list in the head.
        string did = _b.TriedWith switch { [{ Cmd.SetsPackage: true } one] => $"You pressed {one.Words}{(one.Tick > c.Last ? ", but too late" : "")}.", var all when all.All(o => !o.Cmd.SetsPackage) => "You pressed no package key.", var all => $"You gave {all.Count} orders. It takes one." };
        Say("Not yet.", Ui.Accent, $"{did} {_b.ChanceStill}"); Do("Try again (Enter)", () => _b.TryChance()); if (x.Tries >= 2) Do("Show me", () => _b.TryChance(true));
    }
    /// <summary>What matters most in colour, and the rest of the sentence under it.</summary>
    void Say(string lead, Color c, string rest, int size = 22)
    {
        var both = new VBoxContainer(); both.AddThemeConstantOverride("separation", 1); AddChild(both.With(Ui.Label(lead, size, c, true), Ui.Label(rest, 19, null, true)).Fill());
    }
    HBoxContainer? _do; void Do(string s, Action a) { if (_do == null) { AddChild(_do = new()); _do.AddThemeConstantOverride("separation", 8); } _do.AddChild(Ui.Btn(s, a, 20).Fill()); }
}
