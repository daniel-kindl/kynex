using System;
using Android.Util;
using Microsoft.Extensions.Logging;

namespace Kynex.Android.Platform;

/// <summary>
/// Writes the log events of a Kynex component to the Android log with the tag Kynex. The events name the operation and
/// its outcome. They hold no workout values and no health data.
/// </summary>
/// <typeparam name="T">The component that logs.</typeparam>
internal sealed class AndroidLogger<T> : ILogger<T>
{
    private const string TAG = "Kynex";

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel >= LogLevel.Information;
    }

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        if (!IsEnabled(logLevel))
        {
            return;
        }

        // The exception type names the failure. Its message can hold stored values, so the log leaves it out.
        string message = exception is null
            ? $"{eventId.Name} {formatter(state, exception)}"
            : $"{eventId.Name} {formatter(state, exception)} exception={exception.GetType().FullName}";
        LogPriority priority = logLevel switch
        {
            LogLevel.Critical or LogLevel.Error => LogPriority.Error,
            LogLevel.Warning => LogPriority.Warn,
            LogLevel.Information or LogLevel.Debug or LogLevel.Trace or LogLevel.None => LogPriority.Info,
            _ => LogPriority.Info,
        };
        _ = global::Android.Util.Log.WriteLine(priority, TAG, message);
    }
}
