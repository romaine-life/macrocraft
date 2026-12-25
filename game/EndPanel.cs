using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What happened and why, in a sentence or two and one line per squad. Why comes a moment later than the rest, because it is found by playing the fight again.</summary>
public partial class EndPanel : PanelContainer
{
    readonly BattleScreen _b; readonly bool _won; public EndPanel(BattleScreen b, bool won) { _b = b; _won = won; _see = Ui.Btn("Watch replay", () => { _b.StartReplay(0); if (!_won) _b.GoToTurn(); }, 18); }
    readonly VBoxContainer _advice = new(); readonly Button _see;
    static (string Name, Color C)[] Did => [("fighting", Ui.Good), ("moving", new("6fa8dc")), ("backing off", Ui.Fair), ("waiting", new("62707b"))];

    public override void _Ready()
    {
        var pad = new MarginContainer(); foreach (var side in new[] { "left", "right", "top", "bottom" }) pad.AddThemeConstantOverride("margin_" + side, 10); AddChild(pad); var s = _b.Story!; int left = _b.World.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier());
        var v = EndCard.Column(); v.AddChild(EndCard.Head(_won ? "Won" : "Lost", _won ? Ui.Good : Ui.Bad, $"{_b.Sc.Title}   {Hud.Clock(_b.ClockTick * World.Dt)}   {(left == 0 ? "nobody left" : left == 1 ? "1 of yours left" : $"{left} of yours left")}, {s.Killed} of theirs down"));
        var why = new WhyLines(_b) { CustomMinimumSize = new(0, 84) }; why.Known += Advise; v.AddChild(why); _see.Disabled = !_won; if (s.Squads.Count > 0) v.AddChild(new Squads(s)); v.AddChild(_advice); v.AddChild(new ChanceLine(_b)); if (_won) AwayCard.Into(v, _b); if (_won && MarkCard.Of(_b) is { } marks) v.AddChild(marks); if (HandsCard.Offer(_b) is { } hands) v.AddChild(hands);
        // Enter does whatever comes first here, and the retry key works in either case.
        bool on = _b.Next != null || _b.WonLast, tries = _b.EnterTries; string key = Keys.Map.Cap("restart");
        pad.AddChild(v.With(ResultCard.Buttons(on ? _b.Next is { } next ? Profile.OnwardSays(_b.Sc, next) : "Leave" : tries ? null : "Retry", on ? _b.GoOn : _b.Retry, on || tries ? Ui.Btn($"Retry ({key})", _b.Retry, 18) : null, !_won && _b.Sc.CanEdit ? Ui.Btn("Packages (F4)", PackagesScreen.Toggle, 18) : null,
            _see, Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(_b)), 18), _b.WonLast ? null : Ui.Btn(_b.LeaveSays, Main.I.Leave, 18))));
        if (!_won && StillOpen.Line(_b) is { } leave) v.AddChild(leave);
    }

    /// <summary>What can be said once it is known what decided the fight.</summary>
    void Advise()
    {
        var s = _b.Story!; _advice.Clear(); _see.Disabled = false;
        // A package that is being handed over is always introduced. Any other advice has to answer something that was proven to matter.
        string? next = _won || _b.Trying ? null : _b.Advice, over = _b.Trying || _b.TookOverAt is not { } t ? null : _won ? $"You took over at {Hud.Clock(t)}, so this one was practice. Now win it from the start." : _b.Lost != null ? null : $"You took over at {Hud.Clock(t)}. The way out may have been earlier.";
        if (over != null) _advice.AddChild(Ui.Label(over, 18, Ui.Text, true));
        if (next != null) { var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); _advice.AddChild(row.With(new ColorRect { Color = Ui.Accent, CustomMinimumSize = new(4, 0) }, Ui.Label(Keys.Map.InWords(Profile.Spelled(_b.Sc, next)), 20, Ui.Accent, true).Fill())); }
        if (_b.Handed) _advice.AddChild(Ui.Label($"New package: {_b.Sc.Given[0].Name}, on {Keys.Map.Cap("package" + (HomeKeys.Of(_b.Sc.Given[0]) + 1))}", 24, Ui.Accent));
    }

    /// <summary>One line and one bar for every squad: what it had left, what it did, and how it spent its time.</summary>
    public sealed partial class Squads : Control
    {
        const float Head = 20, Each = 42; readonly Story _s; public Squads(Story s) { _s = s; CustomMinimumSize = new(0, Head + s.Squads.Count * Each + 22); }
        public override void _Draw()
        {
            var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float w = Size.X; float Wide(string t, int size) => font.GetStringSize(t, HorizontalAlignment.Left, -1, size).X; void T(float x, float y, string t, Color c, int size = 16, bool right = false) => DrawString(font, new(right ? x - Wide(t, size) : x, y), t, HorizontalAlignment.Left, -1, size, c);
            float k = w - 148, d = w - 70; T(k, 13, "left", Ui.Dim, 14, true); T(d, 13, "dealt", Ui.Dim, 14, true); T(w, 13, "taken", Ui.Dim, 14, true);
            for (int i = 0; i < _s.Squads.Count; i++)
            {
                var q = _s.Squads[i]; float y = Head + i * Each; DrawLine(new(0, y), new(w, y), Ui.Line with { A = .5f }, 1); string name = q.Name.Replace("Your squad of ", ""); if (Wide(name, 16) > 130) /* "5 rifles and 3 brawlers" leaves no room for the flag. */ name = $"{q.Size} soldiers"; T(0, y + 20, name, Ui.Text); float at = Wide(name, 16) + 12; PackageFlag.Row(this, new(at, y + 3), q.Began, k - 62 - at, q.Ran); T(k, y + 20, $"{q.Left} of {q.Size}", q.Left == 0 ? Ui.Bad : Ui.Text, 16, true); T(d, y + 20, $"{q.Dealt:0}", Ui.Text, 16, true); T(w, y + 20, $"{q.Taken:0}", Ui.Text, 16, true);
                if (q.Engaged < 1) { T(0, y + 36, "never met the enemy", Ui.Dim, 14); continue; } float x = 0;
                foreach (var (share, c) in new[] { q.Fighting, q.Moving, q.Backing, q.Waiting }.Zip(Did, (n, e) => (n, e.C))) { float l = w * share; DrawRect(new(x, y + 27, Math.Max(0, l - 1), 9), c); x += l; }
            }
            float lx = 0, ly = Head + _s.Squads.Count * Each + 6; foreach (var (name, c) in Did) { DrawRect(new(lx, ly, 10, 10), c); T(lx + 15, ly + 10, name, Ui.Dim, 14); lx += 32 + Wide(name, 14); }
        }
    }
}
