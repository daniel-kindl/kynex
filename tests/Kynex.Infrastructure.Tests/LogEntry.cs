using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Tests;

/// <summary>One log event that a <see cref="CollectingLogger{T}"/> kept.</summary>
/// <param name="Level">The level.</param>
/// <param name="EventId">The event identifier and name.</param>
/// <param name="Message">The formatted message.</param>
/// <param name="Fields">The structured fields, with the message template.</param>
/// <param name="Exception">The exception, or null.</param>
internal sealed record LogEntry(
    LogLevel Level,
    EventId EventId,
    string Message,
    IReadOnlyList<KeyValuePair<string, object?>> Fields,
    Exception? Exception)
{
    /// <summary>Gets the names of the fields, without the message template.</summary>
    public string[] FieldNames => [.. Fields.Select(static pair => pair.Key).Where(static key => !string.Equals(key, "{OriginalFormat}", StringComparison.Ordinal))];

    /// <summary>Gets all text in the event: the message, the field values and the exception.</summary>
    public string AllText => string.Join('\n', [Message, .. Fields.Select(static pair => pair.Value?.ToString() ?? string.Empty), Exception?.ToString() ?? string.Empty]);
}
