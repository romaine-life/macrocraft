using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>A fight being played or replayed: the simulation clock, the camera and the HUD. Input is in BattleInput.cs.</summary>
public partial class BattleScreen : Node3D
{
    public readonly Scenario Sc; public World World = null!; public BattleView View = null!; public Recording Rec = null!;
    public bool Over => World.Winner >= 0; public bool Started, Replaying; public int ReplayAt;
    /// <summary>The clock stands still, whether for a pause, in a replay or for planning. Once it runs, the planning is over.</summary>
    public bool Paused { get => _paused; set { _paused = value; if (!value) _planning = false; } } bool _paused, _planning;
    /// <summary>The clock waits for the player's plan: somebody has just taken over and it has not run since. Orders count here, as they do before the start.</summary>
    public bool Planning => _paused && _planning;
    /// <summary>A pause stops the player too. There is all the time in the world to look, so none of it can be spent on orders.</summary>
    public bool Frozen => _paused && !_planning && Started && !Over && !Replaying;
    /// <summary>Whether the pause refuses an order. The player sees and hears it, so that nobody thinks the order was kept.</summary>
    public bool Waits() { if (!Frozen) return false; _hud.NotInAPause(); return true; }
    public Package?[] Slots = new Package?[4]; public Frame Now = null!; Frame _prev = null!, _older = null!;
    double _acc; bool _ended, _rush; float _speed = 1;
    /// <summary>This fight just gave the player a package.</summary>
    public bool Handed;
    /// <summary>This fight has never been lost before, so the result only gives a push in the right direction, if the fight has one and the player hasn't found it by himself.</summary>
    bool _firstLoss;
    /// <summary>Where the player took over from a replay, in seconds. A win from there is practice and is not counted.</summary>
    public float? TookOverAt;
    public Story? Story;
    /// <summary>In a replay the camera keeps the fighting in view until the player moves it.</summary>
    public bool Watching; public int Follow; V2? _glide; float _sinceLook;
    Overlay _over = null!; Hud _hud = null!; BasePanel? _base; public V2? Alert; public bool ShowRules;
    public readonly Dictionary<int, SquadWatch> Watches = new(); readonly HashSet<int> _wasHit = new(), _wasLosing = new(); double _saidAt = -9, _switchedAt = -9;

    /// <summary>Another go at the fight just played: it starts at once, with the advice beside it.</summary>
    public bool Again;
    /// <summary>The squads the player makes, for the next try.</summary>
    public SquadNumbers Numbers = null!;
    /// <summary>The enemy's waves, if this fight has them.</summary>
    public WaveWatch Waves = null!;

    public BattleScreen(Scenario s) { Sc = s; Groups = new(() => World.Tick); }

    public override void _Ready()
    {
        Profile.Went(Sc);
        AutoPlay.Battle = this; DealKeys(); World = Sc.Build(Profile.Tuning.Clone()); Rec = new(); Rec.Add(World); Now = _prev = _older = Rec.Frames[0];
        AddChild(View = new BattleView()); View.SetUp(Sc); View.Selected = Sel; View.Preview = Preview; View.PackageTint = Tint;
        OpenView(); AddChild(new SquadFlags(this)); Dress();
        Numbers = new(World); foreach (var c in Numbers.Start(Remembers ? Profile.I.Squads.GetValueOrDefault(Sc.Id) : null, Groups)) Give(c);
        Sel.UnionWith(Groups[Groups.Keys.OrderBy(g => (g + 9) % 10).FirstOrDefault(g => World.Units.Any(u => u.Kind.IsSoldier() && Groups[g].Contains(u.Id)), 1)]); Look(); // the first squad there is, with 0 as the tenth
        Waves = new(Sc, Profile.I.WavesSeen.GetValueOrDefault(Sc.Id)); Waves.See(Now); if (Remembers) foreach (var (p, ids) in Profile.StartWith(Sc, World, [.. Slots, .. Spare])) Give(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p));
        var layer = new CanvasLayer(); AddChild(layer); layer.AddChild(new GoalMarks(this)); layer.AddChild(_over = new Overlay(this)); layer.AddChild(new FlagWords(this)); layer.AddChild(_hud = new Hud(this)); if (LabNote.Has(Sc)) layer.AddChild(new LabNote(this)); layer.AddChild(new GoalBar(this)); layer.AddChild(new WhyPanel(this)); layer.AddChild(_note = new MouseNote(this)); if (Sc.Economy) layer.AddChild(_base = new BasePanel(this));
        FindMouse(); Invite(); if (Again) Begin();
    }
    public override void _ExitTree() { KeepChalk(); Sfx.Still = 0; Sfx.PlayPhrase(false); StopLooking(); _stopAsking?.Cancel(); Profile.Remember(this); if (Input.MouseMode == Input.MouseModeEnum.Confined) Input.MouseMode = Input.MouseModeEnum.Visible; }

    /// <summary>The frame the fight ended on. A little more is recorded, so the last clash can play out in the replay, and no more however long the result stays up.</summary>
    int _endAt = -1; const int Tail = 60; public int EndTick => _endAt < 0 ? World.Tick : _endAt;
    /// <summary>The last clash has played out, and what is left of the fight stands still behind the result.</summary>
    bool Settled => _endAt >= 0 && !Replaying && Rec.Frames.Count > _endAt + Tail;
    /// <summary>What the clock at the top says: it stops when the fight does.</summary>
    public int ClockTick => _endAt >= 0 ? Math.Min(Now.Tick, _endAt) : Now.Tick;
    /// <summary>What the bar at the top counts. It stops with the clock, so that it says the same as the result, whoever still falls in the last clash.</summary>
    public Frame Counted => _endAt >= 0 && Now.Tick > _endAt ? Rec.Frames[_endAt] : Now;
    public string Report() { HearNow(); return $"{Sc.Id} t={World.Time:0.0} winner={World.Winner} mine={World.Units.Count(u => u.Team == 0)} theirs={World.Units.Count(u => u.Team == 1)} selected={Sel.Count} packaged={World.Units.Count(u => u.Team == 0 && u.Package != null)}{Hands()}{(Story is { } s ? " story: " + string.Join(" / ", s.Lines) : "")}{ChanceReport()}"; }

    /// <summary>For scripted runs: what the hands are in the middle of, what whoever is selected was told to do, and the money.</summary>
    string Hands() => (Started ? "" : " briefing") + (Frozen ? " paused" : Planning ? " your move" : "") + (Replaying ? $" showing={Now.Tick * World.Dt:0.0}" : "") + (Aim == Cursor.None ? "" : $" aim={Aim}") + (_base?.Placing is { } k ? $" placing={k}" : "") + (Sc.Economy ? $" minerals={World.Minerals[0]:0}" : "") + $" orders={string.Join(",", World.Units.Where(u => Sel.Contains(u.Id)).Select(u => u.Order.Kind).Distinct())} on={string.Join(",", World.Units.Where(u => Sel.Contains(u.Id) && u.Kind.IsSoldier()).Select(u => u.Package?.Name ?? "Manual").Distinct())} given={World.Log.Count}{OutOfSight}";

    public void Begin() { Started = true; Paused = false; _hud.Refresh(); }
    /// <summary>Another go from the start. A whole game is too much to lose to one key, so there it asks first.</summary>
    public virtual void Retry()
    {
        if (!Sc.FullBase || !Started || Over) Afresh(true); else AskFirst("Start this game over?", $"You are {Hud.Clock(World.Time)} into it, and everything you built would be gone.", "Start over", () => Afresh(true), "Keep playing");
    }
    /// <summary>The same fight from the beginning: with its briefing, or for another go with the clock running at once.</summary>
    public virtual void Afresh(bool again = false) => Main.I.Fight(Sc, again);
    /// <summary>Stops the clock and asks before something that can't be taken back.</summary>
    protected void AskFirst(string what, string cost, string yes, Action go, string no = "Keep fighting") { bool was = Paused; Paused = true; Modal.Ask(this, what, cost, yes, no, go).Closed += () => Paused = was; }
    /// <summary>Once this fight has been won from the start: the one after it in its list, or that it was the last.</summary>
    (Scenario? Next, bool Last) After { get { var all = (ChallengesScreen.Has(Sc) ? Challenges.All : Campaign.All).ToList(); int at = all.FindIndex(x => x.Id == Sc.Id); return at < 0 || World.Winner != 0 || TookOverAt != null ? (null, false) : Profile.Onward(Sc, all, at); } }
    public Scenario? Next => After.Next; public bool WonLast => After.Last;
    /// <summary>What Enter does once a fight is over: onwards after a win, and straight back in after a loss. The retry key is always another go at this one.</summary>
    public virtual void GoOn() { if (EnterTries) TryChance(); else if (Next is { } n) Main.I.Fight(n); else if (WonLast) Main.I.Leave(); else if (SkirmishScreen.Onward(this) is { } up) up(); else Retry(); }
    /// <summary>Whether another try starts with the packages of the last one. Not where the start is chosen somewhere else.</summary>
    public virtual bool Remembers => !Sc.FullBase;
    /// <summary>What starting over is called here, if it means something else.</summary>
    public virtual string? AgainSays => null;
    /// <summary>Goes to another screen in the middle of things. A fight that counts asks first.</summary>
    public virtual void Depart(Action go) => go();
    /// <summary>A round of something bigger is under way: leaving it costs more than this one fight, and Depart says what.</summary>
    public virtual bool Counts => false;
    /// <summary>Where the lab leads back to, if not to its own front page.</summary>
    public virtual Action? Home => null;
    bool Running => Started && !Paused && !Covered && !Held;

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, .1); if (Covered != _covered) { _covered = Covered; if (_covered) LetGo(); else FindMouse(); } HoldMouse(); if (!_covered) Camera(dt);
        float speed = _speed * Profile.Tuning.GameSpeed * Ending(dt); bool run = Running && !Settled;
        if (run) _acc += dt * speed;
        // An order does not wait for the next step: the step is brought forward to this frame, and the clock pays the time back after.
        while (_acc >= World.Dt || (run && _rush && _acc >= 0 && !Replaying && !Over))
        {
            _acc -= World.Dt; _older = _prev; _prev = Now;
            if (Replaying) { if (ReplayAt + 1 < Rec.Frames.Count) { Now = Rec.Frames[++ReplayAt]; View.Play(Now, _speed <= 2); if (Groups.Show(ReplayAt)) LookBack(ReplayAt); else Look(); } else { Paused = true; _acc = 0; } }
            else
            {
                if (_hunt && World.Tick % 45 == 0) Hunt(); _rush = false; BeforeStep(); World.Step(); if (!_ended) Deeds.See(World); if (Sc.FullBase && World.Tick % KeepEvery == 0) _kept.Add(World.Fork(World.Map)); Now = Frame.Of(World, kept: true); if (_endAt < 0 || Rec.Frames.Count <= _endAt + Tail) Rec.Frames.Add(Now); View.Play(Now, true); if (!_ended) { Waves.See(Now); Numbers.See(World, Groups); Notice(); CountUnseen(); EchoStep(); }
                Sel.RemoveWhere(id => World.Get(id) == null); if (Kind is { } k && !Now.Units.Any(u => u.Kind == k && Sel.Contains(u.Id))) Kind = null;
                if (Over && !_ended) { _ended = true; _endAt = Rec.Frames.Count - 1; StrikeLast(); Rec.Names = Numbers.Names(World, Groups); End(); Profile.Ended(this); if (!Sc.FullBase) ThisFightCard.Last = new(Sc, World.Log.ToArray(), EndTick, World.T.Clone(), World.Winner == 0); }
            }
        }
        Hover(); View.Draw(_prev, Now, (float)Math.Clamp(_acc / World.Dt, -1, 1), run ? dt * speed : 0, Replaying || Over, _older); _over.QueueRedraw(); Hear(); _hud.Tick(_covered ? 0 : dt); Shown(); NoteLooks();
    }

    /// <summary>Hands an order to the battle. While the clock waits for a plan it is carried out at once, so the plan can be seen. A replay takes none, and neither does a fight that is over.</summary>
    public void Give(Command c)
    {
        if (Replaying || Over) return; if (Planning && Trying) Paused = false; /* The clock has waited for exactly this. */ Took(c); World.Issue(c); if (Running) { _rush = true; return; }
        World.Flush(); Now = Rec.Frames[^1] = Frame.Of(World);
    }

    public float CardTop => _hud.CardTop;
    /// <summary>In a whole game soldiers keep coming, so there each squad is counted from its last fight on.</summary>
    SquadWatch Watch() => new() { Forgets = Sc.FullBase };
    void Look() { foreach (int g in Groups.Keys) { if (!Watches.TryGetValue(g, out var w)) Watches[g] = w = Watch(); w.See(Now, Groups.Ever(g), World.T); } }
    /// <summary>The same for a moment that was not reached step by step: every squad's state has to be read from the seconds before it.</summary>
    void LookBack(int at) { Watches.Clear(); foreach (int g in Groups.Keys) { var w = Watches[g] = Watch(); for (int i = Math.Max(0, at - 120); i <= at; i++) w.See(Rec.Frames[i], Groups.Ever(g), World.T); } }
    /// <summary>Whether the player can see this place: it is in the window, and not behind the squads, the orders or the rules over them.</summary>
    public bool OnScreen(V2 p)
    {
        var v = GetViewport().GetVisibleRect().Size; var q = View.Screen(p); if (q.X < 20 || q.X > v.X - 20 || q.Y < 30) return false;
        return q.Y < (q.X > v.X - Grid.Edge - Grid.CardWide ? _hud.CardTop : v.Y - Grid.Shelf - Grid.TabTall);
    }

    /// <summary>Most of a squad was sent towards an enemy it could be fighting, has nothing in its package that shoots on the way, and is still walking. Backing off is not that, and walking on past them is.</summary>
    bool WalksIntoFire(int g)
    {
        int all = 0, walks = 0, into = 0; foreach (int id in Groups[g]) if (World.Get(id) is { } u) { all++; if (u.Order.Kind != OrderKind.Move || !u.Kind.IsSoldier() || u.S.Damage <= 0 || u.Package?.Reflexes.Any(r => r.On && r.Do is Act.Shoot or Act.ShootInRange or Act.ShootAhead or Act.ShootStraight) == true) continue; walks++; if (World.SeenBy(0).Any(e => e.Alive && V2.Distance(e.Pos, u.Pos) < 7 && V2.Dot(e.Pos - u.Pos, u.Order.Point - u.Pos) > 0)) into++; }
        if (walks * 2 <= all) _intoFire.Remove(g); else if (into * 2 > all) _intoFire.Add(g); return _intoFire.Contains(g);
    }
    readonly HashSet<int> _intoFire = new();

    /// <summary>Speaks up about squads in trouble that the player cannot see.</summary>
    void Notice()
    {
        Look(); double now = Time.GetTicksMsec() / 1000.0;
        foreach (int g in Groups.Keys)
        {
            var s = Watches[g].State; var away = Away(Watches[g]); bool hit = s.Hit && away != null, losing = s.Losing && away != null;
            if (hit) Alert = away;
            // Once when it starts and once if it goes badly, never a steady nag.
            if ((hit && !_wasHit.Contains(g) || losing && !_wasLosing.Contains(g)) && now - _saidAt > 1.5) { _saidAt = now; Sfx.Play("trouble", losing ? .8f : .6f); }
            if (s.Hit) _wasHit.Add(g); else _wasHit.Remove(g); if (s.Losing) _wasLosing.Add(g); else _wasLosing.Remove(g);
        }
        if (!_hints.Knows(KeyHints.Walk)) _hud.Hint(_hints.Walking(World.Dt, Groups.Keys.Count(g => WalksIntoFire(g) && Watches[g].State.Hit) > 0, Keys.Map.Cap("attack")));
        HearSwaps(now);
        // Workers and buildings have no number, but still need looking after.
        foreach (var e in Now.Events) if (e.Kind is EvKind.Hit && World.GetAny(e.Unit) is { Team: 0 } u && !Groups.Any(u.Id) && !OnScreen(e.A)) { Alert = e.A; if (now - _saidAt > 6) { _saidAt = now; bool home = (u.S.Building || u.Kind == UnitKind.Worker && !u.Scouting) && World.UnderAttack(0); Sfx.Play(home ? "besieged" : "trouble", home ? .85f : .6f); } }
    }

    protected virtual void BeforeStep() { }
    protected virtual void End()
    {
        bool won = World.Winner == 0; Story = Story.Of(Rec, World.T, World.Winner, World.Protect); World.TellGoal(Story); Handed = TookOverAt == null && Profile.ByHand(Sc); Sfx.Play(won ? "win" : "lose");
        if (TookOverAt == null) { Profile.Count(this, won); if (won) { FirstWin = Profile.I.Won.Add(Sc.Id); if (!Profile.I.Best.TryGetValue(Sc.Id, out var b) || World.Time < b) Profile.I.Best[Sc.Id] = World.Time; } else _firstLoss = Profile.I.LostTo.Add(Sc.Id); if (Sc.EnemyPlan != null) Profile.I.PlansSeen.Add(Sc.EnemyPlan.Name); EarnMarks(); Profile.Save(); }
        LookForChance(); Settle(); Ask(); _hud.ShowEnd(won); if (won && TookOverAt == null && !Trying) Farewell();
    }
    /// <summary>Escape on the result goes back to where the fight was chosen. A press meant for the fight that has just ended, or for its last blow, does not count.</summary>
    public void Back() { if (!Told || Time.GetTicksMsec() - _toldAt < 700) return; if (Home is { } home) home(); else Main.I.Leave(); }

    // ------------------------------------------------------------------ replay

    public void StartReplay(int at) { Replaying = Watching = true; Paused = false; Alert = null; Unsettle(); Follow = 0; Kind = null; Aim = Cursor.None; _glide = null; Sel.Clear(); _hud.Refresh(); Seek(at); LookAtAction(true); }
    public int TurnedAt => LastOne?.Last ?? Story?.TurnedAt ?? Rec.TurningPoint(World.Winner == 0 ? 1 : 0);
    public void GoToTurn() { Watching = true; Follow = 0; Seek(Math.Max(0, TurnedAt - (ChanceWords == null ? 30 : Before))); Paused = false; LookAtAction(true); }
    public void Seek(int at)
    {
        bool far = Math.Abs(at - ReplayAt) > 45; ReplayAt = Math.Clamp(at, 0, Rec.Frames.Count - 1); Now = Rec.Frames[ReplayAt]; _prev = _older = Rec.Frames[Math.Max(0, ReplayAt - 1)]; if (ReplayAt == 0) _prev = _older = Now; _acc = World.Dt * .999; View.Reset(); View.LayOut(Rec, ReplayAt, !View.OnlySeen);
        Groups.Show(ReplayAt); LookBack(ReplayAt); if (far && Watching) LookAtAction(true);
    }
    public void Step(int by) { Paused = true; Seek(ReplayAt + by); }
    public void PlayPause() { if (Paused && ReplayAt >= Rec.Frames.Count - 1) Seek(0); Paused = !Paused; }
    static readonly float[] Speeds = [.25f, .5f, 1, 2, 4];
    public void ChangeSpeed(int by) => _speed = Speeds[Math.Clamp(Array.IndexOf(Speeds, _speed) + by, 0, Speeds.Length - 1)];
    public void SetSpeed(float s) => _speed = s; public float Speed => _speed;

    void LookAtAction(bool now)
    {
        V2 to; int i = Follow == 0 ? -1 : Array.FindIndex(Now.Units, u => u.Id == Follow); if (Follow != 0 && i < 0) Follow = 0;
        if (i >= 0) to = Now.Units[i].Pos; else to = Story.Action(Rec, ReplayAt, 30, 60, new V2(View.Focus.X, View.Focus.Y - View.Zoom * .06f));
        to += new V2(0, View.Zoom * .06f); if (now) { View.Focus = new(to.X, to.Y); _glide = null; } else _glide = to;
    }

    /// <summary>A copy of a whole game every two minutes. Going back starts from the nearest one, or it would take seconds late in a long game.</summary>
    readonly List<World> _kept = new(); const int KeepEvery = 120 * World.Rate;
    /// <summary>Plays on from this moment of the replay, with the player back in charge.</summary>
    public void TakeOver()
    {
        if (!Replaying || BackToChance()) return;
        // Never from after the end: there would be nothing left to be in charge of.
        int at = Math.Min(ReplayAt, (_endAt < 0 ? Rec.Frames.Count - 1 : _endAt) - 1); if (at < 0) return;
        var near = _kept.FindLast(k => k.Tick <= at); var w = near == null ? World.Rerun(Sc, World.T, World.Log, at) : World.Rerun(near, World.Log, at); _kept.RemoveAll(k => k.Tick > at); var was = Rec.Frames[at];
        // Orders given while the clock stood still bring on what the fight itself does in that step, so the picture may show arrivals of it already.
        bool early = World.Log.Exists(c => c.Tick == at); if (!early && w.Units.Count != was.Units.Length || was.Units.Any(f => w.Get(f.Id) is { } u ? u.Pos != f.Pos : !early)) GD.PushError("Taking over did not land on the moment being watched.");
        if (!_going) w.Repack(was, World.Log); // The last chance gives the orders of that moment itself.
        World = w; Numbers.Back(at); Rec.Frames.RemoveRange(at + 1, Rec.Frames.Count - at - 1); Rec.Frames[at] = Now = _prev = _older = Frame.Of(w); _acc = 0; _speed = 1; _hunt = false; Story = null; _echo = null;
        if (_going && Lost is { } lost) Groups.Tell(lost.Search.Book.Squads, at); else Groups.Back(at); Groups.Revive(id => w.Get(id) != null); Replaying = Watching = _ended = _ownView = false; _along = null; _endAt = -1; Started = Paused = _planning = true; Follow = 0; Alert = null; Unsettle(); TookOverAt = w.Time; View.Reset(); View.LayOut(Rec, at, false); Sel.Clear(); Sel.UnionWith(Groups[1]); if (Sel.Count == 0) Sel.UnionWith(Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Id));
        LookBack(at);
        // The loss may have handed over a package since, or the player may have changed one. The others stay the very ones the units are on.
        DealKeys();
        _hud.Refresh(); _hud.Say("", 0); Sfx.Play("package"); // The amber plate says whose move it is.
    }

    // ------------------------------------------------------------------ camera

    /// <summary>Starts with every squad in view, and the base if there is one, clear of the panels and the briefing. If they stand too far apart for that, it is the first squad: zooming out for ones on another road would make everyone small for the whole fight. They sit left of the middle, since the enemy comes from the right.</summary>
    void OpenView()
    {
        var all = World.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); var first = World.StartGroups.TryGetValue(1, out var g1) ? all.Where(u => g1.Contains(u.Id)).ToList() : all; if (first.Count == 0) first = World.Units.Where(u => u.Team == 0).ToList(); if (first.Count == 0) return;
        var v = GetViewport().GetVisibleRect().Size; var room = new Rect2(40, 80, v.X - 80 - Grid.CardWide, v.Y - 80 - Grid.Shelf - Grid.TabTall - 30);
        // A base to defend belongs in the picture too, when it fits. A long gate only does from a little farther away.
        var home = Sc.Economy && World.Get(World.Protect) is { } depot ? all.Append(depot).ToList() : []; float near = Sc.Gates.Where(g => g.Long).Select(FarEnough).DefaultIfEmpty(27).Max();
        // On a clear day the enemy is in sight as well, so the view starts with both sides in it.
        var both = Sc.ClearDay ? World.Units.Where(u => u.Kind.IsSoldier()).ToList() : [];
        foreach (var us in new[] { both, home, all, first }) for (float zoom = us == home ? MathF.Max(29, near) : near; zoom <= MathF.Max(31, near); zoom += 1)
        {
            if (us.Count == 0) break; V2 lo = new(us.Min(u => u.Pos.X), us.Min(u => u.Pos.Y)), hi = new(us.Max(u => u.Pos.X), us.Max(u => u.Pos.Y));
            View.Zoom = View.ZoomTo = zoom; View.Focus = new(lo.X, lo.Y); View.PlaceCamera(0); var spot = new Vector2(v.X * .36f, room.GetCenter().Y); var g = View.Ground(spot); var mid = (lo + hi) / 2; View.Focus += new Vector2(mid.X - g.X, mid.Y - g.Y); View.PlaceCamera(0);
            if (us.All(u => room.HasPoint(View.Screen(u.Pos)) && room.HasPoint(View.Screen(u.Pos, 1.2f)))) { Uncover(room, near); return; }
        }
        var c = first.Aggregate(V2.Zero, (a, u) => a + u.Pos) / first.Count; View.Focus = new(c.X + 7, c.Y); View.Zoom = View.ZoomTo = near; View.PlaceCamera(0); Uncover(room, near);
    }

    /// <summary>Everybody of theirs who can be seen before the start. Some fights ask the player to look at them closely.</summary>
    public IEnumerable<UnitFrame> InSight => Now.Units.Where((u, i) => u.Team == 1 && Now.Seen[i]);
    /// <summary>What somebody takes up on the screen: himself and his gun, and for a captain his flag as well.</summary>
    public Rect2 Space(in UnitFrame u)
    {
        float r = u.Radius + .5f; Vector2 a = View.Screen(u.Pos - new V2(r, 0)), b = View.Screen(u.Pos + new V2(u.Captain ? 3.3f : r, 0)), top = View.Screen(u.Pos, u.Captain ? 5 : 1.4f); return new(a.X, top.Y, b.X - a.X, a.Y - top.Y + 8);
    }

    /// <summary>
    /// Moves the view so that nobody of theirs who is already in sight stands under the briefing, as long as the player's own squads stay in the picture too.
    /// Where they are too many for that, at least the captains do: their flags are what there is to read before the start. A view that shows them all stays as it is.
    /// It goes no farther than it has to: a squad on Kite backs away to the left from the first second, and with the picture in the middle of the room it was out of it after four.
    /// </summary>
    void Uncover(Rect2 room, float near)
    {
        room = room.GrowIndividual(0, 0, 14, 0); bool Shown(List<UnitFrame> who) => who.All(u => room.Encloses(Space(u))); var ours = Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList();
        foreach (var them in new[] { InSight.ToList(), InSight.Where(u => u.Captain).ToList() })
        {
            if (Shown(them)) return; var (was, zoomed) = (View.Focus, View.Zoom); var both = ours.Concat(them).ToList();
            for (float zoom = near; zoom <= 34; zoom += .5f)
            {
                View.Focus = was; View.Zoom = View.ZoomTo = zoom; View.PlaceCamera(0);
                for (int i = 0; i < 4; i++) { var all = both.Select(u => Space(u)).Aggregate((a, b) => a.Merge(b)); View.Focus += new Vector2(Out(all.Position.X, all.End.X, room.Position.X + 6, room.End.X - 28), Out(all.Position.Y, all.End.Y, room.Position.Y + 6, room.End.Y - 6)) / View.PixelsPerUnit * new Vector2(1, 1.2f); View.PlaceCamera(0); }
                if (Shown(both)) return;
            }
            View.Focus = was; View.Zoom = View.ZoomTo = zoomed; View.PlaceCamera(0);
        }
    }

    /// <summary>How far something from a to b sticks out of the room between low and high. Where it is too long for the room, both ends stick out alike.</summary>
    static float Out(float a, float b, float low, float high) => b - a > high - low ? (a + b - low - high) / 2 : b > high ? b - high : a < low ? a - low : 0;

    /// <summary>Scripted games have no hand on the mouse, so there the edges only work when a script asks for them.</summary>
    public static bool EdgesInScripts; bool Edges => Profile.I.EdgeScroll && (Main.Auto == null || EdgesInScripts);
    /// <summary>In full screen the mouse stays inside during a fight, or a second screen would swallow it at the edge. Settings changed on the way count at once.</summary>
    void HoldMouse()
    {
        var w = GetWindow(); var want = Edges && Main.Auto == null && w.HasFocus() && w.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
        if (Input.MouseMode != want) Input.MouseMode = want;
    }
    void Camera(float dt)
    {
        var d = Vector2.Zero; if (Keys.Down("left")) d.X--; if (Keys.Down("right")) d.X++; if (Keys.Down("up")) d.Y--; if (Keys.Down("down")) d.Y++;
        if (Edges && (GetWindow().HasFocus() || Main.Auto != null) && _dragFrom == null && _grab == null) { var v = GetViewport().GetVisibleRect().Size; var way = _edge.Way(new(v.X, v.Y), Clock); d += new Vector2(way.X, way.Y); }
        if (d != Vector2.Zero && !StillFighting) { Moved(); View.Focus += d.LimitLength(1) * dt * View.Zoom * 1.35f * Profile.I.Set.Scroll; }
        if (Replaying && Watching && (_sinceLook += dt) > .25f) { _sinceLook = 0; LookAtAction(false); }
        if (_clash is { } c) LastLook(c, dt);
        else if (_glide is { } g) { View.Focus = View.Focus.Lerp(new(g.X, g.Y), 1 - MathF.Exp(-dt * (Replaying ? 2.2f : 5))); if (!Replaying && View.Focus.DistanceTo(new(g.X, g.Y)) < .05f) _glide = null; }
        else GoAlong(dt);
        View.Zoom = Mathf.Lerp(View.Zoom, View.ZoomTo, 1 - MathF.Exp(-dt * 22));
    }
    /// <summary>The player moved the camera, so it is theirs.</summary>
    public void Moved() { Watching = false; Follow = 0; _glide = _clash = null; _ownView = true; }
    public void LookAt(V2 p) { Moved(); View.Focus = new(p.X, p.Y); }
    void CenterOn(IReadOnlySet<int> ids)
    {
        // A scattered squad has nothing at its middle, so look at the thick of it.
        var us = Now.Units.Where(u => ids.Contains(u.Id)).Select(u => u.Pos).ToList(); if (us.Count == 0) return;
        var m = SquadWatch.Thick(us)[0];
        // Whoever looks after a gate too long for one spot wants to see both its ends, clear of the panels.
        if (Sc.HasPost(m) && Sc.GateNear(m) is { Long: true } g && g.H > g.W) LookAlong(g, m.X); else LookOver(m); _ownView = false; _along = null;
    }
    /// <summary>Puts a place in the middle of what the panels leave free.</summary>
    void LookOver(V2 p) => LookAt(p + new V2(0, View.Zoom * .06f));

    // ------------------------------------------------------------------ packages at a glance

    /// <summary>Puts another package on a key, from the list. Only before the fight begins; after that an empty key says why nothing happened.</summary>
    public void ChooseFor(int slot)
    {
        string cap = Keys.Map.Cap("package" + (slot + 1)); if (!Sc.CanEdit) { No($"There's nothing on {cap} in this fight. It's for {HomeKeys.For[slot]}.", 3.5f); return; } if (Started) { No($"There's nothing on {cap}. You can fill it before a fight starts."); return; }
        PackagePicker.Open(this, $"Package on {cap}", Profile.Stays(Sc, slot), Slots[slot], p => PutOn(slot, p), Sc.Given, extra: ("Change the rules", "Opens your packages, where every rule can be edited.", PackagesScreen.Toggle));
    }
    void PutOn(int slot, Package? p)
    {
        var was = Slots[slot]; Profile.SetSlot(Sc, slot, p); DealKeys(); if (was == null || ReferenceEquals(Slots[slot], was)) return;
        // Whoever was on the old one goes along with the change.
        var ids = World.Units.Where(u => u.Team == 0 && ReferenceEquals(u.Package, was)).Select(u => u.Id).ToArray(); if (ids.Length > 0) Give(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: Slots[slot]));
    }

    readonly Dictionary<string, ulong> _touched = new();
    /// <summary>A key or tile was pressed: its tile lights up at once. In a pause nothing that gives an order does, or it would look as if the order had been taken.</summary>
    public void Touch(string id) { if (!Frozen || !(id is "manual" or "spare" or "attack" or "move" or "patrol" or "stop" or "hold" or "ability" || id.StartsWith("package") || id.StartsWith("train"))) _touched[id] = Time.GetTicksMsec(); }
    public float Glow(string id) => _touched.TryGetValue(id, out ulong t) ? Math.Max(0, 1 - (Time.GetTicksMsec() - t) / 220f) : 0;

    /// <summary>Distances to draw on the ground this frame, because the player is reading about them.</summary>
    public readonly List<(float Far, Color Tint)> Rulers = new(), SpotRulers = new();

    // Never amber, blue or orange: those mean "look here", ours and theirs.
    static Color[] Tints => Ui.Slots; public static readonly Color NoPackage = new("93a1ac");
    public static Color SlotTint(int i) => i < 0 ? NoPackage : Tints[i];
    /// <summary>The key a package just handed over is waiting on. Lit until the player presses it, because that press is what teaches what a package is.</summary>
    public int? PressThis => Sc.HandsFirst && !Over && Array.FindIndex(Slots, p => p != null) is var on and >= 0 && !Now.Units.Any(u => u.Team == 0 && u.Package != null) ? on : null;
    /// <summary>Which of the four keys a package is on, or -1.</summary>
    public int SlotOf(Package? p) { if (p == null) return -1; for (int i = 0; i < 4; i++) if (ReferenceEquals(Slots[i], p)) return i; for (int i = 0; i < 4; i++) if (Slots[i]?.Name == p.Name) return i; return -1; }
    public Color Tint(Package? p) => p == null ? NoPackage : SlotOf(p) is var i and >= 0 ? Tints[i] : new("cdd8df");

    // ------------------------------------------------------------------ how fast it answers

    /// <summary>When the last order was read, when the battle acted on it and when that was drawn, in microseconds. For measuring only.</summary>
    public ulong ReadAt, ActedAt, DrawnAt; int _waitTick = -1; /* Without a screen no picture ever comes, and asking for one twice is an error. */ bool _unseen;
    /// <summary>Off puts back the old behaviour, where an order waited for the next step. For measuring only.</summary>
    public static bool Snappy = true;
    void Shown()
    {
        if (!Snappy) _rush = false;
        if (_waitTick >= 0 && Now.Tick > _waitTick) { _waitTick = -1; ActedAt = Time.GetTicksUsec(); if (_unseen) return; _unseen = true; RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, Callable.From(() => { DrawnAt = Time.GetTicksUsec(); _unseen = false; }), (uint)ConnectFlags.OneShot); }
    }
    void Stamp() { ReadAt = Time.GetTicksUsec(); ActedAt = DrawnAt = 0; _waitTick = Now.Tick; if (!Snappy) _rush = false; }
}
