using System.Globalization;

namespace Corruption.Core;

/// Everyone this character's bonds and bond requests name, as hashes. The extra tag still carries one of them for clients
/// from before several bonds, which only read that one.
public readonly record struct BondsTag(IReadOnlyList<string> Hashes)
{
    public const string Key = "CorruptionBonds";
    private const string Version = "B1";
    private const string Nobody = "-";

    public string Format()
        => string.Create(CultureInfo.InvariantCulture, $"{Version}|{(Hashes.Count == 0 ? Nobody : string.Join(',', Hashes))}");

    /// Null for anything that isn't well formed for this version, or names more players than a character can bond with.
    public static BondsTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var list]) return null;
        if (list == Nobody) return new BondsTag([]);
        var hashes = list.Split(',');
        if (hashes.Length > BondBook.MaxBonds || !hashes.All(BondHashes.IsHash)) return null;
        return new BondsTag(hashes);
    }

    public bool Equals(BondsTag other) => Hashes.SequenceEqual(other.Hashes);

    public override int GetHashCode() => string.Join(',', Hashes).GetHashCode();
}
