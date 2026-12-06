using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HealthSync;

namespace Kynex.App.Screens;

/// <summary>
/// The Health Connect line on Home (AC-033, AC-059, HC-001 step 5): the state in text, a tone with its own icon and at
/// most one action. It reads the status that the sync keeps in memory, so it never waits for Health Connect.
/// </summary>
internal sealed class HealthConnectPanel : ObservableObject
{
    private readonly ScreenContext _context;
    private HealthSyncStatus? _shown;
    private HealthAction _action;
    private bool _accessHint;

    /// <summary>Initializes a new instance of the <see cref="HealthConnectPanel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HealthConnectPanel(ScreenContext context)
    {
        _context = context;
        ActionCommand = new AsyncCommand(RunActionAsync, () => _action != HealthAction.None);
        PrivacyCommand = new AsyncCommand(context.Navigator.ShowHealthPrivacyAsync);
        Show(HealthSyncStatus.Checking);
    }

    /// <summary>
    /// Gets a value indicating whether the host has a Health Connect sync, so the line shows. The Android host always has
    /// one. On a phone where Health Connect is not available, the line shows that state.
    /// </summary>
    public bool IsShown => _context.Services.HealthConnect is not null;

    /// <summary>Gets the state in one sentence.</summary>
    public string Text
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the waiting changes and the state of the sessions of other apps, or an empty text.</summary>
    public string Detail
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasDetail));
            }
        }
    } = string.Empty;

    /// <summary>Gets a value indicating whether a detail shows.</summary>
    public bool HasDetail => Detail.Length > 0;

    /// <summary>Gets the tone of the state.</summary>
    public HealthTone Tone
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsGood));
                OnPropertyChanged(nameof(IsAttention));
                OnPropertyChanged(nameof(IsNeutral));
            }
        }
    }

    /// <summary>Gets a value indicating whether the check icon shows.</summary>
    public bool IsGood => Tone == HealthTone.Good;

    /// <summary>Gets a value indicating whether the alert icon shows.</summary>
    public bool IsAttention => Tone == HealthTone.Attention;

    /// <summary>Gets a value indicating whether the info icon shows.</summary>
    public bool IsNeutral => Tone == HealthTone.Neutral;

    /// <summary>Gets the text of the action, or an empty text.</summary>
    public string ActionText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the line has an action.</summary>
    public bool HasAction
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command of the action: connect, allow access or try again.</summary>
    public AsyncCommand ActionCommand { get; }

    /// <summary>Gets the command that opens the screen about how Kynex uses Health Connect.</summary>
    public AsyncCommand PrivacyCommand { get; }

    /// <summary>Reads the status of the sync again. Home calls it when it shows and at each tick.</summary>
    public void Refresh()
    {
        if (_context.Services.HealthConnect is { } healthConnect)
        {
            Show(healthConnect.Sync.Status);
        }
    }

    /// <summary>Shows a status. Nothing changes when the status is the one that shows.</summary>
    /// <param name="status">The status.</param>
    internal void Show(HealthSyncStatus status)
    {
        if (status == _shown)
        {
            return;
        }

        _shown = status;
        (string text, HealthTone tone, HealthAction action) = DescribeExport(status);
        List<string> detail = [];
        if (status.Pending > 0 && status.Export is HealthExportState.PermissionNeeded or HealthExportState.Waiting or HealthExportState.Retrying)
        {
            detail.Add(_context.Formatter.Format(TextKey.HEALTH_PENDING, _context.Formatter.Count(status.Pending)));
        }

        if (status.Import == HealthImportState.Stale)
        {
            detail.Add(_context.Formatter.Format(TextKey.HEALTH_IMPORT_STALE));
            (tone, action) = (HealthTone.Attention, action == HealthAction.None ? HealthAction.Allow : action);
        }
        else if (status.Import == HealthImportState.Retrying)
        {
            detail.Add(_context.Formatter.Format(TextKey.HEALTH_IMPORT_RETRYING, NextAttempt(status)));
            (tone, action) = (HealthTone.Attention, action == HealthAction.None ? HealthAction.Retry : action);
        }

        if (status.HistoryLimited)
        {
            detail.Add(_context.Formatter.Format(TextKey.HEALTH_HISTORY_LIMITED));
        }

        // The hint stays while the access is still missing, and goes when the user allowed it.
        _accessHint &= action is HealthAction.Connect or HealthAction.Allow;
        if (_accessHint)
        {
            detail.Add(_context.Formatter.Format(TextKey.HEALTH_ACCESS_HINT));
        }

        Text = text;
        Detail = string.Join(' ', detail);
        Tone = tone;
        _action = action;
        ActionText = action switch
        {
            HealthAction.Connect => _context.Formatter.Format(TextKey.HEALTH_CONNECT_ACTION),
            HealthAction.Allow => _context.Formatter.Format(TextKey.HEALTH_ALLOW_ACTION),
            HealthAction.Retry => _context.Formatter.Format(TextKey.HEALTH_RETRY_ACTION),
            HealthAction.None => string.Empty,
            _ => string.Empty,
        };
        HasAction = action != HealthAction.None;
        ActionCommand.RaiseCanExecuteChanged();
    }

    private (string Text, HealthTone Tone, HealthAction Action) DescribeExport(HealthSyncStatus status)
    {
        ValueFormatter formatter = _context.Formatter;
        return status.Export switch
        {
            HealthExportState.Unavailable => (formatter.Format(TextKey.HEALTH_UNAVAILABLE), HealthTone.Neutral, HealthAction.None),
            HealthExportState.Off => (formatter.Format(TextKey.HEALTH_OFF), HealthTone.Neutral, HealthAction.Connect),
            HealthExportState.PermissionNeeded => (formatter.Format(TextKey.HEALTH_PERMISSION_NEEDED), HealthTone.Attention, HealthAction.Allow),
            HealthExportState.Waiting => (formatter.Format(TextKey.HEALTH_WAITING), HealthTone.Neutral, HealthAction.None),
            HealthExportState.Retrying => (formatter.Format(TextKey.HEALTH_RETRYING, NextAttempt(status)), HealthTone.Attention, HealthAction.Retry),
            HealthExportState.Failed => (formatter.Format(TextKey.HEALTH_FAILED, formatter.Count(status.Failed)), HealthTone.Attention, HealthAction.Retry),
            HealthExportState.UpToDate => (formatter.Format(TextKey.HEALTH_UP_TO_DATE), HealthTone.Good, HealthAction.None),
            HealthExportState.Checking => (formatter.Format(TextKey.HEALTH_CHECKING), HealthTone.Neutral, HealthAction.None),
            _ => (formatter.Format(TextKey.HEALTH_CHECKING), HealthTone.Neutral, HealthAction.None),
        };
    }

    private string NextAttempt(HealthSyncStatus status)
    {
        DateTimeOffset at = status.NextAttemptAt ?? _context.Services.Clock.GetUtcNow();
        return _context.Formatter.TimeOfDay(at, _context.TimeZone);
    }

    private async Task RunActionAsync()
    {
        if (_context.Services.HealthConnect is not { } healthConnect)
        {
            return;
        }

        if (_action is HealthAction.Connect or HealthAction.Allow)
        {
            // After the user denied a permission twice, Android shows no request, so the access answers at once and shows
            // nothing. The Health Connect settings are then the only place to allow it, so this tap opens them. A request
            // that the user denies never opens them (issue #72). With no rationale, Kynex cannot tell a closed request
            // from a request that Android did not show, so it opens nothing. In that case, and when Android opens no
            // screen, the line tells the user where to allow the access, so the action is never inert (AC-059).
            HealthPermissionAnswer answer = await healthConnect.Access.RequestAsync().ConfigureAwait(true);
            if (answer == HealthPermissionAnswer.NoRationale
                || (answer == HealthPermissionAnswer.NoPrompt && !healthConnect.Access.OpenSettings()))
            {
                _accessHint = true;
                _shown = null;
            }

            healthConnect.Sync.RequestSync();
        }
        else
        {
            healthConnect.Sync.RetryNow();
        }

        Refresh();
    }
}
