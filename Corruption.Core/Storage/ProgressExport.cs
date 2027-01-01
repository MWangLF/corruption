using System.Text.Json;

namespace Corruption.Core;

/// One character's progress as a file the player keeps: written by Export, read by Import.
public sealed class ProgressExport : ISealed
{
    /// Exports from before this day's versions carry no seal, and are taken until then. After it only a sealed export
    /// imports, since an unsealed one could have any level typed into it.
    public static readonly DateTime UnsealedUntilUtc = new(2027, 4, 1, 0, 0, 0, DateTimeKind.Utc);

    public string Seal { get; set; } = "";

    /// Raised only when the wrapper itself changes so older plugins can't read it. New save fields don't need it.
    public const int CurrentFormat = 1;

    public int Format { get; set; }

    /// The plugin version that wrote it. For display only.
    public string PluginVersion { get; set; } = "";

    public DateTime ExportedUtc { get; set; }

    /// `Name@World` of the character it came from. For display only: an import goes into whoever is logged in.
    public string Character { get; set; } = "";

    public CharacterSave? Save { get; set; }

    public static ProgressExport Create(CharacterSave save, string character, string pluginVersion, DateTime now)
        => new() { Format = CurrentFormat, PluginVersion = pluginVersion, ExportedUtc = now, Character = character, Save = save };

    public string Serialize() => SaveSeal.Serialize(this);

    /// The export in <paramref name="text"/>, or null with <paramref name="error"/> saying why it can't be imported.
    public static ProgressExport? Parse(string text, DateTime now, out string? error)
    {
        var seal = SaveSeal.Check(text);
        ProgressExport? export;
        try
        {
            export = JsonStore.Deserialize<ProgressExport>(text);
        }
        catch (JsonException)
        {
            error = "该文件不是 Corruption 的进度导出文件。";
            return null;
        }

        if (export is null || export.Format <= 0 || export.Save is null)
        {
            error = "该文件不是 Corruption 的进度导出文件。";
            return null;
        }
        if (export.Format > CurrentFormat)
        {
            error = "该导出文件由更新版本的 Corruption 生成。请先更新插件再导入。";
            return null;
        }
        if (seal == SealState.Broken)
        {
            error = "该导出文件在 Corruption 写入后被修改过，无法导入。";
            return null;
        }
        if (seal == SealState.Missing && now >= UnsealedUntilUtc)
        {
            error = "该导出文件由 0.4.5.0 之前的版本生成，已无法继续导入；请使用之后版本重新导出。";
            return null;
        }
        error = null;
        return export;
    }

    /// The save as it should go in: time between export and import isn't time away, so nothing fades for it.
    public static CharacterSave PrepareForImport(CharacterSave save, DateTime now)
    {
        save.LastVerifiedUtc = now;
        save.FadedThroughUtc = now;
        return save;
    }
}
