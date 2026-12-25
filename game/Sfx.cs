using Godot;
namespace Macrocraft.Game;

/// <summary>Plays the sounds made in <see cref="Synth"/> through a fixed set of voices.</summary>
public static class Sfx
{
    static readonly Dictionary<string, List<AudioStreamWav>> Bank = new(); static readonly List<AudioStreamPlayer> Fight = new(), Desk = new(); static readonly Dictionary<string, ulong> Last = new(); static readonly Random Rng = new();
    static int _fight, _desk; /* Of the battle, and of buttons, orders and warnings. */ public static float Volume = .7f, Buttons = .7f;
    static readonly string[] OnDesk = ["click", "hover", "order", "package", "manual", "win", "lose", "alert"], OverAll = ["horn", "hound", "ram", "onward", "gate", "flagdip", "flagup", "lastfall"]; const int Sides = 5;

    public static void Init(Node host)
    {
        foreach (var s in Synth.All())
        {
            var d = new byte[s.Data.Length * 2]; for (int i = 0; i < s.Data.Length; i++) { short v = (short)(s.Data[i] * 32767); d[i * 2] = (byte)v; d[i * 2 + 1] = (byte)(v >> 8); }
            string name = s.Name.TrimEnd('2', '3', '4'); if (!Bank.TryGetValue(name, out var takes)) Bank[name] = takes = new(); takes.Add(new() { Data = d, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synth.Hz });
        }
        if (AudioServer.GetBusIndex("Fight") < 0)
        {
            // A big fight is squeezed on its own bus, so it cannot drown out the interface or overload the output.
            AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1 });
            int f = Bus("Fight", "Master"); AudioServer.AddBusEffect(f, new AudioEffectCompressor { Threshold = -16, Ratio = 4, AttackUs = 2000, ReleaseMs = 140 });
            for (int i = 0; i < Sides; i++) AudioServer.AddBusEffect(Bus("Side" + i, "Fight"), new AudioEffectPanner { Pan = (i - Sides / 2) / (Sides / 2f) * .6f });
            // Horns and the alarm have a way out of their own, and the fight steps back for as long as one is heard: the player has half a second to act on it.
            Bus("Over", "Master"); for (int i = 0; i < Sides; i++) AudioServer.AddBusEffect(Bus("Over" + i, "Over"), new AudioEffectPanner { Pan = (i - Sides / 2) / (Sides / 2f) * .5f });
            AudioServer.AddBusEffect(f, new AudioEffectCompressor { Sidechain = "Over", Threshold = -26, Ratio = 1.6f, AttackUs = 3000, ReleaseMs = 260 });
        }
        host.AddChild(new Tidy()); host.AddChild(new Music()); host.AddChild(new Calls()); Fight.Clear(); Desk.Clear(); for (int i = 0; i < 28; i++) { var p = new AudioStreamPlayer { ProcessMode = i < 22 ? Node.ProcessModeEnum.Inherit : Node.ProcessModeEnum.Always }; host.AddChild(p); (i < 22 ? Fight : Desk).Add(p); } // Buttons are still heard while a panel stops the game.
    }
    static int Bus(string name, string to) { AudioServer.AddBus(); int i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, name); AudioServer.SetBusSend(i, to); return i; }

    /// <param name="pan">-1 is the left edge of the screen, 1 the right.</param>
    public static void Play(string name, float gain = 1, float pitch = 1, float pan = 0)
    {
        if (_held && name is ("win" or "lose")) { _phrase = name; return; }
        // The end of a fight gets a phrase of music. Without music the short sound stands in for it.
        if (gain >= 1 && name is ("win" or "lose") && Music.Phrase(name == "win")) return;
        bool desk = Array.IndexOf(OnDesk, name) >= 0; float loud = desk ? Buttons : Volume; if (Fight.Count == 0 || loud <= 0 || !Bank.TryGetValue(name, out var takes)) return; ulong now = Time.GetTicksMsec();
        // The same sound many times at once is just loud, so thin it out.
        if (Last.TryGetValue(name, out var l) && now - l < 26) return; Last[name] = now;
        var p = desk ? Desk[_desk++ % Desk.Count] : Free(); p.Bus = desk ? "Master" : (Array.IndexOf(OverAll, name) >= 0 ? "Over" : "Side") + Math.Clamp((int)MathF.Round((pan + 1) / 2 * (Sides - 1)), 0, Sides - 1);
        p.Stream = takes[Rng.Next(takes.Count)]; p.VolumeDb = Mathf.LinearToDb(gain * loud); p.PitchScale = pitch * (desk ? 1 : .94f + (float)Rng.NextDouble() * .12f); p.Play();
    }
    static bool _held; static string? _phrase;
    /// <summary>The phrase for a win or a loss waits until the last blow has been seen.</summary>
    public static void HoldPhrase() { _held = true; _phrase = null; }
    /// <param name="aloud">False drops it: the player is already on the way to the next try.</param>
    public static void PlayPhrase(bool aloud) { _held = false; if (_phrase is { } p && aloud) Play(p); _phrase = null; }
    /// <summary>How quiet the fight has become, from 0 to 1. The gate and the last body are heard all the same.</summary>
    public static float Still { set { int f = AudioServer.GetBusIndex("Fight"); if (f >= 0) AudioServer.SetBusVolumeDb(f, value <= 0 ? 0 : Mathf.LinearToDb(MathF.Max(.002f, 1 - value))); } }
    /// <summary>Stops everything that is still ringing, when the game closes.</summary>
    internal static void Hush() { foreach (var p in Fight.Concat(Desk)) if (GodotObject.IsInstanceValid(p)) p.Stop(); Calls.Hush(); }
    static AudioEffectRecord? _tape; static string _file = "";
    /// <summary>Records what the player would hear, for checking the mix. An empty name stops and saves.</summary>
    public static void Record(string file)
    {
        Calls.Log(file);
        if (file != "") { _file = file; if (_tape == null) AudioServer.AddBusEffect(0, _tape = new AudioEffectRecord()); _tape.SetRecordingActive(true); }
        else if (_tape != null) { _tape.SetRecordingActive(false); _tape.GetRecording()?.SaveToWav(_file); }
    }
    // Take a silent voice if there is one, so gunfire does not cut an explosion short.
    static AudioStreamPlayer Free() { foreach (var p in Fight) if (!p.Playing) return p; return Fight[_fight++ % Fight.Count]; }
}

/// <summary>
/// Lets go of everything at shutdown while the engine is still whole. Left to chance, the garbage collector
/// sometimes frees an engine object after C# has been taken down, and the game aborts on exit.
/// </summary>
public partial class Tidy : Node
{
    public override void _ExitTree() { Terrain.Forget(); for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } }
}
