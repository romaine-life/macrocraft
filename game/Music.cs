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

    sealed class Track { public AudioStreamPlayer P = null!; public float Now, Want, Up = .5f, Down = .8f, Level = 1; /* Where it begins, in seconds. */ public Func<double> From = () => 0; }
    readonly Track _menu = new() { Up = .35f, Down = .9f }, _battle = new() { Up = .9f, Down = 1.4f }, _room = new() { Up = .3f, Down = .5f }; AudioStreamPlayer _phrase = null!; readonly Dictionary<string, AudioStreamWav> _ready = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<(string Name, AudioStreamWav Sound)> _written = new(); readonly List<System.Threading.Thread> _writers = new(); AudioStreamSynchronized? _layers;
    /// <summary>The part of the battle music the next fight begins with. Two further each time: no two fights in a row begin alike, and none with what was playing when the last one ended.</summary>
    int _part = new Random().Next(Score.Begins.Length);
    float _busy, _din, _hard, _heat, _best0, _hush, _since, _dip, _dipFor; readonly Queue<(float T, float S)> _strength = new(); float _clock; readonly float[] _layer = new float[2];

    /// <summary>How hard the fight is right now, from 0 to 1.</summary>
    public static float Heat => _it?._heat ?? 0;

    public override void _Ready()
    {
        _it = this; ProcessMode = ProcessModeEnum.Always; AudioStreamPlayer New() { var p = new AudioStreamPlayer { VolumeDb = -80, Bus = "Music" }; AddChild(p); return p; }
        _battle.From = () => { double at = Score.Begins[_part]; _part = (_part + 2) % Score.Begins.Length; return at; }; _menu.P = New(); _battle.P = New(); _room.P = New(); _phrase = New(); _try = New();
        // Writing a few minutes of music takes a moment, so it is done on the side and each piece starts when it is ready. Three writers have the battle ready in about half the time of one. Handing 50 MB over to the mixer is done there too: it would cost a frame.
        Score.Stop = false; foreach (var row in Score.Rows)
        {
            var writer = new System.Threading.Thread(() =>
            {
                foreach (var write in row)
                {
                    // Three minutes of battle music in three layers would take 100 MB. It has next to nothing above 8 kHz, so half as many samples hold it just as well.
                    var p = write(); if (Score.Stop) return; bool half = p.Name.StartsWith("battle"); float[] left = half ? Halved(p.L) : p.L, right = half ? Halved(p.R) : p.R; var d = new byte[left.Length * 4]; for (int i = 0; i < left.Length; i++) { short l = (short)(left[i] * 32767), r = (short)(right[i] * 32767); int o = i * 4; d[o] = (byte)l; d[o + 1] = (byte)(l >> 8); d[o + 2] = (byte)r; d[o + 3] = (byte)(r >> 8); }
                    _written.Enqueue((p.Name, new() { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = half ? Score.Hz / 2 : Score.Hz, LoopMode = p.Loops ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopBegin = 0, LoopEnd = left.Length }));
                }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "music" }; _writers.Add(writer); writer.Start();
        }
    }
    /// <summary>A loop with every second sample left out, after taking away what fewer samples cannot hold.</summary>
    static float[] Halved(float[] x) { int n = x.Length; float At(int i) => x[(i + n) % n]; var r = new float[n / 2]; for (int i = 0; i < r.Length; i++) { int j = i * 2; r[i] = .5f * x[j] + .28125f * (At(j - 1) + At(j + 1)) - .03125f * (At(j - 3) + At(j + 3)); } return r; }
    public override void _ExitTree()
    {
        Score.Stop = true; foreach (var t in _writers) t.Join(1500); if (_it == this) _it = null;
        // The mixer lets go of a sound a moment after it is stopped, and there is no next frame to do it in. Fight sounds still ringing are let go here too.
        foreach (var p in new[] { _menu.P, _battle.P, _room.P, _phrase, _try }) p.Stop(); Sfx.Hush(); OS.DelayMsec(120); foreach (var p in new[] { _menu.P, _battle.P, _room.P, _phrase, _try }) p.Stream = null; _ready.Clear(); _written.Clear(); _layers = null;
    }

    // ------------------------------------------------------------------ the Listen page

    /// <summary>Set while a page is open on which single sounds are listened to: no music behind them.</summary>
    public static bool Quiet;
    /// <summary>Every piece by itself, under the name a player would give it.</summary>
    public static IEnumerable<(string Id, string Says)> Pieces { get { yield return ("menu", "Menu"); for (int i = 0; i < Score.Begins.Length; i++) yield return ("battle" + (i + 1), "Battle, part " + (i + 1)); yield return ("won", "A win"); yield return ("lost", "A loss"); yield return ("room", "The room around the table"); } }
    AudioStreamPlayer _try = null!; double _tryLeft; float _tryLoud; bool _tryMix; const float Ending = 1.2f;
    /// <summary>Plays one piece from its start, a part of the battle with drums and brass. "mix" is the battle as it goes on under a big fight. Null stops it.</summary>
    /// <returns>False if it can't be played yet: writing all of the music takes some seconds after the game has started.</returns>
    public static bool Listen(string? piece)
    {
        if (_it is not { } m) return false; m._try.Stop(); m._tryLeft = 0; if (piece == null) return true; bool battle = piece == "mix" || piece.StartsWith("battle"); AudioStream? s = null;
        if (!battle) s = m._ready.GetValueOrDefault(piece); else if (m._layers != null) { var all = new AudioStreamSynchronized { StreamCount = 3 }; for (int i = 0; i < 3; i++) all.SetSyncStream(i, m._ready["battle" + (i + 1)]); s = all; } if (s == null) return false;
        double from = !battle || piece == "mix" ? 0 : Score.Begins[piece[^1] - '1']; m._try.Stream = s; m._tryMix = piece == "mix"; m._tryLoud = piece == "room" ? Sfx.Volume : Volume * (piece is "won" or "lost" ? 1.25f : 1); m._tryLeft = battle ? Score.Begins[1] : 40; m.Try(0); m._try.Play((float)from); return true;
    }
    /// <summary>The piece that is being listened to dies away, instead of stopping dead.</summary>
    public static void LetGo() { if (_it is { _tryLeft: > Ending } m) m._tryLeft = Ending; }
    void Try(double d)
    {
        if (_tryLeft <= 0) return; if ((_tryLeft -= d) <= 0) { _try.Stop(); return; } float g = _tryLoud * MathF.Min(1, (float)_tryLeft / Ending); if (_tryMix) g *= (1 - .6f * _dip) * Under(99); _try.VolumeDb = Mathf.LinearToDb(MathF.Max(1e-4f, g));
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
        // It steps back while a horn is up, so nothing covers the horn, and its drums and brass come in hard with the charge. A horn is no din, though: nothing has to be drowned out yet.
        float din = n;
        foreach (var e in f.Events) if (e.Kind == EvKind.HornRaised) StepBack(1.1f); else if (e.Kind == EvKind.HornBlown) { n += 60; m._hard = MathF.Max(m._hard, .8f); }
        const float dt = World.Dt; m._clock += dt; m._busy += (n / dt - m._busy) * dt / 1.4f; m._din += (din / dt - m._din) * dt / 1.4f; m._best0 = MathF.Max(m._best0, f.Strength0);
        // Hard means outnumbered, or losing a lot quickly. A walkover stays calm however loud it is.
        m._strength.Enqueue((m._clock, f.Strength0)); while (m._strength.Count > 0 && m._clock - m._strength.Peek().T > 4) m._strength.Dequeue(); float lost = m._best0 > 0 ? MathF.Max(0, m._strength.Peek().S - f.Strength0) / m._best0 : 0, share = f.Strength0 + f.Strength1 > 0 ? f.Strength0 / (f.Strength0 + f.Strength1) : .5f;
        m._hard += (Math.Clamp((.62f - share) * 2.4f + lost * 1.8f, 0, 1) - m._hard) * dt / 1.2f; m._since = 0;
    }

    /// <summary>Something wants to be heard for so many seconds: a horn, a warning, a call.</summary>
    public static void StepBack(float secs) { if (_it is { } m) m._dipFor = MathF.Max(m._dipFor, secs); }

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
        if (_since > .2f) { _busy *= MathF.Exp(-dt / 1.4f); _din *= MathF.Exp(-dt / 1.4f); _hard *= MathF.Exp(-dt / 2); } if (b == null || !b.Started) { _strength.Clear(); _best0 = 0; }
        float want = (1 - MathF.Exp(-_busy / 26)) * (.45f + .55f * _hard); _heat = Mathf.MoveToward(_heat, want, dt * (want > _heat ? .55f : .13f));
        bool fight = b is { Over: false }, last = b is { LastBlow: true }, talk = b is { Told: true };
        _battle.Want = !fight ? 0 : !b!.Started ? .55f : b.Paused ? .4f : 1; _menu.Want = fight || last ? 0 : talk ? (_hush > 0 ? 0 : .45f) : Main.I.Current is LabScreen ? .55f : 1; _room.Want = fight && b!.Started ? .5f : 1;
        if (Quiet) _menu.Want = _battle.Want = _room.Want = 0; Try(d);
        // The last blow and the phrase after it need silence around them.
        if (last || _hush > 5 && b is { Over: true }) _battle.Now = Mathf.MoveToward(_battle.Now, 0, dt * (last ? 6 : 2));
        _dipFor = MathF.Max(0, _dipFor - dt); _dip = Mathf.MoveToward(_dip, _dipFor > 0 ? 1 : 0, dt * (_dipFor > 0 ? 12 : .9f)); Fade(_menu, dt, Volume); Fade(_battle, dt, Volume * (1 - .6f * _dip) * Under(_din)); Fade(_room, dt, Sfx.Volume);
        for (int i = 0; i < 2; i++) { float to = i == 0 ? Step(.10f, .38f, _heat) : Step(.40f, .72f, _heat); _layer[i] = Mathf.MoveToward(_layer[i], to, dt * .8f); _layers?.SetSyncStreamVolume(i + 1, Mathf.LinearToDb(MathF.Max(.001f, _layer[i]))); }
    }
    /// <summary>
    /// How strong the battle music is played under this much din of shots, blows and deaths. A few shots do not take much from it, so once they fall it steps back by 4 dB itself.
    /// The biggest fights take so much that of their drums and brass hardly anything was left, so there it is played twice as strong. It stays under the fight in both.
    /// </summary>
    static float Under(float din) => 1 - .4f * Step(.5f, 3, din) + 1.4f * Step(20, 90, din);
    static float Step(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static void Fade(Track t, float dt, float volume)
    {
        if (t.P.Stream == null) return; t.Now = Mathf.MoveToward(t.Now, t.Want, dt * (t.Want > t.Now ? t.Up : t.Down)); float g = t.Now * t.Now * volume * t.Level; bool on = g > .0008f;
        if (on && !t.P.Playing) t.P.Play((float)t.From()); else if (!on && t.P.Playing && t.Want <= 0) t.P.Stop(); if (on) t.P.VolumeDb = Mathf.LinearToDb(g);
    }
}
