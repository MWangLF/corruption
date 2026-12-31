using Corruption.Core;

namespace Corruption.Tests;

public sealed class SaveSealTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), $"corruption-tests-{Guid.NewGuid():N}");
    private string SavePath => Path.Combine(dir, "progress.json");
    private string BackupDir => Path.Combine(dir, "backups");
    private static readonly DateTime Day1 = new(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);

    public SaveSealTests() => Directory.CreateDirectory(BackupDir);

    public void Dispose() => Directory.Delete(dir, recursive: true);

    private static ProgressFile WithLevel(int level)
    {
        var file = new ProgressFile();
        file.Characters["1"] = new CharacterSave { Level = level };
        return file;
    }

    private static string Sealed(int level) => SaveSeal.Serialize(WithLevel(level));

    private static string Unsealed(int level) => JsonStore.Serialize(WithLevel(level));

    private static string Edited(string text, int from, int to) => text.Replace($"\"Level\": {from}", $"\"Level\": {to}");

    private void Backup(string day, string text) => File.WriteAllText(Path.Combine(BackupDir, $"progress-{day}.json"), text);

    private int Load(SealRule rule, out string? message)
        => SaveBackups.LoadWithRecovery<ProgressFile>(SavePath, BackupDir, rule, out message).Characters.GetValueOrDefault("1")?.Level ?? -1;

    [Fact]
    public void AFreshlySealedFileChecksOut()
    {
        var text = Sealed(12);
        Assert.Equal(SealState.Valid, SaveSeal.Check(text));
        Assert.Equal(12, JsonStore.Deserialize<ProgressFile>(text)!.Characters["1"].Level);
    }

    [Fact]
    public void AnEditedFileIsBroken()
    {
        var edited = Edited(Sealed(12), 12, 99);
        Assert.Contains("\"Level\": 99", edited);
        Assert.Equal(SealState.Broken, SaveSeal.Check(edited));
    }

    [Fact]
    public void AFileWithoutASealIsMissingOne()
    {
        Assert.Equal(SealState.Missing, SaveSeal.Check(Unsealed(12)));
        Assert.Equal(SealState.Missing, SaveSeal.Check("{\"Characters\": {}}"));
    }

    [Fact]
    public void ASealSomeoneTypedIsBroken()
        => Assert.Equal(SealState.Broken, SaveSeal.Check(Unsealed(12).Replace("\"Seal\": \"\"", "\"Seal\": \"aGVsbG8=\"")));

    [Fact]
    public void RewrittenLineEndingsDontBreakTheSeal()
    {
        var text = Sealed(12).ReplaceLineEndings("\n");
        Assert.Equal(SealState.Valid, SaveSeal.Check(text));
        Assert.Equal(SealState.Valid, SaveSeal.Check(text.Replace("\n", "\r\n")));
    }

    [Fact]
    public void SavingAgainSealsTheNewContent()
    {
        var file = WithLevel(3);
        JsonStore.SaveSealed(SavePath, file);
        file.Characters["1"].Level = 4;
        JsonStore.SaveSealed(SavePath, file);

        Assert.Equal(SealState.Valid, SaveSeal.Check(File.ReadAllText(SavePath)));
        Assert.Equal(4, Load(SealRule.Required, out var message));
        Assert.Null(message);
    }

    [Fact]
    public void ASaveFromBeforeSealingLoadsUntilTheInstallHasSealedOne()
    {
        File.WriteAllText(SavePath, Unsealed(30));
        Assert.Equal(30, Load(SealRule.AcceptUnsealed, out var message));
        Assert.Null(message);
    }

    [Fact]
    public void AnEditedSaveIsSetAsideAndTheSealedBackupLoads()
    {
        Backup("20261130", Sealed(20));
        File.WriteAllText(SavePath, Edited(Sealed(21), 21, 100));

        Assert.Equal(20, Load(SealRule.Required, out var message));
        Assert.Contains("changed outside Corruption", message);
        Assert.Contains("30 November 2026", message);
        Assert.False(File.Exists(SavePath));
        Assert.Single(Directory.GetFiles(dir, "progress.json.changed-*"));
    }

    [Fact]
    public void AnEditedSaveIsCaughtEvenBeforeTheInstallHasSealedOne()
    {
        Backup("20261130", Sealed(20));
        File.WriteAllText(SavePath, Edited(Sealed(21), 21, 100));
        Assert.Equal(20, Load(SealRule.AcceptUnsealed, out _));
    }

    [Fact]
    public void ASaveWithItsSealStrippedIsNotTakenOnceSealsAreRequired()
    {
        Backup("20261130", Sealed(20));
        File.WriteAllText(SavePath, Unsealed(100));
        Assert.Equal(20, Load(SealRule.Required, out var message));
        Assert.Contains("changed outside Corruption", message);
    }

    [Fact]
    public void ASealedBackupIsPreferredOverANewerUnsealedOne()
    {
        Backup("20261129", Sealed(19));
        Backup("20261130", Unsealed(100));
        File.WriteAllText(SavePath, Unsealed(100));
        Assert.Equal(19, Load(SealRule.Required, out _));
    }

    [Fact]
    public void WithNoSealedBackupLeftTheNewestUnsealedOneIsUsedButNeverABrokenOne()
    {
        Backup("20261128", Unsealed(18));
        Backup("20261129", Unsealed(19));
        Backup("20261130", Edited(Sealed(20), 20, 100));
        File.WriteAllText(SavePath, Edited(Sealed(21), 21, 100));
        Assert.Equal(19, Load(SealRule.Required, out _));
    }

    [Fact]
    public void WithNoBackupAtAllAnEditedSaveStartsFresh()
    {
        File.WriteAllText(SavePath, Edited(Sealed(21), 21, 100));
        Assert.Equal(-1, Load(SealRule.Required, out var message));
        Assert.Contains("set aside as progress.json.changed-", message);
    }

    [Fact]
    public void AnEditedExportIsRefused()
    {
        var text = ProgressExport.Create(new CharacterSave { Level = 27 }, "Someone@World", "0.4.5.0", Day1).Serialize();
        Assert.NotNull(ProgressExport.Parse(text, Day1, out _));

        Assert.Null(ProgressExport.Parse(Edited(text, 27, 100), Day1, out var error));
        Assert.Contains("changed after Corruption wrote it", error);
    }

    [Fact]
    public void AnExportFromBeforeSealingImportsUntilTheCutOff()
    {
        const string old = "{\"Format\": 1, \"Save\": {\"Level\": 9}}";
        Assert.NotNull(ProgressExport.Parse(old, ProgressExport.UnsealedUntilUtc.AddSeconds(-1), out _));

        Assert.Null(ProgressExport.Parse(old, ProgressExport.UnsealedUntilUtc, out var error));
        Assert.Contains("can no longer be imported", error);
    }
}
