using System.Text.Json; using System.Text.Json.Nodes;
namespace Macrocraft.Sim;

/// <summary>
/// How opening a save went. New: there was none yet. Partly: some of it could not be read and starts fresh. Older: it was damaged, and the last good one took its place.
/// Damaged: nothing of it could be read, and there was no good one. Locked: it is there, but it cannot be opened now, so it must be left alone.
/// Busy: another copy of the game that is running has it. It was read, but only that one may write it.
/// </summary>
public enum Opened { New, Fine, Partly, Older, Damaged, Locked, Busy }

/// <param name="Copy">Where the save was put aside as it was, if it could not all be read.</param>
/// <param name="Trouble">Why nothing can be written next to it, or null if that works.</param>
public sealed record Save<T>(T It, Opened How, string? Copy = null, string? Trouble = null);

/// <summary>
/// The file that keeps everything between runs. Whatever is wrong with it, nothing the player once had is written over:
/// a save that cannot be opened is left alone, and one that cannot be read is put aside under a name of its own.
/// </summary>
public static class SaveFile
{
    /// <summary>Behind the name of the save: the last one that could be read, as it was when the game started with it.</summary>
    public const string Good = ".good";
    /// <summary>Behind the name of the save: an empty file that a running game keeps open, so that a second copy sees it. When a game ends, however it ends, the system lets go of it.</summary>
    public const string InUse = ".open";
    static readonly Dictionary<string, FileStream> _ours = new();

    /// <summary>Two copies of the game each hold the whole save and write all of it at every change. So the first one that opens a save keeps it, and any other may only look.</summary>
    static bool Take(string path)
    {
        lock (_ours)
        {
            if (_ours.ContainsKey(path)) return true;
            try { _ours[path] = new(path + InUse, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return true; }
            // The numbers are what Linux, macOS and Windows call a file that somebody else keeps open. Any other trouble doesn't mean that there is a second game, and the first write will tell about it.
            catch (IOException e) when ((e.HResult & 0xFFFF) is 11 or 35 or 32 or 33) { return false; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
        }
    }

    /// <param name="patience">How long another program may hold on to the file before this gives up, in milliseconds.</param>
    public static Save<T> Open<T>(string path, int patience = 2000) where T : class, new()
    {
        if (!Take(path)) return new(File.Exists(path) && Text(path, patience) is { } there ? Read<T>(there).Save ?? new() : new(), Opened.Busy);
        if (!File.Exists(path)) return new(new(), Opened.New); if (Text(path, patience) is not { } text) return new(new(), Opened.Locked);
        var (save, whole) = Read<T>(text); if (save != null && whole) return new(save, Opened.Fine, null, Write(path + Good, text));
        if (Aside(path) is not { } copy) return new(new(), Opened.Locked); if (save != null) return new(save, Opened.Partly, copy);
        return File.Exists(path + Good) && Text(path + Good, patience) is { } old && Read<T>(old).Save is { } was ? new(was, Opened.Older, copy) : new(new(), Opened.Damaged, copy);
    }

    static string? Text(string path, int patience)
    {
        for (long until = Environment.TickCount64 + patience; ;)
            try { return File.ReadAllText(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (Environment.TickCount64 >= until) return null; Thread.Sleep(50); }
    }

    /// <summary>Reads what makes sense. A part that does not starts fresh, instead of taking everything else down with it.</summary>
    /// <returns>Nothing if there is no sense in it at all, and whether every part could be read.</returns>
    static (T? Save, bool Whole) Read<T>(string text) where T : class
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject all) return default; Drop(all);
            try { return (all.Deserialize<T>(), true); } catch (JsonException) { }
            foreach (var (name, part) in all.ToList()) try { new JsonObject { [name] = part!.DeepClone() }.Deserialize<T>(); } catch (JsonException) { all.Remove(name); }
            return (all.Deserialize<T>(), false);
        }
        catch (Exception e) when (e is JsonException or ArgumentException) { return default; }
    }
    /// <summary>A part that says null says nothing, so it is as if it were not there. An empty place in a list stays: it can mean that a unit had no package.</summary>
    static void Drop(JsonNode? n)
    {
        if (n is JsonArray list) foreach (var x in list) Drop(x); if (n is not JsonObject o) return;
        foreach (var (name, part) in o.ToList()) if (part == null) o.Remove(name); else Drop(part);
    }

    static string? Aside(string path)
    {
        for (int n = 1; ; n++)
        {
            string to = $"{path}.bad{(n == 1 ? "" : n)}"; if (File.Exists(to)) continue;
            // A full disk has no room for a copy, but the file itself can still be given another name.
            foreach (var put in new Action[] { () => File.Copy(path, to), () => File.Move(path, to, true) }) try { put(); return to; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            return null;
        }
    }

    /// <summary>Written beside the old save, then put in its place, so a crash or a full disk halfway never costs the player anything.</summary>
    /// <returns>Why it did not work, in words for the player, or null if it did.</returns>
    public static string? Write(string path, string text)
    {
        try { File.WriteAllText(path + ".new", text); File.Move(path + ".new", path, true); return null; }
        // The numbers are what Linux and Windows call a full disk.
        catch (IOException e) when ((e.HResult & 0xFFFF) is 28 or 39 or 112) { return "The disk is full."; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "The game can't write to its folder."; }
    }

    /// <summary>Throws a save away, with everything kept beside it.</summary>
    public static void Forget(string path) { lock (_ours) if (_ours.Remove(path, out var held)) held.Dispose(); foreach (string f in new[] { path, path + ".new", path + Good, path + InUse }) File.Delete(f); }
}
