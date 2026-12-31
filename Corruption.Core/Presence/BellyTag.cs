using System.Globalization;

namespace Corruption.Core;

/// How big a belly this character's own Corruption is drawing on them, as a percentage of full term, so other clients
/// can draw the same one. Only published while there is one: none means no belly. Its own tag, because the body tag's
/// shape is fixed for older clients.
public readonly record struct BellyTag(int Percent)
{
    public const string Key = "CorruptionBelly";
    private const string Version = "G1";

    /// The most any client draws, whatever the tag says.
    public const int MaxPercent = 300;

    /// The belly as BellyPose takes it: 1 is full term.
    public float Amount => Math.Clamp(Percent, 0, MaxPercent) / 100f;

    /// The tag for a belly of this size, or null for none.
    public static BellyTag? Of(float amount)
        => float.IsFinite(amount) && amount > 0.005f ? new BellyTag(Math.Clamp((int)MathF.Round(amount * 100), 1, MaxPercent)) : null;

    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}|{Percent}");

    /// Null for anything that isn't well formed for this version.
    public static BellyTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var size]) return null;
        if (!int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var percent) || percent is < 1 or > MaxPercent) return null;
        return new BellyTag(percent);
    }
}
