using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Setting up a whole game: who to face, how they open, and which plan your own base starts on.</summary>
public partial class SkirmishScreen : Control
{
    static Level _level = Level.Recruit; static Opening? _opening;
    public static void Go(Level l, Opening? o) { _level = l; _opening = o; Profile.I.SkirmishLevel = l.ToString(); Profile.I.SkirmishOpening = o?.ToString() ?? ""; Profile.Save(); Main.I.Fight(Skirmish.Make(l, o ?? (Opening)(GD.Randi() % 3))); }

    static readonly Rect2 Picture = new(BasePages.X(3), MenuScreen.Top, BasePages.Across(6), MenuScreen.BodyTall);
    readonly BaseStage _stage = new(); readonly Control _page = new() { MouseFilter = MouseFilterEnum.Ignore }, _left = new() { MouseFilter = MouseFilterEnum.Ignore }, _base = new() { MouseFilter = MouseFilterEnum.Ignore }; readonly PanelContainer _right = new(); readonly VBoxContainer _words = new();
    readonly Label _clock = Ui.Label("", 22), _doing = Ui.Label("", 18), _note = Ui.Label("", 17, new("b4bfc7")); readonly ColorRect _dark = new() { Color = Ui.Ink, MouseFilter = MouseFilterEnum.Ignore };
    // Until the table is set, which takes a busy PC some seconds, the whole ground is shown large instead of nothing.
    Control _far = null!, _near = null!; readonly Label _where = Ui.Label("The ground: both bases, and the minerals nobody has taken yet.", 18, new("b4bfc7"));
    Scenario _sc = null!; Button _go = null!;

    public override void _Ready()
    {
        // Starts from what was chosen last time.
        if (Enum.TryParse(Profile.I.SkirmishLevel, out Level last)) _level = last; _opening = Enum.TryParse(Profile.I.SkirmishOpening, out Opening first) ? first : null; _sc = Skirmish.Make(Level.Recruit, Opening.Steady);
        this.Full(); Theme = Ui.Theme; _stage.Middle = Picture.GetCenter() - new Vector2(MenuScreen.Wide, MenuScreen.Tall) / 2; AddChild(_stage); AddChild(_page.Middle());
        _page.With(_dark.At(Picture.Position.X, Picture.Position.Y, Picture.Size.X, Picture.Size.Y), new MenuFrame(Picture, MenuScreen.Bar, MenuScreen.Base).Full(), _left, _right, _base);
        BasePages.Bar(_page, "Skirmish", "A whole game. You both start with a depot and six workers.", "Destroy every depot they have before they do it to you.", ("Build plans", Keys.Map.Cap("orders"), Plans, "Read and change what your base does by itself."), ("Packages", "F4", PackagesScreen.Toggle, "Read and change how your squads fight."), ("Controls", "F1", () => Main.I.OpenSheet(Sheet.Controls()), "Every key and what it does."), ("Main menu", "Esc", Main.I.ShowMenu, ""));
        const float big = 620; _far = new BaseMap(_sc).At(Picture.GetCenter().X - big / 2, Picture.GetCenter().Y - big * .32f - 16, big, big * .64f); _near = new BaseMap(_sc).At(Picture.End.X - 24 - 250, Picture.End.Y - 24 - 160, 250, 160);
        _where.HorizontalAlignment = HorizontalAlignment.Center; _page.With(_far, _where.At(Picture.Position.X, Picture.GetCenter().Y + big * .32f, Picture.Size.X, 26), _clock.At(Picture.Position.X + 24, Picture.Position.Y + 16, 200, 30), _near, _doing.At(Picture.Position.X + 24, Picture.End.Y - 70, Picture.Size.X - 320, 26), _note.At(Picture.Position.X + 24, Picture.End.Y - 43, Picture.Size.X - 320, 26));
        _right.At(BasePages.X(9), MenuScreen.Top, BasePages.Across(3), MenuScreen.BodyTall); var pad = new MarginContainer(); foreach (var m in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + m, 14); pad.AddThemeConstantOverride("margin_top", 8); pad.AddThemeConstantOverride("margin_bottom", 12); _right.AddChild(pad); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 14); pad.AddChild(v);
        _words.SizeFlagsVertical = SizeFlags.ExpandFill; _words.AddThemeConstantOverride("separation", 0); _go = MenuParts.Go(Begin, 0, 86, () => ("Start", "Enter", true, 0)); _go.SetMeta("says", "Start"); v.With(_words, _go); Build(); AddChild(new OnKeys(Build));
    }
    void Begin() => Go(_level, _opening);
    void Plans() => PlanScreen.Open(_sc, Build);
    public override void _Process(double d) { _clock.Text = _stage.Caption.Clock; _doing.Text = _stage.Caption.Doing; _dark.Color = Ui.Ink with { A = _stage.Cover }; _far.Modulate = _where.Modulate = new(1, 1, 1, _stage.Cover); _near.Modulate = _clock.Modulate = _doing.Modulate = _note.Modulate = new(1, 1, 1, 1 - _stage.Cover); _go.QueueRedraw(); }

    /// <summary>What an enemy of this kind sends at you.</summary>
    static readonly Dictionary<Level, List<UnitKind>> Sends = Enum.GetValues<Level>().ToDictionary(l => l, l => Skirmish.Enemy(l, Opening.Steady).Lines.Where(x => x.Do == PlanAct.Train && x.Make.IsSoldier()).Select(x => x.Make).Distinct().OrderBy(k => (int)k).ToList());
    /// <summary>The first things an opening makes, workers left out unless they are the point of it.</summary>
    static List<UnitKind> Begins(Opening o) => o switch { Opening.Rush => [UnitKind.Barracks, UnitKind.Brawler, UnitKind.Rifle, UnitKind.Barracks], Opening.Greedy => [UnitKind.Worker, UnitKind.Depot, UnitKind.Barracks, UnitKind.Worker], _ => [UnitKind.Barracks, UnitKind.Rifle, UnitKind.Tower, UnitKind.Depot] };

    void Build()
    {
        _left.Clear(); _base.Clear(); _words.Clear(); float across = BasePages.Across(3), at = MenuScreen.Top; var f = ThemeDB.FallbackFont;

        // Who you face.
        _left.With(Skin.Cap("Who you face").At(BasePages.X(0), at), Ui.Label("They all earn and pay just what you do. The better ones have better plans and packages.", 17, Ui.Dim, true).At(BasePages.X(0), at + 26, across, 50)); at += 86; float tall = (MenuScreen.Base - 16 - at - 16) / 3;
        foreach (var l in Enum.GetValues<Level>())
        {
            var (b, face) = MenuParts.Plate(l.ToString(), () => { _level = l; Build(); }, across, tall); MenuParts.Stand(b, l == _level, false); _left.AddChild(b.At(BasePages.X(0), at, across, tall)); at += tall + 8; bool won = Profile.I.Won.Contains(Skirmish.Id(l)); string best = !won ? Profile.I.LostTo.Contains(Skirmish.Id(l)) ? "Lost" : "" : Profile.I.Best.TryGetValue(Skirmish.Id(l), out float t) ? PlanText.Clock(t) : "Won";
            var about = Ui.Label(Skirmish.Describe(l), 17, Ui.Dim.Lightened(.12f), true); about.AddThemeConstantOverride("line_spacing", 0); face.With(Ui.Label(l.ToString(), 27, l == _level ? Ui.Accent : null).At(24, 12), about.At(24, 50, across - 48, 72));
            face.Draw += () =>
            {
                float w = MenuParts.Width(f, best, 17); if (best != "") face.DrawString(f, new(across - 24 - w, 34), best, HorizontalAlignment.Left, -1, 17, won ? Ui.Text : Ui.Bad); if (won) IconBtn.Paint(face, Glyph.Tick, new(across - 24 - w - 14, 28), 6, Ui.Good); var kinds = Sends[l]; float size = MathF.Min(62, (across - 48 + 6) / kinds.Count - 6); BasePages.Faces(face, new(24, tall - 16 - size), kinds, 1, size);
            };
        }

        // How they open.
        float x = BasePages.X(0), y = MenuScreen.Base; var head = Skin.Cap("How they open"); _base.AddChild(head.At(x, y + 13)); float used = head.GetCombinedMinimumSize().X + 14; var sub = Ui.Label("Each opening has another it does badly against.", 17, Ui.Dim); _base.AddChild(sub.At(x + used, y + 12)); used += sub.GetCombinedMinimumSize().X + 14; _base.AddChild(new Hairline(Ui.Line).At(x + used, y + 25, BasePages.Across(12) - used, 2));
        foreach (Opening? o in new Opening?[] { Opening.Rush, Opening.Greedy, Opening.Steady, null })
        {
            string name = o?.ToString() ?? "Surprise me"; const float high = 152; var (b, face) = MenuParts.Plate(name, () => { _opening = o; Build(); }, across, high); MenuParts.Stand(b, o == _opening, false); _base.AddChild(b.At(x, y + 48, across, high)); x += across + MenuScreen.Gap; bool on = o == _opening;
            face.With(Ui.Label(name, 24, on ? Ui.Accent : null).At(20, 10), Ui.Label(o is { } a ? Skirmish.Describe(a, _level) : "Send a scout, or find out the hard way.", 17, Ui.Dim.Lightened(.12f), true).At(20, 46, across - 40, 48)); if (o is { } first) face.Draw += () => BasePages.Faces(face, new(20, high - 56), Begins(first), 1, 42, true);
        }
        var line = Ui.Label($"Up and down choose who   ·   Left and right choose how   ·   {Keys.Map.Cap("plan1")}, {Keys.Map.Cap("plan2")}, {Keys.Map.Cap("plan3")} and {Keys.Map.Cap("byhand")} choose your plan   ·   Enter starts   ·   Esc goes back to the main menu", 17, MenuParts.Shut); line.HorizontalAlignment = HorizontalAlignment.Center; _base.AddChild(line.At(BasePages.X(0), MenuScreen.Tall - 38, BasePages.Across(12), 26));

        // Your own plan.
        var plans = Profile.PlansFor(_sc); int now = Profile.PlanOn(_sc); var mine = now >= 0 ? plans[now] : null; void Space(float h) => _words.AddChild(new Control { CustomMinimumSize = new(0, h) }); float wide = across - 56;
        _words.AddChild(MenuParts.Small("Your build plan", Ui.Accent)); Space(4); string title = mine?.Name ?? "By hand"; _words.AddChild(Ui.Label(title, MenuParts.Fit(Ui.Heading, title, wide, 46))); var what = Ui.Label(mine?.Note ?? "No plan. You order every worker, soldier and building yourself.", 18, null, true); what.CustomMinimumSize = new(0, 54); what.AddThemeConstantOverride("line_spacing", 0); _words.AddChild(what); Space(12);
        var keys = new GridContainer { Columns = 2 }; keys.AddThemeConstantOverride("h_separation", 8); keys.AddThemeConstantOverride("v_separation", 8); _words.AddChild(keys); float half = (wide - 8) / 2; for (int i = 0; i < 3; i++) if (plans[i] is { } p) { int k = i; keys.AddChild(BasePages.Choice(p.Name, "", () => Pick(k), now == k, half, Keys.Map.Cap("plan" + (i + 1)))); } keys.AddChild(BasePages.Choice("By hand", "", () => Pick(-1), mine == null, half, Keys.Map.Cap("byhand")));
        Space(10); _words.AddChild(Ui.Btn($"Read and change plans ({Keys.Map.Cap("orders")})", Plans, 18)); Space(18); _words.AddChild(new Hairline(Ui.Line)); Space(14);
        Row("To win", "Destroy every depot they have."); Row("Room", $"A depot feeds {Profile.Tuning.PeoplePerDepot:0} people, workers too."); Row("Minerals", "They run out. Put your next depot beside a fresh patch."); Row("Your job", mine == null ? "Everything: the base, the army and overtime." : "The plan runs the base. Moving the army and ordering overtime are up to you.");
        _note.Text = mine == null ? $"Your base by hand, {8} times as fast." : $"Your base run by {mine.Name}, {8} times as fast."; _stage.Show(mine, _level);
        void Row(string name, string says) { var l = Ui.Label(name, 17, MenuParts.Shut); l.CustomMinimumSize = new(92, 0); l.SizeFlagsVertical = SizeFlags.ShrinkBegin; var t = Ui.Label(says, 17, null, true).Fill(); t.AddThemeConstantOverride("line_spacing", 0); var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 0); _words.AddChild(r.With(l, t)); Space(6); }
    }
    void Pick(int plan) { Profile.SetPlanOn(_sc, plan); Build(); }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k || Modal.Top != null) return; var view = GetViewport(); string? id = new[] { "plan1", "plan2", "plan3", "byhand", "orders" }.FirstOrDefault(a => Keys.Map[a] == Keys.Name(k));
        if (id == "orders") Plans(); else if (id == "byhand") Pick(-1); else if (id != null) { int i = id[^1] - '1'; if (Profile.PlansFor(_sc)[i] != null) Pick(i); }
        else switch (k.Keycode)
        {
            case Key.Up or Key.Down: _level = (Level)Math.Clamp((int)_level + (k.Keycode == Key.Down ? 1 : -1), 0, 2); Build(); break;
            case Key.Left or Key.Right: { int o = Math.Clamp((_opening is { } was ? (int)was : 3) + (k.Keycode == Key.Right ? 1 : -1), 0, 3); _opening = o == 3 ? null : (Opening)o; Build(); break; }
            case Key.Enter or Key.KpEnter: view.SetInputAsHandled(); Sfx.Play("click"); Begin(); return; case Key.Escape: view.SetInputAsHandled(); Main.I.ShowMenu(); return; default: return;
        }
        Sfx.Play("hover"); view.SetInputAsHandled();
    }

    /// <summary>The ground a skirmish is fought on: both bases, and the minerals nobody has taken yet.</summary>
    sealed partial class BaseMap : Control
    {
        readonly Scenario _s; public BaseMap(Scenario s) { _s = s; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            float k = Size.X / _s.Width; Vector2 P(System.Numerics.Vector2 p) => new Vector2(p.X, p.Y) * k; var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; void Name(Vector2 at, string t) { float z = font.GetStringSize(t, HorizontalAlignment.Left, -1, 17).X; DrawString(font, at + new Vector2(at.X < Size.X / 2 ? -6 : 6 - z, -12), t, HorizontalAlignment.Left, -1, 17, Colors.White); } // Away from the minerals, which lie on the outer side.
            DrawRect(new(Vector2.Zero, Size), new Color("0a0e12") with { A = .88f }); foreach (var w in _s.Walls) DrawRect(new(P(new(w.X, w.Y)), new Vector2(w.W, w.H) * k), new("6d6a60")); foreach (var m in _s.Minerals) DrawCircle(P(m), 2, new("7fd4e6"));
            foreach (var d in _s.Sites)
            {
                var at = P(d); int team = _s.Squads.FirstOrDefault(q => q.Kind == UnitKind.Depot && new System.Numerics.Vector2(q.X, q.Y) == d)?.Team ?? -1; var c = team == 0 ? Ui.Mine : team == 1 ? Ui.Theirs : Ui.Dim with { A = .8f };
                if (team >= 0) { DrawRect(new(at - new Vector2(6, 6), new(12, 12)), c); Name(at, team == 0 ? "You" : "Them"); } else DrawArc(at, 6, 0, MathF.Tau, 24, c, 1.6f, true);
            }
            foreach (var r in new Rect2[] { new(0, 0, Size.X, 2), new(0, Size.Y - 2, Size.X, 2), new(0, 0, 2, Size.Y), new(Size.X - 2, 0, 2, Size.Y) }) DrawRect(r, Ui.Line);
        }
    }

    /// <summary>What Enter does when a whole game is over: after a win against anybody but a General, somebody better. Null means the same again.</summary>
    public static Action? Onward(BattleScreen b) => b.Sc.FullBase && b.Over && b.World.Winner == 0 && Enum.TryParse(Profile.I.SkirmishLevel, out Level l) && l < Level.General ? () => Go(l + 1, null) : null;

    /// <summary>The card at the end of a whole game: how both bases did, and what the enemy was up to.</summary>
    public static PanelContainer End(BattleScreen b, bool won)
    {
        const float wide = 760; var w = b.World; var v = new VBoxContainer { CustomMinimumSize = new(wide, 0) }; v.AddThemeConstantOverride("separation", 0); void Space(float h) => v.AddChild(new Control { CustomMinimumSize = new(0, h) }); void Line() { Space(14); v.AddChild(new Hairline(Ui.Line)); Space(14); } string level = Enum.TryParse(Profile.I.SkirmishLevel, out Level l) ? l.ToString() : "";
        v.AddChild(new HBoxContainer().With(MenuParts.Small(level == "" ? "Skirmish" : $"Against a {level}", MenuParts.Steel).Fill(), Ui.Label(PlanText.Clock(w.Time), 18, Ui.Dim))); Space(2); v.With(Ui.Label(won ? "Won" : "Lost", 48, won ? Ui.Good : Ui.Bad), Ui.Label(w.Bases[1].GaveUp ? "They gave up. Hardly anybody was left to fight for them." : w.Has(UnitKind.Depot, won ? 1 : 0) ? won ? "They had nobody left, and no minerals for a worker." : "You had nobody left, and no minerals for a worker." : won ? "Their last depot fell." : "Your last depot fell.", 19)); Line();
        var g = new GridContainer { Columns = 3 }; g.AddThemeConstantOverride("h_separation", 0); g.AddThemeConstantOverride("v_separation", 5); v.AddChild(g); var (us, them) = (w.Bases[0], w.Bases[1]);
        void Row(string name, string a, string c) { var cells = new[] { Ui.Label(name, 18, Ui.Dim.Lightened(.12f)), Ui.Label(a, 19, Ui.Mine.Lightened(.5f)), Ui.Label(c, 19, Ui.Theirs.Lightened(.45f)) }; for (int i = 0; i < 3; i++) { cells[i].CustomMinimumSize = new(i == 0 ? 320 : 220, 0); if (i > 0) cells[i].HorizontalAlignment = HorizontalAlignment.Right; g.AddChild(cells[i]); } }
        foreach (var (t, c, i) in new[] { ("", Ui.Dim, 0), ("You", Ui.Mine.Lightened(.35f), 1), ("Them", Ui.Theirs.Lightened(.3f), 2) }) { var h = MenuParts.Small(t, c); h.CustomMinimumSize = new(i == 0 ? 320 : 220, 0); if (i > 0) h.HorizontalAlignment = HorizontalAlignment.Right; g.AddChild(h); }
        Row("Minerals brought in", $"{us.Mined:0}", $"{them.Mined:0}"); Row("Left unspent", $"{w.Minerals[0]:0}", $"{w.Minerals[1]:0}"); Row("Trained", $"{us.UnitsMade}", $"{them.UnitsMade}"); Row("Soldiers lost", $"{us.SoldiersLost}", $"{them.SoldiersLost}"); Row("Workers lost", $"{us.WorkersLost}", $"{them.WorkersLost}"); Line();
        if (Advice(w, won) is { } tip) { var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); v.AddChild(row.With(new ColorRect { Color = Ui.Accent, CustomMinimumSize = new(4, 0) }, Ui.Label(tip, 20, null, true).Fill())); Space(12); }
        v.AddChild(Ui.Label($"Their plan: {b.Sc.EnemyPlan!.Name}. {b.Sc.EnemyPlan.Note}", 18, Ui.Dim, true)); Space(18);
        // One amber button, and Enter does the same. After a win that is somebody better.
        var on = Onward(b); string says = on != null ? $"Face a {l + 1}" : "Play again"; var go = MenuParts.Go(on ?? b.Retry, 0, 72, () => (says, "Enter", true, 0)); go.SetMeta("says", says); v.AddChild(go.Fill()); Space(12); var others = new HBoxContainer(); v.AddChild(others); if (on != null) others.AddChild(Ui.Btn($"Play again ({Keys.Map.Cap("restart")})", b.Retry, 18).Fill());
        others.With(Ui.Btn("Read their plan", () => Read(b, b.Sc.EnemyPlan), 18).Fill(), Ui.Btn("Watch replay", () => b.StartReplay(0), 18).Fill(), Ui.Btn("New game", () => Main.I.Show(new SkirmishScreen()), 18).Fill(), Ui.Btn("Leave (Esc)", Main.I.ShowMenu, 18).Fill()); var pad = new MarginContainer(); foreach (var (side, m) in new[] { ("left", 12), ("right", 12), ("top", 4), ("bottom", 8) }) pad.AddThemeConstantOverride("margin_" + side, m); return new PanelContainer().With(pad.With(v));
    }
    /// <summary>The one thing that would have helped most, going by the numbers. It never asks for what the player's plan did anyway.</summary>
    static string? Advice(World w, bool won)
    {
        var (us, them) = (w.Bases[0], w.Bases[1]); float left = w.Minerals[0]; int rifles = (int)(left / w.T[UnitKind.Rifle].Cost); if (won) return left > 500 ? $"You still had {left:0} minerals. Spent sooner, that is {rifles} more rifles and a quicker win." : null;
        if (left > 400) return $"{left:0} minerals were never spent. That is {rifles} rifles who never fought."; if (w.Time < 330) return "They came early. A tower by the minerals and your first soldiers close to home buy you time.";
        if (us.SoldiersLost > 14 && us.SoldiersLost > them.SoldiersLost * 1.6f) return $"You lost {us.SoldiersLost} soldiers for {them.SoldiersLost} of theirs. A few at a time lose to many. Wait until a dozen are together, or let them come to your towers.";
        if (them.Mined > us.Mined * 1.25f) return $"They brought in {them.Mined / us.Mined * 100 - 100:0}% more minerals than you. A second depot sooner, or overtime at your depot, closes that gap.";
        bool Does(Func<PlanLine, bool> f) => us.PlanOn && us.Plan?.Lines.Exists(l => l.On && f(l)) == true; bool tower = Does(l => l.Do == PlanAct.Build && l.Make == UnitKind.Tower), run = Does(l => l.Do == PlanAct.HideWorkers);
        if (us.WorkersLost > 9 && !(tower && run)) return $"You lost {us.WorkersLost} workers. " + (run ? "A tower by the minerals helps." : tower ? "The line that makes workers run from the enemy helps." : "A tower by the minerals helps, and so does the line that makes workers run from the enemy.");
        return "You had as much to spend as they did, so it was lost in the fighting. The replay shows which package let you down.";
    }
    static void Read(Node host, BuildPlan p)
    {
        var m = new Modal(p.Name, p.Note, 760); var list = new VBoxContainer().Fill(); list.AddThemeConstantOverride("separation", 5); var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 14); m.Body.AddChild(new ScrollContainer { CustomMinimumSize = new(0, 480), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad.With(list)));
        for (int i = 0; i < p.Lines.Count; i++) list.AddChild(Ui.Label($"{i + 1}.  {PlanText.Describe(p.Lines[i])}", 18, PlanText.IsArmyOrder(p.Lines[i].Do) ? new("ffab8f") : null, true));
        m.Body.AddChild(new HBoxContainer().With(Ui.Btn("Copy it to my plans", () => { var c = PlanEditor.Copy(p); m.Close(); BasePanel.Now?.Say($"Saved as {c.Name}."); }, 19, "Without the lines that move an army. That part stays yours."))); m.On(host);
    }
}
