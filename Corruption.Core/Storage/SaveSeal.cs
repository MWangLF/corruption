using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Corruption.Core;

/// A file Corruption seals when it writes it.
public interface ISealed
{
    /// Filled in on the way to disk. It has to be the first property, so it's the first "Seal" in the file.
    string Seal { get; set; }
}

public enum SealState
{
    /// No seal: written before files were sealed, or stripped.
    Missing,
    Valid,
    /// Sealed, and changed since.
    Broken,
}

/// How much a load trusts a file's seal.
public enum SealRule
{
    /// Seals aren't looked at.
    Ignore,
    /// A file from before sealing is still taken; a sealed file that was changed isn't.
    AcceptUnsealed,
    /// Only a file with a good seal is taken.
    Required,
}

/// A keyed checksum over a file's own text, kept inside the file, so a save edited by hand is noticed. The key ships in
/// the plugin, so this deters editing a file; it can't stop someone who reads the source.
public static partial class SaveSeal
{
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("Corruption/save-seal/1:8c1f0e5a-2b7d-4c39-9a64-e0d1b7f35a26");

    [GeneratedRegex("""
        "Seal"\s*:\s*"([A-Za-z0-9+/=]*)"
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SealPattern();

    /// The checksum of <paramref name="text"/> as it reads with an empty seal. Line endings don't count, so a file that
    /// only passed through a tool that rewrites them still checks out.
    private static string Sign(string blank)
        => Convert.ToBase64String(HMACSHA256.HashData(Key, Encoding.UTF8.GetBytes(blank.Replace("\r\n", "\n"))));

    private static string WithSeal(string text, Match match, string seal)
        => string.Concat(text.AsSpan(0, match.Groups[1].Index), seal, text.AsSpan(match.Groups[1].Index + match.Groups[1].Length));

    /// <paramref name="json"/> with its seal filled in. Text without a seal property is returned as it is.
    public static string Stamp(string json)
    {
        var match = SealPattern().Match(json);
        if (!match.Success) return json;
        var blank = WithSeal(json, match, "");
        return WithSeal(json, match, Sign(blank));
    }

    public static SealState Check(string text)
    {
        var match = SealPattern().Match(text);
        if (!match.Success || match.Groups[1].Length == 0) return SealState.Missing;
        byte[] given;
        try { given = Convert.FromBase64String(match.Groups[1].Value); }
        catch (FormatException) { return SealState.Broken; }
        var expected = Convert.FromBase64String(Sign(WithSeal(text, match, "")));
        return CryptographicOperations.FixedTimeEquals(given, expected) ? SealState.Valid : SealState.Broken;
    }

    public static bool Passes(SealState state, SealRule rule) => rule switch
    {
        SealRule.Ignore => true,
        SealRule.AcceptUnsealed => state != SealState.Broken,
        _ => state == SealState.Valid,
    };

    /// <paramref name="value"/> as sealed JSON.
    public static string Serialize<T>(T value) where T : ISealed
    {
        value.Seal = "";
        return Stamp(JsonStore.Serialize(value));
    }
}
