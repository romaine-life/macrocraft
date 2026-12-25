using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Where in a fight the calls of packages come from.</summary>
public partial class BattleScreen
{
    /// <summary>The side of the view where these units are, from -1 at the left edge or beyond it to 1 at the right.</summary>
    Func<float> SideOf(IEnumerable<int> ids)
    {
        var us = ids.ToArray(); float was = 0; return () =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree()) return was; float x = 0; int n = 0; foreach (int id in us) if (World.Get(id) is { } u) { x += u.Pos.X; n++; } if (n == 0) return was;
            return was = Math.Clamp((x / n - View.Focus.X) * View.PixelsPerUnit * 2 / GetViewport().GetVisibleRect().Size.X, -1, 1);
        };
    }
    /// <summary>Blows the call of the package these units have just been given, and the first time that a sort of call is heard, one line says what it means. That waits for a moment when nothing else is being said.</summary>
    void Call(Package? p, int[] ids, string? key)
    {
        if (Calls.Heard && Started && _hud.Quiet && Meaning(p) is { } m && Profile.I.KeysKnown.Add("call " + m.Sort)) _hud.Hint(m.Says); Calls.Blow(p, SideOf(ids), key);
    }
    static (string Sort, string Says)? Meaning(Package? p)
    {
        var s = PackageSign.Of(p); string name = p?.Name ?? ""; return s.Main switch
        {
            Sign.Manual => ("manual", "Manual breaks the call off: now they do only what you tell them."), Sign.Place => ("place", $"The low horn under that call means that {name} keeps to a place."),
            Sign.Back => ("back", $"Hear the call? It falls, because {name} steps back."), Sign.In => ("in", $"Hear the call? It rises, because {name} closes in."), Sign.Around => ("around", $"Hear the call? It turns, because {name} goes round them."),
            Sign.Stands => ("stands", $"One steady note: {name} stands its ground."), _ => null,
        };
    }
    /// <summary>A change of package that was waiting its turn is heard when it happens. The squad's own colours show where.</summary>
    void HearSwaps(double now)
    {
        static bool Mine(World w, Ev e) => e.Kind == EvKind.PackageSet && e.Value > 0 && w.GetAny(e.Unit) is { Team: 0 }; if (now - _switchedAt <= .4 || !Now.Events.Any(e => Mine(World, e))) return;
        _switchedAt = now; var who = Now.Events.Where(e => Mine(World, e)).Select(e => e.Unit).ToArray(); Calls.Blow(World.GetAny(who[0])!.Package, SideOf(who), gain: .8f);
    }
}
