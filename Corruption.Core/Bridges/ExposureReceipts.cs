using System.Security.Cryptography;

namespace Corruption.Core;

/// Durable event identities only. A partial record stops processing rather than replaying rewards.
public sealed class ExposureReceipts(string directory, ulong character)
{
    private const int DigestSize = 32;
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);
    private long readThrough;

    public bool Remember(string fingerprint, DateTime now)
    {
        if (character == 0 || fingerprint.Length != DigestSize * 2) throw new InvalidDataException();
        var digest = Convert.FromHexString(fingerprint);
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"events-{character:X16}.bin");
        using var stream = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (stream.Length < readThrough || stream.Length % (DigestSize * 2) != 0) throw new InvalidDataException();
        stream.Position = readThrough;
        Span<byte> record = stackalloc byte[DigestSize * 2];
        while (stream.Position < stream.Length)
        {
            stream.ReadExactly(record);
            if (!record[DigestSize..].SequenceEqual(SHA256.HashData(record[..DigestSize]))) throw new InvalidDataException();
            seen.Add(Convert.ToHexString(record[..DigestSize]));
        }
        readThrough = stream.Position;
        var key = Convert.ToHexString(digest);
        if (seen.Contains(key)) return false;
        digest.CopyTo(record);
        SHA256.HashData(digest, record[DigestSize..]);
        stream.Write(record);
        stream.Flush(flushToDisk: true);
        readThrough = stream.Position;
        return seen.Add(key);
    }
}
