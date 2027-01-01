using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Corruption.Core;

public static class JsonStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
    };

    // Keep unknown fields on the exact object they belong to, even when picks are reordered or a
    // character is replaced by an import. Export serialization does not include these private fields.
    private static readonly ConditionalWeakTable<object, Dictionary<string, JsonElement>> Extra = new();
    private static readonly JsonSerializerOptions Disk = new(Options)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { PreserveUnknownFields } },
    };

    private static void PreserveUnknownFields(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object || !info.Type.IsClass ||
            (info.Type.Assembly != typeof(JsonStore).Assembly && !typeof(SharedSettings).IsAssignableFrom(info.Type))) return;
        var extra = info.CreateJsonPropertyInfo(typeof(Dictionary<string, JsonElement>), "__extensionData");
        extra.IsExtensionData = true;
        extra.Get = obj => Extra.TryGetValue(obj, out var fields) ? fields : null;
        extra.Set = (obj, fields) => Extra.AddOrUpdate(obj, (Dictionary<string, JsonElement>)fields!);
        info.Properties.Add(extra);
    }

    // Sessions are tied to the loaded object, never just the path. A second read must not make
    // a stale object writable. Missing, unreadable and genuinely empty files are distinct states.
    private sealed class Snapshot(string path, byte[]? bytes, bool blocked = false)
    {
        public readonly string Path = path;
        public byte[]? Bytes = bytes;
        public readonly bool Blocked = blocked;
        public bool Recovered;
    }

    private static readonly ConditionalWeakTable<object, Snapshot> Snapshots = new();
    private static readonly object WriteLock = new();

    internal static byte[]? Read(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static bool HasRemnants(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        return Directory.Exists(directory) && Directory.EnumerateFiles(directory, Path.GetFileName(path) + ".*")
            .Any(file => file.StartsWith(path + ".", StringComparison.OrdinalIgnoreCase));
    }

    public static T LoadRequired<T>(string path, out bool fresh) where T : class, new()
    {
        var value = Load<T>(path, out var error);
        if (error is not null) throw new IOException(error);
        fresh = Snapshots.GetValue(value, _ => throw new InvalidOperationException()).Bytes is null;
        return value;
    }

    public static T Load<T>(string path, out string? error) where T : class, new()
    {
        path = Path.GetFullPath(path);
        var bytes = Read(path); // A locked/inaccessible file is not a missing or corrupt one.
        error = null;
        T value;
        var migrating = false;
        try
        {
            if (bytes is null && HasRemnants(path)) throw new JsonException();
            value = bytes is null ? new T() : Decode<T>(bytes, out migrating);
        }
        catch (JsonException)
        {
            error = $"{Path.GetFileName(path)} 缺失或无法读取，已停止写入，请检查原件和备份。";
            value = new T();
        }
        Snapshots.Add(value, new Snapshot(path, bytes, error is not null));
        if (migrating && error is null) BeforeMigration(value);
        return value;
    }

    internal static T Decode<T>(byte[] bytes) where T : class => Decode<T>(bytes, out _);

    private static T Decode<T>(byte[] bytes, out bool migrating) where T : class
    {
        migrating = false;
        ReadOnlyMemory<byte> data = bytes;
        if (data.Span.StartsWith(Encoding.UTF8.Preamble)) data = data[Encoding.UTF8.Preamble.Length..];
        using var doc = JsonDocument.Parse(data);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        ValidateNames(root);
        var value = root.Deserialize<T>(Disk) ?? throw new JsonException();
        bool Has(string key) => root.EnumerateObject().Any(p => key.Equals(p.Name, StringComparison.OrdinalIgnoreCase));
        switch (value)
        {
            case SharedSettings settings:
                settings.Validate();
                break;
            case ProgressFile progress:
                if (!Has("Characters") || progress.Characters.Any(pair => pair.Value is null ||
                    !ulong.TryParse(pair.Key, out var id) || id == 0 || pair.Key != id.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                    throw new InvalidDataException("进度文件的角色数据无效，已停止写入。");
                migrating = progress.Characters.Values.Any(c => (c.Setup is not null && !c.PartnersSeeded) ||
                    c.Pregnancy.Version < PregnancyBook.StateVersion);
                var characters = root.EnumerateObject().Single(p => p.Name.Equals("Characters", StringComparison.OrdinalIgnoreCase));
                foreach (var character in characters.Value.EnumerateObject())
                foreach (var field in character.Value.EnumerateObject())
                {
                    if (!field.Name.Equals("PluginConsent", StringComparison.OrdinalIgnoreCase)) continue;
                    var keys = field.Value.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (!keys.Overlaps(["Breed", "Arousal", "Climax"])) continue;
                    if (keys.Contains("Allowed")) throw new InvalidDataException("新旧授权字段冲突，已停止写入。");
                    migrating = true;
                }
                break;
            case ActsFile acts:
                migrating = acts.Acts is not null || acts.KnownKeys is not null;
                if (!(Has("Mods") || Has("Folders") || Has("Acts") || Has("KnownKeys") || Has("KnownMods") || Has("Exclusions") || Has("AutoOn") || Has("AutoFolder")) ||
                    acts.Mods.Any(m => m is null) || acts.Folders.Contains(null!) || acts.KnownMods.Contains(null!) ||
                    acts.Acts?.Any(a => a is null) == true || acts.KnownKeys?.Contains(null!) == true ||
                    acts.Exclusions.Values.Any(keys => keys is null || keys.Contains(null!)))
                    throw new InvalidDataException("动作文件结构无效，已停止写入。");
                break;
        }
        return value;
    }

    private static void ValidateNames(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
            foreach (var item in node.EnumerateArray()) ValidateNames(item);
        if (node.ValueKind != JsonValueKind.Object) return;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in node.EnumerateObject())
        {
            if (!names.Add(field.Name)) throw new InvalidDataException("存档包含重复字段，已停止写入。");
            ValidateNames(field.Value);
        }
    }

    internal static void Recover<T>(T original, T recovered) where T : class
    {
        var state = Snapshots.GetValue(original, _ => throw new InvalidOperationException());
        if (state.Bytes is not null) Backup(state.Path, state.Bytes, "bak");
        Snapshots.Add(recovered, new Snapshot(state.Path, state.Bytes) { Recovered = true });
    }

    internal static void AttachSnapshot<T>(string path, T value, byte[]? bytes, bool recovered = false) where T : class
    {
        path = Path.GetFullPath(path);
        Snapshots.AddOrUpdate(value, new Snapshot(path, bytes) { Recovered = recovered });
    }

    public static void BeforeMigration(object value)
    {
        if (Snapshots.TryGetValue(value, out var state) && state.Bytes is not null)
            Backup(state.Path, state.Bytes, "pre-migration");
    }

    private static void Backup(string path, byte[] bytes, string kind)
    {
        var target = $"{path}.{kind}-{Convert.ToHexString(SHA256.HashData(bytes))}";
        if (Read(target) is { } existing && existing.AsSpan().SequenceEqual(bytes)) return;
        Commit(target, bytes, null);
    }

    public static void EnsureUnchanged(object value)
    {
        if (!Snapshots.TryGetValue(value, out var state) || state.Blocked)
            throw new IOException("存档状态不明确，已停止写入。");
        var current = Read(state.Path);
        if (state.Bytes is null ? current is not null : current is null || !state.Bytes.AsSpan().SequenceEqual(current))
            throw new IOException($"{Path.GetFileName(state.Path)} 已发生变化，已停止写入。请重新加载。");
    }

    public static void Save<T>(string path, T value) where T : class
        => SaveInternal(path, value, v => JsonSerializer.SerializeToUtf8Bytes(v, Disk));

    /// Saves with a seal, so a later edit by hand is noticed. See <see cref="SaveSeal"/>.
    public static void SaveSealed<T>(string path, T value) where T : class, ISealed
        => SaveInternal(path, value, v =>
        {
            v.Seal = "";
            return Encoding.UTF8.GetBytes(SaveSeal.Stamp(JsonSerializer.Serialize(v, Disk)));
        });

    private static void SaveInternal<T>(string path, T value, Func<T, byte[]> encode) where T : class
    {
        path = Path.GetFullPath(path);
        lock (WriteLock)
        {
            var state = Snapshots.GetValue(value, _ => new Snapshot(path, null, HasRemnants(path)));
            if (state.Blocked || !string.Equals(path, state.Path, StringComparison.OrdinalIgnoreCase))
                throw new IOException("存档状态不明确，已停止写入。");
            byte[] bytes;
            try
            {
                if (value is SharedSettings settings) settings.Validate();
                bytes = encode(value);
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidDataException)
            {
                throw new IOException("存档内容无效，已停止写入。", ex);
            }
            if (state.Bytes is not null && state.Bytes.AsSpan().SequenceEqual(bytes))
            {
                EnsureUnchanged(value);
                return;
            }
            Commit(path, bytes, state.Bytes, keepPrevious: !state.Recovered);
            state.Bytes = bytes;
            state.Recovered = false;
        }
    }
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T? Deserialize<T>(string text) => JsonSerializer.Deserialize<T>(text, Options);

    public static void WriteDurably(string path, string text) => Commit(path, Encoding.UTF8.GetBytes(text), Read(path));

    public static void CopyDurably(string source, string destination) => Commit(destination, File.ReadAllBytes(source), null);

    // Flush a unique sibling before checking the expected revision and atomically replacing it.
    // A missing destination is created without overwrite. Never reuse another writer's temp file.
    private static void Commit(string path, byte[] bytes, byte[]? expected, bool keepPrevious = false)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        var owned = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (expected is null)
            {
                File.Move(temp, path);
                owned = false;
                return;
            }
            using var current = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (current.Length != expected.Length || !SHA256.HashData(current).AsSpan().SequenceEqual(SHA256.HashData(expected)))
                throw new IOException($"{Path.GetFileName(path)} 已被其他程序修改，已停止写入。请重新加载。");
            File.Replace(temp, path, keepPrevious ? path + ".previous" : null);
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(temp);
        }
    }
}
