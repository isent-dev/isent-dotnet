using System;
using System.Security.Cryptography;

namespace Isent.Internal;

/// <summary>UUID version 7 (RFC 9562): a 48-bit Unix millisecond timestamp followed by random bits.</summary>
internal static class UuidV7
{
    private static readonly RandomNumberGenerator Rng = RandomNumberGenerator.Create();

    internal static string NewId() => NewId(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    internal static string NewId(long unixMilliseconds)
    {
        var bytes = new byte[16];
        lock (Rng)
        {
            Rng.GetBytes(bytes);
        }

        for (var i = 0; i < 6; i++)
        {
            bytes[i] = (byte)(unixMilliseconds >> (8 * (5 - i)));
        }

        bytes[6] = (byte)(0x70 | (bytes[6] & 0x0F));
        bytes[8] = (byte)(0x80 | (bytes[8] & 0x3F));

        var hex = Hex(bytes);
        return string.Concat(hex.Substring(0, 8), "-", hex.Substring(8, 4), "-", hex.Substring(12, 4), "-", hex.Substring(16, 4), "-", hex.Substring(20, 12));
    }

    private static string Hex(byte[] bytes)
    {
        const string Digits = "0123456789abcdef";
        var chars = new char[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            chars[2 * i] = Digits[bytes[i] >> 4];
            chars[(2 * i) + 1] = Digits[bytes[i] & 0x0F];
        }

        return new string(chars);
    }
}
