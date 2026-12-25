using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What happened and why, in a sentence or two and one line per squad. Why comes a moment later than the rest, because it is found by playing the fight again.</summary>
public partial class EndPanel : PanelContainer
{
    readonly BattleScreen _b; readonly bool _won; public EndPanel(BattleScreen b, bool won) { _b = b; _won = won; _see = Ui.Btn("Watch replay", () => { _b.StartReplay(0); if (!_won) _b.GoToTurn(); }, 20); }
    readonly VBoxContainer _lines = new() { CustomMinimumSize = new(0, 62) }, _advice = new(); readonly Button _see; bool _waiting;
    static readonly (string Name, Color C)[] Did = [("fighting", new("7cc576")), ("moving", new("6fa8dc")), ("backing off", new("d9b64a")), ("waiting", new("62707b"))];

    public override void _Ready()
    {
        var pad = new MarginContainer(); foreach (var side in new[] { "left", "right", "top", "bottom" }) pad.AddThemeConstantOverride("margin_" + side, 10); AddChild(pad); var s = _b.Story!; var v = new VBoxContainer { CustomMinimumSize = new(900, 0) }; v.AddThemeConstantOverride("separation", 12);
        var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", 18); int left = _b.World.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()); head.With(Ui.Label(_won ? "Won" : "Lost", 44, _won ? Ui.Good : Ui.Bad));
        var facts = Ui.Label($"{_b.Sc.Title}   {Hud.Clock(_b.Now.Tick * World.Dt)}   {(left == 0 ? "nobody left" : left == 1 ? "1 of yours left" : $"{left} of yours left")}, {s.Killed} of theirs down", 17, Ui.Dim).Fill(); facts.HorizontalAlignment = HorizontalAlignment.Right; facts.SizeFlagsVertical = SizeFlags.ShrinkCenter; v.AddChild(head.With(facts));
        v.AddChild(_lines); if (s.Squads.Count > 0) v.AddChild(new Squads(s) { CustomMinimumSize = new(0, 30 + s.Squads.Count * 30) });
        v.AddChild(_advice); Tell();
        v.AddChild(new ChanceLine(_b));
        // Enter does whatever comes first here, and the retry key works in either case.
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10); bool on = _b.Next != null || _b.WonLast; if (on) row.AddChild(Ui.Btn(_b.WonLast ? "Leave (Enter)" : "Next fight (Enter)", _b.GoOn, 20)); row.AddChild(Ui.Btn($"Retry ({(on || _b.EnterTries ? Keys.Map.Cap("restart") : "Enter")})", _b.Retry, 20)); if (!_won && _b.Sc.CanEdit) row.AddChild(Ui.Btn("Edit packages (F4)", PackagesScreen.Toggle, 20));
        row.With(_see, Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(_b)), 20)); if (!_b.WonLast) row.AddChild(Ui.Btn("Leave", Main.I.Leave, 20)); pad.AddChild(v.With(row));
    }

    public override void _Process(double d) { if (_waiting && !_b.Asking) Tell(); }

    void Tell()
    {
        _lines.Clear(); _advice.Clear(); _waiting = _b.Asking; _see.Disabled = _waiting && !_won; if (_see.Disabled) { _lines.AddChild(Ui.Label("Playing it again to see what decided it...", 21, Ui.Dim)); return; }
        var s = _b.Story!; for (int i = 0; i < s.Lines.Count; i++) _lines.AddChild(Ui.Label(s.Lines[i], i == 0 ? 22 : 19, null, true));
        // A package that is being handed over is always introduced. Any other advice has to answer something that was proven to matter.
        string? next = _won || _b.Trying ? null : _b.Handed && _b.Sc.Lesson != "" ? _b.Sc.Lesson : s.Advice, over = _b.Trying || _b.TookOverAt is not { } t ? null : _won ? $"You took over at {Hud.Clock(t)}, so this one was practice. Now win it from the start." : _b.Lost != null ? null : $"You took over at {Hud.Clock(t)}. The way out may have been earlier.";
        if (over != null) _advice.AddChild(Ui.Label(over, 18, Ui.Text, true));
        if (next != null) { var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); _advice.AddChild(row.With(new ColorRect { Color = Ui.Accent, CustomMinimumSize = new(4, 0) }, Ui.Label(Keys.Map.InWords(next), 20, Ui.Accent, true).Fill())); }
        if (_b.Handed) _advice.AddChild(Ui.Label($"New package: {_b.Sc.Given[0].Name}", 24, Ui.Accent));
    }

    public sealed partial class Squads(Story s) : Control
    {
        public override void _Draw()
        {
            var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float w = Size.X; void T(float x, float y, string t, Color c, int size = 16, bool right = false) => DrawString(font, new(right ? x - font.GetStringSize(t, HorizontalAlignment.Left, -1, size).X : x, y), t, HorizontalAlignment.Left, -1, size, c);
            float a = 0, k = 320, d = 415, h = 500, bar = 525; T(k, 14, "left", Ui.Dim, 14, true); T(d, 14, "dealt", Ui.Dim, 14, true); T(h, 14, "taken", Ui.Dim, 14, true); float lx = bar; foreach (var (name, c) in Did) { DrawRect(new(lx, 4, 10, 10), c); T(lx + 15, 14, name, Ui.Dim, 14); lx += 27 + font.GetStringSize(name, HorizontalAlignment.Left, -1, 14).X; }
            for (int i = 0; i < s.Squads.Count; i++)
            {
                var q = s.Squads[i]; float y = 24 + i * 30; DrawLine(new(0, y), new(w, y), Ui.Line with { A = .5f }, 1); T(a, y + 21, q.Name, Ui.Text); T(a + 110, y + 21, q.Package == "" ? "Manual" : q.Package, Ui.Dim); T(k, y + 21, $"{q.Left} of {q.Size}", q.Left == 0 ? Ui.Bad : Ui.Text, 16, true); T(d, y + 21, $"{q.Dealt:0}", Ui.Text, 16, true); T(h, y + 21, $"{q.Taken:0}", Ui.Text, 16, true);
                float x = bar, full = w - bar; if (q.Engaged < 1) { T(bar, y + 21, "never met the enemy", Ui.Dim); continue; }
                foreach (var (share, c) in new[] { q.Fighting, q.Moving, q.Backing, q.Waiting }.Zip(Did, (n, e) => (n, e.C))) { float l = full * share; DrawRect(new(x, y + 8, Math.Max(0, l - 1), 15), c); if (l > 40) T(x + 6, y + 21, $"{share * 100:0}%", new(0, 0, 0, .75f), 13); x += l; }
            }
        }
    }
}
