using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Plays the sounds made in <see cref="Synth"/>, and decides what a battle sounds like as a whole: how its many sounds share the voices and the loudness,
/// what steps back for what, and where each comes from. Which moment of a fight makes which sound is in <see cref="FightSound"/>.
/// </summary>
public static class Sfx
{
    /// <summary>One take of a sound: the wave, with <see cref="Lead"/> of silence before it, and how loud it is in every fiftieth of a second.</summary>
    sealed record Take(AudioStreamWav Wav, float[] Shape, float Secs);
    sealed class Voice
    {
        public readonly AudioStreamPlayer P = new(); public string Name = ""; public Take T = null!; public float Gain; public int Worth;
        /// <summary>How loud it is at this moment. One that is only about to start counts with its loudest moment.</summary>
        public float Now => Gain * T.Shape[Math.Clamp((int)(P.GetPlaybackPosition() * 50), 0, T.Shape.Length - 1)];
        public float Left => MathF.Max(0, T.Secs - (float)P.GetPlaybackPosition()) / P.PitchScale;
    }
    static readonly Dictionary<string, Take[]> Bank = new(); static readonly Dictionary<string, int> Took = new(); static readonly Dictionary<string, ulong> Last = new(); static readonly Random Rng = new();
    /// <summary>The voices of the battle, those of horns and other signals, and those of buttons, orders and warnings. Signals have their own, so no gunfire can cut one off.</summary>
    static Voice[] _fight = [], _signal = [], _desk = []; static Voice? _answer; /* Of the battle, and of buttons, orders and warnings. */ public static float Volume = .7f, Buttons = .7f;
    static readonly string[] Signals = ["horn", "hound", "ram", "onward", "gate", "flagdip", "flagup", "lastfall"], Alarms = ["trouble", "besieged"]; const int Sides = 5;
    /// <summary>Silence before each sound. Starting inside it lets a sound begin at any moment, not only when a frame does.</summary>
    const float Lead = .1f;

    public static void Init(Node host)
    {
        foreach (var g in Synth.All().GroupBy(s => Synth.Name(s))) Bank[g.Key] = [.. g.Select(Ready)]; if (AudioServer.GetBusIndex("Fight") < 0) Buses();
        host.AddChild(new Tidy()); host.AddChild(new Music()); host.AddChild(new Calls()); Voice[] New(int n, Node.ProcessModeEnum when) { var r = new Voice[n]; for (int i = 0; i < n; i++) { r[i] = new(); r[i].P.ProcessMode = when; host.AddChild(r[i].P); } return r; }
        _fight = New(48, Node.ProcessModeEnum.Inherit); _signal = New(8, Node.ProcessModeEnum.Inherit); _desk = New(8, Node.ProcessModeEnum.Always); _answer = New(1, Node.ProcessModeEnum.Always)[0]; // Buttons are still heard while a panel stops the game.
    }
    static Take Ready(Synth.Sound s)
    {
        int lead = (int)(Lead * Synth.Hz), n = lead + s.Data.Length, w = Synth.Hz / 50; var d = new byte[n * 2]; for (int i = lead; i < n; i++) { short v = (short)(s.Data[i - lead] * 32767); d[i * 2] = (byte)v; d[i * 2 + 1] = (byte)(v >> 8); }
        var shape = new float[n / w + 1]; for (int i = 0; i < s.Data.Length; i++) shape[(i + lead) / w] += s.Data[i] * s.Data[i] / w; for (int i = 0; i < shape.Length; i++) shape[i] = i < lead / w ? s.Loud : MathF.Sqrt(shape[i]);
        return new(new() { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synth.Hz }, shape, n / (float)Synth.Hz);
    }

    // ---------------------------------------------------------------- the mix

    static int Bus(string name, string to) { AudioServer.AddBus(); int i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, name); AudioServer.SetBusSend(i, to); return i; }
    /// <summary>This one steps back for as long as the other is heard. It starts at a level, in dB, and gets stronger the louder the other is.</summary>
    static void StepsBack(int bus, string whenever, float over, float ratio, float release) => AudioServer.AddBusEffect(bus, new AudioEffectCompressor { Sidechain = whenever, Threshold = over, Ratio = ratio, AttackUs = 2000, ReleaseMs = release });
    static void Buses()
    {
        // Buses are worked out from the last to the first, and one can only listen to those that come after it.
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1, PreGainDb = -1 }); int music = Bus("Music", "Master"), f = Bus("Fight", "Master"); Bus("Desk", "Master"); float Pan(int i, float wide) => (i - Sides / 2) / (float)(Sides / 2) * wide;
        // What is out of sight comes from the side it is on and is duller, as anything is that comes from far away.
        for (int i = 0; i < Sides; i++) { AudioServer.AddBusEffect(Bus("Side" + i, "Fight"), new AudioEffectPanner { Pan = Pan(i, .62f) }); int far = Bus("Far" + i, "Fight"); AudioServer.AddBusEffect(far, new AudioEffectLowPassFilter { CutoffHz = 1500, Resonance = .5f }); AudioServer.AddBusEffect(far, new AudioEffectPanner { Pan = Pan(i, .62f) }); }
        int over = Bus("Over", "Master"); for (int i = 0; i < Sides; i++) AudioServer.AddBusEffect(Bus("Over" + i, "Over"), new AudioEffectPanner { Pan = Pan(i, .4f) }); int alarm = Bus("Alarm", "Master"); Bus("Call", "Master");
        // The ground and the walls around a fight answer it, quietly: a shot is short and dry, and then the place it was fired in is heard for a moment.
        AudioServer.AddBusEffect(f, new AudioEffectReverb { RoomSize = .42f, Damping = .55f, Spread = 1, Hipass = .12f, Wet = .11f, Dry = 1, PredelayMsec = 22, PredelayFeedback = 0 });
        // A big fight is squeezed a little, so it cannot overload the output. Godot takes 2.08 dB for every dB over the threshold and then applies the ratio: at anything over 1.9 more guns would come out quieter than fewer.
        AudioServer.AddBusEffect(f, new AudioEffectCompressor { Threshold = -20, Ratio = 1.3f, AttackUs = 2000, ReleaseMs = 140 });
        // The fight steps back for whatever asks the player to do something: a horn leaves him half a second to act on it, a warning says that he is needed elsewhere, a call says what he has just done.
        StepsBack(f, "Over", -29, 1.6f, 260); StepsBack(f, "Alarm", -34, 1.2f, 200); StepsBack(f, "Call", -40, 1.3f, 160);
        // A horn or a warning has done its work once a package is given, so it makes room for the call.
        StepsBack(over, "Call", -44, 1.5f, 160); StepsBack(alarm, "Call", -40, 1.15f, 160); StepsBack(music, "Fight", -44, 1.2f, 900);
    }

    // ---------------------------------------------------------------- playing

    /// <summary>Whether there is such a sound at all.</summary>
    public static bool Knows(string name) => Bank.ContainsKey(name);
    /// <param name="pan">-1 is the left edge of the screen, 1 the right.</param>
    public static void Play(string name, float gain = 1, float pitch = 1, float pan = 0)
    {
        if (_held && name is ("win" or "lose")) { _phrase = name; return; }
        // The end of a fight gets a phrase of music. Without music the short sound stands in for it.
        if (gain >= 1 && name is ("win" or "lose") && Music.Phrase(name == "win")) return;
        // The same warning is not given twice at once, and a warning waits for its turn.
        bool alarm = Array.IndexOf(Alarms, name) >= 0; if (alarm && (Warning == name || Calls.First(name, gain))) return;
        ulong now = Time.GetTicksMsec(); if (Last.TryGetValue(name, out var l) && now - l < 26) return; Last[name] = now;
        if (alarm) { Music.StepBack(.8f); Start(_desk, name, gain * Buttons, pitch, "Alarm", 0, 9); }
        else if (Synth.OfBattle(name)) { bool signal = Array.IndexOf(Signals, name) >= 0; Start(signal ? _signal : _fight, name, gain * Volume, pitch * Vary(), (signal ? "Over" : "Side") + Place(pan), 0, signal ? 9 : Worth(name)); }
        else Start(_desk, name, gain * Buttons, pitch, "Desk", 0, 9);
    }
    /// <summary>The warning that is being given at this moment, or null.</summary>
    internal static string? Warning { get { foreach (var v in _desk) if (v.P.Playing && Array.IndexOf(Alarms, v.Name) >= 0 && v.P.GetPlaybackPosition() < Lead + .6f) return v.Name; return null; } }
    static float Vary() => .94f + (float)Rng.NextDouble() * .12f;
    static int Place(float pan) => Math.Clamp((int)MathF.Round((pan + 1) / 2 * (Sides - 1)), 0, Sides - 1);
    /// <summary>What a sound is worth when there are more of them than voices.</summary>
    static int Worth(string name) => name switch { "boom" or "flagdown" => 3, "lob" or "death" or "cannon" or "hooked" or "fieldup" or "fielddown" or "roar" => 2, "hit" or "mend" or "mine" or "fuse" or "creak" or "spent" => 0, _ => 1 };
    /// <summary>From here on a sound is always heard out.</summary>
    const int Kept = 3;
    /// <summary>How many of one kind are heard at once. More of them would only be noise.</summary>
    static int Most(string name) => name switch { "hit" => 5, "mend" => 3, "mine" or "creak" or "spent" => 2, "fuse" or "block" => 4, _ => 14 };

    /// <summary>What a squad says when it is picked, or when it is told something. Only the newest is heard out.</summary>
    /// <param name="told">False when it has only been picked.</param>
    public static void Answer(UnitKind who, bool told, int many)
    {
        string name = Synth.AnswerOf(who, told); ulong now = Time.GetTicksMsec(); if (_answer == null || Buttons <= 0 || !Bank.ContainsKey(name)) return;
        // Fast fingers give three orders a second. The first is answered, and the rest only knock.
        if (told && Last.TryGetValue(name, out var l) && now - l < 900) { Play("order", .6f); return; } Last[name] = now; Start([_answer], name, Buttons * (many > 1 ? 1 : .8f), 1, "Desk", 0, 9);
    }

    /// <summary>The call of a package has begun: the answer of the squad it goes to has done its work.</summary>
    internal static void StepAside() { if (_answer is { } a && a.P.Playing) a.P.VolumeDb -= 14; }

    readonly record struct Cue(string Name, float Gain, float Pitch, float Pan, bool Near, float Late);
    static readonly List<Cue> Step = new();
    /// <summary>A sound of the fight, one of all that happen in the same step. They are heard together, at the next <see cref="Volley"/>.</summary>
    /// <param name="late">Seconds after the moment itself, at most <see cref="FightSound.Latest"/>.</param>
    public static void Among(string name, float gain, float pitch, float pan, bool near, float late = 0) { if (gain > 0) Step.Add(new(name, gain, pitch, pan, near, late)); }
    /// <summary>
    /// The fight moves in thirty steps a second, but no two guns fire at the same instant. So what happened in this step is spread over the time until the next one.
    /// Of many that are alike a few are played, from different places, and they carry the weight of the others: ten guns are louder than one.
    /// </summary>
    public static void Volley()
    {
        foreach (var g in Step.GroupBy(c => c.Name))
        {
            var all = g.OrderByDescending(c => c.Near).ThenBy(_ => Rng.Next()).ToList(); int k = Math.Min(all.Count, g.Key is "shot" or "boom" ? 3 : 2); var some = new List<Cue>(); foreach (var c in all) if (some.Count < k && some.All(o => Place(o.Pan) != Place(c.Pan))) some.Add(c); foreach (var c in all) if (some.Count < k && !some.Contains(c)) some.Add(c);
            float more = MathF.Min(2, MathF.Pow(all.Sum(c => c.Gain * c.Gain) / some.Sum(c => c.Gain * c.Gain), .4f)); foreach (var c in all.Skip(some.Count)) Log($"thin {c.Name} {c.Gain:0.000} {c.Pitch:0.000} {c.Pan:0.00}");
            for (int i = 0; i < some.Count; i++) { var c = some[i]; Start(_fight, c.Name, c.Gain * more * Volume * (c.Near ? 1 : .5f), c.Pitch * Vary(), (c.Near ? "Side" : "Far") + Place(c.Pan), c.Late + (i + (float)Rng.NextDouble()) / some.Count * World.Dt, Worth(c.Name)); }
        }
        Step.Clear();
    }

    static void Start(Voice[] from, string name, float gain, float pitch, string bus, float late, int worth)
    {
        if (gain <= 0 || from.Length == 0) return; if (!Bank.TryGetValue(name, out var takes)) { GD.PushError($"There is no sound called {name}"); Log($"unknown {name}"); return; }
        // Never the same take twice in a row.
        int take = takes.Length == 1 ? 0 : Rng.Next(takes.Length - 1); if (takes.Length > 1 && Took.TryGetValue(name, out int before) && take >= before) take++; var t = takes[take]; var v = Free(from, name, gain * t.Shape[0], worth, out string stole); if (v == null) { Log($"thin {name} {gain:0.000} {pitch:0.000} 0"); return; }
        Took[name] = take; int busy = _tape == null ? 0 : from.Count(x => x.P.Playing); v.Name = name; v.T = t; v.Gain = gain; v.Worth = worth; v.P.Bus = bus; v.P.Stream = t.Wav; v.P.VolumeDb = Mathf.LinearToDb(gain); v.P.PitchScale = pitch; v.P.Play(Math.Max(0, Lead - late * pitch));
        Log($"play {name} {take} {gain:0.000} {gain:0.0000} {pitch:0.000} {late:0.0000} {bus} {busy} {stole}", late);
    }
    /// <summary>A silent voice if there is one. Otherwise the quietest at this moment among those that are worth no more, and only if the new sound is louder than what is left of it.</summary>
    static Voice? Free(Voice[] from, string name, float loud, int worth, out string stole)
    {
        Voice? idle = null, least = null, own = null; float low = loud, ownLow = 1e9f; int alike = 0; stole = "-";
        foreach (var v in from) if (!v.P.Playing) idle ??= v; else { float now = v.Now; if (v.Name == name) { alike++; if (now < ownLow) { ownLow = now; own = v; } } if (v.Worth <= worth && v.Worth < Kept && now < low) { low = now; least = v; } }
        if (from == _fight && alike >= Most(name)) { if (ownLow >= loud) return null; idle = null; least = own; } if (idle != null) return idle; if (from.Length == 1) return from[0]; if (least != null) stole = FormattableString.Invariant($"{least.Name}:{least.Left:0.000}:{least.T.Secs - least.Left:0.000}:{least.Now / Math.Max(1e-6f, loud):0.000}"); return least;
    }

    static bool _held; static string? _phrase;
    /// <summary>The phrase for a win or a loss waits until the last blow has been seen.</summary>
    public static void HoldPhrase() { _held = true; _phrase = null; }
    /// <param name="aloud">False drops it: the player is already on the way to the next try.</param>
    public static void PlayPhrase(bool aloud) { _held = false; if (_phrase is { } p && aloud) Play(p); _phrase = null; }
    /// <summary>How quiet the fight has become, from 0 to 1. The gate and the last body are heard all the same.</summary>
    public static float Still { set { int f = AudioServer.GetBusIndex("Fight"); if (f >= 0) AudioServer.SetBusVolumeDb(f, value <= 0 ? 0 : Mathf.LinearToDb(MathF.Max(.002f, 1 - value))); } }
    /// <summary>Stops everything that is still ringing, when the game closes.</summary>
    internal static void Hush() { foreach (var v in _fight.Concat(_signal).Concat(_desk).Append(_answer)) if (v != null && GodotObject.IsInstanceValid(v.P)) v.P.Stop(); Calls.Hush(); }

    // ---------------------------------------------------------------- the Listen page

    /// <summary>One that is played on the way for signals, and not among the sounds of the fight.</summary>
    public static bool IsSignal(string name) => Array.IndexOf(Signals, name) >= 0;
    /// <summary>The Listen page stops the game behind it, and with it the voices of the battle. While it is open they go on.</summary>
    public static void Listen(bool on) { Quiet(); foreach (var v in _fight.Concat(_signal)) v.P.ProcessMode = on ? Node.ProcessModeEnum.Always : Node.ProcessModeEnum.Inherit; }
    /// <summary>Stops what is ringing, buttons aside.</summary>
    public static void Quiet() { Step.Clear(); foreach (var v in _fight.Concat(_signal)) v.P.Stop(); _answer?.P.Stop(); Calls.Hush(); }

    // ---------------------------------------------------------------- for checking

    static AudioEffectRecord? _tape; static string _file = ""; static List<string>? _log; static ulong _from;
    /// <summary>Records what the player would hear, for checking the mix, and beside it which sound began when. An empty name stops and saves.</summary>
    public static void Record(string file)
    {
        Calls.Log(file);
        if (file != "") { _file = file; if (_tape == null) AudioServer.AddBusEffect(0, _tape = new AudioEffectRecord()); _tape.SetRecordingActive(true); _log = new(); _from = Time.GetTicksUsec(); }
        else if (_tape != null) { _tape.SetRecordingActive(false); _tape.GetRecording()?.SaveToWav(_file); if (_log != null) System.IO.File.WriteAllLines(_file + ".events", _log); _log = null; }
    }
    internal static void Log(FormattableString s, float late = 0) => _log?.Add(FormattableString.Invariant($"{(Time.GetTicksUsec() - _from) / 1e6 + late:0.0000} ") + FormattableString.Invariant(s));
}

/// <summary>
/// Lets go of everything at shutdown while the engine is still whole. Left to chance, the garbage collector
/// sometimes frees an engine object after C# has been taken down, and the game aborts on exit.
/// </summary>
public partial class Tidy : Node
{
    public override void _ExitTree() { Terrain.Forget(); for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } }
}
