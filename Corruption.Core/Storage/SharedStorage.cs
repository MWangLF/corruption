using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Corruption.Core;

/// The handle, not the existence of the file, owns the session. This also works across plugin
/// load contexts, processes, and a Dispose on a different thread from the constructor.
public sealed class SharedStorage : IDisposable
{
    private readonly FileStream lease;
    public string SettingsPath { get; }
    public string DataDirectory { get; }

    public SharedStorage(FileInfo configFile, bool alreadyActive)
    {
        if (alreadyActive) throw new InvalidOperationException("请先停用已运行的 Corruption 版本。");
        var root = configFile.DirectoryName ?? throw new IOException("无法确定插件配置目录。");
        SettingsPath = Path.Combine(root, "Corruption.json");
        DataDirectory = Path.Combine(root, "Corruption");
        Directory.CreateDirectory(DataDirectory);
        try
        {
            lease = new FileStream(Path.Combine(DataDirectory, ".session.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new IOException("无法独占 Corruption 存档。请检查其他版本或客户端是否已启用。", ex);
        }
    }

    public void Dispose() => lease.Dispose();
}

/// Keep the original Dalamud type tag first. It is data only, never passed to a type resolver.
public abstract class SharedSettings
{
    public const string OriginalType = "Corruption.Settings, Corruption";
    private readonly int currentVersion;

    protected SharedSettings(int version) => Version = currentVersion = version;

    [JsonPropertyName("$type"), JsonPropertyOrder(-1)]
    public string TypeTag { get; set; } = OriginalType;

    [JsonRequired]
    public int Version { get; set; }

    internal void Validate()
    {
        if (Version < 0 || Version > currentVersion || TypeTag is null ||
            !Regex.IsMatch(TypeTag, @"\ACorruption\.Settings, Corruption(?:, Version=[0-9]+(?:\.[0-9]+){3}, Culture=neutral, PublicKeyToken=null)?\z"))
            throw new InvalidDataException("Corruption 设置类型或版本不兼容，已停止写入。");
    }
}
