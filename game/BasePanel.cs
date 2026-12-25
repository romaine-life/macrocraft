using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Minerals, training buttons for the selected buildings, and the standing orders list. Only present in fights with a base.</summary>
public partial class BasePanel : Control
{
    readonly BattleScreen _b; readonly Label _money = Ui.Label("", 26, Ui.Accent); readonly HBoxContainer _train = new(); readonly VBoxContainer _orders = new(); PanelContainer _ordersBox = null!, _trainBox = null!; string _trainFor = ""; readonly List<StandingOrder> _list; CheckButton _on = null!; readonly List<(Label L, StandingOrder O)> _lines = new();
    public static readonly (Key Key, UnitKind Kind)[] Keys = [(Key.Z, UnitKind.Rifle), (Key.X, UnitKind.Brawler), (Key.C, UnitKind.Shieldbearer), (Key.V, UnitKind.Lobber)];
    static readonly Dictionary<string, List<StandingOrder>> Remembered = new();

    public BasePanel(BattleScreen b)
    {
        _b = b; _list = (Remembered.TryGetValue(b.Sc.Id, out var r) ? r : b.World.Standing).Select(x => x.Clone()).ToList();
    }

    public override void _Ready()
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme;
        _money.Position = new(20, 66); AddChild(_money);
        _trainBox = new PanelContainer { Visible = false }; AddChild(_trainBox.With(_train)); _trainBox.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); _trainBox.GrowHorizontal = GrowDirection.Both; _trainBox.GrowVertical = GrowDirection.Begin; _trainBox.OffsetBottom = _trainBox.OffsetTop = -104;
        _ordersBox = new PanelContainer { CustomMinimumSize = new(470, 0), Position = new(16, 112), Visible = false }; AddChild(_ordersBox.With(_orders)); Build(); if (_list.Count > 0) Send();
    }

    public void Toggle() { _ordersBox.Visible = !_ordersBox.Visible; Sfx.Play("click"); }

    void Send() { Remembered[_b.Sc.Id] = _list.Select(x => x.Clone()).ToList(); _b.World.Issue(new(0, OrderKind.Idle, [], Standing: _list.Select(x => x.Clone()).ToList())); }

    void Build()
    {
        _orders.Clear(); _lines.Clear(); _on = new CheckButton { Text = "Standing orders", ButtonPressed = _b.World.StandingOn, FocusMode = FocusModeEnum.None }; _on.Toggled += v => _b.World.Issue(new(0, OrderKind.Idle, [], StandingOn: v)); _orders.AddChild(_on);
        _orders.AddChild(Ui.Label("Checked from the top. The first one we can afford is trained.", 15, Ui.Dim, true));
        for (int i = 0; i < _list.Count; i++)
        {
            var o = _list[i]; int at = i; var line = Ui.Label(o.Describe(), 17, null, true); line.CustomMinimumSize = new(430, 0); _lines.Add((line, o)); _orders.AddChild(line);
            var pick = new OptionButton { FocusMode = FocusModeEnum.None }; var kinds = World.FromBarracks.Append(UnitKind.Worker).ToArray(); foreach (var k in kinds) pick.AddItem(k.ToString()); pick.Selected = Array.IndexOf(kinds, o.Make); pick.ItemSelected += n => { o.Make = kinds[n]; Changed(); };
            var row = new HBoxContainer(); row.With(pick, Slide("at", 25, 500, 25, o.AtMinerals, v => o.AtMinerals = v), Slide("up to", 1, 40, 1, o.UpTo, v => o.UpTo = v), Slide("after", 0, 170, 5, o.After, v => o.After = v)); _orders.AddChild(row);
            var row2 = new HBoxContainer(); row2.With(Ui.Btn("Move up", () => { if (at > 0) { (_list[at - 1], _list[at]) = (_list[at], _list[at - 1]); Send(); Build(); } }, 14), Ui.Btn("Remove", () => { _list.RemoveAt(at); Send(); Build(); }, 14)); _orders.AddChild(row2); _orders.AddChild(new HSeparator());
        }
        _orders.AddChild(Ui.Btn("Add an order", () => { _list.Add(new()); Send(); Build(); }, 17));
        void Changed() { foreach (var (l, o) in _lines) l.Text = o.Describe(); Send(); }
        VBoxContainer Slide(string name, float min, float max, float step, float val, Action<float> set)
        {
            var l = Ui.Label($"{name} {val:0}", 14, Ui.Dim); var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = val, CustomMinimumSize = new(92, 18), FocusMode = FocusModeEnum.None }; s.ValueChanged += v => { set((float)v); l.Text = $"{name} {v:0}"; Changed(); };
            var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 2); return v.With(l, s);
        }
    }

    public bool Press(Key k)
    {
        if (k == Key.F3) { Toggle(); return true; }
        var b = Selected(); if (b.Count == 0) return false; foreach (var (key, kind) in Options(b)) if (key == k) { Train(kind); return true; }
        return false;
    }
    List<UnitFrame> Selected() => _b.Now.Units.Where(u => u.Team == 0 && u.Kind >= UnitKind.Depot && _b.Sel.Contains(u.Id)).ToList();
    static IEnumerable<(Key, UnitKind)> Options(List<UnitFrame> b) => b.Any(u => u.Kind == UnitKind.Barracks) ? Keys : [(Key.Z, UnitKind.Worker)];
    void Train(UnitKind k) { if (_b.Now.Minerals < _b.World.T[k].Cost) { Sfx.Play("manual", .6f); return; } _b.World.Issue(new(0, OrderKind.Idle, Selected().Select(u => u.Id).ToArray(), Train: k)); Sfx.Play("click"); }

    public override void _Process(double d)
    {
        var f = _b.Now; int workers = f.Units.Count(u => u.Kind == UnitKind.Worker); _money.Text = $"{f.Minerals:0} minerals   {workers} workers"; Visible = !_b.Replaying || _money.Visible; var sel = Selected(); _trainBox.Visible = sel.Count > 0 && !_b.Replaying && !_b.Over;
        string id = string.Join(",", sel.Select(u => u.Id)); if (id != _trainFor) { _trainFor = id; _train.Clear(); if (sel.Count > 0) foreach (var (key, kind) in Options(sel)) _train.AddChild(Ui.Btn($"{key}  {kind}  {_b.World.T[kind].Cost:0}", () => Train(kind), 17)); _train.AddChild(Ui.Label("", 16, Ui.Dim)); }
        if (sel.Count > 0 && _train.GetChildCount() > 0 && _train.GetChild(_train.GetChildCount() - 1) is Label l) l.Text = string.Join("   ", sel.Where(u => u.Making > 0).Select(u => $"{u.MakingKind} {u.MakeShare * 100:0}%" + (u.Making > 1 ? $" +{u.Making - 1}" : "")));
    }
}
