using System.Globalization;
using System.Text.Json;

namespace Corruption.Core;

/// Copies of a save kept beside it: one a day, and one before each import, so a damaged or overwritten save can be
/// recovered.
public static class SaveBackups
{
    public const int DailyKept = 7;
    public const int SafetyKept = 5;
    private const string SafetyPrefix = "pre-import-";

    private static string Stem(string path) => Path.GetFileNameWithoutExtension(path);

    private static string DailyName(string path, DateTime day) => $"{Stem(path)}-{day:yyyyMMdd}.json";

    /// The daily backups, newest first. Their names sort by date.
    private static IEnumerable<string> Daily(string path, string backupDir)
        => Newest(backupDir, $"{Stem(path)}-*.json").Where(f =>
        {
            var date = Path.GetFileNameWithoutExtension(f)[(Stem(path).Length + 1)..];
            return date.Length == 8 && date.All(char.IsAsciiDigit);
        });

    private static IEnumerable<string> Safety(string backupDir) => Newest(backupDir, $"{SafetyPrefix}*.json");

    private static IEnumerable<string> Newest(string backupDir, string pattern)
        => Directory.Exists(backupDir)
            ? Directory.GetFiles(backupDir, pattern).OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            : [];

    /// Copies <paramref name="path"/> to today's backup when there isn't one yet, and removes daily backups past the
    /// newest <see cref="DailyKept"/>. Returns an error rather than throwing, since a failed backup mustn't fail a save.
    public static string? TryDaily(string path, string backupDir, DateTime now)
    {
        try
        {
            var target = Path.Combine(backupDir, DailyName(path, now.Date));
            if (File.Exists(target)) return null;
            Directory.CreateDirectory(backupDir);
            JsonStore.CopyDurably(path, target);
            foreach (var old in Daily(path, backupDir).Skip(DailyKept)) File.Delete(old);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"无法备份 {Path.GetFileName(path)}: {ex.Message}";
        }
    }

    /// Copies <paramref name="path"/> aside before an import replaces part of it, keeping the newest
    /// <see cref="SafetyKept"/> such copies. Daily rotation never removes them. Throws when the copy can't be made, so
    /// the import doesn't go ahead without it.
    public static void Safety(string path, string backupDir, DateTime now)
    {
        if (!File.Exists(path)) return;
        Directory.CreateDirectory(backupDir);
        var target = Path.Combine(backupDir, $"{SafetyPrefix}{now:yyyyMMddHHmmss}.json");
        if (File.Exists(target)) target = Path.Combine(backupDir, $"{SafetyPrefix}{now:yyyyMMddHHmmss}-{Guid.NewGuid():N}.json");
        JsonStore.CopyDurably(path, target);
        foreach (var old in Safety(backupDir).Skip(SafetyKept)) File.Delete(old);
    }

    /// Loads <paramref name="path"/>. When it's unreadable, or missing while backups exist, loads the newest backup that
    /// reads instead. <paramref name="message"/> tells the user what happened; it's null for a normal load or a fresh
    /// install.
    public static T LoadWithRecovery<T>(string path, string backupDir, out string? message) where T : class, new()
        => LoadWithRecovery<T>(path, backupDir, SealRule.Ignore, out message);

    /// The same, for a sealed file. A file that fails <paramref name="rule"/> was changed outside the plugin: it's set
    /// aside and the newest backup with a good seal is loaded instead. Backups from before sealing are only used when
    /// no sealed one is left, and a backup whose seal is broken never is.
    public static T LoadWithRecovery<T>(string path, string backupDir, SealRule rule, out string? message) where T : class, new()
    {
        var missing = !File.Exists(path);
        var changed = !missing && rule != SealRule.Ignore && !SaveSeal.Passes(SealOf(path), rule);
        T value;
        string? error;
        if (changed)
        {
            value = new T();
            error = SetAside(path);
        }
        else
            value = JsonStore.Load<T>(path, out error);
        message = null;
        if (!missing && error is null) return value;

        var candidates = Daily(path, backupDir).Concat(Safety(backupDir))
            .Concat(File.Exists(path + ".previous") ? [path + ".previous"] : Array.Empty<string>())
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ThenByDescending(Path.GetFileName, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0 && error is null) return value;

        // Sealed backups first, each group newest first.
        var rules = changed || rule == SealRule.Required ? new[] { SealRule.Required, SealRule.AcceptUnsealed } : [rule];
        foreach (var backupRule in rules)
        {
            foreach (var backup in candidates)
            {
                if (!TryRead<T>(backup, backupRule, out var recovered)) continue;
                if (changed) JsonStore.AttachSnapshot(path, recovered, null, recovered: true);
                else JsonStore.Recover(value, recovered);
                var what = missing ? $"{Path.GetFileName(path)} 已缺失"
                    : changed ? $"{Path.GetFileName(path)} 在 Corruption 外部被修改"
                    : $"{Path.GetFileName(path)} 无法读取";
                message = $"{what}，已从{Describe(backup)}恢复你的进度。";
                return recovered;
            }
        }

        if (changed)
        {
            JsonStore.AttachSnapshot(path, value, null, recovered: true);
            message = $"{error} 也没有可用的备份，进度将从头开始。";
            return value;
        }
        throw new IOException($"{Path.GetFileName(path)} 缺失或损坏，且没有可用备份，已停止写入。");
    }

    private static SealState SealOf(string path)
    {
        try { return SaveSeal.Check(File.ReadAllText(path)); }
        // Left to the normal load, which reports a file it can't read.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return SealState.Valid; }
    }

    /// Moves a changed save out of the way, and says where it went.
    private static string SetAside(string path)
    {
        var aside = $"{path}.changed-{DateTime.UtcNow:yyyyMMddHHmmss}";
        try
        {
            File.Move(path, aside, overwrite: true);
            return $"{Path.GetFileName(path)} 在 Corruption 外部被修改，已移至 {Path.GetFileName(aside)}。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"{Path.GetFileName(path)} 在 Corruption 外部被修改且无法移走：{ex.Message}";
        }
    }

    private static bool TryRead<T>(string path, SealRule rule, out T value) where T : class, new()
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            if (!SaveSeal.Passes(SaveSeal.Check(text), rule))
            {
                value = new T();
                return false;
            }
            value = JsonStore.Decode<T>(bytes);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            value = new T();
            return false;
        }
    }

    /// "the backup of 8 December 2026", or "the copy saved before an import on 8 December 2026".
    private static string Describe(string backup)
    {
        var name = Path.GetFileNameWithoutExtension(backup);
        if (name.StartsWith(SafetyPrefix, StringComparison.Ordinal)
            && DateTime.TryParseExact(name[SafetyPrefix.Length..], "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
            return $"导入前保存的副本（{at:yyyy-MM-dd}）";
        return DateTime.TryParseExact(name[^8..], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? $"备份（{day:yyyy-MM-dd}）"
            : Path.GetFileName(backup);
    }
}
