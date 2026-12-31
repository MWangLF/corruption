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
            return $"Couldn't back up {Path.GetFileName(path)}: {ex.Message}";
        }
    }

    /// Copies <paramref name="path"/> aside before an import replaces part of it, keeping the newest
    /// <see cref="SafetyKept"/> such copies. Daily rotation never removes them. Throws when the copy can't be made, so
    /// the import doesn't go ahead without it.
    public static void Safety(string path, string backupDir, DateTime now)
    {
        if (!File.Exists(path)) return;
        Directory.CreateDirectory(backupDir);
        JsonStore.CopyDurably(path, Path.Combine(backupDir, $"{SafetyPrefix}{now:yyyyMMddHHmmss}.json"));
        foreach (var old in Safety(backupDir).Skip(SafetyKept)) File.Delete(old);
    }

    /// Loads <paramref name="path"/>. When it's unreadable, or missing while backups exist, loads the newest backup that
    /// reads instead. <paramref name="message"/> tells the user what happened; it's null for a normal load or a fresh
    /// install.
    public static T LoadWithRecovery<T>(string path, string backupDir, out string? message) where T : new()
        => LoadWithRecovery<T>(path, backupDir, SealRule.Ignore, out message);

    /// The same, for a sealed file. A file that fails <paramref name="rule"/> was changed outside the plugin: it's set
    /// aside and the newest backup with a good seal is loaded instead. Backups from before sealing are only used when
    /// no sealed one is left, and a backup whose seal is broken never is.
    public static T LoadWithRecovery<T>(string path, string backupDir, SealRule rule, out string? message) where T : new()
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
        message = error;
        if (!missing && error is null) return value;

        var candidates = Daily(path, backupDir).Concat(Safety(backupDir)).ToList();
        if (candidates.Count == 0) return value;

        // Sealed backups first, each group newest first.
        var rules = changed || rule == SealRule.Required ? new[] { SealRule.Required, SealRule.AcceptUnsealed } : [rule];
        foreach (var backupRule in rules)
        {
            foreach (var backup in candidates)
            {
                if (!TryRead<T>(backup, backupRule, out var recovered)) continue;
                var what = missing ? $"{Path.GetFileName(path)} was missing"
                    : changed ? $"{Path.GetFileName(path)} was changed outside Corruption"
                    : $"{Path.GetFileName(path)} couldn't be read";
                message = $"{what}, so your progress was restored from {Describe(backup)}.";
                return recovered;
            }
        }

        message = missing
            ? $"{Path.GetFileName(path)} was missing and no backup could be read, so progress starts fresh."
            : $"{error} No backup could be read either, so progress starts fresh.";
        return value;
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
            return $"{Path.GetFileName(path)} was changed outside Corruption, so it was set aside as {Path.GetFileName(aside)}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"{Path.GetFileName(path)} was changed outside Corruption and couldn't be set aside: {ex.Message}";
        }
    }

    private static bool TryRead<T>(string path, SealRule rule, out T value) where T : new()
    {
        try
        {
            var text = File.ReadAllText(path);
            if (!SaveSeal.Passes(SaveSeal.Check(text), rule))
            {
                value = new T();
                return false;
            }
            value = JsonStore.Deserialize<T>(text) ?? new T();
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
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
            return $"the copy saved before an import on {at:d MMMM yyyy}";
        return DateTime.TryParseExact(name[^8..], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? $"the backup of {day:d MMMM yyyy}"
            : Path.GetFileName(backup);
    }
}
