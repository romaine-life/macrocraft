namespace Macrocraft.Sim;

/// <summary>What a call is blown on. It tells the job before the first note is over: a field horn for packages that keep their distance, a bugle for those that close in,
/// a reed for those that hold their ground or keep to a place, and a whistle for those about a tool: kegs, hooks, beams, fields and the charge.</summary>
public enum Pipe { Horn, Bugle, Reed, Whistle }

/// <summary>
/// The call that goes with a package: up to three notes on a small field horn, made from what the package does (<see cref="PackageSign"/>), so that a switch
/// can be heard without looking. A call that falls steps back, one that rises closes in, one that turns goes round, one steady note stands, and manual breaks off.
/// The farther it goes the wider the leap. A second, low horn under it keeps to a place. All of it is in D minor, like the music.
/// Only the notes are here; game/FieldHorn.cs blows them and game/Calls.cs says when.
/// </summary>
public sealed record PackageCall
{
    /// <summary>When the first note starts, after the stroke that the key makes; how long the last note goes on by itself; and when it is over, in seconds.</summary>
    public const float First = .05f, Late = .24f, Held = .425f, Ends = .5f;
    /// <summary>The note of the low horn: D, a fifth and more under everything else.</summary>
    public const int Low = 62;
    // The ladder all calls are made of: D minor without the two notes that rub against its chords. Falls start at the top, rises at the bottom, so the very first note tells them apart.
    const int D4 = 62, F4 = 65, G4 = 67, A4 = 69, C5 = 72, D5 = 74, F5 = 77, G5 = 79, A5 = 81, C6 = 84, D6 = 86;

    /// <summary>The notes in order, as piano keys are counted: 69 is the A of 440 Hz. The last one can be held.</summary>
    public int[] Notes { get; init; } = [];
    /// <summary>It begins like any other call and is cut short. That is manual, and a package without rules.</summary>
    public bool Broken { get; init; }
    /// <summary>The notes stand apart, as the squad does.</summary>
    public bool Apart { get; init; }
    /// <summary>The low horn: 0 is silent, 1 blows from the start, 2 comes in late, for a squad that seldom goes home or only from far away.</summary>
    public int Place { get; init; }
    public Pipe On { get; init; }
    /// <summary>Two calls with the same key sound the same.</summary>
    public string Key => (On switch { Pipe.Bugle => "b", Pipe.Reed => "r", Pipe.Whistle => "w", _ => "" }) + (Broken ? "x" : Apart ? "a" : "") + (Place > 0 ? "p" + Place : "") + string.Join('.', Notes);

    /// <summary>When each note starts and how long it lasts, in seconds.</summary>
    public (float At, float Len)[] Beats
    {
        get
        {
            if (Broken) return [(First, .095f), (First + .095f, .045f)];
            float[] at = Notes.Length switch { 1 => [First], 2 => [First, .19f], _ => [First, .145f, Late] }; var r = new (float, float)[at.Length];
            for (int i = 0; i < at.Length; i++) { bool last = i == at.Length - 1; float len = (last ? Ends : at[i + 1]) - at[i]; r[i] = (at[i], last || !Apart ? len : len * .55f); } return r;
        }
    }

    public static PackageCall Of(Package? p)
    {
        var s = PackageSign.Of(p); if (p == null || s.Main <= Sign.Nothing) return new() { Notes = [A4, D5], Broken = true };
        // A package about a place moves like any other, over the low horn.
        var way = s.Main != Sign.Place ? s.Main : s.Around ? Sign.Around : s.In > 0 ? Sign.In : s.Back > 0 ? Sign.Back : Sign.Stands;
        return new() { Notes = Tune(p, s, way), Apart = s.Apart, Place = s.Place == 1 && Seldom(p) ? 2 : s.Place, On = s.Main == Sign.Place ? Pipe.Reed : way switch { Sign.In => Pipe.Bugle, Sign.Stands => Pipe.Reed, Sign.Keg or Sign.Hook or Sign.Beam or Sign.Field or Sign.Horn => Pipe.Whistle, _ => Pipe.Horn } };
    }

    static int[] Tune(Package p, PackageSign s, Sign way)
    {
        var who = Who(p); switch (way)
        {
            // Out to the side and back to where it began.
            case Sign.Around: return s.Behind ? [G5, C6, G5] : [D5, A4, D5];
            case Sign.Stands: return s.Reflex || who != For.Nearest ? [F5, F5] : [F5];
            // Kegs run up and up, a hook flies out and hauls something back, a medic rocks between two friends, a field shuts everything down, and a charge knocks twice and leaps.
            case Sign.Keg: return [A4, D5, A5]; case Sign.Hook: return [A4, D6, D5]; case Sign.Beam: return [F5, D5, F5]; case Sign.Field: return [C6, C6, C5]; case Sign.Horn: return [D5, D5, A5];
        }
        bool up = way == Sign.In; int far = up ? s.In : s.Back, from = up ? A4 : A5, to = up ? far switch { 1 => C5, 2 => F5, _ => A5 } : far switch { 1 => G5, 2 => D5, _ => A4 };
        if (s.Apart) to = Step(to, up ? 1 : -1);
        // It goes the other way as well: past the mark, and one step back.
        if (up && s.Back > 0 || !up && s.In > 0) return [from, Step(to, up ? 1 : -1), to];
        // Farther still when it is in trouble.
        if (!up && Flees(p) is var most && most > far) return [from, to, most == 2 ? D5 : G4];
        return who switch
        {
            For.Kind => [up ? F4 : C6, from, to], For.Big => [up ? D4 : D6, from, to],
            // It may act in the middle of a move, so there is a note in the middle of the leap. Where there is no room for one, the last note is struck twice.
            _ when s.Reflex => [from, far == 1 ? to : up && far == 2 ? D5 : F5, to],
            For.Some => [from, from, to], _ => [from, to],
        };
    }
    static int Step(int note, int by) { int[] ladder = [D4, F4, G4, A4, C5, D5, F5, G5, A5, C6, D6]; return ladder[Array.IndexOf(ladder, note) + by]; }

    // ---------------------------------------------------------------- whom it goes for

    /// <summary>Nearest is the usual, and is not heard. Some picks by something else, Kind waits for one kind of enemy, Big goes for the dangerous ones or for whoever attacks a friend.</summary>
    enum For { Nearest, Some, Kind, Big }

    static List<Rule> Main(Package p) => new[] { p.Attack, p.LeftAlone, p.Reflexes }.FirstOrDefault(part => part.Any(r => r.On && !r.IsAim)) ?? p.Attack;
    static For Who(Package p) => Main(p).FirstOrDefault(r => r.On && r.IsAim)?.Do switch
    {
        null or Act.AimNearest or Act.AimWithSquad => For.Nearest, Act.AimType => For.Kind, Act.AimMostDangerous or Act.AimAttackers or Act.AimCrowd => For.Big, _ => For.Some,
    };
    /// <summary>It goes back to its place only now and then: every rule that sends it there waits for something to happen first.</summary>
    static bool Seldom(Package p) => Main(p).Where(r => r.On && r.Do == Act.BackToSpot).All(r => r.When.Any(c => c.Kind is not (Cond.Always or Cond.FarFromSpot)));
    /// <summary>How far it steps back when things go badly, in the grades of <see cref="PackageSign.Back"/>.</summary>
    static int Flees(Package p)
    {
        int most = 0; foreach (var r in Main(p)) { if (r.On && r.Do is Act.BackAway or Act.BackToStart) { float v = r.Do == Act.BackToStart ? 99 : r.Value; if (r.For <= 0) foreach (var c in r.When) if (c.Kind is Cond.EnemyWithin or Cond.TargetWithin) v = MathF.Min(v, c.Value); most = Math.Max(most, v <= 2.5f ? 1 : v <= 5 ? 2 : 3); } if (!r.IsAim && RuleText.Closes(r)) break; }
        return most;
    }

    // ---------------------------------------------------------------- telling two apart

    /// <summary>For how many seconds of two calls something else can be heard: another note, a new stroke where the other has none, or the low horn. Half a second is everything.</summary>
    public static float Unlike(PackageCall a, PackageCall b)
    {
        const float dt = .005f; float sum = 0; for (float t = First; t < Ends; t += dt) { var (n, x) = a.At(t); var (m, y) = b.At(t); if (n != m && (n == 0 || m == 0 || Math.Abs(n - m) > 1) || x != y || a.Deep(t) != b.Deep(t)) sum += dt; } return sum;
    }
    /// <summary>The note at a moment, or 0, and whether it has only just been struck.</summary>
    (int Note, bool Struck) At(float t) { var b = Beats; for (int i = 0; i < b.Length; i++) if (t >= b[i].At && t < b[i].At + b[i].Len) return (Notes[i], t < b[i].At + .05f); return (0, false); }
    bool Deep(float t) => Place == 1 || Place == 2 && t >= Late;
}
