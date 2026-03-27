using System.Security.Cryptography;
using deskOTP.Models;

namespace deskOTP.Services;

public sealed class TotpGenerator
{
    private static readonly long[] PowersOf10 = [1, 10, 100, 1_000, 10_000, 100_000,
        1_000_000, 10_000_000, 100_000_000, 1_000_000_000, 10_000_000_000];

    public string GenerateCode(OtpEntry entry, byte[] secretBytes)
    {
        return GenerateCode(entry, DateTimeOffset.UtcNow, secretBytes);
    }

    public string GenerateCode(OtpEntry entry, DateTimeOffset timestamp, byte[] secretBytes)
    {
        long timeStep = timestamp.ToUnixTimeSeconds() / entry.Period;

        byte[] timeBytes = BitConverter.GetBytes(timeStep);
        if (BitConverter.IsLittleEndian)
            Array.Reverse(timeBytes);

        using HMAC hmac = CreateHmac(entry.Algorithm, secretBytes);
        byte[] hash = hmac.ComputeHash(timeBytes);

        int offset = hash[^1] & 0x0F;
        int binaryCode =
            ((hash[offset] & 0x7F) << 24) |
            ((hash[offset + 1] & 0xFF) << 16) |
            ((hash[offset + 2] & 0xFF) << 8) |
            (hash[offset + 3] & 0xFF);

        long otp = binaryCode % PowersOf10[entry.Digits];
        return otp.ToString().PadLeft(entry.Digits, '0');
    }

    private static HMAC CreateHmac(string algorithm, byte[] key)
    {
        return algorithm.ToUpperInvariant() switch
        {
            "SHA256" => new HMACSHA256(key),
            "SHA512" => new HMACSHA512(key),
            _ => new HMACSHA1(key),
        };
    }

    public static byte[] Base32Decode(string base32)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        string input = base32.TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>();
        int buffer = 0, bitsLeft = 0;

        foreach (char c in input)
        {
            int val = alphabet.IndexOf(c);
            if (val < 0) continue;
            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)(buffer >> bitsLeft));
                buffer &= (1 << bitsLeft) - 1;
            }
        }
        return [.. output];
    }
}
