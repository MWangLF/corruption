using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

public sealed class ExposurePreferencesTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("corruption-preferences-").FullName;
    private string ExposurePath => Path.Combine(root, "CorruptionCompat", "exposure.json");
    private SharedStorage Open() => new(new FileInfo(Path.Combine(root, "CorruptionCompat.json")), false);
    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void OnlyTheSidecarChangesAndUnknownFieldsSurvive()
    {
        using var storage = Open();
        var first = ExposurePreferences.Load(storage);
        Assert.Equal(ExposureSource.Auto, first.ExposureSource);
        File.WriteAllText(ExposurePath, """{"ExposureSource":1,"Future":{"Number":4}}""");
        Assert.Throws<IOException>(() => first.Save());
        var second = ExposurePreferences.Load(storage);
        Assert.Equal(ExposureSource.Cummy, second.ExposureSource);
        second.ExposureSource = ExposureSource.Slappy;
        second.Save();
        Assert.Equal(ExposureSource.Slappy, ExposurePreferences.Load(storage).ExposureSource);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(ExposurePath));
        Assert.Equal(4, doc.RootElement.GetProperty("Future").GetProperty("Number").GetInt32());
        Assert.False(File.Exists(storage.SettingsPath));
        Assert.False(File.Exists(Path.Combine(root, "CorruptionCompat.json")));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"ExposureSource\":99}")]
    [InlineData("{\"ExposureSource\":1,\"ExposureSource\":0}")]
    public void CorruptFileDoesNotResetSelectionToAuto(string json)
    {
        using var storage = Open();
        Directory.CreateDirectory(Path.GetDirectoryName(ExposurePath)!);
        File.WriteAllText(ExposurePath, json);
        var error = Record.Exception(() => ExposurePreferences.Load(storage));
        Assert.True(error is InvalidDataException or IOException);
        Assert.Equal(json, File.ReadAllText(ExposurePath));
    }
}
