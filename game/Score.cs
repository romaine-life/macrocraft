namespace Macrocraft.Game;

/// <summary>
/// Writes the music note by note, all of it in D minor, so the menu, the battle and the end phrases belong together.
/// Loops are written onto a reel that wraps round: a note or an echo that runs past the end carries on at the start, so there is no seam to hide.
/// Has no Godot in it, so tools/sfxcheck can measure it.
/// </summary>
public static class Score
{
    public const int Hz = 44100;
    /// <param name="Loud">The level of its loudest three seconds, as RMS.</param>
    /// <param name="Bar">Length of a bar in seconds.</param>
    /// <param name="Chords">The notes of the chord under each bar, 0 being C.</param>
    public sealed record Piece(string Name, float[] L, float[] R, float Loud, bool Loops, double Bar, int[][] Chords)
    {
        /// <summary>The tune, if it has one: when each note starts, how long it lasts, and its pitch.</summary>
        public (double At, double Len, float Note)[] Tune = [];
    }

    /// <summary>Set to stop writing early, when the game is closing.</summary>
    public static volatile bool Stop;

    // ------------------------------------------------------------------ instruments

    sealed class Reel
    {
        public readonly float[] L, R, Wet; public readonly int N; readonly bool _loop; readonly Random _r;
        public Reel(double secs, bool loop, int seed) { N = (int)Math.Round(secs * Hz); L = new float[N]; R = new float[N]; Wet = new float[N]; _loop = loop; _r = new(seed); }
        public float Rand(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        int Start(double at) { int i = (int)Math.Round(at * Hz); return _loop ? ((i % N) + N) % N : Math.Max(0, i); }
        /// <summary>Lays a sound down at a moment, running on past the end of a loop to its start.</summary>
        void Lay(double at, float[] s, float gain, float pan, float wet)
        {
            float l = gain * MathF.Cos((pan + 1) * MathF.PI / 4), r = gain * MathF.Sin((pan + 1) * MathF.PI / 4), w = gain * wet; int j = Start(at);
            for (int i = 0; i < s.Length; i++, j++) { if (j >= N) { if (!_loop) break; j -= N; } float x = s[i]; L[j] += x * l; R[j] += x * r; Wet[j] += x * w; }
        }

        /// <summary>Bowed strings: three players a hair out of tune, spread across the room.</summary>
        public void Bow(double at, double len, float note, float gain, float pan = 0, float attack = .9f, float release = 1.3f, float bright = .35f, float wet = .5f)
        {
            if (Stop) return; int n = (int)((len + release) * Hz), a = (int)(attack * Hz), held = (int)(len * Hz); var s = new float[n]; float f = Freq(note);
            for (int p = -1; p <= 1; p++)
            {
                float ph = Rand(0, 1), step = f * (1 + p * .0021f) / Hz, slow = Rand(.11f, .19f) / Hz, sp = Rand(0, 1);
                for (int i = 0; i < n; i++) { ph += step; if (ph >= 1) ph -= 1; sp += slow; if (sp >= 1) sp -= 1; float b = bright + .12f * Sine.At(sp); s[i] = Dark.At(ph) * (1 - b) + Bright.At(ph) * b; }
                for (int i = 0; i < n; i++) s[i] *= Rise(i, a) * Fall(i - held, n - held); Lay(at, s, gain * .55f, Math.Clamp(pan + p * .55f, -1, 1), wet);
            }
        }
        /// <summary>A soft horn. It opens up as it gets louder, and the vibrato only comes in on a held note.</summary>
        public void Horn(double at, double len, float note, float gain, float pan = 0, float attack = .11f, float release = .4f, float bite = .4f, float wet = .55f)
        {
            if (Stop) return; int n = (int)((len + release) * Hz), a = (int)(attack * Hz), held = (int)(len * Hz); var s = new float[n]; float f = Freq(note), ph = 0, vp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Hz; vp += 5.1f / Hz; if (vp >= 1) vp -= 1; float vib = .0028f * Math.Clamp((t - .35f) * 1.6f, 0, 1) * Sine.At(vp); ph += f * (1 + vib) / Hz; if (ph >= 1) ph -= 1;
                float e = Rise(i, a) * Fall(i - held, n - held) * (.82f + .18f * MathF.Exp(-t * 3)), b = Math.Clamp(e * bite * 1.4f, 0, 1); s[i] = (Mellow.At(ph) * (1 - b) + Brass.At(ph) * b) * e;
            }
            Lay(at, s, gain, pan, wet);
        }
        /// <summary>A plucked string: a burst of noise going round and round, losing its edge each time.</summary>
        public void Pluck(double at, float note, float gain, float pan = 0, float hold = .9962f, float soft = .5f, float wet = .4f, float secs = 3)
        {
            if (Stop) return; int n = (int)(secs * Hz); var s = new float[n]; float f = Freq(note), len = Hz / f - .5f; int d = (int)len; float frac = len - d; var ring = new float[d + 2]; float lp = 0;
            for (int i = 0; i < d; i++) { lp += (Rand(-1, 1) - lp) * soft; ring[i] = lp; } float mean = ring.Take(d).Average(); for (int i = 0; i < d; i++) ring[i] -= mean;
            int size = d + 2, w = d; for (int i = 0; i < n; i++)
            {
                int r0 = (w - d + size) % size, r1 = (r0 - 1 + size) % size, r2 = (r1 - 1 + size) % size; float x = ring[r0] * (1 - frac) + ring[r1] * frac, y = ring[r1] * (1 - frac) + ring[r2] * frac;
                float v = (x + y) * .5f * hold; ring[w] = v; w = (w + 1) % size; s[i] = v * Fall(i - n + 4000, 4000);
            }
            Lay(at, s, gain * 1.6f, pan, wet);
        }
        /// <summary>A big hide drum: the skin drops in pitch as it settles, over the slap of the stick.</summary>
        public void Drum(double at, float gain, float from = 116, float to = 58, float decay = 5.5f, float slap = .35f, float pan = 0, float wet = .35f)
        {
            if (Stop) return; int n = (int)(MathF.Min(1.3f, 6 / decay) * Hz); var s = new float[n]; float ph = 0, p2 = 0, lp = 0;
            for (int i = 0; i < n; i++) { float t = i / (float)Hz, f = to + (from - to) * MathF.Exp(-t * 26); ph += f / Hz; p2 += f * 1.59f / Hz; lp += (Rand(-1, 1) - lp) * .16f; s[i] = (MathF.Sin(ph * MathF.Tau) * MathF.Exp(-t * decay) + .3f * MathF.Sin(p2 * MathF.Tau) * MathF.Exp(-t * decay * 2.2f) + lp * slap * 2.2f * MathF.Exp(-t * 38)) * Rise(i, 40) * Fall(i - n + 2000, 2000); }
            Lay(at, s, gain, pan, wet);
        }
        /// <summary>A dry tick, like a rim or a shaker.</summary>
        public void Tick(double at, float gain, float pan = 0, float decay = 60, float edge = .55f)
        {
            if (Stop) return; int n = (int)(6 / decay * Hz); var s = new float[n]; float lp = 0; for (int i = 0; i < n; i++) { float x = Rand(-1, 1); lp += (x - lp) * edge; s[i] = (x - lp) * MathF.Exp(-i / (float)Hz * decay) * Rise(i, 30); } Lay(at, s, gain, pan, .12f);
        }
        /// <summary>Air rushing up to a moment and stopping there.</summary>
        public void Swell(double until, double len, float gain) { if (Stop) return; int n = (int)(len * Hz); var s = new float[n]; float lp = 0; for (int i = 0; i < n; i++) { float t = i / (float)n; lp += (Rand(-1, 1) - lp) * (.04f + .3f * t * t); s[i] = lp * t * t * t * Fall(i - n + 900, 900); } Lay(until - len, s, gain, 0, .5f); }

        /// <summary>Adds the room, trims what is too low to hear, and sets the level.</summary>
        public Piece Done(string name, float loud, double bar, int[][] chords, float room = .3f)
        {
            if (!Stop) { Room(L, 0, room); Room(R, 23, room); LowCut(L); LowCut(R); }
            // The loudest three seconds decide the level, so a quiet bar does not make the rest too loud.
            int w = Math.Min(N, Hz * 3); double sum = 0, best = 0; for (int i = 0; i < N; i++) { sum += (L[i] * (double)L[i] + R[i] * (double)R[i]) / 2; if (i >= w) sum -= (L[i - w] * (double)L[i - w] + R[i - w] * (double)R[i - w]) / 2; best = Math.Max(best, sum); }
            float g = best > 0 ? loud / (float)Math.Sqrt(best / w) : 0;
            for (int i = 0; i < N; i++) { L[i] = Round(L[i] * g); R[i] = Round(R[i] * g); }
            if (!_loop) for (int i = 0; i < Hz / 5; i++) { float k = i / (Hz / 5f); L[N - 1 - i] *= k; R[N - 1 - i] *= k; }
            return new(name, L, R, loud, _loop, bar, chords);
        }
        static float Round(float x) { float a = MathF.Abs(x); return a < .55f ? x : MathF.Sign(x) * (.55f + .3f * MathF.Tanh((a - .55f) / .3f)); }
        // Eight echoes and four smears, run over a loop twice so that what rings past the end is already there at the start.
        void Room(float[] into, int wide, float gain)
        {
            int[] cl = [1557, 1617, 1491, 1422, 1277, 1356, 1188, 1116], al = [225, 556, 441, 341]; var c = cl.Select(x => new float[x + wide]).ToArray(); var a = al.Select(x => new float[x + wide]).ToArray(); var ci = new int[8]; var ai = new int[4]; var low = new float[8]; const float back = .845f, damp = .32f;
            float bass = 0; for (int pass = _loop ? 0 : 1; pass < 2; pass++) for (int i = 0; i < N; i++)
            {
                if ((i & 65535) == 0 && Stop) return; bass += (Wet[i] - bass) * .026f; float x = (Wet[i] - bass) * .03f, o = 0; // echoes of low notes only turn to mud
                for (int k = 0; k < 8; k++) { var b = c[k]; int j = ci[k]; float y = b[j]; o += y; low[k] = y * (1 - damp) + low[k] * damp; b[j] = x + low[k] * back; if (++j >= b.Length) j = 0; ci[k] = j; }
                for (int k = 0; k < 4; k++) { var b = a[k]; int j = ai[k]; float y = b[j]; b[j] = o + y * .5f; o = y - o; if (++j >= b.Length) j = 0; ai[k] = j; }
                if (pass == 1) into[i] += o * gain * 3;
            }
        }
        void LowCut(float[] x) { const float p0 = .9945f; float p = 0, o = 0; for (int pass = _loop ? 0 : 1; pass < 2; pass++) for (int i = 0; i < N; i++) { float v = x[i]; o = v - p + p0 * o; p = v; if (pass == 1) x[i] = o; } }
    }

    /// <summary>One turn of a wave, made from its overtones.</summary>
    sealed class Wave
    {
        const int Size = 2048; readonly float[] _t = new float[Size + 1];
        public Wave(params float[] parts) { for (int i = 0; i <= Size; i++) { double s = 0; for (int k = 0; k < parts.Length; k++) s += parts[k] * Math.Sin(Math.Tau * (k + 1) * i / Size); _t[i] = (float)s; } float rms = MathF.Sqrt(_t.Take(Size).Average(x => x * x)); for (int i = 0; i <= Size; i++) _t[i] *= .5f / rms; }
        public float At(float p) { float x = p * Size; int i = (int)x; return _t[i] + (_t[i + 1] - _t[i]) * (x - i); }
        public static Wave Falling(int n, float power) => new(Enumerable.Range(1, n).Select(k => 1 / MathF.Pow(k, power)).ToArray());
    }
    static readonly Wave Sine = new(1), Dark = Wave.Falling(8, 1.9f), Bright = Wave.Falling(14, 1.15f), Mellow = new(1, .5f, .28f, .14f, .07f, .03f), Brass = new(.7f, .9f, 1, .8f, .6f, .42f, .28f, .19f, .12f, .08f, .05f);
    static float Freq(float note) => 440 * MathF.Pow(2, (note - 69) / 12);
    static float Rise(int i, int n) => i >= n ? 1 : .5f - .5f * MathF.Cos(MathF.PI * i / n);
    static float Fall(int i, int n) => i <= 0 ? 1 : i >= n ? 0 : .5f + .5f * MathF.Cos(MathF.PI * i / n);

    // ------------------------------------------------------------------ the pieces

    static readonly int[] Dm = [2, 5, 9], Bb = [10, 2, 5], F = [5, 9, 0], C = [0, 4, 7], Gm = [7, 10, 2], BbM = [10, 2, 5, 9], Asus = [9, 2, 4], A = [9, 1, 4], D = [2, 6, 9];

    public static IEnumerable<Piece> All() => Rows.SelectMany(row => row).Select(write => write());
    /// <summary>The same pieces in three rows that can be written side by side, because no piece needs another one. What is heard first stands first.</summary>
    public static readonly Func<Piece>[][] Rows = [[TableRoom, Menu, Won, Lost], [Pulse, Drums], [BrassLayer]];

    /// <summary>The menu: slow strings, a horn tune that climbs by step, and a few plucked notes. The second half leaves the tune out.</summary>
    static Piece Menu()
    {
        const double beat = 60 / 63.0, bar = beat * 4; var r = new Reel(bar * 32, true, 11);
        // One entry per two bars, the last chord split: the notes the strings hold, lowest first.
        (int[] Name, float[] Notes)[] h = [(Dm, [38, 45, 50, 53, 57]), (Bb, [34, 46, 50, 53, 58]), (F, [41, 45, 48, 53, 57]), (C, [36, 43, 48, 52, 55]), (Gm, [31, 46, 50, 55, 58]), (Dm, [41, 45, 50, 53, 57]), (BbM, [34, 50, 53, 57]), (Asus, [33, 45, 50, 52, 57]), (A, [33, 45, 49, 52, 57])];
        var chords = new int[32][];
        for (int half = 0; half < 2; half++)
        {
            for (int k = 0; k < 9; k++)
            {
                int b0 = half * 16 + (k < 8 ? k * 2 : 15); int bars = k < 7 ? 2 : 1; if (k == 7) b0 = half * 16 + 14; for (int q = 0; q < bars; q++) chords[b0 + q] = h[k].Name;
                int notes = h[k].Notes.Length; for (int i = 0; i < notes; i++) r.Bow(b0 * bar, bars * bar - .2, h[k].Notes[i], i == 0 ? .11f : h[k].Notes[i] < 50 ? .06f : half == 0 ? .085f : .12f, i == 0 ? 0 : (i % 2 == 0 ? .4f : -.4f), 1.1f, 1.5f, i == 0 ? .4f : half == 0 ? .25f : .36f);
                // The same chord again an octave up, thinner, for air.
                for (int i = 1; i < notes; i++) if (h[k].Notes[i] >= 50) r.Bow(b0 * bar + .3, bars * bar - .5, h[k].Notes[i] + 12, half == 0 ? .035f : .055f, i % 2 == 0 ? -.7f : .7f, 1.6f, 1.8f, .3f, .7f);
                // Plucked notes answer the tune, and carry the second half alone.
                var up = h[k].Notes.Skip(1).Select(x => x + 12).ToArray(); int[] when = half == 0 ? [3, 6] : [0, 3, 4, 6, 7]; for (int q = 0; q < bars; q++) for (int i = 0; i < when.Length; i++) { int step = q * 3 + i * (half == 0 ? 2 : 1); r.Pluck((b0 + q) * bar + when[i] * beat / 2 + r.Rand(-.008f, .008f), up[step % up.Length] + (half == 1 && i == 3 ? 12 : 0), r.Rand(.12f, .17f) * (i == 0 ? 1.2f : 1), i % 2 == 0 ? -.35f : .35f); }
            }
            r.Drum(half * 16 * bar, .15f, 104, 56, 3.4f, .16f, 0, .6f); r.Drum((half * 16 + 8) * bar, .11f, 104, 56, 3.4f, .16f, 0, .6f);
        }
        // (bar, beat, length in beats, note): the same rising shape four times over the changing chords, then a turn back home.
        (int B, double T, double Len, float N)[] tune = [(0, 0, 2, 57), (0, 2, 2, 62), (1, 0, 1, 64), (1, 1, 3, 65), (2, 0, 1.5, 65), (2, 1.5, .5, 64), (2, 2, 2, 62), (3, 0, 4, 58), (4, 0, 2, 60), (4, 2, 2, 65), (5, 0, 1, 67), (5, 1, 3, 69), (6, 0, 1.5, 67), (6, 1.5, .5, 65), (6, 2, 2, 64), (7, 0, 4, 60),
            (8, 0, 2, 62), (8, 2, 2, 67), (9, 0, 1, 69), (9, 1, 3, 70), (10, 0, 1.5, 69), (10, 1.5, .5, 67), (10, 2, 2, 65), (11, 0, 4, 62), (12, 0, 1, 62), (12, 1, 1, 64), (12, 2, 2, 65), (13, 0, 2, 69), (13, 2, 2, 65), (14, 0, 2, 64), (14, 2, 2, 62), (15, 0, 4, 61)];
        foreach (var (b, t, len, n) in tune) { r.Horn(b * bar + t * beat, len * beat * .94, n, .40f, -.12f, .10f, .35f, .35f, .4f); r.Horn(b * bar + t * beat + .012, len * beat * .94, n - 12, .08f, .2f, .16f, .4f, .15f); }
        return r.Done("menu", .085f, bar, chords) with { Tune = tune.Select(x => (x.B * bar + x.T * beat, x.Len * beat, x.N)).ToArray() };
    }

    // ------------------------------------------------------------------ the battle

    const double BattleBeat = 60 / 104.0, BattleBar = BattleBeat * 4; const int PartBars = 16;
    /// <summary>One part of the battle music: eight chords of two bars each, how the low strings run, where the drums and the brass land, and a tune of its own.</summary>
    /// <param name="Run">The steps of the low strings over two bars, in eighths. 15 is the third above the octave.</param>
    /// <param name="Lean">The eighths they lean on.</param>
    /// <param name="Beats">The big drum: which eighths of a bar, and how hard.</param>
    /// <param name="Taps">The small drums between them.</param>
    /// <param name="Holds">The brass: from which beat of two bars, for how many beats, how loud.</param>
    sealed record Part((int[] Name, float Root, float[] Mid)[] Chords, int[][] Run, int[] Lean, (int I, float G)[] Beats, int[] Taps, (double T, double Len, float G)[] Holds, (int B, double T, double Len, float N)[] Tune);
    static readonly (int[], float, float[]) dm = (Dm, 38, [53, 57, 62]), dm2 = (Dm, 38, [50, 53, 57]), bb = (Bb, 34, [50, 53, 58]), c = (C, 36, [52, 55, 60]), gm = (Gm, 43, [50, 55, 58]), a = (A, 33, [49, 52, 57]), f = (F, 41, [53, 57, 60]);

    /// <summary>
    /// Five parts, three minutes and five seconds in all. Each ends on a chord that leads into the next, the last one into the first, and every fight begins with another one
    /// (<see cref="Music"/>): the march with the tune of the menu; a long line that climbs; a dark one with half the drums; a rise in three steps; and short calls that answer each other.
    /// </summary>
    static readonly Part[] Parts =
    [
        new([dm, dm2, bb, c, dm, dm2, gm, a], [[0, 0, 7, 0, 12, 0, 15, 12], [0, 0, 7, 12, 15, 12, 7, 0]], [0, 3, 6], [(0, 1), (3, .72f), (6, .82f)], [2, 5, 7], [(0, 1.35, 1), (1.5, 1.35, .8f), (3, .8, .9f), (4, 3.2, 1)],
            [(0, 0, 1.5, 57), (0, 1.5, 1.5, 62), (0, 3, 1, 64), (1, 0, 4, 65), (2, 0, 1.5, 65), (2, 1.5, 1.5, 64), (2, 3, 1, 62), (3, 0, 4, 57), (4, 0, 1.5, 58), (4, 1.5, 1.5, 62), (4, 3, 1, 65), (5, 0, 4, 70), (6, 0, 1.5, 67), (6, 1.5, 1.5, 64), (6, 3, 1, 62), (7, 0, 4, 60),
             (8, 0, 1.5, 57), (8, 1.5, 1.5, 62), (8, 3, 1, 64), (9, 0, 4, 65), (10, 0, 1.5, 69), (10, 1.5, 1.5, 67), (10, 3, 1, 65), (11, 0, 4, 62), (12, 0, 1.5, 62), (12, 1.5, 1.5, 67), (12, 3, 1, 69), (13, 0, 4, 70), (14, 0, 1.5, 69), (14, 1.5, 1.5, 67), (14, 3, 1, 64), (15, 0, 4, 61)]),
        new([dm, f, c, gm, bb, f, gm, a], [[0, 7, 12, 7, 15, 7, 12, 7], [0, 7, 12, 15, 12, 7, 12, 7]], [0, 4], [(0, 1), (4, .7f), (7, .45f)], [2, 6], [(0, 3.4, 1), (4, 1.35, .8f), (5.5, 1.35, .8f), (7, .8, .9f)],
            [(0, 0, 3, 69), (0, 3, 1, 67), (1, 0, 4, 65), (2, 0, 3, 69), (2, 3, 1, 72), (3, 0, 4, 69), (4, 0, 3, 67), (4, 3, 1, 64), (5, 0, 4, 60), (6, 0, 3, 62), (6, 3, 1, 67), (7, 0, 4, 70), (8, 0, 3, 70), (8, 3, 1, 69), (9, 0, 4, 65), (10, 0, 3, 69), (10, 3, 1, 67), (11, 0, 4, 60),
             (12, 0, 2, 62), (12, 2, 2, 67), (13, 0, 4, 70), (14, 0, 2, 69), (14, 2, 2, 64), (15, 0, 4, 61)]),
        new([dm2, gm, dm2, a, bb, gm, a, a], [[0, 0, 0, 7, 0, 0, 7, 0], [0, 0, 0, 7, 12, 7, 0, 0]], [0, 3, 6], [(0, 1), (5, .55f)], [3, 7], [(0, 6.4, .95f), (7, .8, .7f)],
            [(0, 0, 4, 57), (1, 0, 3, 62), (1, 3, 1, 60), (2, 0, 4, 58), (3, 0, 3, 62), (3, 3, 1, 60), (4, 0, 4, 57), (5, 0, 4, 65), (6, 0, 4, 64), (7, 0, 4, 61), (8, 0, 4, 62), (9, 0, 2, 65), (9, 2, 2, 58), (10, 0, 4, 55), (11, 0, 2, 58), (11, 2, 2, 62), (12, 0, 4, 57), (13, 0, 2, 61), (13, 2, 2, 64), (14, 0, 4, 69), (15, 0, 4, 61)]),
        new([bb, c, dm, dm2, bb, c, a, dm], [[0, 7, 12, 15, 12, 7, 12, 15], [12, 7, 0, 7, 12, 15, 12, 7]], [0, 3, 6], [(0, 1), (3, .8f), (4, .5f), (6, .85f)], [1, 5, 7], [(0, 1.85, 1), (2, 1.85, .85f), (4, 1.85, .95f), (6, 1.85, 1)],
            [(0, 0, 1.5, 58), (0, 1.5, 2.5, 65), (1, 0, 4, 62), (2, 0, 1.5, 60), (2, 1.5, 2.5, 67), (3, 0, 4, 64), (4, 0, 1.5, 62), (4, 1.5, 2.5, 69), (5, 0, 4, 65), (6, 0, 1.5, 69), (6, 1.5, 1.5, 67), (6, 3, 1, 65), (7, 0, 4, 62), (8, 0, 1.5, 62), (8, 1.5, 2.5, 70), (9, 0, 4, 65), (10, 0, 1.5, 64), (10, 1.5, 2.5, 72), (11, 0, 4, 67),
             (12, 0, 1.5, 69), (12, 1.5, 1.5, 67), (12, 3, 1, 64), (13, 0, 4, 61), (14, 0, 1.5, 65), (14, 1.5, 1.5, 64), (14, 3, 1, 61), (15, 0, 4, 62)]),
        new([gm, dm, bb, f, gm, dm2, a, dm], [[0, 12, 7, 12, 0, 12, 7, 15], [0, 12, 7, 12, 15, 12, 7, 0]], [0, 3, 6], [(0, 1), (2, .5f), (3, .72f), (6, .82f)], [4, 5, 7], [(0, .8, 1), (1.5, .8, .9f), (3, .8, .9f), (4, .8, 1), (5.5, .8, .9f), (6.5, 1.3, 1)],
            [(0, 0, .5, 62), (0, .5, .5, 62), (0, 1, 2, 67), (0, 3, 1, 70), (1, 0, 3, 67), (2, 0, .5, 62), (2, .5, .5, 62), (2, 1, 2, 65), (2, 3, 1, 69), (3, 0, 3, 65), (4, 0, .5, 65), (4, .5, .5, 65), (4, 1, 2, 70), (4, 3, 1, 69), (5, 0, 3, 65), (6, 0, .5, 60), (6, .5, .5, 60), (6, 1, 2, 65), (6, 3, 1, 69), (7, 0, 3, 72),
             (8, 0, .5, 62), (8, .5, .5, 62), (8, 1, 2, 70), (8, 3, 1, 69), (9, 0, 3, 67), (10, 0, .5, 62), (10, .5, .5, 62), (10, 1, 2, 69), (10, 3, 1, 67), (11, 0, 3, 65), (12, 0, .5, 64), (12, .5, .5, 64), (12, 1, 2, 69), (12, 3, 1, 67), (13, 0, 3, 64), (14, 0, 1.5, 65), (14, 1.5, 1.5, 64), (14, 3, 1, 61), (15, 0, 4, 62)]),
    ];
    /// <summary>When each part of the battle music begins, in seconds.</summary>
    public static double[] Begins => [.. Enumerable.Range(0, Parts.Length).Select(i => i * PartBars * BattleBar)];
    static int[][] BattleChords() => [.. Parts.SelectMany(p => Enumerable.Range(0, PartBars).Select(b => p.Chords[b / 2].Name))];
    static IEnumerable<(Part P, int B, double At)> Bars() => Parts.SelectMany((p, i) => Enumerable.Range(0, PartBars).Select(b => (p, b, (i * PartBars + b) * BattleBar)));

    // The battle has three layers of the same length that are always playing together: a pulse, then drums, then brass. The game fades the upper two in as the fight gets harder.

    /// <summary>Low strings that push forward without being loud. Chord notes only, so the harmony is clear even when this plays alone.</summary>
    static Piece Pulse()
    {
        const double beat = BattleBeat, bar = BattleBar, half = beat / 2; var p = new Reel(Parts.Length * PartBars * bar, true, 21);
        foreach (var (part, b, at) in Bars())
        {
            var (name, root, mid) = part.Chords[b / 2]; float o = root + (root < 38 ? 12 : 0); bool major = (name[1] - name[0] + 12) % 12 == 4; var run = part.Run[b % 2];
            for (int i = 0; i < 8; i++) { bool strong = part.Lean.Contains(i); int step = run[i]; if (step == 15 && major) step = 16; p.Bow(at + i * half + p.Rand(-.004f, .004f), half * .42, o + step, strong ? .26f : .16f, strong ? 0 : (i % 2 == 0 ? .35f : -.35f), .012f, .09f, strong ? .7f : .45f, .3f); }
            if (b % 2 == 0) { p.Bow(at, bar * 2 - .15, root, .07f, 0, .5f, .7f, .5f, .3f); foreach (float n in mid) p.Bow(at, bar * 2 - .15, n, .05f, (n - 57) / 9, .7f, .8f, .25f, .6f); } if (b % 4 == 0) p.Drum(at, .16f, 100, 54, 3.6f, .2f, 0, .5f);
        }
        return p.Done("battle1", .06f, bar, BattleChords(), .22f);
    }
    static Piece Drums()
    {
        const double beat = BattleBeat, bar = BattleBar, half = beat / 2; var d = new Reel(Parts.Length * PartBars * bar, true, 22);
        foreach (var (part, b, at) in Bars())
        {
            bool turn = b % 4 == 3; foreach (var (i, g) in part.Beats) d.Drum(at + i * half, .48f * g, 128, 64, 6.5f, .75f, i == 0 ? 0 : i % 2 == 1 ? -.25f : .25f);
            foreach (int i in part.Taps) d.Drum(at + i * half + d.Rand(-.005f, .005f), .19f, 240, 150, 12, 1f, i == 5 ? .5f : -.5f, .25f);
            if (turn) for (int i = 0; i < 6; i++) d.Drum(at + (5 + i * .5) * half, .16f + .05f * i, 250 - i * 14, 150 - i * 8, 10, .9f, -.5f + i * .2f, .3f);
            for (int i = 0; i < 16; i++) d.Tick(at + i * half / 2 + d.Rand(-.003f, .003f), (i % 4 == 2 ? .17f : .09f) * d.Rand(.8f, 1.15f), i % 2 == 0 ? .35f : -.35f, i % 4 == 2 ? 42 : 85);
        }
        return d.Done("battle2", .075f, bar, BattleChords(), .22f);
    }
    /// <summary>Brass holds the chord and leans on the beats of its part; a horn plays the tune.</summary>
    static Piece BrassLayer()
    {
        const double beat = BattleBeat, bar = BattleBar; var h = new Reel(Parts.Length * PartBars * bar, true, 23); var tune = new List<(double, double, float)>();
        for (int q = 0; q < Parts.Length; q++)
        {
            double from = q * PartBars * bar; for (int k = 0; k < PartBars / 2; k++)
            {
                double at = from + k * 2 * bar; var (_, root, mid) = Parts[q].Chords[k]; float low = root + (root < 36 ? 12 : 0); foreach (float n in mid) h.Bow(at, bar * 2 - .1, n + 12, .05f, n % 2 == 0 ? .6f : -.6f, .35f, .5f, .6f, .4f);
                foreach (var (t, len, g) in Parts[q].Holds) foreach (float n in new[] { low, low + 7, low + 12 }) h.Horn(at + t * beat, len * beat, n, .125f * g, n == low ? 0 : n > low + 9 ? .3f : -.3f, .035f, .16f, .85f, .4f);
            }
            foreach (var (b, t, len, n) in Parts[q].Tune) { h.Horn(from + b * bar + t * beat, len * beat * .92, n, n < 65 ? .47f : .43f, -.1f, .035f, .14f, n < 65 ? .3f : .62f, .35f); /* Low notes are blown softer, or their own octave would cover them. */ tune.Add((from + b * bar + t * beat, len * beat, n)); }
        }
        return h.Done("battle3", .075f, bar, BattleChords(), .26f) with { Tune = [.. tune] };
    }

    /// <summary>The tune's first four notes, turned to the major and arriving.</summary>
    static Piece Won()
    {
        const double beat = 60 / 104.0; var r = new Reel(6.2, false, 31); double t = .02;
        foreach (var (at, len, n) in new[] { (0.0, .45, 57f), (.5, .45, 62f), (1.0, .45, 64f), (1.5, .45, 66f), (2.0, 4.4, 74f) }) { r.Horn(t + at * beat, len * beat, n, .27f, -.1f, .03f, .5f, .7f); r.Horn(t + at * beat, len * beat, n - 12, .2f, .2f, .03f, .5f, .5f); }
        foreach (var (n, g) in new[] { (38f, .1f), (45f, .07f), (50f, .15f), (54f, .06f), (57f, .1f), (62f, .15f), (66f, .05f), (69f, .06f) }) { r.Horn(t + 2 * beat, 4.2 * beat, n, g, (n - 54) / 26, .05f, 1.2f, .5f); if (n >= 50) r.Bow(t + 2 * beat, 4.2 * beat, n + 12, g * .4f, (54 - n) / 26, .3f, 1.3f, .4f); }
        r.Swell(t + 2 * beat, 1.1, .4f); r.Drum(t, .32f, 128, 64, 6, .7f); r.Drum(t + .5 * beat, .2f, 128, 64, 6, .7f); r.Drum(t + beat, .24f, 128, 64, 6, .7f); r.Drum(t + 1.5 * beat, .28f, 128, 64, 6, .7f); r.Drum(t + 2 * beat, .55f, 124, 58, 4, .8f, 0, .5f); r.Drum(t + 4 * beat, .22f, 118, 58, 4, .6f);
        return r.Done("won", .11f, 6.2, [D], .3f);
    }

    /// <summary>The same notes falling instead, down to a bare low chord.</summary>
    static Piece Lost()
    {
        const double beat = 60 / 76.0; var r = new Reel(6.6, false, 32); double t = .02;
        foreach (var (at, len, n) in new[] { (0.0, .95, 65f), (1.0, .95, 64f), (2.0, 3.6, 62f) }) { r.Horn(t + at * beat, len * beat, n, .27f, -.1f, .09f, .8f, .3f); r.Horn(t + at * beat, len * beat, n - 12, .15f, .2f, .1f, .8f, .2f); }
        foreach (float n in new[] { 34f, 46, 53, 58 }) r.Bow(t, 1.85 * beat, n, n == 34 ? .1f : .11f, (n - 48) / 30, .15f, .5f, .35f); foreach (float n in new[] { 38f, 50, 53, 57 }) r.Bow(t + 2 * beat, 3.4 * beat, n, n < 40 ? .1f : .11f, (n - 50) / 20, .25f, 1.6f, .3f);
        r.Drum(t, .18f, 112, 58, 3.8f, .4f, 0, .5f); r.Drum(t + 2 * beat, .34f, 108, 54, 3.2f, .5f, 0, .6f); r.Drum(t + 3 * beat, .13f, 108, 54, 3.4f, .3f, 0, .6f);
        return r.Done("lost", .1f, 6.6, [Dm], .34f);
    }

    /// <summary>A quiet room around the table: low air, a hearth in the corner, now and then a board that settles.</summary>
    static Piece TableRoom()
    {
        const double secs = 47; var r = new Reel(secs, true, 41); float a = 0, b = 0, c = 0; var air = new float[r.N + Hz];
        for (int i = 0; i < air.Length && !Stop; i++) { a += (r.Rand(-1, 1) - a) * .022f; b += (a - b) * .03f; c += (r.Rand(-1, 1) - c) * .05f; air[i] = b * 1.1f * (.75f + .25f * Sine.At((float)((i * 3L % r.N) / (double)r.N))) + c * .012f; }
        // Noise has no beginning, so a second more than needed is made and folded back over the start.
        for (int i = 0; i < Hz; i++) { float k = i / (float)Hz; air[i] = air[i] * MathF.Sqrt(k) + air[r.N + i] * MathF.Sqrt(1 - k); }
        for (int i = 0; i < r.N; i++) { r.L[i] += air[i]; r.R[i] += air[(i + r.N / 3) % r.N]; }
        double t = 0; while (t < secs) { t += -Math.Log(1 - r.Rand(0, .999f)) * .16; r.Tick(t, .012f * MathF.Pow(r.Rand(.2f, 1), 3) * 6, r.Rand(.2f, .8f), r.Rand(90, 420), r.Rand(.25f, .7f)); }
        foreach (double at in new[] { 8.3, 21.7, 38.9 }) for (int i = 0; i < 5; i++) r.Drum(at + i * r.Rand(.05f, .09f), .012f, 190 + i * 12, 150, 26, .5f, -.6f, .5f);
        return r.Done("room", .012f, secs, [], .5f);
    }
}
