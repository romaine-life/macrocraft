namespace Macrocraft.Game;

/// <summary>Makes every sound from sine waves and noise. Has no Godot in it, so tools/sfxcheck can measure the results.</summary>
public static partial class Synth
{
    public const int Hz = 44100;
    /// <param name="Loud">Loudest 50 ms, as RMS. Sounds of one family share a level, so the mix is set by gain alone.</param>
    public sealed record Sound(string Name, float[] Data, float Loud);

    sealed class Take(float secs, int seed)
    {
        public readonly float[] D = new float[(int)(secs * Hz)]; readonly Random _r = new(seed); public float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        /// <summary>A tone that slides from one pitch to another and dies away.</summary>
        public Take Tone(float at, float f0, float f1, float slide, float decay, float gain, float attack = .001f, float second = 0)
        {
            double ph = 0; for (int i = (int)(at * Hz); i < D.Length; i++) { float t = i / (float)Hz - at; ph += Math.Tau * (f1 + (f0 - f1) * MathF.Exp(-t * slide)) / Hz; float s = (float)(Math.Sin(ph) + second * Math.Sin(ph * 2)); D[i] += s * MathF.Exp(-t * decay) * Math.Min(1, t / attack) * gain; } return this;
        }
        /// <summary>Noise kept between two frequencies.</summary>
        public Take Hiss(float at, float low, float high, float decay, float gain, float attack = .0008f)
        {
            float a = 1 - MathF.Exp(-MathF.Tau * high / Hz), b = 1 - MathF.Exp(-MathF.Tau * low / Hz), l1 = 0, l2 = 0, h = 0; float norm = MathF.Sqrt(Hz / 2f / Math.Max(200, high - low)) * 2.1f;
            for (int i = (int)(at * Hz); i < D.Length; i++) { float t = i / (float)Hz - at; l1 += (R(-1, 1) - l1) * a; l2 += (l1 - l2) * a; h += (l2 - h) * b; D[i] += (l2 - h) * norm * MathF.Exp(-t * decay) * Math.Min(1, t / attack) * gain; } return this;
        }
        /// <summary>Struck metal: partials that are not in tune with each other.</summary>
        public Take Ring(float at, float f, float decay, float gain) { float[] m = [1, 1.51f, 2.32f, 3.17f, 4.23f]; for (int k = 0; k < m.Length; k++) Tone(at, f * m[k], f * m[k], 0, decay * (1 + k * .5f), gain / (1 + k * .8f)); return this; }
        /// <summary>A horn. The harder it is blown the brighter it gets, as real brass does, and a growl makes it shake.</summary>
        /// <param name="pitch">Pitch at each moment of the note, in Hz.</param>
        /// <param name="blow">How hard it is blown at each moment, from 0 to 1.</param>
        public Take Brass(float at, float secs, Func<float, float> pitch, Func<float, float> blow, float gain, float bright, float growl = 0, float rate = 27)
        {
            double ph = R(0, 6), gp = 0; float drift = 0, h = 0; int from = (int)(at * Hz), to = Math.Min(D.Length, from + (int)(secs * Hz)); Span<float> amp = stackalloc float[28];
            for (int i = from; i < to; i++)
            {
                float t = (i - from) / (float)Hz, b = Math.Clamp(blow(t), 0, 1), f = pitch(t) * (1 + .004f * MathF.Sin(t * 34) * b); if ((i & 63) == 0) { drift += (R(-1, 1) - drift) * .1f; float cut = bright * (.18f + b * b); for (int k = 0; k < amp.Length; k++) amp[k] = f * (k + 1) > 9000 ? 0 : MathF.Exp(-f * k / cut) / MathF.Sqrt(k + 1); }
                ph += Math.Tau * f / Hz; gp += Math.Tau * rate * (1 + drift * .3f) / Hz; double c = Math.Cos(ph) * 2, s0 = 0, s1 = Math.Sin(ph), sum = 0; for (int k = 0; k < amp.Length && amp[k] > 1e-3f; k++) { sum += s1 * amp[k]; double n = c * s1 - s0; s0 = s1; s1 = n; }
                h += (R(-1, 1) - h) * .2f; D[i] += (float)(sum + h * .25 * b) * b * (1 - growl * (.5f + .5f * (float)Math.Sin(gp))) * gain;
            }
            return this;
        }
        /// <summary>A cast bell: a hum, a strike note and a minor third, as bells have.</summary>
        public Take Bell(float at, float f, float gain) { (float M, float G, float D)[] p = [(.5f, .5f, 2.2f), (1, 1, 3.4f), (1.19f, .7f, 4.4f), (1.5f, .45f, 5), (2, .8f, 6), (2.74f, .4f, 9), (3.76f, .28f, 13), (5.4f, .16f, 20)]; foreach (var (m, g, d) in p) Tone(at, f * m, f * m, 0, d, gain * g * .4f, .0008f); return Hiss(at, 1500, 7000, 170, gain * .35f); }
        public Take Drive(float k) { for (int i = 0; i < D.Length; i++) D[i] = MathF.Tanh(D[i] * k); return this; }
        public Sound Done(string name, float loud)
        {
            // Remove any constant offset, then fade both ends to zero so nothing clicks.
            float last = 0, prev = 0; for (int i = 0; i < D.Length; i++) { float x = D[i]; last = x - prev + .9975f * last; prev = x; D[i] = last; }
            int fi = (int)(Hz * .0006f), fo = Math.Min(D.Length / 4, (int)(Hz * .02f)); for (int i = 0; i < D.Length; i++) D[i] *= Math.Min(1, i / (float)fi) * Math.Min(1, (D.Length - 1 - i) / (float)fo);
            float g = loud / Math.Max(1e-6f, Loudest(D)), peak = 0; for (int i = 0; i < D.Length; i++) { D[i] *= g; peak = Math.Max(peak, Math.Abs(D[i])); }
            // Sharp attacks are rounded off rather than clipped, then held under the ceiling.
            if (peak > .6f) for (int i = 0; i < D.Length; i++) { float a = Math.Abs(D[i]); if (a > .6f) D[i] = MathF.Sign(D[i]) * (.6f + .28f * MathF.Tanh((a - .6f) / .28f)); }
            return new(name, D, loud);
        }
    }
    public static float Loudest(float[] d) { int w = Math.Min(d.Length, Hz / 20); double sum = 0, best = 0; for (int i = 0; i < d.Length; i++) { sum += d[i] * (double)d[i]; if (i >= w) sum -= d[i - w] * (double)d[i - w]; best = Math.Max(best, sum); } return (float)Math.Sqrt(best / w); }

    static float Ease(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
    /// <summary>Sounds named "shot", "shot2", ... are takes of the same sound, picked at random.</summary>
    public static string Name(Sound s) => s.Name.TrimEnd('2', '3', '4', '5', '6');
    public static IEnumerable<Sound> All() => Rest().Concat(Answers());
    static IEnumerable<Sound> Rest()
    {
        static string N(string s, int i) => i == 0 ? s : s + (i + 1);
        // Weapons: a hard crack, a chest-level body under it, and a tail that is gone before the next one. No two shots are quite the same length or quite as loud.
        for (int i = 0; i < 6; i++) { var t = new Take(.2f, 10 + i); float q = new[] { 1f, 1.2f, .86f, 1.08f, .78f, .94f }[i], g = new[] { 1f, .84f, 1.1f, .9f, 1.04f, .95f }[i]; yield return t.Hiss(0, 1400, 7000, 85 * q, 1.7f).Hiss(.002f, 350, 1900, 55 * q, .75f).Tone(0, t.R(300, 340), 88, 62, 36 * q, 1.15f, .0008f, .3f).Drive(1.25f).Done(N("shot", i), .2f * g); }
        // A tower's gun is twice the size: hardly a crack, and a long push of air.
        for (int i = 0; i < 3; i++) { var t = new Take(.6f, 14 + i); yield return t.Hiss(0, 1600, 6500, 190, 1.1f).Tone(0, t.R(116, 128), 41, 24, 8, 1.5f, .0015f, .1f).Hiss(.002f, 50, 330, 12, 1.2f).Hiss(.09f, 1200, 4200, 22, .12f, .03f).Drive(1.7f).Done(N("cannon", i), .27f - .015f * i); }
        // A hammer: no edge at all, a slow heavy thud and the iron in it.
        for (int i = 0; i < 4; i++) { var t = new Take(.34f, 20 + i); float q = new[] { 1f, 1.15f, .88f, 1.06f }[i]; yield return t.Hiss(0, 260, 1500, 52 * q, 1.1f).Tone(0, t.R(172, 190), 78, 30, 21 * q, 1.15f, .0012f, .6f).Ring(.002f, t.R(395, 430), 15 * q, .3f).Hiss(.05f, 180, 800, 30, .4f, .006f).Drive(1.4f).Done(N("melee", i), .24f - .012f * i); }
        // A shield is swung flat: the whole plate rings. A blade is all air and edge. A worker has only his pick.
        for (int i = 0; i < 3; i++) { var t = new Take(.42f, 26 + i); yield return t.Hiss(0, 1800, 6500, 150, .7f).Ring(0, t.R(610, 650), 8, .5f).Ring(.002f, t.R(1540, 1640), 12, .22f).Tone(0, 158, 92, 36, 34, .4f, .001f, .3f).Done(N("bash", i), .19f - .01f * i); }
        for (int i = 0; i < 4; i++) { var t = new Take(.17f, 30 + i); yield return t.Hiss(0, 2600, 9000, 42, .5f, .02f).Ring(.022f, t.R(2350, 2800), 50, .12f).Hiss(.024f, 700, 2600, 85, .22f).Done(N("slash", i), .15f - .012f * (i % 3)); }
        for (int i = 0; i < 2; i++) { var t = new Take(.12f, 36 + i); yield return t.Tone(0, t.R(930, 1010), 740, 60, 60, .7f, .0006f, .3f).Hiss(0, 1500, 4200, 260, .4f).Tone(0, 250, 180, 40, 55, .4f).Done(N("pick", i), .13f); }
        // What a bullet or a blade does to armour: a dull knock with a little metal on top.
        for (int i = 0; i < 5; i++) { var t = new Take(.11f, 160 + i); yield return t.Tone(0, t.R(205, 240), 112, 46, 50 + 4 * i, .9f, .0008f, .35f).Hiss(0, 450, 2300, 125, .75f).Ring(0, t.R(1450, 1900), 95, .1f).Done(N("hit", i), .12f - .008f * (i % 3)); }
        for (int i = 0; i < 3; i++) { var t = new Take(.34f, 40 + i); yield return t.Hiss(0, 1200, 5500, 90, 1f).Ring(0, t.R(430, 490), 17, .5f).Tone(0, 170, 82, 36, 26, .7f, .001f, .3f).Drive(1.15f).Done(N("block", i), .18f); }
        // A mortar has no crack at all. A thump you feel, the hollow note of the pipe (a pipe with one open end sounds its lowest note and the odd ones above it), and the ring of its steel, which is what is still heard of it in a big fight.
        for (int i = 0; i < 3; i++)
        {
            var t = new Take(.42f, 50 + i); float f = t.R(98, 103), h = f * 3, r = 2480 * t.R(.97f, 1.03f); t.Tone(0, f * 1.5f, f, 22, 29, 1.6f, .004f); foreach (var (off, g, d) in new[] { (.955f, .4f, 9.5f), (1, .54f, 8.6f), (1.05f, .4f, 9.5f) }) t.Tone(0, h * off * 1.25f, h * off, 24, d, g, .006f, .08f);
            yield return t.Tone(0, f * 5.75f, f * 5, 24, 22, .18f, .006f).Tone(.002f, r, r, 0, 16, .34f).Tone(.002f, r * 1.51f, r * 1.51f, 0, 26, .17f).Hiss(0, 260, 900, 65, .35f, .005f).Drive(1.25f).Done(N("lob", i), .24f - .012f * i);
        }
        for (int i = 0; i < 3; i++) { var t = new Take(1.0f, 60 + i); t.Hiss(0, 700, 4200, 55, 1f).Tone(0, t.R(118, 134), 34, 15, 6.5f, 1.6f, .0015f, .18f).Hiss(0, 45, 520, 8, 1.3f).Hiss(.03f, 300, 1600, 16, .5f); for (int k = 0; k < 6; k++) t.Hiss(t.R(.14f, .5f), 500, 2400, 80, t.R(.05f, .14f)); yield return t.Drive(2f).Done(N("boom", i), .32f); }
        // A body in armour going down: the blow, the fall, and one small settle.
        for (int i = 0; i < 3; i++) { var t = new Take(.42f, 70 + i); float f = t.R(190, 230); yield return t.Hiss(0, 350, 3000, 60, 1f).Tone(0, 165, 66, 28, 22, .9f, .001f, .35f).Tone(.13f, f, f * .7f, 24, 38, .7f, .001f, .45f).Hiss(.13f, 500, 3200, 75, .7f).Ring(.135f, t.R(430, 500), 36, .16f).Tone(.225f, f * .9f, f * .7f, 24, 48, .3f, .001f, .4f).Hiss(.225f, 600, 3000, 110, .3f).Drive(1.2f).Done(N("death", i), .2f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.28f, 80 + i); yield return t.Ring(0, 1050 + i * 130, 22, .3f).Hiss(0, 1500, 6000, 90, .4f).Tone(.05f, 1580, 1580, 0, 30, .14f).Done(N("mine", i), .14f); }

        // Special units: a fizzing fuse, a creaking rope, a throw, a bite of metal, a humming field, a soft chime.
        for (int i = 0; i < 2; i++) { var t = new Take(.45f, 100 + i); t.Hiss(0, 2600, 8000, 3.5f, .5f, .02f); for (int k = 0; k < 12; k++) t.Hiss(t.R(.02f, .4f), 2000, 7000, 140, t.R(.15f, .5f)); yield return t.Done(N("fuse", i), .1f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.4f, 104 + i); for (int k = 0; k < 9; k++) t.Tone(k * .034f + t.R(0, .01f), 240 + k * 22, 190 + k * 20, 40, 75, .5f, .002f, .4f).Hiss(k * .034f, 500, 2600, 160, .25f); yield return t.Done(N("creak", i), .1f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.5f, 108 + i); t.Hiss(0, 900, 5200, 8.5f, .6f, .1f).Tone(0, 170, 80, 30, 26, .35f); for (int k = 0; k < 7; k++) t.Ring(.05f + k * .052f + t.R(0, .012f), t.R(1900, 2700), 46, .15f - .012f * k); yield return t.Done(N("throw", i), .17f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.55f, 112 + i); t.Hiss(0, 300, 4500, 60, .8f).Tone(0, 150, 60, 30, 16, 1.1f, .001f, .3f).Ring(.004f, t.R(780, 860), 6, .46f); for (int k = 0; k < 3; k++) t.Ring(.1f + k * .06f, t.R(1500, 1900), 42, .16f - .04f * k); yield return t.Drive(1.4f).Done(N("hooked", i), .26f); }
        yield return new Take(.95f, 116).Tone(0, 62, 118, 5, 2.6f, .7f, .08f, .5f).Tone(0, 93, 178, 5, 2.8f, .4f, .1f, .4f).Tone(0, 124.7f, 237, 5, 3, .3f, .1f, .3f).Hiss(0, 300, 1400, 4, .15f, .1f).Drive(1.3f).Done("fieldup", .2f);
        yield return new Take(.6f, 117).Tone(0, 178, 60, 7, 6, .7f, .004f, .5f).Tone(0, 119, 41, 7, 6, .4f, .004f, .4f).Hiss(0, 300, 1200, 14, .2f).Done("fielddown", .18f);
        for (int i = 0; i < 2; i++) { var t = new Take(.6f, 118 + i); float f = i == 0 ? 659.3f : 784; yield return t.Tone(0, f, f, 0, 7, .3f, .02f, .15f).Tone(.07f, f * 1.5f, f * 1.5f, 0, 8, .22f, .02f, .1f).Tone(0, f / 4, f / 4, 0, 6, .3f, .03f, .3f).Hiss(0, 3500, 9000, 12, .12f, .03f).Done(N("mend", i), .1f); }

        // Captains. The horn going up is short, rising and bright, in the gap between gunfire and explosions, so it cuts through both.
        yield return new Take(.7f, 130).Ring(0, 1175, 13, .30f).Brass(0, .68f, t => 146.8f + 146.8f * Ease(t / .34f), t => (.25f + .95f * Ease(t / .3f)) * (1 - Ease((t - .5f) / .15f)), .62f, 2600, .12f, 31).Brass(.02f, .66f, t => 220 + 220 * Ease(t / .34f), t => .9f * Ease(t / .3f) * (1 - Ease((t - .48f) / .15f)), .34f, 3000).Drive(1.3f).Done("horn", .275f);
        // Hounds: a hunting call that leaps a fifth and turns into a howl. Rams: one deep note, two of them rubbing against each other, over drums.
        yield return new Take(1.75f, 131).Brass(0, 1.7f, t => (t < .16f ? 146.8f : 220 * (1 + .06f * Ease((t - .5f) / .5f) - .2f * Ease((t - 1.05f) / .6f))) * (1 + .012f * Ease((t - .4f) / .4f) * MathF.Sin(t * 36)), t => Ease(t / .03f) * (t < .16f ? .8f : 1) * (1 - Ease((t - 1.1f) / .58f)), .8f, 2500, .30f, 33).Brass(.16f, 1.5f, t => 110 * (1 - .15f * Ease((t - .9f) / .6f)), t => Ease(t / .05f) * (1 - Ease((t - .95f) / .5f)), .75f, 1500, .35f, 29).Brass(.18f, 1.4f, t => 331.5f * (1 + .05f * Ease((t - .45f) / .5f) - .18f * Ease((t - .95f) / .5f)), t => .75f * Ease(t / .12f) * (1 - Ease((t - .8f) / .55f)), .28f, 2600, .2f, 37).Tone(0, 130, 52, 22, 9, .9f).Hiss(0, 100, 900, 22, .5f).Drive(1.5f).Done("hound", .32f);
        yield return new Take(2.2f, 132).Brass(0, 2.1f, t => 73.4f * (1 - .03f * Ease((t - 1.3f) / .8f)), t => (.45f + .55f * Ease(t / .45f)) * Ease(t / .06f) * (1 - Ease((t - 1.35f) / .7f)), .9f, 1500, .48f, 22).Brass(.02f, 2.1f, t => 74.6f * (1 - .03f * Ease((t - 1.3f) / .8f)), t => (.4f + .6f * Ease(t / .5f)) * Ease(t / .08f) * (1 - Ease((t - 1.3f) / .7f)), .75f, 1300, .4f, 25).Brass(.25f, 1.7f, t => 110, t => .8f * Ease(t / .4f) * (1 - Ease((t - .95f) / .6f)), .35f, 1700, .3f, 19).Tone(0, 104, 36, 16, 5.5f, 1.5f, .002f, .3f).Hiss(0, 60, 700, 16, .8f).Tone(.52f, 98, 36, 16, 5.5f, 1.2f, .002f, .3f).Hiss(.52f, 60, 700, 16, .6f).Drive(1.6f).Done("ram", .34f);
        // Your own captain: a clear call, short-short-long, up a fourth and then to the octave, with no growl in it. The long note lands as the charge begins.
        yield return new Take(1.9f, 133).Brass(0, .15f, t => 196, t => Ease(t / .02f) * (1 - Ease((t - .09f) / .05f)), .7f, 3200, .03f, 24).Brass(.19f, .15f, t => 261.6f, t => Ease(t / .02f) * (1 - Ease((t - .09f) / .05f)), .75f, 3200, .03f, 24).Brass(.38f, 1.45f, t => 392 * (1 + .006f * MathF.Sin(t * 33) * Ease((t - .3f) / .3f)), t => Ease(t / .03f) * (1 - Ease((t - .75f) / .65f)), .8f, 3000, .04f, 24).Brass(.38f, 1.4f, t => 261.6f, t => .9f * Ease(t / .05f) * (1 - Ease((t - .7f) / .6f)), .45f, 2400, .05f, 24).Brass(.38f, 1.4f, t => 130.8f, t => Ease(t / .06f) * (1 - Ease((t - .7f) / .6f)), .5f, 1500, .08f, 22).Tone(.38f, 120, 50, 20, 8, .8f).Hiss(.38f, 100, 900, 20, .3f).Drive(1.3f).Done("onward", .3f);
        // A captain changes his flag: heavy cloth flapping down to a knock on the ground, and the other one snapping open over two short drums.
        { var t = new Take(.62f, 140); for (int k = 0; k < 6; k++) t.Hiss(.02f + k * .062f, 250, 2400 - k * 220, 55, .75f - .07f * k, .006f); yield return t.Tone(.42f, 210, 120, 30, 34, .8f, .001f, .4f).Hiss(.42f, 400, 2600, 80, .5f).Done("flagdip", .2f); }
        { var t = new Take(.7f, 141); t.Hiss(0, 500, 3600, 26, .5f, .04f).Hiss(.09f, 900, 6800, 95, 1.2f).Hiss(.13f, 500, 3000, 45, .6f); foreach (float at in new[] { .1f, .25f }) t.Tone(at, 178, 88, 26, 15, 1.1f, .001f, .35f).Hiss(at, 200, 1300, 60, .5f); yield return t.Drive(1.3f).Done("flagup", .24f); }
        // Many throats at once: rough voices around the open vowel of a shout, over feet.
        for (int i = 0; i < 2; i++) { var t = new Take(1.3f, 134 + i); for (int k = 0; k < 7; k++) { float f = t.R(105, 185), rise = t.R(.06f, .2f), end = t.R(.55f, .85f), wob = t.R(3, 7), at = t.R(0, .09f); t.Brass(at, 1.15f, x => f * (1 + .22f * Ease(x / .25f) - .2f * Ease((x - .5f) / .6f) + .02f * MathF.Sin(x * wob * 6)), x => Ease(x / rise) * (1 - Ease((x - end + .3f) / .55f)), .3f, 1900, .45f, t.R(38, 60)); } yield return t.Hiss(0, 550, 1300, 3.4f, .55f, .12f).Hiss(0, 2000, 3400, 5, .16f, .12f).Hiss(0, 60, 260, 3, .5f, .1f).Drive(1.6f).Done(N("roar", i), .22f); }
        // Worn out: the squad breathes out, plates sag and knock.
        for (int i = 0; i < 2; i++) { var t = new Take(1.0f, 138 + i); t.Hiss(0, 350, 1500, 4.6f, .8f, .13f).Hiss(.03f, 1600, 3400, 7, .2f, .12f).Brass(.02f, .6f, x => 118 - 36 * Ease(x / .5f), x => .55f * Ease(x / .1f) * (1 - Ease((x - .2f) / .35f)), .3f, 900, .3f, 40); for (int k = 0; k < 6; k++) t.Ring(t.R(.12f, .55f), t.R(420, 900), 34, t.R(.05f, .12f)); yield return t.Done(N("spent", i), .13f); }
        // A captain and his flag go down: cloth, a long pole, one low drum.
        // The last one to fall, alone in the silence: heavy wood on the table, then two smaller knocks as it comes to rest.
        yield return new Take(1.5f, 151).Hiss(0, 110, 900, 15, 1f).Tone(0, 148, 50, 24, 6, 1.4f, .002f, .3f).Tone(.003f, 238, 204, 20, 14, .95f, .001f, .35f).Tone(.004f, 520, 455, 34, 22, .42f, .001f, .3f).Hiss(.002f, 700, 3600, 60, .8f).Tone(.20f, 216, 182, 24, 30, .34f, .001f, .45f).Hiss(.20f, 500, 2800, 80, .3f).Tone(.31f, 230, 192, 24, 38, .16f, .001f, .4f).Hiss(.31f, 600, 2600, 95, .14f).Drive(1.25f).Done("lastfall", .28f);
        yield return new Take(1.1f, 141).Hiss(0, 250, 1600, 7, .5f, .05f).Tone(.16f, 210, 150, 24, 30, .8f, .001f, .45f).Hiss(.16f, 500, 3200, 70, .7f).Tone(.29f, 180, 140, 24, 36, .5f, .001f, .45f).Hiss(.29f, 500, 3000, 90, .4f).Ring(.17f, 640, 12, .22f).Tone(.16f, 92, 40, 14, 5, 1.1f, .002f, .25f).Drive(1.3f).Done("flagdown", .26f);
        // Somebody is through the gate: timber bursting, then the alarm bell.
        for (int i = 0; i < 2; i++) { var t = new Take(1.7f, 143 + i); t.Hiss(0, 900, 6000, 60, 1.1f).Tone(0, 160, 58, 26, 15, 1.2f, .001f, .4f).Hiss(.01f, 200, 1500, 26, .8f); for (int k = 0; k < 9; k++) { float at = t.R(.01f, .22f), f = t.R(260, 620); t.Hiss(at, 900, 5200, 170, t.R(.2f, .6f)).Tone(at, f, f * .8f, 30, 60, .25f, .001f, .5f); } t.Bell(.20f, 587.3f, .75f).Bell(.50f, 587.3f, .7f).Bell(.80f, 587.3f, .62f); yield return t.Drive(1.25f).Done(N("gate", i), .26f); }

        // Gunners who watch you: a low wooden note as they believe you a little less, and a snap when they are wide awake again.
        yield return new Take(.5f, 150).Tone(0, 196, 147, 9, 9, .8f, .004f, .35f).Tone(.02f, 98, 73, 9, 7, .7f, .006f, .3f).Hiss(0, 300, 1100, 40, .25f).Done("doubt", .16f);
        yield return new Take(.5f, 151).Hiss(0, 900, 5200, 60, .8f).Tone(0, 330, 523, 30, 9, .6f, .002f, .5f).Tone(.07f, 523, 784, 30, 9, .55f, .002f, .45f).Drive(1.2f).Done("wake", .2f);

        // Interface. Quiet and low: a small steel latch, felt more than heard. The full thud is kept for swapping packages.
        yield return new Take(.1f, 90).Tone(0, 200, 108, 50, 52, .9f, .001f, .35f).Tone(0, 390, 340, 30, 80, .4f).Hiss(0, 700, 3200, 170, .7f).Drive(1.1f).Done("click", .14f);
        yield return new Take(.035f, 91).Tone(0, 340, 300, 60, 150, .5f, .002f).Hiss(0, 400, 1600, 220, .2f, .0015f).Done("hover", .02f);
        yield return new Take(.09f, 92).Tone(0, 210, 128, 50, 52, .9f, .001f, .25f).Hiss(0, 700, 2600, 190, .3f).Done("order", .11f);
        // Swapping packages: a latch, a drop, then a fifth that says it took. Manual is the same latch falling open.
        yield return new Take(.3f, 93).Hiss(0, 1200, 4600, 190, .7f).Ring(0, 620, 75, .2f).Tone(.04f, 185, 88, 40, 27, 1f, .0012f, .35f).Hiss(.04f, 350, 2400, 80, .7f).Tone(.055f, 294, 294, 0, 17, .2f, .006f, .3f).Tone(.1f, 440, 440, 0, 17, .19f, .006f, .25f).Drive(1.15f).Done("package", .21f);
        yield return new Take(.28f, 94).Tone(0, 330, 330, 0, 20, .16f, .005f, .25f).Tone(.07f, 220, 220, 0, 18, .18f, .005f, .25f).Tone(.07f, 150, 66, 40, 25, 1f, .0012f, .3f).Hiss(.07f, 700, 3000, 150, .35f).Drive(1.3f).Done("manual", .18f);
        // Warnings. They come from outside the view, so each says what it is about by itself. A squad in trouble: two notes of a horn that fall, over a drum. The base: a bell that is hammered. Something that can wait: two soft wooden notes that rise.
        yield return new Take(.8f, 97).Brass(0, .18f, t => 440, t => Ease(t / .012f) * (1 - Ease((t - .11f) / .06f)), .8f, 3200, .04f, 24).Brass(.17f, .6f, t => 293.7f * (1 - .03f * Ease((t - .2f) / .35f)), t => Ease(t / .014f) * (1 - Ease((t - .18f) / .38f)), .95f, 3000, .08f, 24).Brass(.17f, .6f, t => 146.8f * (1 - .03f * Ease((t - .2f) / .35f)), t => .9f * Ease(t / .014f) * (1 - Ease((t - .16f) / .36f)), .5f, 1700, .1f, 22).Tone(.17f, 120, 52, 24, 10, .8f, .0015f, .3f).Hiss(0, 900, 3600, 130, .3f).Drive(1.25f).Done("trouble", .26f);
        { var t = new Take(.95f, 98); for (int k = 0; k < 5; k++) t.Bell(k * .115f, 880, k % 2 == 0 ? .7f : .55f).Tone(k * .115f, 293.7f, 293.7f, 0, 13, .55f, .001f, .3f); yield return t.Drive(1.15f).Done("besieged", .23f); }
        yield return new Take(.5f, 99).Tone(0, 293.7f, 293.7f, 0, 13, .5f, .004f, .2f).Tone(0, 881, 881, 0, 30, .1f, .003f).Tone(.15f, 440, 440, 0, 11, .5f, .004f, .2f).Tone(.15f, 1320, 1320, 0, 28, .1f, .003f).Done("notice", .13f);
        // News from the base. Good news is two blows of a hammer and a chord that settles; bad news two dull blocks of wood, the second one lower.
        { var t = new Take(.9f, 100); foreach (float at in new[] { 0f, .13f }) t.Tone(at, 270, 190, 40, 46, .6f, .0008f, .4f).Ring(at, 880, 48, .12f).Hiss(at, 900, 3200, 190, .3f); foreach (var (f, g) in new[] { (174.6f, .3f), (349.2f, .22f), (440f, .2f), (523.3f, .14f) }) t.Tone(.27f, f, f, 0, 5.5f, g, .02f, .15f); yield return t.Done("built", .13f); }
        yield return new Take(.62f, 101).Tone(0, 233.1f, 220, 30, 17, .8f, .001f, .5f).Hiss(0, 300, 1300, 90, .5f).Tone(.19f, 155.6f, 146.8f, 30, 11, .95f, .001f, .5f).Hiss(.19f, 250, 1000, 80, .5f).Done("badnews", .15f);
        yield return new Take(.26f, 102).Tone(0, 165, 128, 40, 40, 1f, .001f, .5f).Hiss(0, 300, 1500, 130, .5f).Tone(.105f, 150, 112, 40, 34, 1f, .001f, .5f).Hiss(.105f, 300, 1300, 120, .5f).Drive(1.2f).Done("error", .15f);
        var win = new Take(2.3f, 95); float[] up = [196, 261.6f, 329.6f, 392]; for (int k = 0; k < 4; k++) { float at = k * .13f; win.Tone(at, up[k], up[k], 0, k == 3 ? 1.7f : 2.6f, .26f, .012f, .35f).Tone(at, up[k] * 1.004f, up[k] * 1.004f, 0, 2.4f, .16f, .012f, .3f); } win.Tone(0, 130, 98, 30, 9, .4f).Tone(.39f, 196, 130.8f, 30, 3.2f, .4f).Tone(.39f, 523.3f, 523.3f, 0, 2, .16f, .012f, .2f).Hiss(.39f, 200, 2400, 18, .3f); yield return win.Done("win", .22f);
        var lose = new Take(2.1f, 96); float[] down = [220, 207.7f, 164.8f]; for (int k = 0; k < 3; k++) lose.Tone(k * .26f, down[k], down[k], 0, k == 2 ? 1.8f : 3, .3f, .018f, .3f).Tone(k * .26f, down[k] / 2, down[k] / 2, 0, 2.4f, .25f, .018f); lose.Tone(0, 160, 110, 30, 8, .3f).Tone(.52f, 160, 82.4f, 24, 3.4f, .45f, .001f, .3f).Hiss(.52f, 80, 700, 9, .3f); yield return lose.Done("lose", .22f);
    }
}
