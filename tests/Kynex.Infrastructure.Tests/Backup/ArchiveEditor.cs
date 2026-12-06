using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>
/// Changes the entries of a backup file for a validation test. By default, <see cref="Build"/> writes the manifest with
/// the true size and checksum of each changed entry, so the test reaches the check that it names.
/// </summary>
internal sealed class ArchiveEditor
{
    public ArchiveEditor(byte[] file)
    {
        using ZipArchive archive = new(new MemoryStream(file), ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            using Stream stream = entry.Open();
            using MemoryStream bytes = new();
            stream.CopyTo(bytes);
            Entries[entry.FullName] = bytes.ToArray();
        }

        Manifest = JsonNode.Parse(Entries["manifest.json"])!.AsObject();
        Library = JsonNode.Parse(Entries["library.json"])!.AsObject();
        Workouts = [.. Encoding.UTF8.GetString(Entries["workouts.ndjson"]).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static line => JsonNode.Parse(line)!.AsObject())];
    }

    public Dictionary<string, byte[]> Entries { get; } = [with(StringComparer.Ordinal)];

    public JsonObject Manifest { get; }

    public JsonObject Library { get; }

    public List<JsonObject> Workouts { get; }

    public byte[] Build(bool fixManifest = true)
    {
        Entries["library.json"] = Encoding.UTF8.GetBytes(Library.ToJsonString());
        Entries["workouts.ndjson"] = Encoding.UTF8.GetBytes(string.Concat(Workouts.Select(static workout => workout.ToJsonString() + "\n")));
        if (fixManifest)
        {
            foreach (JsonNode? entry in Manifest["entries"]!.AsArray())
            {
                byte[] bytes = Entries[entry!["name"]!.GetValue<string>()];
                entry["size"] = bytes.LongLength;
                entry["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes));
            }
        }

        Entries["manifest.json"] = Encoding.UTF8.GetBytes(Manifest.ToJsonString());
        return Zip(Entries);
    }

    public static byte[] Zip(IReadOnlyDictionary<string, byte[]> entries)
    {
        using MemoryStream file = new();
        using (ZipArchive archive = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, byte[] bytes) in entries)
            {
                using Stream stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
                stream.Write(bytes);
            }
        }

        return file.ToArray();
    }
}
