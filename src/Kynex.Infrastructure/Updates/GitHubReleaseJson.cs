using System;
using System.Collections.Generic;
using System.Text.Json;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>Reads the release object of the GitHub REST API: the tag, the draft and pre-release flags and the uploaded assets.</summary>
internal static class GitHubReleaseJson
{
    private const string DIGEST_PREFIX = "sha256:";
    private const int SHA256_BYTES = 32;

    /// <summary>Reads a release object of the GitHub API. Only uploaded assets count.</summary>
    /// <param name="root">The release object.</param>
    /// <returns>The release.</returns>
    /// <exception cref="InvalidOperationException">A value has another JSON type.</exception>
    /// <exception cref="KeyNotFoundException">A required property is missing.</exception>
    /// <exception cref="FormatException">A value is not valid.</exception>
    public static PublishedRelease Read(JsonElement root)
    {
        List<ReleaseAsset> assets = [];
        foreach (JsonElement asset in root.GetProperty("assets").EnumerateArray())
        {
            if (string.Equals(asset.GetProperty("state").GetString(), "uploaded", StringComparison.Ordinal))
            {
                assets.Add(ReadAsset(asset));
            }
        }

        return new PublishedRelease(
            root.GetProperty("tag_name").GetString() ?? throw new FormatException("The release has no tag."),
            root.GetProperty("draft").GetBoolean(),
            root.GetProperty("prerelease").GetBoolean(),
            assets);
    }

    private static ReleaseAsset ReadAsset(JsonElement asset)
    {
        string name = asset.GetProperty("name").GetString() ?? throw new FormatException("An asset has no name.");
        string address = asset.GetProperty("browser_download_url").GetString() ?? throw new FormatException("An asset has no address.");
        Uri url = Uri.TryCreate(address, UriKind.Absolute, out Uri? parsed) ? parsed : throw new FormatException("An asset address is not absolute.");
        return new ReleaseAsset(name, url, asset.GetProperty("size").GetInt64(), ReadDigest(asset));
    }

    private static string? ReadDigest(JsonElement asset)
    {
        if (!asset.TryGetProperty("digest", out JsonElement digest) || digest.GetString() is not { } text || !text.StartsWith(DIGEST_PREFIX, StringComparison.Ordinal))
        {
            return null;
        }

        // FromHexString refuses text that is not hex. The digest is 32 bytes, written back in lowercase.
        byte[] bytes = Convert.FromHexString(text.AsSpan(DIGEST_PREFIX.Length));
        return bytes.Length == SHA256_BYTES ? Convert.ToHexStringLower(bytes) : throw new FormatException("An asset digest is not SHA-256.");
    }
}
