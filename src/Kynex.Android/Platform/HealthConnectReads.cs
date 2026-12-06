using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Health.Connect;
using Android.Health.Connect.ChangeLog;
using Android.Health.Connect.DataTypes;
using Java.Time;
using Kynex.Core.HealthSync;
using Class = Java.Lang.Class;

namespace Kynex.Android.Platform;

/// <summary>
/// The reads of the import: the change token, the change log and the exercise sessions of a time window. The reads see
/// the records of each app. They never change a record.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class HealthConnectReads(Context context)
{
    private const int PAGE_SIZE = 100;

    private readonly HealthSessionReader _reader = new(context);

    /// <summary>Gets a change token for exercise sessions.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The token, or the failure.</returns>
    public async Task<HealthChangeToken> GetChangeTokenAsync(CancellationToken cancellationToken)
    {
        if (HealthConnectCall.Manager(context) is not { } manager)
        {
            return new HealthChangeToken(HealthFailure.Unavailable, Token: null);
        }

        using Class sessionType = Class.FromType(typeof(ExerciseSessionRecord));
        using ChangeLogTokenRequest.Builder builder = new();
        using ChangeLogTokenRequest request = builder.AddRecordType(sessionType).Build();
        HealthCallResult<ChangeLogTokenResponse> result = await HealthConnectCall.RunAsync<ChangeLogTokenResponse>(
            receiver => manager.GetChangeLogToken(request, context.MainExecutor!, receiver),
            cancellationToken).ConfigureAwait(false);
        using ChangeLogTokenResponse? response = result.Value;
        HealthFailure failure = Settle(result.Failure, response);
        return failure == HealthFailure.None ? new HealthChangeToken(HealthFailure.None, response!.Token) : new HealthChangeToken(failure, Token: null);
    }

    /// <summary>Reads one page of the exercise session changes after a change token.</summary>
    /// <param name="token">The change token.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public async Task<HealthChangesPage> ReadChangesAsync(string token, CancellationToken cancellationToken)
    {
        if (HealthConnectCall.Manager(context) is not { } manager)
        {
            return HealthChangesPage.Failed(HealthFailure.Unavailable);
        }

        using ChangeLogsRequest.Builder builder = new(token);
        using ChangeLogsRequest request = builder.SetPageSize(PAGE_SIZE).Build();
        HealthCallResult<ChangeLogsResponse> result = await HealthConnectCall.RunAsync<ChangeLogsResponse>(
            receiver => manager.GetChangeLogs(request, context.MainExecutor!, receiver),
            cancellationToken).ConfigureAwait(false);
        using ChangeLogsResponse? response = result.Value;

        // Health Connect refuses a token whose changes it no longer keeps as an invalid argument.
        HealthFailure failure = result.Reason == HealthConnectExceptionErrorReason.InvalidArgument ? HealthFailure.TokenExpired : Settle(result.Failure, response);
        return failure != HealthFailure.None
            ? HealthChangesPage.Failed(failure)
            : new HealthChangesPage(
                HealthFailure.None,
                Sessions(response!.UpsertedRecords),
                [.. response.DeletedLogs.Select(static log => log.DeletedRecordId).OfType<string>()],
                response.NextChangesToken,
                response.HasMorePages);
    }

    /// <summary>Reads one page of the exercise sessions that end after a time.</summary>
    /// <param name="from">The start of the read window.</param>
    /// <param name="pageToken">The token of the page, or null for the first page.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public async Task<HealthSessionsPage> ReadSessionsAsync(DateTimeOffset from, string? pageToken, CancellationToken cancellationToken)
    {
        if (HealthConnectCall.Manager(context) is not { } manager)
        {
            return HealthSessionsPage.Failed(HealthFailure.Unavailable);
        }

        using ReadRecordsRequestUsingFilters request = SessionsRequest(from, pageToken);
        HealthCallResult<ReadRecordsResponse> result = await HealthConnectCall.RunAsync<ReadRecordsResponse>(
            receiver => manager.ReadRecords(request, context.MainExecutor!, receiver),
            cancellationToken).ConfigureAwait(false);
        using ReadRecordsResponse? response = result.Value;
        HealthFailure failure = Settle(result.Failure, response);
        if (failure != HealthFailure.None)
        {
            return HealthSessionsPage.Failed(failure);
        }

        string? next = response!.NextPageToken == -1 ? null : response.NextPageToken.ToString(CultureInfo.InvariantCulture);
        return new HealthSessionsPage(HealthFailure.None, Sessions(response.Records), next);
    }

    /// <summary>Builds the request of one page of exercise sessions from the start of the window to one day after now.</summary>
    /// <param name="from">The start of the read window.</param>
    /// <param name="pageToken">The token of the page, or null for the first page.</param>
    /// <returns>The request. The caller disposes it.</returns>
    private static ReadRecordsRequestUsingFilters SessionsRequest(DateTimeOffset from, string? pageToken)
    {
        using Class sessionType = Class.FromType(typeof(ExerciseSessionRecord));
        using Instant start = HealthRecordFactory.ToInstant(from);
        using Instant end = HealthRecordFactory.ToInstant(DateTimeOffset.UtcNow.AddDays(1));
        using TimeInstantRangeFilter.Builder rangeBuilder = new();
        using TimeInstantRangeFilter range = rangeBuilder.SetStartTime(start).SetEndTime(end).Build();
        using ReadRecordsRequestUsingFilters.Builder builder = new(sessionType);
        _ = builder.SetTimeRangeFilter(range).SetPageSize(PAGE_SIZE);
        if (long.TryParse(pageToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out long token))
        {
            _ = builder.SetPageToken(token);
        }

        return builder.Build();
    }

    /// <summary>Gives the failure of a read. A read with no failure and no response failed too.</summary>
    /// <param name="failure">The failure of the call.</param>
    /// <param name="response">The response, or null.</param>
    /// <returns>The failure to report, or <see cref="HealthFailure.None"/>.</returns>
    private HealthFailure Settle(HealthFailure failure, Java.Lang.Object? response)
    {
        HealthFailure settled = HealthConnectPermissions.Settle(context, failure, HealthConnectPermissions.Import);
        return settled == HealthFailure.None && response is null ? HealthFailure.Transient : settled;
    }

    private ExternalExerciseSession[] Sessions(IEnumerable records)
    {
        return [.. records.OfType<ExerciseSessionRecord>().Select(_reader.Read).OfType<ExternalExerciseSession>()];
    }
}
