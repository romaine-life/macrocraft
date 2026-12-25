using Macrocraft.Sim;
namespace Macrocraft.Game;

// The commanders of the campaign, at the table itself. Each of them opens the first fight of their part, the first time it is played, and comes back once when the last of their fights is won.
// Who they are and what they say is in sim/Cast.cs, the picture is in TableGuest.cs, and their small plate beside the briefing and the result is in CastPlate.cs.
public partial class BattleScreen
{
    TableGuest? _commander; bool _theirLast;
    /// <summary>A commander is at the table just now, so their plate beside the result can wait.</summary>
    public bool Visited => _commander is { Here: true };

    /// <summary>Whether a fight is the first of somebody's part and was never started.</summary>
    static CastPart? Opens(Scenario? s) => s != null && Cast.In(s) is { At: 0 } c && !Profile.I.Won.Contains(s.Id) && Profile.I.CastStarts.GetValueOrDefault(s.Id) == 0 ? c.Part : null;
    /// <summary>This fight may be the next one: whoever opens it can get ready, which takes a second.</summary>
    public static void Coming(Scenario? s) { if (Opens(s) is { } part) TableGuest.Expect(part.Who); }

    void Invite()
    {
        if (Cast.In(Sc) is not { } c) return; _theirLast = !Profile.I.Won.Contains(Sc.Id) && Cast.Fights(c.Part).All(s => s.Id == Sc.Id || Profile.I.Won.Contains(s.Id));
        if (Opens(Sc) != null) _commander = TableGuest.Introduce(this, c.Part.Who, Cast.Before(c.Part, c.At, c.Of)); if (_theirLast) _commander ??= TableGuest.StandBy(this, c.Part.Who);
    }
    /// <summary>The fight is won and counts. If it was the last of their part, they take a look at it and leave the table. Then whoever comes next gets ready.</summary>
    void Farewell() { if (_theirLast) _commander?.After(true); Coming(Next); }
}
