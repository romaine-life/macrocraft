using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>Everything the commanders of the campaign have said, the latest last.</summary>
    public List<string> CastSaid { get; set; } = new();
    /// <summary>How often each campaign fight was started, and how often it was lost since it was last won.</summary>
    public Dictionary<string, int> CastStarts { get; set; } = new(); public Dictionary<string, int> CastLosses { get; set; } = new();
}

/// <summary>
/// Whoever commands the enemy in this part of the campaign, with a line of theirs: under the briefing, and beside the result.
/// They have a plate of their own that stands only where nothing else does, so what they say never takes room from the words that help. What they say is in sim/Cast.cs.
/// </summary>
public partial class CastPlate : Control
{
    /// <summary>Narrower than this and they say nothing.</summary>
    const float Narrow = 340;
    readonly BattleScreen _b; readonly (CastPart Part, int At, int Of)? _in; readonly bool _won, _known; readonly float _best;
    Control? _plate, _card; CastFacts? _facts; string? _line; bool _big, _began, _judged, _chosen, _heard; double _shown;

    public CastPlate(BattleScreen b)
    {
        _b = b; _in = Cast.In(b.Sc); string id = b.Sc.Id; _won = Profile.I.Won.Contains(id); _known = _won || Profile.I.LostTo.Contains(id); _best = Profile.I.Best.GetValueOrDefault(id, 0);
    }
    public override void _Ready() { this.Full(); MouseFilter = MouseFilterEnum.Ignore; SetProcess(_in != null); }

    public override void _Process(double dt)
    {
        if (_b.Started && !_began) { _began = true; Profile.I.CastStarts[_b.Sc.Id] = Profile.I.CastStarts.GetValueOrDefault(_b.Sc.Id) + 1; }
        if (!_b.Started) { Brief(dt); return; }
        if (!_b.Over || _b.Story == null) { Drop(); _judged = false; return; }
        if (!_judged) { Drop(); Judge(); }
        // The reason for the result comes first. They wait until it is there, because it is what they talk about, and then a moment longer.
        if (!_chosen && !_b.Asking) { _chosen = true; _line = _facts is { } f ? Cast.After(_in!.Value.Part, f.Because(_b.Story.Cause), _big, Profile.I.CastSaid) : null; }
        if (_line == null || _b.Replaying) { if (_plate != null) _plate.Visible = false; return; }
        if (_b.Visited) return; // They are standing at the table themselves.
        if (_card == null || !IsInstanceValid(_card) || _card.IsQueuedForDeletion()) _card = Result(GetParent()); if (_card == null) return;
        // Never before the result itself, which may still be on its way in from the side.
        if (_card.GetGlobalRect().End.X <= Size.X + 2) _shown += dt; Beside(Math.Clamp((float)(_shown - .7) / .35f, 0, 1));
    }
    /// <summary>The result, wherever on the screen it hangs.</summary>
    static EndPanel? Result(Node under) { foreach (var n in under.GetChildren()) if (!n.IsQueuedForDeletion() && (n as EndPanel ?? Result(n)) is { } e) return e; return null; }
    void Drop() { _b.TakenLeft = 0; _plate?.QueueFree(); _plate = null; _card = null; _shown = 0; _heard = false; }

    // ------------------------------------------------------------------ before

    void Brief(double dt)
    {
        if (GetParent() is not Hud hud || hud.GetChildren().OfType<BriefPanel>().FirstOrDefault()?.GetChild(0) is not Control brief) return;
        var (part, at, of) = _in!.Value; if (_plate == null) AddChild(_plate = Small(part, Cast.Before(part, at, of, _won), brief.Size.X, "commands the enemy"));
        // Out of sight it still has to be laid out, or nobody could tell whether there is room for it.
        var r = brief.GetGlobalRect(); _plate.Position = new(r.Position.X, r.End.Y + Grid.Gap); _plate.Size = new(r.Size.X, 0); _shown += dt; _plate.Modulate = new(1, 1, 1, brief.Visible && _plate.Position.Y + _plate.Size.Y <= hud.CardTop - Grid.Gap ? Math.Clamp((float)(_shown - .15) / .3f, 0, 1) : 0);
    }

    // ------------------------------------------------------------------ after

    /// <summary>What there is to know about the fight that has just ended, before the reason for it is known.</summary>
    void Judge()
    {
        _judged = true; _chosen = false; _facts = null; _line = null; _big = false; if (_b.TookOverAt != null || _b.Trying) return; // practice
        var part = _in!.Value.Part; string id = _b.Sc.Id; var p = Profile.I; int lost = p.CastLosses.GetValueOrDefault(id);
        var f = CastFacts.Of(_b.World, _b.Sc) with { LostBefore = lost, Again = _won, FirstTry = !_known && p.CastStarts.GetValueOrDefault(id) == 1, Faster = _won && p.Best.GetValueOrDefault(id, 0) < _best - .5f };
        p.CastLosses[id] = f.Won ? 0 : lost + 1; _facts = f; _big = f.Won && !f.Again && Cast.Fights(part).All(s => p.Won.Contains(s.Id));
    }

    void Beside(float light)
    {
        // It is there a moment before it can be seen, because its size is only right once it has been laid out.
        if (_shown < .5 || _card == null) return;
        // The result stands at the right. A few words go along the bottom, beside the small map. The big one takes the left side above the map, so the place that decided the fight stays free between them.
        float x = _big ? Grid.Edge : Grid.MidLeft, wide = Math.Min(_big ? 430 : 600, _card.GetGlobalRect().Position.X - Grid.Gap - x), low = Size.Y - Grid.Foot; if (_big) low = (GetParent().GetChildren().OfType<Minimap>().FirstOrDefault()?.GetGlobalRect().Position.Y ?? low) - Grid.Gap; if (_plate == null) AddChild(_plate = _big ? Large(_in!.Value.Part, _line!, wide) : Small(_in!.Value.Part, _line!, wide));
        // Its picture takes whatever the words leave.
        _plate.Visible = wide >= Narrow; _plate.Size = new(wide, _big ? Math.Min(600, low - 66) : 0); _plate.Position = new(x, low - _plate.Size.Y); _plate.Modulate = new(1, 1, 1, light); if (_big && _plate.Visible) _b.TakenLeft = x + wide;
        if (!_heard && light > .5f && _plate.Visible) { _heard = true; Profile.I.CastSaid.Remove(_line!); Profile.I.CastSaid.Add(_line!); }
    }

    // ------------------------------------------------------------------ the two plates

    static Color Ink(string who) => RivalPicture.Tint(who).Lightened(.2f);
    const float Face = 76;
    /// <summary>What they say, broken after a sentence rather than wherever the line happens to end, if that takes no more room.</summary>
    static Label Said(string line, float wide)
    {
        const int size = 20; string s = $"\"{line}\""; var f = ThemeDB.FallbackFont; int Rows(string t) => (int)MathF.Round(f.GetMultilineStringSize(t, HorizontalAlignment.Left, wide, size).Y / f.GetHeight(size)); int rows = Rows(s);
        if (rows > 1) for (int i = s.Length - 2; i > 0; i--) if (s[i] == ' ' && s[i - 1] is '.' or '?') { string t = s[..i] + "\n" + s[(i + 1)..]; if (Rows(t) <= rows) { s = t; break; } }
        return Ui.Label(s, size, null, true);
    }
    static VBoxContainer Col(int gap) { var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", gap); return v; }

    /// <summary>Their face, their name and a line.</summary>
    static Control Small(CastPart part, string line, float wide, string role = "")
    {
        var who = part.Person; var name = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; name.AddThemeConstantOverride("separation", 10); name.AddChild(MenuParts.Small(who.Name, Ink(who.Id), 17)); if (role != "") name.AddChild(Ui.Label(role, 17, Ui.Dim));
        var words = Col(3); words.Alignment = BoxContainer.AlignmentMode.Center; words.With(name, Said(line, wide - 28 - Face - 14)).Fill();
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 14); var face = RivalPicture.Framed(who.Id, new(Face, Face), true); face.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return new PanelContainer { MouseFilter = MouseFilterEnum.Ignore }.With(row.With(face, words));
    }

    /// <summary>All of their part has been won: the whole picture, their last word, and a match if you want one.</summary>
    static Control Large(CastPart part, string line, float wide)
    {
        var who = part.Person; var over = Col(-4); over.Alignment = BoxContainer.AlignmentMode.End; over.With(Ui.Label(who.Name, 40), Ui.Label(who.Title, 18, Ink(who.Id))); var photo = RivalPicture.Framed(who.Id, new(0, 200), false, .6f).With(Pad(over, 14, 0, 10)); photo.SizeFlagsVertical = SizeFlags.ExpandFill;
        var again = Ui.Btn(part.Rematch, () => RivalScreen.Meet(who.Id), 20); again.CustomMinimumSize = new(0, 48);
        var all = Col(0); var plate = new PanelContainer(); plate.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 1, 2, Ui.Line)); return plate.With(all.With(photo, Pad(Col(10).With(MenuParts.Small($"You beat {who.Name}", Ui.Good, 17), Said(line, wide - 30), again), 14, 12, 14)));
    }
    static MarginContainer Pad(Control inside, int side, int top, int bottom)
    {
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; foreach (var (name, n) in new[] { ("left", side), ("right", side), ("top", top), ("bottom", bottom) }) m.AddThemeConstantOverride("margin_" + name, n); return m.With(inside);
    }
}
