using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using SQLitePCL;

namespace Kynex.Infrastructure.Storage;

/// <summary>The log events of the workout store. An event has no workout data, path or exception text.</summary>
internal static partial class StoreLog
{
    /// <summary>The outcome when the store has data that this build cannot read.</summary>
    public const string INVALID_STORED_DATA = "invalid stored data";

    /// <summary>Gets the outcome of a SQLite failure as the stable SQLite error text, for example "constraint failed".</summary>
    /// <param name="exception">The SQLite failure.</param>
    /// <returns>The outcome.</returns>
    public static string Outcome(SqliteException exception)
    {
        return raw.sqlite3_errstr(exception.SqliteErrorCode).utf8_to_string();
    }

    /// <summary>Reports a terminal store failure once, at the store boundary.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="operation">The store operation, for example "migrate".</param>
    /// <param name="outcome">The outcome.</param>
    [LoggerMessage(EventId = 1, EventName = "StoreOperationFailed", Level = LogLevel.Error, Message = "Workout store operation {Operation} failed: {Outcome}")]
    public static partial void OperationFailed(ILogger logger, string operation, string outcome);
}
