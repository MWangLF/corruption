using Corruption.Core;

namespace Corruption.Tests;

public class ExposureRoutingTests
{
    private const string Report = """{"v":1,"plugin":"GrabbySlappyUI","eventId":"s1-p1-42","kind":"creampie","sourceName":"Test Player","sourceWorld":"TestWorld","part":"pussy","remainingSeconds":60,"allowBreed":true}""";

    [Fact]
    public void OnlyUnambiguousAbsenceAllowsSlappy()
    {
        foreach (var source in Enum.GetValues<ExposureSource>())
        foreach (var loaded in new[] { false, true })
        {
            Assert.Equal(ExposureSource.Off, ExposureRouting.Resolve(source, CummyPresence.Unknown, loaded));
            var cummy = ExposureRouting.Resolve(source, CummyPresence.Active, loaded);
            Assert.Equal(source is ExposureSource.Auto or ExposureSource.Cummy ? ExposureSource.Cummy : ExposureSource.Off, cummy);
            var absent = ExposureRouting.Resolve(source, CummyPresence.Absent, loaded);
            Assert.Equal(loaded && source is ExposureSource.Auto or ExposureSource.Slappy ? ExposureSource.Slappy : ExposureSource.Off, absent);
        }
    }

    [Fact]
    public void WrongThreadAndMalformedReportsNeverReachEngine()
    {
        int calls = 0;
        string ReportToEngine(ExposureEvent e) { calls++; return "accepted"; }
        Assert.Equal("wrong-thread", ExposureRouting.Receive(Report, false, ReportToEngine));
        Assert.Equal("invalid", ExposureRouting.Receive("{}", true, ReportToEngine));
        Assert.Equal(0, calls);
        Assert.Equal("accepted", ExposureRouting.Receive(Report, true, ReportToEngine));
        Assert.Equal(1, calls);
        Assert.Equal("error", ExposureRouting.Receive(Report, true, _ => throw new IOException("private")));
    }

    [Fact]
    public void ReplayIsRejectedAcrossReloadsAndIndependentForEachCharacter()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var a = new ExposureReceipts(dir.FullName, 1);
            var b = new ExposureReceipts(dir.FullName, 2);
            var id = new string('A', 64);
            var now = DateTime.UtcNow;
            Assert.True(a.Remember(id, now));
            Assert.False(a.Remember(id, now));
            Assert.True(b.Remember(id, now));
            var reload = new ExposureReceipts(dir.FullName, 1);
            Assert.False(reload.Remember(id, now.AddHours(1)));
            var id2 = new string('B', 64);
            Assert.True(reload.Remember(id2, now));
            Assert.False(a.Remember(id2, now));
            var file = dir.GetFiles("*1.bin").Single();
            using (var writer = file.Open(FileMode.Append, FileAccess.Write, FileShare.None))
            {
                Assert.Throws<IOException>(() => a.Remember(id, now));
                writer.WriteByte(1);
            }
            Assert.Throws<InvalidDataException>(() => new ExposureReceipts(dir.FullName, 1).Remember(id, now));
            Assert.Equal(129, File.ReadAllBytes(file.FullName).Length);
            var bytes = File.ReadAllBytes(file.FullName)[..128];
            bytes[0] ^= 1;
            File.WriteAllBytes(file.FullName, bytes);
            Assert.Throws<InvalidDataException>(() => new ExposureReceipts(dir.FullName, 1).Remember(id, now));
        }
        finally { dir.Delete(true); }
    }
}
