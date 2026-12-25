using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Plays what <see cref="Score"/> writes. A calm theme in the menus and the lab; in a fight, a pulse that is always there,
/// with drums and then brass coming in as the fight gets harder; a phrase for a win or a loss; and a quiet room underneath.
/// </summary>
public partial class Music : Node
{
    /// <summary>The player's setting, from 0 to 1. The room follows the setting for effects instead.</summary>
    public static float Volume = .5f;
    static Music? _it;

    sealed class Track { public AudioStreamPlayer P = null!; public float Now, Want, Up = .5f, Down = .8f, Level = 1; }
    readonly Track _menu = new() { Up = .35f, Down = .9f }, _battle = new() { Up = .9f, Down = 1.4f }, _room = new() { Up = .3f, Down = .5f }; AudioStreamPlayer _phrase = null!; readonly Dictionary<string, AudioStreamWav> _ready = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<(string Name, AudioStreamWav Sound)> _written = new(); System.Threading.Thread? _writer; AudioStreamSynchronized? _layers;
    float _busy, _hard, _heat, _best0, _hush, _since, _dip, _dipFor; readonly Queue<(float T, float S)> _strength = new(); float _clock; readonly float[] _layer = new float[2];

    /// <summary>How hard the fight is right now, from 0 to 1.</summary>
    public static float Heat => _it?._heat ?? 0;

    public override void _Ready()
    {
        _it = this; ProcessMode = ProcessModeEnum.Always; AudioStreamPlayer New() { var p = new AudioStreamPlayer { VolumeDb = -80 }; AddChild(p); return p; }
        _menu.P = New(); _battle.P = New(); _room.P = New(); _phrase = New();
        // Writing a few minutes of music takes a moment, so it is done on the side and each piece starts when it is ready. Handing 20 MB over to the mixer is done there too: it would cost a frame.
        Score.Stop = false; _writer = new(() =>
        {
            foreach (var p in Score.All())
            {
                if (Score.Stop) return; var d = new byte[p.L.Length * 4]; for (int i = 0; i < p.L.Length; i++) { short l = (short)(p.L[i] * 32767), r = (short)(p.R[i] * 32767); int o = i * 4; d[o] = (byte)l; d[o + 1] = (byte)(l >> 8); d[o + 2] = (byte)r; d[o + 3] = (byte)(r >> 8); }
                _written.Enqueue((p.Name, new() { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = Score.Hz, LoopMode = p.Loops ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopBegin = 0, LoopEnd = p.L.Length }));
            }
        }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "music" }; _writer.Start();
    }
    public override void _ExitTree()
    {
        Score.Stop = true; _writer?.Join(1500); if (_it == this) _it = null;
        // The mixer lets go of a sound a moment after it is stopped, and there is no next frame to do it in. Fight sounds still ringing are let go here too.
        foreach (var p in new[] { _menu.P, _battle.P, _room.P, _phrase }) p.Stop(); Sfx.Hush(); OS.DelayMsec(120); foreach (var p in new[] { _menu.P, _battle.P, _room.P, _phrase }) p.Stream = null; _ready.Clear(); _written.Clear(); _layers = null;
    }

    void Take()
    {
        if (!_written.TryDequeue(out var w)) return; var (name, s) = w; _ready[name] = s; if (name == "menu") _menu.P.Stream = s; if (name == "room") _room.P.Stream = s;
        if (_layers == null && _ready.ContainsKey("battle1") && _ready.ContainsKey("battle2") && _ready.ContainsKey("battle3")) { _layers = new() { StreamCount = 3 }; for (int i = 0; i < 3; i++) { _layers.SetSyncStream(i, _ready["battle" + (i + 1)]); _layers.SetSyncStreamVolume(i, i == 0 ? 0 : -60); } _battle.P.Stream = _layers; }
    }

    /// <summary>Told about every moment of a fight that can be heard.</summary>
    public static void Feel(Frame f)
    {
        if (_it is not { } m) return; float n = 0; foreach (var e in f.Events) n += e.Kind switch { EvKind.Hit => 1, EvKind.Shot or EvKind.Melee or EvKind.Blocked => .5f, EvKind.ShellLanded or EvKind.Blast or EvKind.Hooked => 3, EvKind.Death => 5, _ => 0 };
        // It steps back while a horn is up, so nothing covers the horn, and comes in hard with the charge.
        foreach (var e in f.Events) if (e.Kind == EvKind.HornRaised) m._dipFor = 1.1f; else if (e.Kind == EvKind.HornBlown) { n += 60; m._hard = MathF.Max(m._hard, .8f); }
        const float dt = World.Dt; m._clock += dt; m._busy += (n / dt - m._busy) * dt / 1.4f; m._best0 = MathF.Max(m._best0, f.Strength0);
        // Hard means outnumbered, or losing a lot quickly. A walkover stays calm however loud it is.
        m._strength.Enqueue((m._clock, f.Strength0)); while (m._strength.Count > 0 && m._clock - m._strength.Peek().T > 4) m._strength.Dequeue(); float lost = m._best0 > 0 ? MathF.Max(0, m._strength.Peek().S - f.Strength0) / m._best0 : 0, share = f.Strength0 + f.Strength1 > 0 ? f.Strength0 / (f.Strength0 + f.Strength1) : .5f;
        m._hard += (Math.Clamp((.62f - share) * 2.4f + lost * 1.8f, 0, 1) - m._hard) * dt / 1.2f; m._since = 0;
    }

    /// <returns>False if there is no phrase to play yet, so something else should.</returns>
    public static bool Phrase(bool won)
    {
        if (_it is not { } m || Volume <= 0 || !m._ready.TryGetValue(won ? "won" : "lost", out var s)) return false;
        m._phrase.Stream = s; m._phrase.VolumeDb = Mathf.LinearToDb(Volume * 1.25f); m._phrase.Play(); m._hush = 7; return true;
    }

    public override void _Process(double d)
    {
        Take(); float dt = (float)Math.Min(d, .1); var b = Main.I.Current as BattleScreen; _hush = MathF.Max(0, _hush - dt); _since += dt;
        // Nothing heard from the fight for a moment: it is paused, over, or the player left.
        if (_since > .2f) { _busy *= MathF.Exp(-dt / 1.4f); _hard *= MathF.Exp(-dt / 2); } if (b == null || !b.Started) { _strength.Clear(); _best0 = 0; }
        float want = (1 - MathF.Exp(-_busy / 26)) * (.45f + .55f * _hard); _heat = Mathf.MoveToward(_heat, want, dt * (want > _heat ? .55f : .13f));
        bool fight = b is { Over: false }, last = b is { LastBlow: true }, talk = b is { Told: true };
        _battle.Want = !fight ? 0 : !b!.Started ? .55f : b.Paused ? .4f : 1; _menu.Want = fight || last ? 0 : talk ? (_hush > 0 ? 0 : .45f) : Main.I.Current is LabScreen ? .55f : 1; _room.Want = fight && b!.Started ? .5f : 1;
        // The last blow and the phrase after it need silence around them.
        if (last || _hush > 5 && b is { Over: true }) _battle.Now = Mathf.MoveToward(_battle.Now, 0, dt * (last ? 6 : 2));
        _dipFor = MathF.Max(0, _dipFor - dt); _dip = Mathf.MoveToward(_dip, _dipFor > 0 ? 1 : 0, dt * (_dipFor > 0 ? 12 : .9f)); Fade(_menu, dt, Volume); Fade(_battle, dt, Volume * (1 - .6f * _dip)); Fade(_room, dt, Sfx.Volume);
        for (int i = 0; i < 2; i++) { float to = i == 0 ? Step(.10f, .38f, _heat) : Step(.40f, .72f, _heat); _layer[i] = Mathf.MoveToward(_layer[i], to, dt * .8f); _layers?.SetSyncStreamVolume(i + 1, Mathf.LinearToDb(MathF.Max(.001f, _layer[i]))); }
    }
    static float Step(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static void Fade(Track t, float dt, float volume)
    {
        if (t.P.Stream == null) return; t.Now = Mathf.MoveToward(t.Now, t.Want, dt * (t.Want > t.Now ? t.Up : t.Down)); float g = t.Now * t.Now * volume * t.Level; bool on = g > .0008f;
        if (on && !t.P.Playing) t.P.Play(); else if (!on && t.P.Playing && t.Want <= 0) t.P.Stop(); if (on) t.P.VolumeDb = Mathf.LinearToDb(g);
    }
}
