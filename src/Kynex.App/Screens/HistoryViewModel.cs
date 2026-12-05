using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>History: the finished workouts, the newest first.</summary>
internal sealed class HistoryViewModel : Screen
{

    /// <summary>Initializes a new instance of the <see cref="HistoryViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HistoryViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = new AsyncCommand(async () => Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.StartAsync(ScreenContext.NoCancel), Context).ConfigureAwait(true));
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets the finished workouts.</summary>
    public ObservableCollection<HistoryItem> Workouts { get; } = [];

    /// <summary>Gets a value indicating whether no workout is finished.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the session of the row that opened the detail, so that focus can return to it.</summary>
    public Guid? LastOpened { get; private set; }

    /// <inheritdoc/>
    public override object? FocusTarget => LastOpened is { } sessionId ? Workouts.FirstOrDefault(item => item.SessionId == sessionId) : null;

    /// <summary>Gets the command that starts a free workout, the next action of the empty state.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            IReadOnlyList<WorkoutSession> sessions = await Context.Services.Sessions.ListCompletedAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Workouts.Clear();
            foreach (WorkoutSession session in sessions)
            {
                Workouts.Add(ToItem(session));
            }

            IsEmpty = Workouts.Count == 0;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private HistoryItem ToItem(WorkoutSession session)
    {
        Guid sessionId = session.Id;
        DateTimeOffset started = SessionText.StartedAt(session) ?? DateTimeOffset.MinValue;
        string date = Context.Formatter.Date(started, Context.TimeZone);
        string time = Context.Formatter.TimeOfDay(started, Context.TimeZone);
        string duration = Context.Formatter.Duration(session.GetActiveDuration(started));
        string size = SessionText.Size(Context, session);
        return new HistoryItem(
            sessionId,
            date,
            time,
            duration,
            size,
            Context.Formatter.Format(TextKey.HISTORY_ROW, date, time, duration, size),
            new AsyncCommand(() =>
            {
                LastOpened = sessionId;
                return Context.Navigator.ShowDetailAsync(sessionId);
            }));
    }
}
