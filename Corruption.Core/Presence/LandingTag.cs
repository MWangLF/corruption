using System.Globalization;

namespace Corruption.Core;

/// The seventh tag: where this character's climax lands on one partner, named only by a hash. Count is the climax count
/// the presence tag carries, so the partner can match the choice to the climax they credited.
public readonly record struct LandingTag(string TargetHash, int Count, string Spot)
{
    public const string Key = "CorruptionLanding";
    private const string Version = "L1";

    /// The picker is open: a place is coming.
    public const string Choosing = "?";

    /// No place: it lands where the bones say.
    public const string ByItself = "-";

    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}|{TargetHash}|{Count}|{Spot}");

    /// Null for anything that isn't well formed for this version, or names a place this version doesn't know.
    public static LandingTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var hash, var number, var spot]) return null;
        if (!BondHashes.IsHash(hash) || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var count)) return null;
        if (spot is not (Choosing or ByItself) && !LandingSpots.IsSpot(spot)) return null;
        return new LandingTag(hash, count, spot);
    }
}
