using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The Left alone part of a package that does the same as on Attack: one line with one slider, in place of a second list of rules.</summary>
public partial class PackageEditor
{
    void AloneLine()
    {
        var info = RuleText.Alone; var flow = new HFlowContainer().Fill(); flow.AddThemeConstantOverride("h_separation", 6); flow.AddThemeConstantOverride("v_separation", 4); string[] words = info.Text.Split("{v}");
        var chip = new NumberChip(P!.AloneWithin, info.Min, info.Max, info.Step); chip.Moved += (v, done) => Edit(p => p.AloneWithin = v, done, false);
        if (Sweeps != null) chip.Sweep = () => Sweeps(new(Sweep.Spot.Alone, "Left alone: " + char.ToLowerInvariant(info.Text[0]) + info.Text[1..].Replace("{v}", "___"), info.Min, info.Max, info.Step, "", P!.AloneWithin, v => Edit(p => p.AloneWithin = v)));
        Label Word(string s) { var l = Ui.Label(s, 18); l.CustomMinimumSize = new(0, 32); l.VerticalAlignment = VerticalAlignment.Center; return l; }
        var box = new PanelContainer(); var look = Ui.Box(Ui.Raised, 8, 5, Ui.Quiet with { A = .8f }, 0); look.BorderWidthLeft = 5; look.ContentMarginLeft = 14; box.AddThemeStyleboxOverride("panel", look);
        _rules.AddChild(box.With(flow.With(Word(words[0].Trim()), chip))); if (words[1].Trim(' ', '.') is { Length: > 0 } rest) flow.AddChild(Word(rest));
        var own = Ui.Btn("Write separate rules", () => Edit(p => p.AloneByItself()), 16, "Left alone, it then follows a list of its own. The list starts as a copy of the Attack rules."); own.Flat = true; own.AddThemeColorOverride("font_color", Ui.Dim); own.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; _rules.AddChild(own);
    }
}
