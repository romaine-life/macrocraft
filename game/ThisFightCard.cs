using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The orders of a fight that was fought to its end, to try packages in it while the next try has not ended yet.</summary>
public sealed record LastPlayed(Scenario Sc, (int Tick, Command Cmd)[] Log, int End, Tuning T, bool Won);

/// <summary>
/// The fight the player came from, with the package that is open: the orders of the last try again, each at its moment, from a hundred slightly different starts. It says how many of them are won, how many
/// were won with the packages as they were in that try, and what every version in between did. It stands first on the packages page whenever a fight waits behind it.
/// </summary>
public partial class ThisFightCard : VBoxContainer
{
    /// <summary>The last fight that ended. Kept only while the game runs.</summary>
    public static LastPlayed? Last;

    readonly BattleScreen _b; readonly LastPlayed? _of; /// <summary>There was a last try, and no order was given in it.</summary>
    readonly bool _idle; LabFight? _f, _was; Task<(LabFight Now, LabFight Then)>? _making; Dictionary<string, Package> _live = new(); Package? _p; Batch? _t; Batch? _before; int _drawn = -1; bool _noted; float _ask = -1;
    /// <summary>One version of the package and what it did here. The first is how the last try was fought.</summary>
    sealed record Version(string Rules, Package? Package, string Says, int Wins); readonly List<Version> _tried = new(); /// <summary>Goes back to an earlier version.</summary>
    public Action<Package>? Back; /// <summary>The fight can be played now, so the picture can be made.</summary>
    public Action? Playable;
    readonly Label _big = Ui.Label("", 34), _then = Ui.Label("", 17, Ui.Dim), _how = Ui.Label("", 16, Ui.Dim, true), _cap = Skin.Cap("What you've tried"); readonly Control _bar = new() { CustomMinimumSize = new(0, 18), MouseFilter = MouseFilterEnum.Ignore }; readonly VBoxContainer _rows = new();

    public ThisFightCard(BattleScreen b) { _b = b; SizeFlagsVertical = SizeFlags.ExpandFill; AddThemeConstantOverride("separation", 8); var last = b.Over ? new(b.Sc, b.World.Log.ToArray(), b.EndTick, b.World.T.Clone(), b.World.Winner == 0) : Last is { } l && Same(l.Sc, b.Sc) ? l : null; _idle = last is { Log.Length: 0 }; _of = _idle ? null : last; }
    /// <summary>A game with a base takes minutes, so there is no playing it a hundred times.</summary>
    public static bool Fits(BattleScreen? b) => b is { Sc.FullBase: false };
    static bool Same(Scenario a, Scenario b) => ReferenceEquals(a, b) || a.Id == b.Id && (Campaign.All.Contains(b) || Challenges.All.Contains(b));

    public override void _Ready()
    {
        _then.SizeFlagsVertical = SizeFlags.ShrinkCenter; var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 14); _how.CustomMinimumSize = new(500, 0); _how.AddThemeConstantOverride("line_spacing", 0); _rows.AddThemeConstantOverride("separation", 4); _bar.Draw += PaintBar;
        this.With(top.With(_big, _then), _bar, _how, new Control { CustomMinimumSize = new(0, 4) }, _cap, _rows);
        // Every package of that try as the player has it now, looked up here because the rest is done beside the game.
        if (_of is not { } o) return; foreach (var p in o.Log.Where(x => x.Cmd is { Team: 0, SetsPackage: true }).Select(x => x.Cmd.Package).Concat(o.Sc.Squads.Where(q => q.Team == 0).Select(q => q.Package)).OfType<Package>()) if (!_live.ContainsKey(p.Name)) _live[p.Name] = PackagesScreen.Became(o.Sc, p) ?? p;
        var live = _live.ToDictionary(); _making = Task.Run(() => (LabFight.AsPlayed(o.Sc, o.Log, o.End, o.T, p => live.GetValueOrDefault(p.Name, p)), LabFight.AsPlayed(o.Sc, o.Log, o.End, o.T)));
    }
    public override void _ExitTree() { Stop(); try { _making?.Wait(2000); } catch (AggregateException) { } }
    public void Stop() { _t?.Cancel(); _before?.Cancel(); _ask = -1; }

    /// <summary>Whether the package that is open was used in that try.</summary>
    bool Used => _f != null && _f.Packages.Any(p => ReferenceEquals(p, _p));
    /// <summary>The fight with the package that is open. Where nobody had it in the last try, or there was none yet, everybody has it.</summary>
    public LabFight? Set()
    {
        if (_p == null || _making != null) return null; if (_f == null) return EveryFight.Setup(_b.Sc, _p); if (Used) return _f; var s = _f.Scenario;
        return _f.With(_f.Packages.Select((p, i) => _f.Seats[i] is { Squad: var q } && s.Squads[q] is { Team: 0 } us && (us.Kind.IsSoldier() || us.Kind == UnitKind.Barracks) ? _p : p).ToArray());
    }
    /// <summary>The places in it that the package is in.</summary>
    public int[] Places(LabFight f) => Enumerable.Range(0, f.Packages.Length).Where(i => ReferenceEquals(f.Packages[i], _p)).ToArray();
    /// <summary>What the picture shows, in words.</summary>
    public string Caption => _of == null ? $"{_p?.Name} in {_b.Sc.Title}" : "The same orders again";

    /// <summary>Changing one of the game's own packages has just made a copy, which stands wherever the original did.</summary>
    public void Took(Package old, Package now) { if (_f == null) return; for (int i = 0; i < _f.Packages.Length; i++) if (ReferenceEquals(_f.Packages[i], old)) _f.Packages[i] = now; if (ReferenceEquals(_p, old)) _p = now; }
    /// <summary>Shows this package, or the same one after a change.</summary>
    /// <param name="moving">A number is still being dragged, so this version is not written down.</param>
    public void Take(Package p) { if (!ReferenceEquals(p, _p)) { _tried.Clear(); _before?.Cancel(); _before = null; } _p = p; Same(); if (_making == null) Play(); }

    void Play()
    {
        if (Set() is not { } f) return; _t?.Cancel(); _t = new(f, Profile.Tuning); _drawn = -1; _noted = false;
        // With nothing changed since, the two are one and the same.
        if (_of != null && _before == null) _before = _was!.Fingerprint() == f.Fingerprint() ? _t : new(_was, _of.T); Say(); Playable?.Invoke();
    }
    static string RulesOf(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }

    /// <summary>The page may hold another copy of the very package that the squads had. They are the same if they have the same name.</summary>
    void Same() { if (_f != null && _p != null) for (int i = 0; i < _f.Packages.Length; i++) if (_f.Packages[i]?.Name == _p.Name && _f.Scenario.Squads[Math.Max(0, _f.Seats[i].Squad)].Team == 0) _f.Packages[i] = _p; }
    public override void _Process(double dt)
    {
        var m0 = _making; if (_making is { IsCompleted: true } m)
        {
            _making = null; if (m.IsFaulted) GD.PushError(m.Exception!.ToString());
            // Squads that came with a package have it as it is now too, and not only those that were given one.
            else { (_f, _was) = m.Result; for (int i = 0; i < _f.Packages.Length; i++) if (_f.Seats[i].Squad is >= 0 and var q && _f.Scenario.Squads[q].Team == 0 && _f.Packages[i] is { } x && _live.TryGetValue(x.Name, out var now)) _f.Packages[i] = now; Same(); }
        }
        if (m0 != _making) { if (Visible && _p != null) Play(); }
        if (!Visible || _t is not { } t) return; if (t.Error is { } e) { GD.PushError(e.ToString()); _t = null; return; } int done = t.Done + (_before?.Done ?? 0); if (done == _drawn) return; _drawn = done; if (t.Finished && !_noted) Note(t); Say(); _bar.QueueRedraw();
    }
    int Wins(Batch t) => t.Results.Count(r => r.Won);
    void Say()
    {
        if (_t is not { } t) return; bool done = t.Finished, compared = _before is { Finished: true } b && !ReferenceEquals(b, t) && _tried.Count > 0; int now = Wins(t), was = _before is { Finished: true } x ? Wins(x) : -1; _big.Text = done ? $"Wins {now} of {t.Count}" : $"Playing {t.Done} of {t.Count}"; _big.AddThemeColorOverride("font_color", !done ? Ui.Dim : now >= EveryFight.Enough ? Ui.Good : Ui.Text);
        _then.Text = !done || !compared ? "" : $"was {was}"; _then.AddThemeColorOverride("font_color", now > was + 10 ? Ui.Good : now < was - 10 ? Ui.Bad : Ui.Dim);
        _how.Text = _of == null ? (_idle ? "You gave no orders in your last try. Here" : "You haven't fought this one to its end yet. Here") + $" every squad has {_p!.Name} and gets one attack order, from {t.Count} slightly different starts." : Used ? $"Your last try again: the same orders at the same moments, from {t.Count} slightly different starts." : $"Nobody had {_p!.Name} in your last try. Here everybody has it, with the orders you gave.";
        // A narrow loss that wins most of the time looks like a mistake of the page, and so does the other way round.
        if (_of is { } o && was >= 0 && Used && (o.Won ? was < 50 : was >= 50)) _how.Text += o.Won ? " You won it, but only just: most of these are lost." : " It was close: as you fought it, most of these are won.";
        _cap.Visible = _rows.Visible = _tried.Count > 1;
        if (done && was >= 0 && Main.Auto != null && _said != (_said = $"{_p!.Name}: wins {now} of {t.Count}, was {was}, {(Used ? "used" : "not used")}, just as it was: {(_of == null ? "never fought" : _exact)}")) GD.Print($"auto: this fight with {_said}");
    }
    /// <summary>For scripted runs: the last try given again from the very same start has to end as it did.</summary>
    string _exact => _was!.Run(_of!.T).Won == _of.Won ? "the same end" : "ANOTHER END"; string _said = "";
    void PaintBar()
    {
        float w = _bar.Size.X, h = _bar.Size.Y; _bar.DrawRect(new(0, 3, w, h - 6), Ui.Inset); if (_t is not { } t || t.Done == 0) return; float now = Wins(t) / (float)t.Done; bool good = now * 100 >= EveryFight.Enough; _bar.DrawRect(new(0, 3, w * now, h - 6), (good ? Ui.Good : Ui.Accent).Darkened(t.Finished ? .15f : .4f));
        _bar.DrawLine(new(w / 2, 0), new(w / 2, h), new(1, 1, 1, .5f), 1.5f); if (_before is { Finished: true } b && !ReferenceEquals(b, t)) { float x = Math.Clamp(w * Wins(b) / b.Count, 1, w - 1); _bar.DrawLine(new(x, 0), new(x, h), Ui.Accent, 2); }
    }

    /// <summary>Writes a finished version down.</summary>
    void Note(Batch t)
    {
        _noted = true; if (_of == null || !Used) return; string rules = RulesOf(_p!); if (_before is not { } b) return; if (_tried.Count == 0) { var then = _was!.Packages.FirstOrDefault(p => p != null && _live.TryGetValue(p.Name, out var l) && (ReferenceEquals(l, _p) || HomeKeys.MadeFrom(_p!) == p.Name)) ?? _p!; _tried.Add(new(RulesOf(then), then, "As you fought it", -1)); }
        int at = _tried.FindIndex(v => v.Rules == rules); if (at > 0) _tried[at] = _tried[at] with { Wins = Wins(t) }; else if (at < 0) _tried.Add(new(rules, _p!.Clone(), Told(_tried[0].Package!, _p!), Wins(t))); Rows();
    }
    /// <summary>What is different about a version: the line that was changed, or the first of them.</summary>
    static string Told(Package was, Package now) { var l = OwnLine.Between(was, now); return l.Count == 0 ? now.AloneWithin != was.AloneWithin ? RuleText.DescribeAlone(now) : "Nothing changed" : (l.Count > 1 ? $"{l.Count} lines changed. " : "") + (l[0].Gone ? "Without: " : "") + l[0].Words; }
    void Rows()
    {
        _rows.Clear(); string now = RulesOf(_p!); foreach (var v in _tried.Take(1).Concat(_tried.Skip(1).TakeLast(6)))
        {
            var it = v; bool on = v.Rules == now; var (b, face) = MenuParts.Plate(v.Says, () => { if (!on && it.Package is { } p) Back?.Invoke(p); }, 100, 34, on ? "" : "Go back to this one"); if (on) Skin.On(b); face.Draw += () =>
            {
                var f = ThemeDB.FallbackFont; float w = face.Size.X; int n = it.Wins >= 0 ? it.Wins : _before is { Finished: true } x ? Wins(x) : -1; string says = it.Says; while (says.Length > 6 && MenuParts.Width(f, says, 16) > w - 76) says = says[..^3].TrimEnd() + "…";
                face.DrawString(f, new(12, 23), says, HorizontalAlignment.Left, -1, 16, on ? Colors.White : Ui.Dim); face.DrawString(f, new(0, 23), n < 0 ? "..." : n.ToString(), HorizontalAlignment.Right, w - 12, 18, n >= EveryFight.Enough ? Ui.Good : Ui.Text);
            }; _rows.AddChild(b);
        }
    }
}
