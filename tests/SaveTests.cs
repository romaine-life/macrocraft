using System.Text.Json; using System.Text.Json.Serialization; using Macrocraft.Sim; using Xunit;
/// <summary>Whatever happens to the file that keeps the player's progress, nothing in it may be lost without a copy.</summary>
public sealed class SaveTests : IDisposable
{
    /// <summary>The kinds of parts the game's own save has.</summary>
    sealed class Kept
    {
        public HashSet<string> Won { get; set; } = new(); public Dictionary<string, string> Keys { get; set; } = new(); public Dictionary<string, string[]> Slots { get; set; } = new(); public float Volume { get; set; } = .7f;
        public Dictionary<string, Dictionary<int, OnKey?[]>> Began { get; set; } = new(); public EndlessRun? Endless { get; set; } [JsonExtensionData] public Dictionary<string, JsonElement>? Newer { get; set; }
    }
    readonly string _dir = Directory.CreateTempSubdirectory("macrocraft-save").FullName; string Path => System.IO.Path.Combine(_dir, "save.json"); public void Dispose() { SaveFile.Forget(Path); Directory.Delete(_dir, true); }
    const string Two = """{"Won":["overrun","ring"],"Keys":{"attack":"Q"}}"""; Save<Kept> Start(string save) { File.WriteAllText(Path, save); return SaveFile.Open<Kept>(Path, 100); }

    [Fact] public void ASaveThatAnotherProgramHoldsIsLeftAlone()
    {
        File.WriteAllText(Path, Two); Save<Kept> s; using (new FileStream(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) s = SaveFile.Open<Kept>(Path, 100);
        Assert.Equal(Opened.Locked, s.How); Assert.Null(s.Copy); Assert.Equal([Path], Saves()); Assert.Equal(Two, File.ReadAllText(Path)); Assert.Equal(["overrun", "ring"], SaveFile.Open<Kept>(Path).It.Won);
    }
    [Fact] public void AProgramThatLetsGoInTimeIsWaitedFor()
    {
        File.WriteAllText(Path, Two); var hold = new FileStream(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); var free = new Thread(() => { Thread.Sleep(250); hold.Dispose(); }); free.Start();
        var s = SaveFile.Open<Kept>(Path, 60000); free.Join(); Assert.Equal(Opened.Fine, s.How); Assert.Equal(2, s.It.Won.Count);
    }

    /// <summary>Two copies of the game each hold the whole save. If both wrote it, whatever is saved last would put an old evening over a new one.</summary>
    [Fact] public void OnlyOneCopyOfTheGameWritesTheSave()
    {
        File.WriteAllText(Path, Two); Save<Kept> second; using (Another(Path))
        {
            second = SaveFile.Open<Kept>(Path, 100); Assert.Equal(Opened.Busy, second.How); Assert.Equal(["overrun", "ring"], second.It.Won); Assert.Null(second.Copy);
            // A save it can't read is the other copy's business as well. Nothing is put aside, and nothing is written next to it.
            File.WriteAllText(Path, Two[..30]); Assert.Equal(Opened.Busy, SaveFile.Open<Kept>(Path, 100).How); File.Delete(Path); Assert.Equal(Opened.Busy, SaveFile.Open<Kept>(Path, 100).How); Assert.Empty(Saves());
        }
        // Once the other one is closed, "Try again" opens it for good, as often as anybody likes.
        File.WriteAllText(Path, Two); Assert.Equal(Opened.Fine, SaveFile.Open<Kept>(Path, 100).How); Assert.Equal(Opened.Fine, SaveFile.Open<Kept>(Path, 100).How); Assert.ThrowsAny<IOException>(() => Another(Path)); SaveFile.Forget(Path); Another(Path).Dispose();
    }
    /// <summary>What another copy of the game does with the save it has open.</summary>
    static FileStream Another(string path) => new(path + SaveFile.InUse, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); string[] Saves() => Directory.GetFiles(_dir).Where(f => !f.EndsWith(SaveFile.InUse)).ToArray();

    [Fact] public void EveryDamagedSaveKeepsItsOwnCopy()
    {
        string[] broken = ["", """{"Won":["overrun","ring"],"Ke""", "[1, 2]", "null"]; var copies = broken.Select(b => { var s = Start(b); Assert.Equal(Opened.Damaged, s.How); Assert.Empty(s.It.Won); return s.Copy!; }).ToList();
        Assert.Equal(broken, copies.Select(File.ReadAllText));
    }
    [Fact] public void ADamagedSaveGoesBackToTheLastGoodOne()
    {
        Assert.Equal(Opened.Fine, Start(Two).How); var s = Start(Two[..30]); Assert.Equal(Opened.Older, s.How); Assert.Equal(["overrun", "ring"], s.It.Won); Assert.Equal("Q", s.It.Keys["attack"]); Assert.Equal(Two[..30], File.ReadAllText(s.Copy!));
    }

    [Fact] public void ANullIsAsIfItWereNotThere()
    {
        var s = Start("""{"Won":null,"Keys":null,"Slots":{"ring":null,"overrun":["Kite"]},"Volume":null,"Endless":null}"""); Assert.Equal(Opened.Fine, s.How); Assert.Empty(s.It.Won); Assert.Empty(s.It.Keys); Assert.Equal(["overrun"], s.It.Slots.Keys); Assert.Equal(.7f, s.It.Volume);
    }
    [Fact] public void AUnitThatHadNoPackageStillHadNone()
    {
        var was = new Kept { Began = { ["ring"] = new() { [0] = [new(1, "Kite"), null, new(1, "Kite")], [2] = [null] } } }; var s = Start(JsonSerializer.Serialize(was)); Assert.Equal(Opened.Fine, s.How);
        Assert.Equal<OnKey?>(new OnKey?[] { new(1, "Kite"), null, new(1, "Kite") }, s.It.Began["ring"][0].ToList()); Assert.Equal<OnKey?>(new OnKey?[] { null }, s.It.Began["ring"][2].ToList());
    }

    [Fact] public void APartThatMakesNoSenseDoesNotTakeTheRestAlong()
    {
        const string odd = """{"Won":{"overrun":3},"Keys":{"attack":"Q"},"Volume":0.2,"Medals":[7]}"""; var s = Start(odd); Assert.Equal(Opened.Partly, s.How); Assert.Empty(s.It.Won); Assert.Equal("Q", s.It.Keys["attack"]); Assert.Equal(.2f, s.It.Volume);
        Assert.Equal(odd, File.ReadAllText(s.Copy!)); Assert.Contains("\"Medals\":[7]", JsonSerializer.Serialize(s.It));
    }

    [Fact] public void WhatIsWrittenIsReadBack()
    {
        Assert.Equal(Opened.New, SaveFile.Open<Kept>(Path).How); Assert.Null(SaveFile.Write(Path, Two)); Assert.Null(SaveFile.Write(Path, """{"Won":["ring"]}""")); Assert.Equal(["ring"], SaveFile.Open<Kept>(Path).It.Won);
        SaveFile.Forget(Path); Assert.Empty(Directory.GetFiles(_dir));
    }
    [Fact] public void AFailedWriteSaysSoAndLeavesTheOldSave()
    {
        File.WriteAllText(Path, Two); Directory.CreateDirectory(Path + ".new"); Assert.Equal("The game can't write to its folder.", SaveFile.Write(Path, "{}")); Assert.Equal(Two, File.ReadAllText(Path)); Directory.Delete(Path + ".new");
        // Linux has a file that always says the disk is full.
        if (!File.Exists("/dev/full")) return; File.CreateSymbolicLink(Path + ".new", "/dev/full"); Assert.Equal("The disk is full.", SaveFile.Write(Path, "{}")); Assert.Equal(Two, File.ReadAllText(Path));
    }
    [Fact] public void AFolderThatCannotBeWrittenIsNoticedAtTheStart()
    {
        File.WriteAllText(Path, Two); Directory.CreateDirectory(Path + SaveFile.Good + ".new"); var s = SaveFile.Open<Kept>(Path); Assert.Equal(Opened.Fine, s.How); Assert.Equal(2, s.It.Won.Count); Assert.NotNull(s.Trouble);
    }
}
