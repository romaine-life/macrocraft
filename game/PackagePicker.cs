using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Cards for choosing a package, and for reading one without changing it.</summary>
public static class PackagePicker
{
    /// <summary>Packages of enemies the player has met, one of each name, with the fight they came from. What is offered in lists is the shorter <see cref="Profile.Shelf"/>.</summary>
    public static List<(Package P, string From)> Enemies() => Campaign.All.Concat(Challenges.All).Where(Profile.Knows).SelectMany(s => s.Squads.Where(q => q.Team == 1 && q.Package != null).Select(q => (P: q.Package!, From: s.Title))).DistinctBy(x => x.P.Name).ToList();
    public static List<Package> Shipped() => Shelf.Shipped();

    public static void Open(Node host, string title, string? sub, Package? now, Action<Package?> got, IEnumerable<Package>? here = null, (string Text, string Help, Action? Go)? extra = null)
    {
        var m = new Modal(title, sub, 1320); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 20); void Done(Package? p) { m.Close(); Calls.Show(p); got(p); }
        VBoxContainer Col(string name)
        {
            var outer = new VBoxContainer().Fill(); outer.AddChild(Skin.Cap(name)); var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", 6); var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 12); pad.AddChild(v);
            outer.AddChild(new ScrollContainer { CustomMinimumSize = new(0, 600), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad)); row.AddChild(outer); return v;
        }
        Button One(Package p, string help, bool fresh = false) { var b = PackageFlag.Choice(p, p.Name, help, () => { Profile.Seen(p); Done(p); }, p.Name == now?.Name, fresh); b.TooltipText = Text(p); if (fresh) b.MouseEntered += () => Profile.Seen(p); return b; }
        var mine = Col("Yours"); if (extra is { } x) { var b = Modal.Choice(x.Text, x.Help, () => { m.Close(); x.Go!(); }); mine.AddChild(b); if (x.Go == null) { b.Disabled = true; b.Modulate = new(1, 1, 1, .6f); } }
        mine.AddChild(Modal.Choice("+ New package", "Starts plain: aim at the nearest, then shoot.", () => { var p = new Package { Name = PackageEditor.FreeName("New package"), Attack = { new(Act.AimNearest), new(Act.Shoot) }, AloneWithin = Package.UsualAlone }; Profile.Mine.Add(p); Profile.Save(); Done(p); }, false, Ui.Good)); mine.AddChild(Modal.Choice("+ Paste a package", "From text that someone sent you.", () => ShareCard.Paste(host, Done), false, Ui.Good)); foreach (var p in Profile.Mine) mine.AddChild(One(p, p.Note));
        // What belongs to the place this was opened from always stands here, and so does whatever is chosen now.
        var shelf = Profile.Shelf; var foes = shelf.Foes(); var game = shelf.Game(); var near = (here ?? []).Concat(now != null && !Profile.Mine.Contains(now) ? [now] : []).DistinctBy(p => p.Name).Where(p => foes.All(k => k.P.Name != p.Name) && Profile.Mine.All(k => k.Name != p.Name)).ToList();
        var ship = Col("From the game"); foreach (var p in near) ship.AddChild(One(p, p.Note)); foreach (var g in game.Where(g => near.All(p => p.Name != g.P.Name) && foes.All(k => k.P.Name != g.P.Name))) ship.AddChild(One(g.P, g.Says, g.New)); ship.AddChild(PackageFlag.Choice(null, "No package", "Units only do the obvious: walk up and fight.", () => Done(null), now == null)); if (shelf.MoreToFind() is not "" and var more) ship.AddChild(Ui.Label(more, 17, Ui.Dim, true));
        var beaten = Col("Learned from enemies"); foreach (var f in foes) beaten.AddChild(One(f.P, f.Says, f.New)); if (foes.Count == 0) beaten.AddChild(Ui.Label("Win a fight, and the packages its enemies used are yours too.", 17, Ui.Dim, true));
        m.Body.AddChild(row); m.On(host);
    }

    /// <summary>The rules that are on, as numbered sentences under each part.</summary>
    public static void Lines(VBoxContainer v, Package p)
    {
        foreach (var part in Enum.GetValues<Part>())
        {
            if (part == Part.LeftAlone && p.AloneLikeAttack) { v.AddChild(Skin.Cap(RuleGuide.PartTitle(part))); v.AddChild(Ui.Label(RuleText.DescribeAlone(p), 18, null, true)); continue; }
            if (p[part].All(r => !r.On)) continue; v.AddChild(Skin.Cap(RuleGuide.PartTitle(part))); int n = 0;
            for (int i = 0; i < p[part].Count; i++) if (p[part][i] is { On: true } r) v.AddChild(Ui.Label($"{++n}.  {RuleText.Describe(p[part], i)}", 18, r.IsAim ? PackageEditor.AimTint : null, true));
        }
        if (v.GetChildCount() == 0) v.AddChild(Ui.Label("It has no rules.", 18, Ui.Dim));
    }

    /// <summary>The whole package as plain sentences, for a tooltip.</summary>
    public static string Text(Package p) => string.Join("\n\n", Enum.GetValues<Part>().Where(x => p[x].Count > 0 || x == Part.LeftAlone && p.AloneLikeAttack).Select(x => RuleGuide.PartTitle(x) + "\n" + (x == Part.LeftAlone && p.AloneLikeAttack ? RuleText.DescribeAlone(p) : string.Join("\n", Enumerable.Range(0, p[x].Count).Where(i => p[x][i].On).Select(i => RuleText.Describe(p[x], i))))));
    public static void Read(Node host, Package p, string? useText = null, Action? use = null)
    {
        var m = new Modal(p.Name, p.Note, 760); var v = new VBoxContainer(); Lines(v, p); m.Tall(v);
        if (use != null) m.Body.AddChild(new HBoxContainer().With(Ui.Btn(useText!, () => { m.Close(); use(); }, 19))); m.On(host);
    }
}
