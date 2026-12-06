using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Reads the release list of the GitHub REST API, and writes the fields that Kynex uses in the same shape for the cache.
/// A release or an asset with a missing or wrong field makes the whole list invalid.
/// </summary>
internal static class GitHubReleaseJson
{
    private const int MAX_DEPTH = 16;

    /// <summary>Reads a release list.</summary>
    /// <param name="json">The JSON array of releases.</param>
    /// <returns>The releases in the order of the list, or null when the list is not in the API shape.</returns>
    public static IReadOnlyList<PublishedRelease>? Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json.ToArray(), new JsonDocumentOptions { MaxDepth = MAX_DEPTH });
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            List<PublishedRelease> releases = [];
            foreach (JsonElement release in document.RootElement.EnumerateArray())
            {
                releases.Add(Release(release));
            }

            return releases;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or UriFormatException)
        {
            return null;
        }
    }

    /// <summary>Writes the fields that Kynex uses, in the API shape.</summary>
    /// <param name="releases">The releases.</param>
    /// <returns>The JSON array.</returns>
    public static byte[] Write(IReadOnlyList<PublishedRelease> releases)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartArray();
            foreach (PublishedRelease release in releases)
            {
                writer.WriteStartObject();
                writer.WriteString("url", release.ApiUri.AbsoluteUri);
                writer.WriteString("tag_name", release.Tag);
                writer.WriteBoolean("draft", release.IsDraft);
                writer.WriteBoolean("prerelease", release.IsPrerelease);
                writer.WriteStartArray("assets");
                foreach (ReleaseAsset asset in release.Assets)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", asset.Name);
                    writer.WriteNumber("size", asset.Size);
                    writer.WriteString("state", asset.IsUploaded ? "uploaded" : "open");
                    writer.WriteString("digest", asset.Digest);
                    writer.WriteString("browser_download_url", asset.DownloadUri.AbsoluteUri);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteString("body", release.Notes);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return stream.ToArray();
    }

    private static string Text(JsonElement element, string name)
    {
        JsonElement value = element.GetProperty(name);
        return value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new FormatException("The release field " + name + " is not a string.");
    }

    private static PublishedRelease Release(JsonElement release)
    {
        List<ReleaseAsset> assets = [];
        foreach (JsonElement asset in release.GetProperty("assets").EnumerateArray())
        {
            assets.Add(Asset(asset));
        }

        return new PublishedRelease(
            new Uri(Text(release, "url"), UriKind.Absolute),
            Text(release, "tag_name"),
            release.GetProperty("draft").GetBoolean(),
            release.GetProperty("prerelease").GetBoolean(),
            assets)
        {
            Notes = OptionalText(release, "body"),
        };
    }

    private static string OptionalText(JsonElement element, string name)
    {
        return !element.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null
            ? string.Empty
            : Text(element, name);
    }

    private static ReleaseAsset Asset(JsonElement asset)
    {
        string? digest = asset.TryGetProperty("digest", out JsonElement value) && value.ValueKind != JsonValueKind.Null ? value.GetString() : null;
        return new ReleaseAsset(
            Text(asset, "name"),
            asset.GetProperty("size").GetInt64(),
            string.Equals(Text(asset, "state"), "uploaded", StringComparison.Ordinal),
            digest,
            new Uri(Text(asset, "browser_download_url"), UriKind.Absolute));
    }
}
