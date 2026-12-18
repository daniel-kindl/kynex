using System;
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

    /// <summary>
    /// Gets a value indicating whether the primary action is Next or Finish workout: the current cardio block stopped. A strength
    /// exercise never has it, because it always allows another set.
    /// </summary>
    public bool ShowsCardioNextStep => IsCardioSelected && Cardio.IsStopped;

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
        if (Timed.IsLocked)
        {
            // A timed set starts, runs or saves, so the exercise stays the same until it ends.
            _ = Picker.Close();
            return;
        }

        if (!await KeepCardioValuesAsync().ConfigureAwait(true))
        {
            return;
        }

        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        if (await RunAsync(() => Context.Services.Sessions.AddCardioActivityAsync(SessionId, activityId, type, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
        {
            _selectedId = activityId;
            _ = Picker.Close();
            await ReloadAsync(prefill: true).ConfigureAwait(true);
        }
    }

    private (AsyncCommand Start, AsyncCommand Stop, AsyncCommand Save) CreateCardioCommands()
    {
        return (
            new AsyncCommand(() => RunOnCardioAsync(id => Context.Services.Sessions.StartCardioAsync(SessionId, id, ScreenContext.NoCancel)), () => IsActive && IsCardioSelected && Cardio.IsNotStarted),
            new AsyncCommand(() => RunOnCardioAsync(id => Context.Services.Sessions.StopCardioAsync(SessionId, id, ScreenContext.NoCancel)), () => IsCardioSelected && Cardio.IsRunning),
            new AsyncCommand(SaveCardioAsync, () => IsActive && IsCardioSelected && !IsWriting));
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
        _ = await TrySaveCardioAsync().ConfigureAwait(true);
    }

    /// <summary>Saves the typed distance and resistance of the current cardio block.</summary>
    /// <returns>True when the store saved them. False when a value is not valid or the store failed.</returns>
    private async Task<bool> TrySaveCardioAsync()
    {
        if (Selected is not { IsCardio: true } selected)
        {
            return false;
        }

        if (Cardio.CreateSave(Context.Services.Sessions, SessionId, selected.ActivityId) is not { } save)
        {
            RejectInput(Context.Formatter.Format(TextKey.STATUS_INVALID_CARDIO));
            return false;
        }

        object? before = _session;

        // The inputs stay locked until the reload ends and they show the stored text, so a newer edit is never replaced.
        IsWriting = true;
        try
        {
            if (!await RunAsync(save).ConfigureAwait(true))
            {
                return false;
            }

            // The save took what it wrote as the baseline, also when the reload failed. The inputs show the stored text only after a
            // reload that read the session again. After a failed read the typed text stays as the user wrote it.
            if (!ReferenceEquals(before, _session))
            {
                Cardio.FillFromStored();
            }

            return true;
        }
        finally
        {
            IsWriting = false;
        }
    }

    /// <summary>
    /// Saves typed distance and resistance before the screen leaves the current cardio block, because a reload of another
    /// activity replaces the inputs. A value that is not valid shows its status and keeps the user on the block.
    /// </summary>
    /// <returns>True when nothing is pending or the store saved it, so the screen may leave the block.</returns>
    private async Task<bool> KeepCardioValuesAsync()
    {
        if (!IsCardioSelected || !Cardio.HasPendingValues || await TrySaveCardioAsync().ConfigureAwait(true))
        {
            return true;
        }

        // The sheet and the picker cover the status, so they close to show it.
        IsSheetOpen = false;
        _ = Picker.Close();
        return false;
    }

    private string CardioDetail(SessionActivity activity)
    {
        return CardioPanel.StateOf(Context.Formatter, activity);
    }

    private string CardioName(CardioType type)
    {
        return CardioPanel.NameOf(Context.Formatter, type);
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
