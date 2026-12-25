using System.Text.RegularExpressions; using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile { /// <summary>Packages written down from the player's hands: by name, where that was and the rules as they were then. So a first draft nobody touched can make way for a better one.</summary>
    public Dictionary<string, string> HandsWritten { get; set; } = new(); }

/// <summary>
/// What the game saw the player do, as rules in sentences, each with what was seen beside it. It is worked out in the background by playing the fight again.
/// See sim/MyHands.cs for the watching and the writing.
/// </summary>
public partial class HandsCard : VBoxContainer
{
    readonly Task<HandNotes> _job; readonly CancellationTokenSource _stop = new(); readonly VBoxContainer _rules = new(); readonly float _wide; bool _told;
    /// <summary>Known once it has been written.</summary>
    public HandNotes? Notes { get; private set; } public event Action<HandNotes>? Written;

    /// <param name="wide">How much room there is. What was seen goes beside a rule if both fit, and under it otherwise.</param>
    public HandsCard(float wide, Func<CancellationToken, HandNotes> write) { _wide = wide; _rules.CustomMinimumSize = new(0, wide < 700 ? 146 : 96); _job = Task.Run(() => write(_stop.Token), _stop.Token); AddThemeConstantOverride("separation", 6); _rules.AddThemeConstantOverride("separation", wide < 700 ? 6 : 3); }
    public override void _Ready() { this.With(MenuParts.Small("This is what I saw you do", Ui.Dim, 15), _rules); _rules.AddChild(Ui.Label("Writing it down...", 20, Ui.Dim)); }
    public override void _ExitTree() => _stop.Cancel();
    public override void _Process(double d)
    {
        if (_told || !_job.IsCompleted) return; _told = true; if (_job.IsFaulted) GD.PushError(_job.Exception!.ToString()); Notes = _job.IsCompletedSuccessfully ? _job.Result : new() { Word = "I could not make anything of that one." };
        _rules.Clear(); foreach (var r in Notes.Rules)
        {
            bool beside = Long(r.Says, 20) + Long(r.Seen, 16) + 24 < _wide; BoxContainer row = beside ? new HBoxContainer() : new VBoxContainer(); row.AddThemeConstantOverride("separation", beside ? 24 : 0);
            var seen = Ui.Label(r.Seen, 16, Ui.Dim); if (beside) seen.SizeFlagsVertical = SizeFlags.ShrinkCenter; _rules.AddChild(row.With(Sentence(r.Says).Fill(), seen));
        }
        if (Notes.Rules.Count == 0) _rules.AddChild(Ui.Label(Notes.Word, 20, null, true)); Written?.Invoke(Notes);
    }
    static float Long(string s, int size) => (Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont).GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
    /// <summary>A rule in words, with its numbers in amber: they are what to change.</summary>
    static RichTextLabel Sentence(string s) { var l = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, Text = Regex.Replace(s, @"\d+(\.\d+)?", $"[color=#{Ui.Accent.ToHtml(false)}]$0[/color]") }; l.AddThemeFontSizeOverride("normal_font_size", 20); return l; }

    // ------------------------------------------------------------------ keeping it

    static string Rules(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }
    /// <summary>The player's own package from the same place, if they have not changed it since.</summary>
    static Package? Untouched(string place) => Profile.Mine.Find(m => Profile.I.HandsWritten.TryGetValue(m.Name, out var x) && x == place + "|" + Rules(m));
    /// <summary>Puts it among the player's own packages. An earlier one from the same place that they never touched makes way for it.</summary>
    /// <param name="where">For its note, as in "in Step back between shots".</param>
    public static Package Keep(Package p, string place, string where)
    {
        var c = Untouched(place); if (c == null) Profile.Mine.Add(c = new Package { Name = PackageEditor.FreeName(MyHands.Name) }); else foreach (var part in Enum.GetValues<Part>()) c[part].Clear(); c.AloneWithin = p.AloneWithin;
        foreach (var part in Enum.GetValues<Part>()) c[part].AddRange(p[part].Select(r => r.Clone())); c.Note = $"{MyHands.Mark}, in {where}."; Profile.I.HandsWritten[c.Name] = place + "|" + Rules(c); Profile.Save(); return c;
    }

    // ------------------------------------------------------------------ after a fight

    /// <summary>For the result of a fight where packages can be edited: a line that offers to write down what the player did with a squad on Manual. Nothing, if they led none.</summary>
    public static Control? Offer(BattleScreen b)
    {
        if (!b.Sc.CanEdit || b.Sc.FullBase || !Campaign.All.Contains(b.Sc) && !Challenges.All.Contains(b.Sc)) return null; var led = MyHands.Led(b.Rec, b.EndTick, b.World.Log).Where(s => s.Orders > 1 && MyHands.Sees(s.Kind) && s.Shots >= MyHands.Fewest(s.Kind, b.World.T) && b.Sc.Squads.Any(q => q.Team == 0 && q.Group == s.Tag && q.Kind == s.Kind) /* Units a base makes cannot be practised with. */).ToList(); if (led.Count == 0) return null;
        var row = new HBoxContainer { CustomMinimumSize = new(0, 40) }; row.AddThemeConstantOverride("separation", 12); var says = Ui.Label($"You led {Called(b, led[0])} by hand.", 19, null, true).Fill(); says.SizeFlagsVertical = SizeFlags.ShrinkCenter; var go = Ui.Btn("Write down what I did", () => { }, 20, "Turns what you did by hand into a package of rules");
        go.Pressed += () => new HandsNote(b, led, (p, key) => { says.Text = $"{p.Name} is on {key} for the next try."; says.AddThemeColorOverride("font_color", Ui.Good); go.Visible = false; }).On(b); return row.With(says, go);
    }
    /// <summary>"your rifles", or "the rifles of squad 2" if there are more squads.</summary>
    public static string Called(BattleScreen b, HandSquad s) => b.Groups.Keys.Count() > 1 && s.Tag > 0 ? $"the {RuleText.TypeNames(s.Kind)} of {Story.Lower(Story.Called(b.Rec, s.Tag))}" : $"your {RuleText.TypeNames(s.Kind)}";

    /// <summary>
    /// Which key it goes on: the one that already has it, then an empty one, and otherwise the fourth, which belongs to the fight. The other three mean the same in
    /// every fight, and a first draft has no business there. The player can put it there themselves.
    /// </summary>
    static int KeyFor(BattleScreen b, string place)
    {
        var keys = Profile.SlotsFor(b.Sc); if (Untouched(place) is { } old && Array.FindIndex(keys, k => k?.Name == old.Name) is var on and >= 0) return on; int free = Array.FindIndex(keys, k => k == null); return free >= 0 ? free : HomeKeys.Lent;
    }

    /// <summary>The same card over the result of a fight.</summary>
    sealed partial class HandsNote : Modal
    {
        const float Inside = 1000; readonly BattleScreen _b; readonly Action<Package, string> _kept; readonly VBoxContainer _page = new(); HandsCard _card = null!; HandSquad _who; readonly List<HandSquad> _led;
        public HandsNote(BattleScreen b, List<HandSquad> led, Action<Package, string> kept) : base("Your hands, written down", "I watched what you did without a package and put it into rules. It copies mistakes as faithfully as good ideas.", Inside + 44) { (_b, _led, _kept, _who) = (b, led, kept, led[0]); _page.AddThemeConstantOverride("separation", 14); Body.AddChild(_page); Fill(); }
        string Place => $"{_b.Sc.Id} {_who.Tag} {_who.Kind}"; static string Upper(string s) => char.ToUpperInvariant(s[0]) + s[1..];

        void Fill()
        {
            _page.Clear(); if (_led.Count > 1) _page.AddChild(MatchupCard.Pair(null, _led.Take(4).Select(s => (Upper(Called(_b, s)), s == _who, (Action)(() => { _who = s; Fill(); }))).ToArray()));
            var (who, rec, end, sc, t, log) = (_who, _b.Rec, _b.EndTick, _b.Sc, _b.World.T.Clone(), _b.World.Log.ToArray()); var had = sc.Squads.Select(q => q.Team != 0 ? q.Package : MyHands.Mostly(rec, end, q.Group, q.Kind)).ToArray();
            LabFight With(Package p) { var f = new LabFight(sc, null, sc.SurviveFor > 0 ? LabOrder.LeftAlone : LabOrder.Attack); for (int i = 0; i < had.Length; i++) f.Packages[i] = sc.Squads[i] is { Team: 0 } q && q.Group == who.Tag && q.Kind == who.Kind ? p : had[i]; return f; }
            _page.AddChild(_card = new(Inside, stop => MyHands.Write(MyHands.Watch(rec, end, t, who, log), With, t, 60, stop))); var word = Ui.Label("", 19, null, true); word.CustomMinimumSize = new(0, 52); _page.AddChild(word);
            var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10); _page.AddChild(row); row.CustomMinimumSize = new(0, 42);
            _card.Written += n =>
            {
                // Standing and shooting is what they do anyway, so that is not worth a key.
                if (n.Package == null || n.Plain) { word.Text = n.Rules.Count == 0 ? "" : n.Word; row.AddChild(MenuParts.GoSmall("All right", Close, "Enter")); if (n.Package != null) row.AddChild(Ui.Btn("Keep it anyway", Keep, 20)); return; }
                int k = KeyFor(_b, Place); var there = Profile.SlotsFor(_b.Sc)[k]; string cap = Keys.Map.Cap("package" + (k + 1)); row.With(MenuParts.GoSmall($"Keep it as {MyHands.Name}", Keep, "Enter"), Ui.Btn("Not now", Close, 20));
                word.Text = $"It is a starting point. Try it, change a number, try it again. Without orders they do the same to anybody who comes close. It goes on {cap}{(there == null || there == Untouched(Place) ? "" : $", in place of {there.Name}")}. {Profile.Stays(_b.Sc, k)}";
            };
        }
        void Keep()
        {
            if (_card.Notes?.Package is not { } p) return; Sfx.Play("package"); int k = KeyFor(_b, Place); var kept = HandsCard.Keep(p, Place, _b.Sc.Title); Profile.SetSlot(_b.Sc, k, kept); Close(); _kept(kept, Keys.Map.Cap("package" + (k + 1)));
        }
        public override void _Input(InputEvent e) { if (Top == this && !TuningPanel.Showing && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter }) { GetViewport().SetInputAsHandled(); if (_card.Notes is { Package: null } or { Plain: true }) Close(); else Keep(); return; } base._Input(e); }
    }
}
