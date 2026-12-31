namespace Corruption.Core;

/// Makes a 16-bit sound file quieter by scaling its samples, for a player that has no volume of its own.
public static class WaveVolume
{
    /// A copy of the file at this volume, 0 to 1. A file that isn't a plain 16-bit one comes back as it was.
    public static byte[] Scale(byte[] file, float volume)
    {
        var copy = (byte[])file.Clone();
        if (volume >= 1f || !float.IsFinite(volume) || Data(copy) is not { } data) return copy;
        var gain = Math.Max(0f, volume);
        // Heard loudness follows the square more nearly than the plain factor.
        gain *= gain;
        for (var i = data.Start; i + 1 < data.Start + data.Length; i += 2)
        {
            var sample = (short)(copy[i] | copy[i + 1] << 8);
            var scaled = (short)Math.Clamp(MathF.Round(sample * gain), short.MinValue, short.MaxValue);
            copy[i] = (byte)scaled;
            copy[i + 1] = (byte)(scaled >> 8);
        }
        return copy;
    }

    /// Where the samples are, when the file is 16-bit PCM.
    private static (int Start, int Length)? Data(byte[] b)
    {
        if (b.Length < 12 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F' || b[8] != 'W' || b[9] != 'A' || b[10] != 'V' || b[11] != 'E') return null;
        var plain = false;
        for (var p = 12; p + 8 <= b.Length;)
        {
            var size = BitConverter.ToInt32(b, p + 4);
            if (size < 0) return null;
            var id = (char)b[p] + "" + (char)b[p + 1] + (char)b[p + 2] + (char)b[p + 3];
            if (id == "fmt " && p + 24 <= b.Length) plain = BitConverter.ToUInt16(b, p + 8) == 1 && BitConverter.ToUInt16(b, p + 22) == 16;
            if (id == "data") return plain ? (p + 8, Math.Min(size, b.Length - p - 8)) : null;
            p += 8 + size + (size & 1);
        }
        return null;
    }
}
