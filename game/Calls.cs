using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Blows the call of the package a squad has just been given. The key itself is one stroke on a drum, at once; the horn follows, from the side of the view where the squad is.
/// Only the newest call is heard out, so fast keys sound like a drummer giving orders. A key that is held holds the last note.
/// The notes come from <see cref="PackageCall"/> and the sound from <see cref="FieldHorn"/>.
/// </summary>
public partial class Calls : Node
{
    /// <summary>The player's setting, from 0 to 1. At 0 a package key makes the plain thud it made before there were calls.</summary>
    static float Loud => Math.Clamp(Profile.I.Set.Calls, 0, 1);
    public static bool On => _it != null && Loud > 0;
    /// <summary>On, and the game as a whole is not silent either.</summary>
    public static bool Heard => On && Profile.I.Set.Loud > 0;
    /// <summary>The setting at its highest is still under the quietest warning, and far under a captain's horn.</summary>
    internal const float Most = .43f; const float HornSide = .8f, DrumSide = .45f, Gone = .03f, Fall = .06f; const int Voices = 3;

    sealed class Voice
    {
        public readonly AudioStreamPlayer Horn = new(), Drum = new(); public readonly AudioEffectPanner HornPan = new(), DrumPan = new(); public AudioStreamWav? Wav; public Func<float>? Side;
        /// <summary>The key that is being held for it, or null once nothing holds it.</summary>
        public string? Key;
        public float T, Gain = 1, Left = 1, Pan, Cut = -1; public bool Going, Falling;
    }
    static Calls? _it; readonly Voice[] _all = new Voice[Voices]; int _next, _strokes, _look; ulong _strokeAt; readonly Dictionary<string, AudioStreamWav> _ready = new(); readonly List<AudioStreamWav> _drum = new(), _loose = new(); readonly Package?[] _seen = new Package?[5]; bool _manual;

    public override void _Ready()
    {
        _it = this; ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < Voices; i++) { var v = _all[i] = new(); Put(v.Horn, "Call" + i, "Call", v.HornPan); Put(v.Drum, "Beat" + i, "Desk", v.DrumPan); }
        foreach (var s in Synth.Strokes()) (s.Name.StartsWith("stroke") ? _drum : _loose).Add(Wav(s.Data));
    }
    void Put(AudioStreamPlayer p, string bus, string to, AudioEffectPanner pan)
    {
        int i = AudioServer.GetBusIndex(bus); if (i < 0) { AudioServer.AddBus(); i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, bus); AudioServer.SetBusSend(i, to); } while (AudioServer.GetBusEffectCount(i) > 0) AudioServer.RemoveBusEffect(i, 0); AudioServer.AddBusEffect(i, pan); p.Bus = bus; AddChild(p);
    }
    public override void _ExitTree() { Hush(); if (_it == this) _it = null; }
    /// <summary>Everything stops at once, when the game closes.</summary>
    internal static void Hush() { if (_it is { } c) foreach (var v in c._all) if (v != null && IsInstanceValid(v.Horn)) { v.Horn.Stop(); v.Drum.Stop(); v.Going = false; } }

    // ---------------------------------------------------------------- what the game says

    /// <param name="p">Null for manual.</param>
    /// <param name="side">Where the squad is: -1 is the left edge of the view or anywhere beyond it, 1 the right. Asked again for as long as the call sounds, because squads and the view move.</param>
    /// <param name="key">The key a finger is on. Its last note then sounds until <see cref="LetGo"/>.</param>
    public static void Blow(Package? p, Func<float>? side = null, string? key = null, float gain = 1)
    {
        if (!On) Sfx.Play(p == null ? "manual" : "package", gain); else _it!.Start(PackageCall.Of(p), side, key, gain);
    }
    /// <summary>On a page where packages are looked at: the call alone, because the click has already been heard. After a change to its rules it is only blown again if it has changed too.</summary>
    public static void Show(Package? p, bool edited = false) { if (!On) return; var c = PackageCall.Of(p); if (edited && c.Key == _shown) return; _shown = c.Key; _it!.Start(c, null, null, 1, false); }
    /// <summary>The page has opened on this package. Its call is known, and not blown.</summary>
    public static void Look(Package? p) => _shown = PackageCall.Of(p).Key;
    static string _shown = "";
    /// <summary>What the call of a package with this sign tells, for whoever wants to look it up.</summary>
    public static string Words(PackageSign s)
    {
        string way = s.Main switch
        {
            Sign.Back => "Its call falls: it steps back.", Sign.In => "Its call rises: it closes in.", Sign.Around => "Its call turns: it goes round them.", Sign.Stands => "Its call stays on one note: they stand their ground.",
            Sign.Keg => "Its call runs up, like fire along a fuse.", Sign.Hook => "Its call leaps up and drops back, like a hook.", Sign.Beam => "Its call rocks between two notes, from friend to friend.", Sign.Field => "Its call drops at the end, as when something is switched off.", Sign.Horn => "Its call knocks twice and leaps up: your captain blows his horn.",
            Sign.Place => "Its call has a low horn under it: it keeps to a place.", _ => "Its call breaks off: there are no rules to follow.",
        };
        return s.Place > 0 && s.Main != Sign.Place ? way + " The low horn under it: it also keeps to a place." : way;
    }
    /// <summary>A borrowed package went back: one stroke, and no call.</summary>
    public static void Back(Func<float>? side = null) => Stroke(false, side, .7f);
    /// <summary>What a package key sounds like at once, by itself.</summary>
    /// <param name="loose">The key for Manual.</param>
    public static void Stroke(bool loose, Func<float>? side = null, float gain = 1) { if (!On) Sfx.Play(loose ? "manual" : "package", gain); else _it!.Beat(_it.Take(side), loose, gain); }
    /// <summary>The finger came off a key, or off all of them. A tap is heard out; a note that was held stops.</summary>
    public static void LetGo(string? key = null)
    {
        if (_it is not { } c) return; foreach (var v in c._all) if (v.Going && v.Key != null && (key == null || v.Key == key)) { v.Key = null; if (v.Wav != null) v.Wav.LoopMode = AudioStreamWav.LoopModeEnum.Disabled; if (v.T >= HeldPackages.HoldFor) v.Falling = true; c.Note("off", v, ""); }
    }

    /// <summary>A warning that comes while a call has just begun, or while another warning is being given, waits for it: each takes about half a second, and of two at once neither is understood. Of two that wait, the more urgent stays. False when it can be given now.</summary>
    internal static bool First(string warning, float gain) { if (_it is not { } c || c._waited > Patience || !c.Blowing && Sfx.Warning == null) return false; if (c._warning is not { } w || gain >= w.Gain) c._warning = (warning, gain); return true; }
    const float Patience = .6f; (string Name, float Gain)? _warning; float _waited; bool Blowing => _all.Any(v => v.Going && v.Cut < 0 && v.T < PackageCall.Ends);

    // ---------------------------------------------------------------- making it sound

    /// <summary>The next voice, moved to the side where the squad is. Whatever was still being blown is cut off.</summary>
    Voice Take(Func<float>? side)
    {
        foreach (var o in _all) if (o.Going && o.Cut < 0 && !o.Falling) { o.Left = 0; o.Cut = 0; o.Key = null; o.Horn.VolumeDb = -80; }
        var v = _all[_next++ % Voices]; v.Horn.Stop(); v.Going = false; v.Side = side; v.Pan = Math.Clamp(side?.Invoke() ?? 0, -1, 1); v.HornPan.Pan = v.Pan * HornSide; v.DrumPan.Pan = v.Pan * DrumSide; return v;
    }
    void Start(PackageCall call, Func<float>? side, string? key, float gain, bool stroke = true)
    {
        var v = Take(side); if (stroke) Beat(v, call.Broken, gain); var w = v.Wav = Made(call); w.LoopMode = key != null && w.LoopEnd > 0 ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled;
        v.Key = key; v.T = 0; v.Gain = gain; v.Left = 1; v.Cut = -1; v.Falling = false; v.Going = true; v.Horn.Stream = w; v.Horn.PitchScale = 1; v.Horn.VolumeDb = Db(v); v.Horn.Play(); Music.StepBack(.6f); if (stroke) Sfx.StepAside(); Note("on", v, call.Key);
    }
    void Beat(Voice v, bool loose, float gain)
    {
        // Two squads that change in the same moment are one stroke, not one twice as loud.
        ulong now = Time.GetTicksMsec(); if (Sfx.Buttons <= 0 || now - _strokeAt < 26) return; _strokeAt = now; var from = loose ? _loose : _drum; v.Drum.Stream = from[_strokes++ % from.Count]; v.Drum.VolumeDb = Mathf.LinearToDb(gain * Sfx.Buttons * Even(v.Pan * DrumSide)); v.Drum.Play();
    }
    /// <summary>Godot adds what it takes from one side to the other, which makes a sound louder the further out it is. This keeps it as loud as in the middle.</summary>
    static float Even(float pan) => 1 / MathF.Sqrt(1 + pan * pan);
    static float Db(Voice v)
    {
        // A note held for long steps back a little, so that it says "still on" without covering anything.
        float held = v.T < PackageCall.Held ? 1 : .55f + .45f * MathF.Exp(-(v.T - PackageCall.Held) / .9f); return Mathf.LinearToDb(MathF.Max(1e-4f, Loud * Most * v.Gain * held * v.Left * Even(v.Pan * HornSide)));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta; var b = Main.I.Current as BattleScreen; if (_warning is { } w && ((_waited += dt) > Patience || !Blowing && Sfx.Warning == null)) { _warning = null; Sfx.Play(w.Name, w.Gain); } if (_warning == null) _waited = 0; foreach (var v in _all)
        {
            if (!v.Going) continue; v.T += dt; if (v.Cut >= 0 && (v.Cut += dt) > Gone || !v.Horn.Playing) { v.Horn.Stop(); v.Going = false; v.Key = null; continue; } if (v.Cut >= 0) continue;
            // A note never outlives the finger that holds it, whatever became of the key.
            if (v.Key != null && (b is not { Over: false } || v.T > PackageCall.Ends && !Input.IsAnythingPressed())) LetGo(v.Key);
            if (v.Falling && (v.Left -= dt / Fall) <= 0) { v.Left = 0; v.Cut = 0; }
            if (v.Side != null) { v.Pan = Mathf.MoveToward(v.Pan, Math.Clamp(v.Side(), -1, 1), dt * 3); v.HornPan.Pan = v.Pan * HornSide; }
            // The longer it is held the more it lives, as a breath does.
            float live = Math.Clamp((v.T - PackageCall.Ends) / .5f, 0, 1); v.Horn.PitchScale = 1 + .0026f * live * MathF.Sin(v.T * MathF.Tau * 5.1f); v.Horn.VolumeDb = Db(v);
        }
        // The calls of the packages on the keys are written before anybody needs them, one in a frame.
        if (b != null && Loud > 0) { int i = _look++ % 6; if (i == 5) { if (!_manual) { _manual = true; Made(PackageCall.Of(null)); } } else if ((i < 4 ? b.Slots[i] : b.Spare.FirstOrDefault()) is { } p && !ReferenceEquals(_seen[i], p)) { _seen[i] = p; Made(PackageCall.Of(p)); } }
    }

    AudioStreamWav Made(PackageCall c)
    {
        if (_ready.TryGetValue(c.Key, out var w)) return w; var (data, from, to) = FieldHorn.Blow(c); w = Wav(data); w.LoopBegin = from; w.LoopEnd = to; return _ready[c.Key] = w;
    }
    static AudioStreamWav Wav(float[] x) { var d = new byte[x.Length * 2]; for (int i = 0; i < x.Length; i++) { short v = (short)(Math.Clamp(x[i], -1, 1) * 32767); d[i * 2] = (byte)v; d[i * 2 + 1] = (byte)(v >> 8); } return new() { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synth.Hz }; }

    // ---------------------------------------------------------------- for checking

    static List<string>? _log; static string _file = ""; static ulong _from;
    /// <summary>Beside a recording made with the "hear" step: when each call began and what it was, for tools/sfxcheck.</summary>
    internal static void Log(string file)
    {
        if (file != "") { _file = file; _log = new(); _from = Time.GetTicksUsec(); } else if (_log != null) { System.IO.File.WriteAllLines(_file + ".calls", _log); _log = null; }
    }
    void Note(string what, Voice v, string call) => _log?.Add(FormattableString.Invariant($"{(Time.GetTicksUsec() - _from) / 1e6:0.000} {what} {v.Pan:0.00} {Loud * Most * v.Gain:0.000} {call}"));
}
