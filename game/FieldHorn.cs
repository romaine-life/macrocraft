using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Blows the notes of a <see cref="PackageCall"/> on a small field horn. Has no Godot in it, so tools/sfxcheck can measure the results.</summary>
public static class FieldHorn
{
    const int Hz = Synth.Hz;
    /// <summary>How loud the loudest tenth of a second is, as RMS. All calls share it.</summary>
    public const float Level = .12f;
    /// <param name="From">The last note between here and <paramref name="To"/> goes round for as long as the key is held. The end of the call comes after it. Both are 0 for a call that cannot be held.</param>
    public sealed record Blown(float[] Data, int From, int To);

    public static double Pitch(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);
    static float Ease(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    public static Blown Blow(PackageCall c)
    {
        var beats = c.Beats; int k = beats.Length; float stop = c.Broken ? beats[^1].At + beats[^1].Len : PackageCall.Held, end = c.Broken ? stop + .012f : PackageCall.Ends; int to = (int)(PackageCall.Held * Hz), round = 0;
        var pitch = c.Notes.Select(Pitch).ToArray(); double low = Pitch(PackageCall.Low);
        // The stretch that goes round has to hold a whole number of waves of both horns, or it would click once every time round. The best length bends them by less than anyone can hear.
        if (!c.Broken)
        {
            double best = 1e9; for (int n = Hz * 45 / 1000; n <= Hz * 66 / 1000; n++) { double off = Math.Max(Cents(pitch[^1], n), c.Place > 0 ? Cents(low, n) : 0); if (off < best - 1e-9) { best = off; round = n; } }
            pitch[^1] = Whole(pitch[^1], round); if (c.Place > 0) low = Whole(low, round);
        }
        var d = new float[(int)((end + .036f) * Hz)]; Horn(d, beats, pitch, stop, end, .30f, c.On, c.Apart, 7);
        if (c.Place > 0) { float at = c.Place == 1 ? PackageCall.First : PackageCall.Late; Horn(d, [(at, PackageCall.Ends - at)], [low], stop, end, .25f, null, false, 9); }
        Near(d);
        int w = Hz / 10; double sum = 0, most = 0; for (int i = 0; i < d.Length; i++) { sum += d[i] * (double)d[i]; if (i >= w) sum -= d[i - w] * (double)d[i - w]; most = Math.Max(most, sum); } float g = Level / (float)Math.Sqrt(most / w); for (int i = 0; i < d.Length; i++) d[i] *= g;
        for (int i = 1; i < k; i++) Tap(d, beats[i].At, i == k - 1 ? .20f : .14f, 20 + i); int fade = (int)(.004f * Hz); for (int i = 0; i < fade; i++) d[^(i + 1)] *= i / (float)fade;
        return new(d, c.Broken ? 0 : to - round, c.Broken ? 0 : to);
    }
    static double Whole(double f, int n) => Math.Round(f * n / Hz) * Hz / n;
    static double Cents(double f, int n) => Math.Abs(1200 * Math.Log2(Whole(f, n) / f));

    /// <summary>One horn, blown without a break through all its notes. Each is tongued: a short dip, a small slide up into the pitch, a bright start that settles.</summary>
    static void Horn(float[] d, (float At, float Len)[] notes, double[] pitch, float stop, float end, float gain, Pipe? on, bool apart, int seed)
    {
        const int block = 32; var r = new Random(seed); double ph = 0; float air = 0; Span<float> now = stackalloc float[24], step = stackalloc float[24]; int from = (int)(notes[0].At * Hz), last = Math.Min(d.Length, (int)(end * Hz)), n = 0;
        for (int i = from; i < last; i++)
        {
            float t = i / (float)Hz; while (n + 1 < notes.Length && t >= notes[n + 1].At) n++; float x = t - notes[n].At; double f = pitch[n] * (1 - .02f * (1 - Ease(x / .024f)));
            if ((i - from) % block == 0) { float b = Breath(t + block / (float)Hz, notes, stop, end, apart); for (int k = 0; k < now.Length; k++) step[k] = (Part(k + 1, f, b, on) - now[k]) / block; }
            ph += Math.Tau * f / Hz; double c = Math.Cos(ph) * 2, s0 = 0, s1 = Math.Sin(ph), sum = 0; for (int k = 0; k < now.Length; k++) { now[k] += step[k]; sum += s1 * now[k]; double q = c * s1 - s0; s0 = s1; s1 = q; }
            air += ((float)r.NextDouble() * 2 - 1 - air) * .22f; d[i] += ((float)sum + air * (on == Pipe.Whistle ? .5f : .22f) * (1 - Ease(x / .05f)) * Ease(x / .006f)) * gain;
        }
    }
    /// <summary>How hard the horn is blown at a moment, from 0 to 1. Nothing moves any more 80 ms into a note, so the last one can go round.</summary>
    static float Breath(float t, (float At, float Len)[] notes, float stop, float end, bool apart)
    {
        int n = 0; while (n + 1 < notes.Length && t >= notes[n + 1].At) n++; float x = t - notes[n].At; if (x < 0) return 0; bool tied = n > 0 && !apart; float rest = tied ? .22f : 0;
        float b = (rest + (1 - rest) * Ease(x / .013f)) * (.66f + .26f * (1 - Ease(x / .08f)));
        if (n + 1 < notes.Length) b *= apart ? 1 - Ease((x - notes[n].Len + .018f) / .018f) : 1 - .78f * Ease((x - (notes[n + 1].At - notes[n].At) + .014f) / .013f);
        return t <= stop ? b : b * (1 - Ease((t - stop) / (end - stop)));
    }
    /// <summary>How strong one overtone is. Harder blowing brings out the high ones, and the bell carries what lies round 1300 Hz.</summary>
    /// <param name="on">Null for the low horn under a call.</param>
    static float Part(int k, double f, float b, Pipe? on)
    {
        double at = f * k; if (at > 9000 || b <= 0) return 0; double hard = .16 + b * b; double Near(double hz, double wide) { double far = Math.Log2(at / hz) / wide; return Math.Exp(-far * far); }
        return b * (float)(on switch
        {
            Pipe.Bugle => Math.Exp(-(at - f) / (4600 * hard)) / Math.Pow(k, .42) * (.6 + 1.15 * Near(2200, .75)),
            // A reed has its odd overtones, and hardly any of the even ones.
            Pipe.Reed => Math.Exp(-(at - f) / (4200 * hard)) / Math.Sqrt(k) * (k % 2 == 0 ? .22 : 1) * (.6 + 1.1 * Near(1900, .8)),
            // A whistle is almost one pure tone; blown this hard the octave and the fifth above it come along.
            Pipe.Whistle => k switch { 1 => 1.1, 2 => .75, 3 => .42, 4 => .3, 5 => .1, _ => 0 },
            Pipe.Horn => Math.Exp(-(at - f) / (3300 * hard)) / Math.Sqrt(k) * (.6 + .9 * Near(1300, .75)),
            _ => Math.Exp(-(at - f) / (2100 * hard)) / Math.Sqrt(k) * (.6 + .9 * Near(1300, .75)),
        });
    }
    /// <summary>The ground and a wall close by answer a moment later. Without that a horn sounds as if it were blown inside your head.</summary>
    static void Near(float[] d) { var dry = (float[])d.Clone(); foreach (var (late, g) in new[] { (577, .20f), (957, .14f), (1513, .09f) }) for (int i = late; i < d.Length; i++) d[i] += dry[i - late] * g; }
    /// <summary>A light stroke on a side drum under a note. Gone completely before the note goes round.</summary>
    static void Tap(float[] d, float at, float gain, int seed)
    {
        var r = new Random(seed); double ph = 0; float l1 = 0, l2 = 0, h = 0; int from = (int)(at * Hz), n = Math.Min((int)(.075f * Hz), d.Length - from);
        for (int i = 0; i < n; i++) { float t = i / (float)Hz; ph += Math.Tau * (172 + 90 * MathF.Exp(-t * 60)) / Hz; l1 += ((float)r.NextDouble() * 2 - 1 - l1) * .5f; l2 += (l1 - l2) * .5f; h += (l2 - h) * .16f; d[from + i] += ((float)Math.Sin(ph) * MathF.Exp(-t * 42) + (l2 - h) * .9f * MathF.Exp(-t * 60)) * Math.Min(1, t / .0012f) * (1 - Ease((t - .04f) / .034f)) * gain; }
    }
}

public static partial class Synth
{
    /// <summary>What a package key sounds like at once, before its call: the thud it always had, struck on a field drum. Left hand, right hand, and never quite the same twice. "loose" is the same for manual, a latch falling open.</summary>
    public static IEnumerable<Sound> Strokes()
    {
        for (int i = 0; i < 4; i++) { var t = new Take(.3f, 150 + i); float f = (i % 2 == 0 ? 1.02f : .975f) * t.R(.99f, 1.01f), snare = i % 2 == 0 ? .2f : .15f; yield return t.Hiss(0, 1200, 4600, 190, .7f).Ring(0, 620 * f, 75, .2f).Tone(.04f, 185 * f, 88 * f, 40, 27, 1f, .0012f, .35f).Hiss(.04f, 350, 2400, 80, .7f).Tone(.04f, 268 * f, 178 * f, 36, 32, .3f, .001f, .4f).Hiss(.043f, 1700, 6500, 34, snare, .002f).Drive(1.15f).Done("stroke" + (i + 1), .21f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.28f, 156 + i); float f = i == 0 ? 1.015f : .985f; yield return t.Hiss(0, 900, 3400, 200, .35f).Ring(0, 540 * f, 70, .12f).Tone(.07f, 150 * f, 66 * f, 40, 25, 1f, .0012f, .3f).Hiss(.07f, 700, 3000, 150, .35f).Drive(1.3f).Done("loose" + (i + 1), .18f); }
    }
}
