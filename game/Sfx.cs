using Godot;
namespace Macrocraft.Game;

/// <summary>Sounds synthesised at start-up, played through a small pool of voices.</summary>
public static class Sfx
{
    static readonly Dictionary<string, AudioStreamWav> Bank = new(); static readonly List<AudioStreamPlayer> Pool = new(); static readonly Dictionary<string, ulong> Last = new();
    static int _next; public static float Volume = 0.7f;
    const int Hz = 32000;

    public static void Init(Node host)
    {
        var rng = new Random(7); float N() => (float)rng.NextDouble() * 2 - 1;
        static float S(float hz, float t) => MathF.Sin(MathF.Tau * hz * t);
        // A low knock under a short burst of noise gives each sound some weight.
        Make("shot", .11f, t => N() * MathF.Exp(-t * 60) * .55f + S(190 - t * 900, t) * MathF.Exp(-t * 38) * .7f);
        Make("melee", .14f, t => N() * MathF.Exp(-t * 45) * .35f + S(110 - t * 250, t) * MathF.Exp(-t * 26) * .9f);
        Make("block", .22f, t => (S(820, t) + S(1310, t) * .6f + S(2110, t) * .3f) * MathF.Exp(-t * 22) * .33f + N() * MathF.Exp(-t * 90) * .3f);
        Make("lob", .28f, t => S(95 - t * 90, t) * MathF.Exp(-t * 12) * .9f + N() * MathF.Exp(-t * 35) * .35f);
        float lp = 0; Make("boom", .65f, t => { lp += (N() - lp) * .16f; return lp * MathF.Exp(-t * 6) * 2.1f + S(58 - t * 30, t) * MathF.Exp(-t * 7) * .9f; });
        Make("death", .3f, t => S(240 - t * 480, t) * MathF.Exp(-t * 11) * .45f + N() * MathF.Exp(-t * 28) * .25f);
        Make("click", .12f, t => S(130, t) * MathF.Exp(-t * 42) * .95f + N() * MathF.Exp(-t * 220) * .5f + S(620, t) * MathF.Exp(-t * 110) * .25f);
        Make("hover", .03f, t => S(900, t) * MathF.Exp(-t * 190) * .12f);
        Make("package", .24f, t => (S(330, t) + S(495, MathF.Max(0, t - .06f)) * (t > .06f ? 1 : 0)) * MathF.Exp(-t * 14) * .33f + S(110, t) * MathF.Exp(-t * 30) * .5f);
        Make("manual", .2f, t => (S(415, t) * (t < .07f ? 1 : 0) + S(277, t) * (t >= .07f ? 1 : 0)) * MathF.Exp(-t * 14) * .4f);
        Make("order", .05f, t => S(480, t) * MathF.Exp(-t * 85) * .3f);
        Make("win", 1.3f, t => (S(262, t) + (t > .16f ? S(330, t) : 0) + (t > .32f ? S(392, t) : 0) + (t > .5f ? S(523, t) : 0)) * MathF.Exp(-t * 2.6f) * .24f);
        Make("lose", 1.2f, t => (S(196, t) + (t > .25f ? S(185, t) : 0) + (t > .5f ? S(147, t) : 0)) * MathF.Exp(-t * 2.6f) * .28f);
        for (int i = 0; i < 20; i++) { var p = new AudioStreamPlayer(); host.AddChild(p); Pool.Add(p); }
    }
    static void Make(string name, float secs, Func<float, float> f)
    {
        int n = (int)(secs * Hz); var d = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Hz, fade = Math.Min(1, (n - i) / (Hz * .006f)); short v = (short)(Math.Clamp(MathF.Tanh(f(t)) * fade, -1, 1) * 30000);
            d[i * 2] = (byte)v; d[i * 2 + 1] = (byte)(v >> 8);
        }
        Bank[name] = new AudioStreamWav { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Hz };
    }
    public static void Play(string name, float gain = 1, float pitch = 1, float pan = 0)
    {
        if (Pool.Count == 0 || Volume <= 0) return; ulong now = Time.GetTicksMsec();
        // The same sound many times at once is just loud, so thin it out.
        if (Last.TryGetValue(name, out var l) && now - l < 28) return; Last[name] = now;
        var p = Pool[_next++ % Pool.Count]; p.Stream = Bank[name == "slash" ? "melee" : name]; p.VolumeDb = Mathf.LinearToDb(gain * Volume); p.PitchScale = pitch * (0.95f + (now % 11) * .01f); p.Play();
    }
}
