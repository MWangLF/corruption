using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

public sealed class SharedStorageTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("corruption-storage-").FullName;
    private string PathOf(string file) => Path.Combine(root, file);
    private SharedStorage Start(string name) => new(new FileInfo(PathOf(name + ".json")), false);
    public void Dispose() => Directory.Delete(root, true);

    private sealed class SampleSettings() : SharedSettings(4)
    {
        public bool ShowHud { get; set; }
    }

    [Theory]
    [InlineData("Corruption", "CorruptionCompat")]
    [InlineData("CorruptionCompat", "Corruption")]
    public void EitherStartupOrderIsExclusiveAndCanReload(string first, string second)
    {
        using (var owner = Start(first))
        {
            Assert.Equal(PathOf("Corruption.json"), owner.SettingsPath);
            Assert.Equal(PathOf("Corruption"), owner.DataDirectory);
            Assert.Throws<IOException>(() => Start(second));
            Assert.False(File.Exists(owner.SettingsPath));
        }
        using var next = Start(second);
        Assert.Equal(PathOf("Corruption.json"), next.SettingsPath);
    }

    [Fact]
    public void RecognizedRunningPluginStopsBeforeCreatingStorage()
    {
        Assert.Throws<InvalidOperationException>(() => new SharedStorage(new FileInfo(PathOf("Corruption.json")), true));
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    public void ExistingMetadataAndUnknownObjectsSurviveMigrationAndAlternatingSaves()
    {
        const string tag = "Corruption.Settings, Corruption, Version=0.3.8.0, Culture=neutral, PublicKeyToken=null";
        var path = PathOf("Corruption.json");
        var original = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["$type"] = tag, ["Version"] = 3, ["ShowHud"] = false,
            ["Future"] = new Dictionary<string, object> { ["$type"] = "Unknown, Test", ["Data"] = new[] { 7, 8 } },
        });
        File.WriteAllBytes(path, original);
        var expected = false;
        foreach (var plugin in new[] { "Corruption", "CorruptionCompat", "Corruption", "CorruptionCompat" })
        {
            using var storage = Start(plugin);
            var settings = JsonStore.LoadRequired<SampleSettings>(storage.SettingsPath, out var fresh);
            Assert.False(fresh);
            Assert.Equal(expected, settings.ShowHud);
            if (settings.Version < 4) JsonStore.BeforeMigration(settings);
            settings.Version = 4;
            settings.ShowHud = expected = !expected;
            JsonStore.Save(storage.SettingsPath, settings);
        }
        Assert.Equal(original, File.ReadAllBytes(Assert.Single(Directory.GetFiles(root, "*.pre-migration-*"))));
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        Assert.Equal(tag, doc.RootElement.EnumerateObject().First().Value.GetString());
        var future = doc.RootElement.GetProperty("Future");
        Assert.Equal("Unknown, Test", future.GetProperty("$type").GetString());
        Assert.Equal(8, future.GetProperty("Data")[1].GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Version\":4,\"version\":2}")]
    [InlineData("{\"Version\":4,\"$type\":\"Untrusted.Type, Other\"}")]
    [InlineData("{\"Version\":5}")]
    [InlineData("{\"Version\":4,\"ShowHud\":null}")]
    public void InvalidConfigurationCannotBeReplacedWithDefaults(string json)
    {
        var path = PathOf("Corruption.json");
        File.WriteAllText(path, json);
        Assert.ThrowsAny<Exception>(() => JsonStore.LoadRequired<SampleSettings>(path, out _));
        Assert.Throws<IOException>(() => JsonStore.Save(path, new SampleSettings()));
        Assert.Equal(json, File.ReadAllText(path));
    }

    [Fact]
    public void ExternalEditsAndDeletionAreNeverOverwritten()
    {
        var path = PathOf("Corruption.json");
        JsonStore.Save(path, new SampleSettings());
        var stale = JsonStore.LoadRequired<SampleSettings>(path, out _);
        var other = JsonStore.LoadRequired<SampleSettings>(path, out _);
        other.ShowHud = true;
        JsonStore.Save(path, other);
        Assert.Throws<IOException>(() => JsonStore.Save(path, stale));
        Assert.True(JsonStore.LoadRequired<SampleSettings>(path, out _).ShowHud);
        File.Delete(path);
        Assert.ThrowsAny<IOException>(() => JsonStore.Save(path, other));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(root, "*.tmp"));
    }

    [Fact]
    public void InterruptedSaveKeepsItsTempAndCannotTurnIntoANewInstall()
    {
        var path = PathOf("acts.json");
        File.WriteAllText(path + ".tmp", "unfinished");
        Assert.Throws<IOException>(() => JsonStore.LoadRequired<ActsFile>(path, out _));
        File.WriteAllText(path, "{\"Mods\":[]}");
        var loaded = JsonStore.LoadRequired<ActsFile>(path, out _);
        loaded.Folders.Add("test");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => JsonStore.Save(path, loaded));
            Assert.ThrowsAny<IOException>(() => JsonStore.LoadRequired<ActsFile>(path, out _));
        }
        Assert.Equal("{\"Mods\":[]}", File.ReadAllText(path));
        JsonStore.Save(path, loaded);
        Assert.Equal("unfinished", File.ReadAllText(path + ".tmp"));
        Assert.Single(Directory.GetFiles(root, "*.tmp"));
    }

    [Fact]
    public void ProgressAndPicksRetainUnknownFieldsByObjectIdentity()
    {
        var path = PathOf("progress.json");
        File.WriteAllText(path, """{"Future":true,"Characters":{"1":{"Level":9,"PluginConsent":{"Allowed":true,"Future":{"Amount":12}}},"2":{"Level":2,"Other":3}}}""");
        var progress = JsonStore.LoadRequired<ProgressFile>(path, out _);
        progress.ForCharacter(1, DateTime.UtcNow).Level++;
        JsonStore.Save(path, progress);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        Assert.True(doc.RootElement.GetProperty("Future").GetBoolean());
        var characters = doc.RootElement.GetProperty("Characters");
        Assert.Equal(12, characters.GetProperty("1").GetProperty("PluginConsent").GetProperty("Future").GetProperty("Amount").GetInt32());
        Assert.Equal(3, characters.GetProperty("2").GetProperty("Other").GetInt32());
        var actsPath = PathOf("acts.json");
        File.WriteAllText(actsPath, """{"Mods":[{"ModDirectory":"a","Future":1},{"ModDirectory":"b","Future":2}]}""");
        var acts = JsonStore.LoadRequired<ActsFile>(actsPath, out _);
        acts.Mods.RemoveAt(0);
        JsonStore.Save(actsPath, acts);
        using var picks = JsonDocument.Parse(File.ReadAllBytes(actsPath));
        Assert.Equal(2, picks.RootElement.GetProperty("Mods")[0].GetProperty("Future").GetInt32());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"Characters\":{\"1\":null}}")]
    [InlineData("{\"Characters\":{\"01\":{}}}")]
    [InlineData("{\"Characters\":{\"1\":{\"PluginConsent\":{\"Allowed\":false,\"Breed\":true}}}}")]
    public void AmbiguousCharactersOrConsentNeverFallBackToOlderPermissions(string json)
    {
        var path = PathOf("progress.json");
        File.WriteAllText(path, json);
        File.WriteAllText(PathOf("progress-20261201.json"), """{"Characters":{"1":{"PluginConsent":{"Allowed":true}}}}""");
        Assert.Throws<InvalidDataException>(() => SaveBackups.LoadWithRecovery<ProgressFile>(path, root, out _));
        Assert.Equal(json, File.ReadAllText(path));
    }

    [Fact]
    public void InvalidBackupsAreSkippedAndRecoveryCanBeSavedSafely()
    {
        var path = PathOf("progress.json");
        File.WriteAllText(path, "broken");
        File.WriteAllText(PathOf("progress-20261201.json"), """{"Characters":{"1":{"Level":9}}}""");
        File.WriteAllText(PathOf("progress-20261202.json"), "null");
        var recovered = SaveBackups.LoadWithRecovery<ProgressFile>(path, root, out _);
        Assert.Equal(9, recovered.Characters["1"].Level);
        JsonStore.Save(path, recovered);
        Assert.Equal("broken", File.ReadAllText(Assert.Single(Directory.GetFiles(root, "*.bak-*"))));
        Assert.Equal(9, JsonStore.LoadRequired<ProgressFile>(path, out _).Characters["1"].Level);
    }
}
