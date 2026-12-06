using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Keeps the update preferences in a small JSON file (R-045). A write replaces the file through a temporary file. A
/// damaged file gives the defaults, so that the worst result is a banner or a question again.
/// </summary>
public sealed class FileUpdatePreferencesStore : IUpdatePreferencesStore
{
    private const int SCHEMA = 1;
    private const int MAX_BYTES = 16 * 1024;

    private readonly string _path;

    /// <summary>Initializes a store.</summary>
    /// <param name="path">The absolute path of the file. The store makes its folder when it writes.</param>
    public FileUpdatePreferencesStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("The path must be absolute.", nameof(path));
        }

        _path = path;
    }

    /// <inheritdoc/>
    public async Task<UpdatePreferences> LoadAsync(CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            FileInfo file = new(_path);
            if (!file.Exists || file.Length > MAX_BYTES)
            {
                return UpdatePreferences.Default;
            }

            bytes = await File.ReadAllBytesAsync(_path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new UpdateStateException("The update preferences could not be read.", exception);
        }

        return Parse(bytes) ?? UpdatePreferences.Default;
    }

    /// <inheritdoc/>
    public Task SaveAsync(UpdatePreferences preferences, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            WriteFile(_path, preferences);
            return Task.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Task.FromException(new UpdateStateException("The update preferences could not be written.", exception));
        }
    }

    private static void WriteFile(string path, UpdatePreferences preferences)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Write(stream, preferences);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }

    private static void Write(Stream stream, UpdatePreferences preferences)
    {
        using Utf8JsonWriter writer = new(stream);
        writer.WriteStartObject();
        writer.WriteNumber("schema", SCHEMA);
        WriteText(writer, "dismissedVersion", preferences.DismissedVersion);
        writer.WriteBoolean("notificationsEnabled", preferences.NotificationsEnabled);
        WriteText(writer, "notifiedVersion", preferences.NotifiedVersion);
        WriteText(writer, "consentedDigest", preferences.ConsentedDigest);
        WriteText(writer, "consentedTag", preferences.ConsentedTag);
        writer.WriteEndObject();
    }

    private static void WriteText(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is not null)
        {
            writer.WriteString(name, value);
        }
    }

    private static UpdatePreferences? Parse(byte[] bytes)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement root = document.RootElement;
            return root.ValueKind != JsonValueKind.Object || root.GetProperty("schema").GetInt32() != SCHEMA
                ? null
                : new UpdatePreferences
                {
                    DismissedVersion = OptionalText(root, "dismissedVersion"),
                    NotificationsEnabled = root.TryGetProperty("notificationsEnabled", out JsonElement enabled) && enabled.GetBoolean(),
                    NotifiedVersion = OptionalText(root, "notifiedVersion"),
                    ConsentedDigest = OptionalText(root, "consentedDigest"),
                    ConsentedTag = OptionalText(root, "consentedTag"),
                };
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static string? OptionalText(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;
    }
}
