using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Corruption.Core;

/// A validated v1 ReportExposure payload. Sender identity and consent still require runtime checks.
public sealed record ExposureEvent(string Plugin, string EventId, string Kind, string SourceName, string SourceWorld,
    string Part, int RemainingSeconds, bool AllowBreed)
{
    private const int MaxBytes = 2048;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 1,
    };

    private sealed record Payload(int V, string Plugin, string EventId, string Kind, string SourceName = "",
        string SourceWorld = "", string Part = "", int RemainingSeconds = 0, bool AllowBreed = false);

    public static bool TryParse(string? json, [NotNullWhen(true)] out ExposureEvent? result)
    {
        result = null;
        if (json is null or { Length: 0 or > MaxBytes }) return false;

        Payload? data;
        try
        {
            if (StrictUtf8.GetByteCount(json) > MaxBytes) return false;
            data = JsonSerializer.Deserialize<Payload>(json, Options);
        }
        catch (EncoderFallbackException) { return false; }
        catch (JsonException) { return false; }

        if (data is not { V: 1 }) return false;
        var candidate = new ExposureEvent(data.Plugin, data.EventId, data.Kind, data.SourceName, data.SourceWorld,
            data.Part, data.RemainingSeconds, data.AllowBreed);
        if (!candidate.IsValid()) return false;
        result = candidate;
        return true;
    }

    public bool IsValid()
    {
        if (EventId is null || SourceName is null || SourceWorld is null || Part is null) return false;
        if (this is not { Plugin: "GrabbySlappyUI" } || EventId.Length is 0 or > 96
            || !EventId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':')) return false;

        if (SourceName == "" && SourceWorld == "")
        {
            if (Kind is "layer" or "creampie") return false;
        }
        else if (!ValidSourceField(SourceName) || !ValidSourceField(SourceWorld)) return false;

        if (AllowBreed && (Kind != "creampie" || Part != CreampieAim.Pussy)) return false;
        if (Kind != "creampie" && RemainingSeconds != 0) return false;
        return Kind switch
        {
            "layer" => Part == "" || CummyParts.All.Contains(Part),
            "creampie" => Part is CreampieAim.Pussy or CreampieAim.Ass && RemainingSeconds is >= 1 and <= 60,
            "drip-end" => Part is CreampieAim.Pussy or CreampieAim.Ass,
            "clean" or "reset" => Part == "",
            _ => false,
        };
    }

    // Keep the two components of PeerRecord.Key unambiguous, including for localized names.
    private static bool ValidSourceField(string value)
        => value.Length is > 0 and <= 64 && value == value.Trim()
            && !value.EnumerateRunes().Any(r => r.Value is '@' or '|' or '/' or '\\' or ':'
                || Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format
                    or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
}
