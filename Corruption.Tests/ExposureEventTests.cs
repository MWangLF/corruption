using System.Text;
using Corruption.Core;

namespace Corruption.Tests;

public class ExposureEventTests
{
    private const string Sample = """
        {"v":1,"plugin":"GrabbySlappyUI","eventId":"s1-p1-42","kind":"creampie","sourceName":"Test Player","sourceWorld":"TestWorld","part":"pussy","remainingSeconds":60,"allowBreed":true}
        """;
    private const string Source = ",\"sourceName\":\"Test Player\",\"sourceWorld\":\"TestWorld\"";

    private static string Message(string kind, string extra = "")
        => $$"""{"v":1,"plugin":"GrabbySlappyUI","eventId":"s1-p1-42","kind":"{{kind}}"{{extra}}}""";

    private static ExposureEvent Parse(string json)
    {
        Assert.True(ExposureEvent.TryParse(json, out var result));
        return result;
    }

    private static void Reject(string? json)
    {
        Assert.False(ExposureEvent.TryParse(json, out var result));
        Assert.Null(result);
    }

    [Fact]
    public void ContractSampleIsStableAcrossDeliveries()
    {
        var expected = new ExposureEvent("GrabbySlappyUI", "s1-p1-42", "creampie", "Test Player", "TestWorld", "pussy", 60, true);
        Assert.Equal(expected, Parse(Sample));
        Assert.Equal(expected, Parse(Sample));
    }

    [Theory]
    [InlineData("clean", "")]
    [InlineData("reset", "")]
    [InlineData("drip-end", "ass")]
    [InlineData("drip-end", "pussy")]
    public void MaintenanceAllowsOmittedDefaults(string kind, string part)
    {
        var expected = new ExposureEvent("GrabbySlappyUI", "s1-p1-42", kind, "", "", part, 0, false);
        Assert.Equal(expected, Parse(Message(kind, part == "" ? "" : $",\"part\":\"{part}\"")));
        Assert.Equal(expected, Parse(Message(kind, $",\"part\":\"{part}\",\"sourceName\":\"\",\"sourceWorld\":\"\",\"remainingSeconds\":0,\"allowBreed\":false")));
        Assert.Equal("Test Player", Parse(Message(kind, Source + $",\"part\":\"{part}\"")).SourceName);
    }

    [Fact]
    public void LayerAcceptsOnlyKnownExternalPartsOrUnknownLocation()
    {
        var unknown = Parse(Message("layer", Source));
        Assert.Equal("", unknown.Part);
        Assert.Equal(0, unknown.RemainingSeconds);
        Assert.False(unknown.AllowBreed);
        Assert.Equal(unknown, Parse(Message("layer", Source + ",\"part\":\"\"")));
        foreach (var part in CummyParts.All)
            Assert.Equal(unknown with { Part = part }, Parse(Message("layer", Source + $",\"part\":\"{part}\"")));
        foreach (var part in new[] { CummyParts.FullBody, "face", "pussy", "ass", "MO", " " })
            Reject(Message("layer", Source + $",\"part\":\"{part}\""));
    }

    [Theory]
    [InlineData("pussy", 1)]
    [InlineData("ass", 60)]
    public void BreedingDefaultsToFalse(string part, int seconds)
    {
        var parsed = Parse(Message("creampie", Source + $",\"part\":\"{part}\",\"remainingSeconds\":{seconds}"));
        Assert.Equal(part, parsed.Part);
        Assert.Equal(seconds, parsed.RemainingSeconds);
        Assert.False(parsed.AllowBreed);
    }

    [Theory]
    [InlineData("creampie", "ass", 60, true)]
    [InlineData("creampie", "pussy", 61, false)]
    [InlineData("creampie", "pussy", 0, false)]
    [InlineData("creampie", "ass", -1, false)]
    [InlineData("creampie", "gr", 30, false)]
    [InlineData("creampie", "", 30, false)]
    [InlineData("layer", "mo", 1, false)]
    [InlineData("layer", "gr", 0, true)]
    [InlineData("drip-end", "pussy", 0, true)]
    [InlineData("drip-end", "ass", 1, false)]
    [InlineData("drip-end", "bt", 0, false)]
    [InlineData("drip-end", "", 0, false)]
    [InlineData("clean", "ch", 0, false)]
    [InlineData("clean", "", 0, true)]
    [InlineData("reset", "pussy", 0, false)]
    [InlineData("reset", "", -1, false)]
    [InlineData("Layer", "", 0, false)]
    [InlineData("other", "", 0, false)]
    public void RejectsInconsistentEventFields(string kind, string part, int seconds, bool allow)
        => Reject(Message(kind, Source + $",\"part\":\"{part}\",\"remainingSeconds\":{seconds},\"allowBreed\":{(allow ? "true" : "false")}"));

    [Fact]
    public void RequiredFieldsCannotBeOmitted()
    {
        foreach (var field in new[] { "\"v\":1,", "\"plugin\":\"GrabbySlappyUI\",", "\"eventId\":\"s1-p1-42\",", "\"kind\":\"creampie\",",
            "\"sourceName\":\"Test Player\",", "\"sourceWorld\":\"TestWorld\",", "\"part\":\"pussy\",", "\"remainingSeconds\":60," })
            Reject(Sample.Replace(field, ""));
        Reject(Message("layer"));
        Reject(Message("layer", ",\"sourceName\":\"Test Player\""));
        Reject(Message("drip-end"));
        Reject(Message("clean", ",\"sourceWorld\":\"TestWorld\""));
    }

    [Theory]
    [InlineData("\"v\":1", "\"v\":2")]
    [InlineData("\"v\":1", "\"V\":1")]
    [InlineData("\"v\":1", "\"v\":\"1\"")]
    [InlineData("\"v\":1", "\"v\":1.0")]
    [InlineData("GrabbySlappyUI", "GrabbySlappy")]
    [InlineData("GrabbySlappyUI", "grabbyslappyui")]
    [InlineData("\"GrabbySlappyUI\"", "null")]
    [InlineData("\"s1-p1-42\"", "42")]
    [InlineData("\"s1-p1-42\"", "null")]
    [InlineData("\"creampie\"", "{}")]
    [InlineData("\"Test Player\"", "false")]
    [InlineData("\"TestWorld\"", "[]")]
    [InlineData("\"pussy\"", "null")]
    [InlineData("60", "\"60\"")]
    [InlineData("60", "1e1")]
    [InlineData("60", "2147483648")]
    [InlineData("true", "1")]
    [InlineData("true", "\"true\"")]
    public void RejectsWrongVersionSenderOrType(string original, string replacement) => Reject(Sample.Replace(original, replacement));

    [Theory]
    [InlineData(",\"v\":1")]
    [InlineData(",\"eventId\":\"other\"")]
    [InlineData(",\"part\":\"\",\"p\\u0061rt\":\"\"")]
    [InlineData(",\"allowBreed\":true,\"allowBreed\":false")]
    [InlineData(",\"AllowBreed\":false")]
    [InlineData(",\"xp\":1")]
    [InlineData(",\"$type\":\"Example\"")]
    [InlineData(",\"sourceName\":null")]
    [InlineData(",\"sourceWorld\":null")]
    [InlineData(",\"part\":null")]
    [InlineData(",\"remainingSeconds\":null")]
    [InlineData(",\"allowBreed\":null")]
    [InlineData(",\"\\uD800\":0")]
    [InlineData(",")]
    [InlineData("/*comment*/")]
    public void RejectsDuplicateUnknownOrMalformedFields(string extra) => Reject(Message("reset", extra));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData(Sample + "{}")]
    public void RejectsInvalidRoot(string? json) => Reject(json);

    [Fact]
    public void EventIdIsBoundedSafeAscii()
    {
        var id = "A0_.:-" + new string('z', 90);
        Assert.Equal(id, Parse(Sample.Replace("s1-p1-42", id)).EventId);
        foreach (var invalid in new[] { "", id + "z", "a b", "a/b", "a\\\\b", "编号", "a\\n", "a\\u007f" })
            Reject(Sample.Replace("s1-p1-42", invalid));
    }

    [Fact]
    public void ChecksBothSourceComponentsBeforeBuildingAnIdentity()
    {
        var max = new string('a', 64);
        Assert.Equal(max, Parse(Sample.Replace("Test Player", max)).SourceName);
        foreach (var invalid in new[] { "", " ", " Name", "Name ", "a@b", "a|b", "a/b", "a\\\\b", max + "a",
            "a\\u0000", "a\\n", "a\\u0085", "a\\u2028", "a\\u2029", "\\u200b", "a\\u202e" })
        {
            Reject(Sample.Replace("Test Player", invalid));
            Reject(Sample.Replace("TestWorld", invalid));
        }
    }

    [Fact]
    public void RejectsUnpairedSurrogatesBeforeAndAfterJsonUnescaping()
    {
        foreach (var invalid in new[] { "\uD800", "\uDC00", "\\uD800", "\\uDC00", "\\uD800x" })
            Reject(Sample.Replace("Test Player", invalid));
        Assert.Equal("\U00020000", Parse(Sample.Replace("Test Player", "\\uD840\\uDC00")).SourceName);
    }

    [Fact]
    public void CountsUtf8BytesIncludingWhitespace()
    {
        var json = Sample.Replace("Test Player", "测试角色").Replace("TestWorld", "测试世界");
        var atLimit = json + new string(' ', 2048 - Encoding.UTF8.GetByteCount(json));
        Assert.Equal("测试角色", Parse(atLimit).SourceName);
        Reject(atLimit + " ");
        Reject(Sample.PadRight(2049));
    }
}
