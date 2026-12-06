using System;
using System.Security.Cryptography;
using Kynex.Tests.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>Synthetic APK bytes for download tests. They are not an APK. Only the size and the hash matter.</summary>
internal static class SyntheticApk
{
    public static byte[] Bytes(int size, byte seed = 1)
    {
        byte[] bytes = new byte[size];
        for (int index = 0; index < size; index++)
        {
            bytes[index] = (byte)((index * 31) + seed);
        }

        return bytes;
    }

    public static string Sha256(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    public static ManifestFields Fields(byte[] bytes, string version = "1.2.0", int versionCode = 12, long sequence = 3)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return new ManifestFields(version, versionCode, sequence) { ApkSha256 = Sha256(bytes), ApkSize = bytes.Length };
    }
}
