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
    /// <summary>Blows the call of the package these units have just been given. What it means may be told a moment later.</summary>
    void Call(Package? p, int[] ids, string? key) { _calledAt = Clock; _toTell = Calls.Heard && Started ? Meaning(p) : null; Calls.Blow(p, SideOf(ids), key); }
    (string Sort, string Says)? _toTell; double _calledAt = -9;
    /// <summary>The first time that a sort of call is heard, one line says what it means. It comes a second later, when the keys have come to rest: right away it would talk about a call that the next key cut off. It names the package, because another call may follow while it is being read. If something else is being said by then, it waits for the next time.</summary>
    void TellCall(double now)
    {
        if (_toTell is not { } m || now - _calledAt < 1) return; _toTell = null; if (now - _calledAt < 3 && _hud.Quiet && Profile.I.KeysKnown.Add("call " + m.Sort)) _hud.Hint(m.Says);
    }
    static (string Sort, string Says)? Meaning(Package? p)
    {
        var s = PackageSign.Of(p); string name = p?.Name ?? ""; return s.Main switch
        {
            Sign.Manual => ("manual", "Manual breaks the call off: now they do only what you tell them."), Sign.Place => ("place", $"The low horn under {name}'s call means that they keep to a place."),
            Sign.Back => ("back", $"Hear {name}'s call? It falls, because {name} steps back."), Sign.In => ("in", $"Hear {name}'s call? It rises, because {name} closes in."), Sign.Around => ("around", $"Hear {name}'s call? It turns, because {name} goes round them."),
            Sign.Stands => ("stands", $"{name}'s call is one steady note, because {name} stands its ground."), _ => null,
        };
    }
    /// <summary>A change of package that was waiting its turn is heard when it happens. A squad arrives one after the other and each changes when it is there, so the first one is heard for all of them. A call for each would be a stutter.</summary>
    void HearSwaps(double now)
    {
        TellCall(now); foreach (var e in Now.Events)
        {
            if (e.Kind != EvKind.PackageSet || e.Value <= 0 || World.GetAny(e.Unit) is not { Team: 0 } u) continue; int squad = Groups.Keys.FirstOrDefault(g => Groups[g].Contains(u.Id), -1); var k = (squad, u.Package?.Name ?? "");
            if (_swaps.TryGetValue(k, out double at) && now - at < 3) { _swaps[k] = now; continue; }
            // Never into the middle of another one. Whoever comes next is heard instead.
            if (now - Math.Max(_switchedAt, _calledAt) <= PackageCall.Ends) continue; _swaps[k] = _switchedAt = now; IEnumerable<int> all = squad < 0 ? new[] { u.Id } : Groups[squad]; Calls.Blow(u.Package, SideOf(all), gain: .8f);
        }
    }
    readonly Dictionary<(int Squad, string Package), double> _swaps = new();
}
