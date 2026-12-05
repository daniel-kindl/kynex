using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The cardio part of the active workout.</summary>
internal sealed partial class ActiveWorkoutViewModel
{
    /// <summary>Gets the current cardio block.</summary>
    public CardioPanel Cardio { get; }

    /// <summary>Gets the command that starts the current cardio block now.</summary>
    public AsyncCommand StartCardioCommand { get; }

    /// <summary>Gets the command that stops the current cardio block now.</summary>
    public AsyncCommand StopCardioCommand { get; }

    /// <summary>Gets the command that saves the typed distance and resistance.</summary>
    public AsyncCommand SaveCardioCommand { get; }

    /// <summary>Adds a cardio block as the last activity and makes it the current one.</summary>
    /// <param name="type">The kind of cardio.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public async Task AddCardioAsync(CardioType type)
    {
        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        if (await RunAsync(() => Context.Services.Sessions.AddCardioActivityAsync(SessionId, activityId, type, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
        {
            _selectedId = activityId;
            IsPickerOpen = false;
            await ReloadAsync(prefill: true).ConfigureAwait(true);
        }
    }

    private (AsyncCommand Start, AsyncCommand Stop, AsyncCommand Save) CreateCardioCommands()
    {
        return (
            new AsyncCommand(() => RunOnCardioAsync(id => Context.Services.Sessions.StartCardioAsync(SessionId, id, ScreenContext.NoCancel)), () => IsActive && IsCardioSelected && Cardio.IsNotStarted),
            new AsyncCommand(() => RunOnCardioAsync(id => Context.Services.Sessions.StopCardioAsync(SessionId, id, ScreenContext.NoCancel)), () => IsCardioSelected && Cardio.IsRunning),
            new AsyncCommand(SaveCardioAsync, () => IsActive && IsCardioSelected));
    }

    private async Task RunOnCardioAsync(Func<Guid, Task<SessionCommandResult>> command)
    {
        if (Selected is { IsCardio: true } selected)
        {
            _ = await RunAsync(() => command(selected.ActivityId), prefill: false).ConfigureAwait(true);
        }
    }

    private async Task SaveCardioAsync()
    {
        if (Selected is not { IsCardio: true } selected)
        {
            return;
        }

        if (!Cardio.TryRead(out Distance? distance, out Resistance? resistance))
        {
            Status = Context.Formatter.Format(TextKey.STATUS_INVALID_CARDIO);
            return;
        }

        _ = await RunAsync(() => Context.Services.Sessions.RecordCardioAsync(SessionId, selected.ActivityId, distance, resistance, ScreenContext.NoCancel)).ConfigureAwait(true);
    }

    private IEnumerable<ExerciseChoice> CardioOptions()
    {
        return Enum.GetValues<CardioType>().Select(type =>
        {
            string name = CardioName(type);
            return new ExerciseChoice(
                name,
                Context.Formatter.Format(TextKey.FORM_CARDIO),
                Context.Formatter.Format(TextKey.ADD_ACTIVITY_NAME, name),
                new AsyncCommand(() => AddCardioAsync(type)));
        });
    }

    private string CardioDetail(SessionActivity activity)
    {
        return CardioPanel.StateOf(Context.Formatter, activity);
    }

    private string CardioName(CardioType type)
    {
        return Context.Formatter.Format(type switch
        {
            CardioType.IndoorCycling => TextKey.CARDIO_INDOOR_CYCLING,
            CardioType.Running => TextKey.CARDIO_RUNNING,
            CardioType.Walking => TextKey.CARDIO_WALKING,
            CardioType.GenericCardio => TextKey.CARDIO_GENERIC,
            _ => TextKey.CARDIO_GENERIC,
        });
    }

    private void ReloadCardio(bool fillInputs)
    {
        SessionActivity? activity = Selected is { IsCardio: true } selected ? _session!.Activities.FirstOrDefault(candidate => candidate.Id == selected.ActivityId) : null;
        Cardio.Show(_session!, activity, _units.Distance, fillInputs);
        StartCardioCommand.RaiseCanExecuteChanged();
        StopCardioCommand.RaiseCanExecuteChanged();
        SaveCardioCommand.RaiseCanExecuteChanged();
    }

    private void TickCardio(WorkoutSession session, DateTimeOffset now)
    {
        Cardio.Tick(session, now);
    }
}
