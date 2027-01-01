using Corruption.Core;
using Xunit;

namespace Corruption.Tests;

public class WaveVolumeTests
{
    private static byte[] Wave(ushort format, ushort bits, params short[] samples)
    {
        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + samples.Length * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write(format); w.Write((ushort)1); w.Write(32000); w.Write(64000); w.Write((ushort)2); w.Write(bits);
        w.Write("data"u8); w.Write(samples.Length * 2);
        foreach (var s in samples) w.Write(s);
        return stream.ToArray();
    }

    private static short At(byte[] file, int sample) => BitConverter.ToInt16(file, 44 + sample * 2);

    [Fact]
    public void HalfVolumeIsAQuarterOfTheSamplesAndTheOriginalIsLeftAlone()
    {
        var file = Wave(1, 16, 1000, -2000, 32767);
        var quiet = WaveVolume.Scale(file, 0.5f);
        Assert.Equal(250, At(quiet, 0));
        Assert.Equal(-500, At(quiet, 1));
        Assert.Equal(8192, At(quiet, 2));
        Assert.Equal(1000, At(file, 0));
        Assert.Equal(file[..44], quiet[..44]);
    }

    [Fact]
    public void FullVolumeAndFilesItCannotReadComeBackUnchanged()
    {
        var file = Wave(1, 16, 1000, -2000);
        Assert.Equal(file, WaveVolume.Scale(file, 1f));
        Assert.Equal(0, At(WaveVolume.Scale(file, 0f), 0));
        var floats = Wave(3, 32, 1000, -2000);
        Assert.Equal(floats, WaveVolume.Scale(floats, 0.5f));
        Assert.Equal(new byte[] { 1, 2, 3 }, WaveVolume.Scale([1, 2, 3], 0.5f));
    }

    [Fact]
    public void TheShippedSoundsArePlainSixteenBit()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Corruption", "sounds");
        foreach (var name in new[] { "contraction.wav", "push.wav", "birth.wav" })
        {
            var file = File.ReadAllBytes(Path.Combine(folder, name));
            Assert.Equal(1, BitConverter.ToUInt16(file, 20));
            Assert.Equal(16, BitConverter.ToUInt16(file, 34));
            // Scaling changes a file it can read.
            Assert.NotEqual(file, WaveVolume.Scale(file, 0.5f));
        }
    }
}
