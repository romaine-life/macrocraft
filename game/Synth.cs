namespace Macrocraft.Game;

/// <summary>Makes every sound from sine waves and noise. Has no Godot in it, so tools/sfxcheck can measure the results.</summary>
public static class Synth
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

    /// <summary>Sounds named "shot", "shot2", ... are takes of the same sound, picked at random.</summary>
    public static IEnumerable<Sound> All()
    {
        static string N(string s, int i) => i == 0 ? s : s + (i + 1);
        // Weapons: a hard crack, a chest-level body under it, and a tail that is gone before the next one.
        for (int i = 0; i < 4; i++) { var t = new Take(.18f, 10 + i); yield return t.Hiss(0, 1400, 7000, 85, 1.7f).Hiss(.002f, 350, 1900, 55, .75f).Tone(0, t.R(300, 340), 92, 62, 36, 1.0f, .0008f, .3f).Drive(1.25f).Done(N("shot", i), .2f); }
        for (int i = 0; i < 4; i++) { var t = new Take(.26f, 20 + i); yield return t.Hiss(0, 600, 4200, 80, 1.1f).Tone(0, t.R(190, 215), 70, 34, 23, 1.05f, .001f, .4f).Hiss(.004f, 180, 1200, 34, .7f).Ring(.002f, t.R(520, 610), 36, .2f).Drive(1.4f).Done(N("melee", i), .24f); }
        for (int i = 0; i < 3; i++) { var t = new Take(.16f, 30 + i); yield return t.Hiss(0, 1300, 5200, 44, .42f, .01f).Ring(.016f, t.R(1150, 1350), 60, .15f).Tone(.014f, 260, 95, 42, 34, .7f, .001f, .3f).Hiss(.014f, 250, 1500, 60, .35f).Done(N("slash", i), .16f); }
        for (int i = 0; i < 3; i++) { var t = new Take(.34f, 40 + i); yield return t.Hiss(0, 1200, 5500, 90, 1f).Ring(0, t.R(430, 490), 17, .5f).Tone(0, 170, 82, 36, 26, .7f, .001f, .3f).Drive(1.15f).Done(N("block", i), .18f); }
        for (int i = 0; i < 3; i++) { var t = new Take(.42f, 50 + i); yield return t.Tone(0, t.R(175, 195), 48, 26, 12f, 1.3f, .0015f, .3f).Hiss(0, 150, 1300, 28, 1f).Hiss(0, 1000, 4200, 60, .9f).Drive(1.5f).Done(N("lob", i), .26f); }
        for (int i = 0; i < 3; i++) { var t = new Take(1.0f, 60 + i); t.Hiss(0, 700, 4200, 55, 1f).Tone(0, t.R(118, 134), 34, 15, 6.5f, 1.6f, .0015f, .18f).Hiss(0, 45, 520, 8, 1.3f).Hiss(.03f, 300, 1600, 16, .5f); for (int k = 0; k < 6; k++) t.Hiss(t.R(.14f, .5f), 500, 2400, 80, t.R(.05f, .14f)); yield return t.Drive(2f).Done(N("boom", i), .32f); }
        // A body in armour going down: the blow, the fall, and one small settle.
        for (int i = 0; i < 3; i++) { var t = new Take(.42f, 70 + i); float f = t.R(190, 230); yield return t.Hiss(0, 350, 3000, 60, 1f).Tone(0, 165, 66, 28, 22, .9f, .001f, .35f).Tone(.13f, f, f * .7f, 24, 38, .7f, .001f, .45f).Hiss(.13f, 500, 3200, 75, .7f).Ring(.135f, t.R(430, 500), 36, .16f).Tone(.225f, f * .9f, f * .7f, 24, 48, .3f, .001f, .4f).Hiss(.225f, 600, 3000, 110, .3f).Drive(1.2f).Done(N("death", i), .2f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.28f, 80 + i); yield return t.Ring(0, 1050 + i * 130, 22, .3f).Hiss(0, 1500, 6000, 90, .4f).Tone(.05f, 1580, 1580, 0, 30, .14f).Done(N("mine", i), .14f); }

        // Special units: a fizzing fuse, a creaking rope, a throw, a bite of metal, a humming field, a soft chime.
        for (int i = 0; i < 2; i++) { var t = new Take(.45f, 100 + i); t.Hiss(0, 2600, 8000, 3.5f, .5f, .02f); for (int k = 0; k < 12; k++) t.Hiss(t.R(.02f, .4f), 2000, 7000, 140, t.R(.15f, .5f)); yield return t.Done(N("fuse", i), .1f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.4f, 104 + i); for (int k = 0; k < 9; k++) t.Tone(k * .034f + t.R(0, .01f), 240 + k * 22, 190 + k * 20, 40, 75, .5f, .002f, .4f).Hiss(k * .034f, 500, 2600, 160, .25f); yield return t.Done(N("creak", i), .1f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.4f, 108 + i); yield return t.Hiss(0, 500, 3800, 11, .8f, .05f).Tone(0, 170, 70, 30, 24, .7f).Ring(.03f, t.R(1900, 2100), 30, .1f).Ring(.1f, t.R(1700, 1900), 34, .08f).Done(N("throw", i), .2f); }
        for (int i = 0; i < 2; i++) { var t = new Take(.5f, 112 + i); yield return t.Hiss(0, 300, 4500, 60, .8f).Tone(0, 150, 60, 30, 16, 1.1f, .001f, .3f).Ring(.005f, t.R(780, 860), 14, .3f).Drive(1.4f).Done(N("hooked", i), .26f); }
        yield return new Take(.95f, 116).Tone(0, 62, 118, 5, 2.6f, .7f, .08f, .5f).Tone(0, 93, 178, 5, 2.8f, .4f, .1f, .4f).Tone(0, 124.7f, 237, 5, 3, .3f, .1f, .3f).Hiss(0, 300, 1400, 4, .15f, .1f).Drive(1.3f).Done("fieldup", .2f);
        yield return new Take(.6f, 117).Tone(0, 178, 60, 7, 6, .7f, .004f, .5f).Tone(0, 119, 41, 7, 6, .4f, .004f, .4f).Hiss(0, 300, 1200, 14, .2f).Done("fielddown", .18f);
        for (int i = 0; i < 2; i++) { var t = new Take(.6f, 118 + i); float f = i == 0 ? 659.3f : 784; yield return t.Tone(0, f, f, 0, 7, .3f, .02f, .15f).Tone(.07f, f * 1.5f, f * 1.5f, 0, 8, .22f, .02f, .1f).Tone(0, f / 4, f / 4, 0, 6, .3f, .03f, .3f).Hiss(0, 3500, 9000, 12, .12f, .03f).Done(N("mend", i), .1f); }

        // Interface. Quiet and low: a small steel latch, felt more than heard. The full thud is kept for swapping packages.
        yield return new Take(.1f, 90).Tone(0, 200, 108, 50, 52, .9f, .001f, .35f).Tone(0, 390, 340, 30, 80, .4f).Hiss(0, 700, 3200, 170, .7f).Drive(1.1f).Done("click", .14f);
        yield return new Take(.035f, 91).Tone(0, 340, 300, 60, 150, .5f, .002f).Hiss(0, 400, 1600, 220, .2f, .0015f).Done("hover", .02f);
        yield return new Take(.09f, 92).Tone(0, 210, 128, 50, 52, .9f, .001f, .25f).Hiss(0, 700, 2600, 190, .3f).Done("order", .11f);
        // Swapping packages: a latch, a drop, then a fifth that says it took. Manual is the same latch falling open.
        yield return new Take(.3f, 93).Hiss(0, 1200, 4600, 190, .7f).Ring(0, 620, 75, .2f).Tone(.04f, 185, 88, 40, 27, 1f, .0012f, .35f).Hiss(.04f, 350, 2400, 80, .7f).Tone(.055f, 294, 294, 0, 17, .2f, .006f, .3f).Tone(.1f, 440, 440, 0, 17, .19f, .006f, .25f).Drive(1.15f).Done("package", .21f);
        yield return new Take(.28f, 94).Tone(0, 330, 330, 0, 20, .16f, .005f, .25f).Tone(.07f, 220, 220, 0, 18, .18f, .005f, .25f).Tone(.07f, 150, 66, 40, 25, 1f, .0012f, .3f).Hiss(.07f, 700, 3000, 150, .35f).Drive(1.3f).Done("manual", .18f);
        // Somebody off screen needs help: two low horn notes, clear of the range of the guns.
        yield return new Take(.5f, 97).Tone(0, 311, 311, 0, 7, .3f, .008f, .5f).Tone(.13f, 415, 415, 0, 7, .3f, .008f, .5f).Tone(0, 155.5f, 155.5f, 0, 8, .25f, .008f, .2f).Done("alert", .2f);
        var win = new Take(2.3f, 95); float[] up = [196, 261.6f, 329.6f, 392]; for (int k = 0; k < 4; k++) { float at = k * .13f; win.Tone(at, up[k], up[k], 0, k == 3 ? 1.7f : 2.6f, .26f, .012f, .35f).Tone(at, up[k] * 1.004f, up[k] * 1.004f, 0, 2.4f, .16f, .012f, .3f); } win.Tone(0, 130, 98, 30, 9, .4f).Tone(.39f, 196, 130.8f, 30, 3.2f, .4f).Tone(.39f, 523.3f, 523.3f, 0, 2, .16f, .012f, .2f).Hiss(.39f, 200, 2400, 18, .3f); yield return win.Done("win", .22f);
        var lose = new Take(2.1f, 96); float[] down = [220, 207.7f, 164.8f]; for (int k = 0; k < 3; k++) lose.Tone(k * .26f, down[k], down[k], 0, k == 2 ? 1.8f : 3, .3f, .018f, .3f).Tone(k * .26f, down[k] / 2, down[k] / 2, 0, 2.4f, .25f, .018f); lose.Tone(0, 160, 110, 30, 8, .3f).Tone(.52f, 160, 82.4f, 24, 3.4f, .45f, .001f, .3f).Hiss(.52f, 80, 700, 9, .3f); yield return lose.Done("lose", .22f);
    }
}
