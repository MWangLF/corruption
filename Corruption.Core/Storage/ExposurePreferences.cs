using System.Text.Json.Serialization;

namespace Corruption.Core;

/// Compatibility-only settings are never added to the ordinary Dalamud configuration.
public sealed class ExposurePreferences
{
    [JsonRequired]
    public ExposureSource ExposureSource { get; set; } = ExposureSource.Auto;

    private string path = null!;

    public static ExposurePreferences Load(SharedStorage storage)
    {
        var directory = Path.Combine(Path.GetDirectoryName(storage.SettingsPath)!, "CorruptionCompat");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "exposure.json");
        var preferences = JsonStore.LoadRequired<ExposurePreferences>(path, out _);
        if (!Enum.IsDefined(preferences.ExposureSource)) throw new InvalidDataException("痕迹来源设置无效。");
        preferences.path = path;
        return preferences;
    }

    public void Save()
    {
        if (!Enum.IsDefined(ExposureSource)) throw new IOException("痕迹来源设置无效。");
        JsonStore.Save(path, this);
    }
}
