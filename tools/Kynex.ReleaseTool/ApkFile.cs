using System;
using System.IO;
using System.Security.Cryptography;

namespace Kynex.ReleaseTool;

/// <summary>The identity of an APK file.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Size">The size, in bytes.</param>
/// <param name="Sha256">The SHA-256, in lowercase hex.</param>
internal sealed record ApkFile(string Name, long Size, string Sha256)
{
    /// <summary>Reads the identity of an APK file.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The identity.</returns>
    public static ApkFile Read(string path)
    {
        using FileStream stream = File.OpenRead(path);
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(stream));
        return new ApkFile(Path.GetFileName(path), stream.Length, sha256);
    }
}
