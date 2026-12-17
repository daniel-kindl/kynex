using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-007 (UI) and AC-057: the active cardio block. Its times come from the session times, a value that the user did not
/// record shows as absent and never as 0, and without a sensor the heart rate shows as unavailable with no number.
/// </summary>
public sealed class ActiveCardioTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheCardioKindsFromThePickerAddACardioBlock()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.OpenPickerCommand.ExecuteAsync();

        Assert.Equal(4, active.Picker.CardioChoices.Count);
        await active.Picker.CardioChoices.Single(static choice => string.Equals(choice.Name, "[CardioRunning]", StringComparison.Ordinal)).PickCommand.ExecuteAsync();

        Assert.False(active.IsPickerOpen);
        ActivityItem item = Assert.Single(active.Activities);
        Assert.True(item.IsCardio);
        Assert.Same(item, active.Selected);
        Assert.True(active.IsCardioSelected);
        Assert.False(active.IsStrengthSelected);
        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        SessionActivity stored = Assert.Single((await SessionAsync(active)).Activities);
        Assert.Equal(CardioType.Running, stored.Cardio!.Type);
    }

    [Fact]
    public async Task ABlockThatDidNotStartShowsAbsentValuesAndNoZero()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();

        Assert.True(active.Cardio.IsNotStarted);
        Assert.Equal("[CardioNotStarted]", active.Cardio.StateText);
        Assert.Equal("Not recorded", active.Cardio.ElapsedText);
        Assert.Equal("Not recorded", active.Cardio.ActiveText);
        Assert.Equal("Not recorded", active.Cardio.DistanceShown);
        Assert.Equal("Not recorded", active.Cardio.ResistanceShown);
        Assert.Equal(string.Empty, active.Cardio.DistanceText);
        Assert.Equal(string.Empty, active.Cardio.ResistanceText);
        Assert.True(active.StartCardioCommand.CanExecute(parameter: null));
        Assert.False(active.StopCardioCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task WithoutASensorTheHeartRateIsUnavailableAndHasNoNumber()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(3));
        active.Tick();

        Assert.Equal("[HeartRateUnavailable]", active.HeartRate.ValueText);
        Assert.Equal("[NoSensor]", active.HeartRate.StatusText);
        Assert.DoesNotContain(active.HeartRate.ValueText, char.IsDigit);
    }

    [Fact]
    public async Task StartAndStopSetTheElapsedTimeFromTheSessionTimes()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        Assert.True(active.Cardio.IsRunning);
        Assert.Equal("[CardioRunningState]", active.Cardio.StateText);

        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        active.Tick();
        Assert.Equal("2:00", active.Cardio.ElapsedText);

        await active.StopCardioCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(5));
        active.Tick();

        Assert.True(active.Cardio.IsStopped);
        Assert.Equal("2:00", active.Cardio.ElapsedText);
        Assert.False(active.StartCardioCommand.CanExecute(parameter: null));
        Assert.False(active.StopCardioCommand.CanExecute(parameter: null));
        ActivePeriod period = Assert.Single((await SessionAsync(active)).Activities).CardioPeriod!.Value;
        Assert.Equal(TimeSpan.FromMinutes(2), period.End - period.Start);
    }

    [Fact]
    public async Task APauseFreezesTheActiveTimeButNotTheElapsedTime()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(1));
        await active.PauseCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(3));
        active.Tick();

        Assert.Equal("4:00", active.Cardio.ElapsedText);
        Assert.Equal("1:00", active.Cardio.ActiveText);
    }

    [Theory]
    [InlineData(DistanceUnit.Kilometres, "5.2", 5200, "5.2 km")]
    [InlineData(DistanceUnit.Miles, "3", 4828, "3 mi")]
    public async Task TheDistanceIsTypedInTheDisplayUnitAndStoredInMetres(DistanceUnit unit, string typed, int metres, string shown)
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Kilograms, unit), TestWorkspace.Cancel);
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = typed;
        active.Cardio.ResistanceText = "7";

        await active.SaveCardioCommand.ExecuteAsync();

        CardioEntry entry = Assert.Single((await SessionAsync(active)).Activities).Cardio!;
        Assert.Equal(metres, entry.Distance!.Metres);
        Assert.Equal(7, entry.Resistance!.Level);
        Assert.Null(entry.AverageHeartRate);
        Assert.Equal(shown, active.Cardio.DistanceShown);
        Assert.Equal("7", active.Cardio.ResistanceShown);
        Assert.False(active.HasStatus);
    }

    [Fact]
    public async Task AnEmptyValueStaysAbsentWhenTheOtherIsSaved()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.ResistanceText = "4";

        await active.SaveCardioCommand.ExecuteAsync();

        CardioEntry entry = Assert.Single((await SessionAsync(active)).Activities).Cardio!;
        Assert.Null(entry.Distance);
        Assert.Equal("Not recorded", active.Cardio.DistanceShown);
    }

    [Theory]
    [InlineData("abc", "")]
    [InlineData("", "-1")]
    [InlineData("-2", "")]
    public async Task AnInvalidValueShowsAStatusAndSavesNothing(string distance, string resistance)
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = distance;
        active.Cardio.ResistanceText = resistance;

        await active.SaveCardioCommand.ExecuteAsync();

        Assert.Equal("[StatusInvalidCardio]", active.InputStatus);
        Assert.True(active.HasInputStatus);
        Assert.Null(active.Status);
        CardioEntry entry = Assert.Single((await SessionAsync(active)).Activities).Cardio!;
        Assert.Null(entry.Distance);
        Assert.Null(entry.Resistance);
    }

    [Fact]
    public async Task ARejectedValueShowsItsErrorNextToTheFieldUntilTheNextSave()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        active.Cardio.DistanceText = "abc";
        await active.SaveCardioCommand.ExecuteAsync();
        Assert.True(active.HasInputStatus);

        active.Cardio.DistanceText = "3.1";
        await active.SaveCardioCommand.ExecuteAsync();

        Assert.False(active.HasInputStatus);
        Assert.Null(active.InputStatus);
        Assert.Equal(3100, Assert.Single((await SessionAsync(active)).Activities).Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task ASearchFindsACardioKindByItsShownName()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.OpenPickerCommand.ExecuteAsync();

        await active.Picker.SearchAsync("cardiorun");

        ExerciseChoice found = Assert.Single(active.Picker.Results);
        Assert.Equal("[CardioRunning]", found.Name);
        await found.PickCommand.ExecuteAsync();
        Assert.Equal(CardioType.Running, Assert.Single((await SessionAsync(active)).Activities).Cardio!.Type);
    }

    [Fact]
    public async Task ASearchFindsAnExerciseAndACardioKindTogetherInTheOrderOfTheShownNames()
    {
        Assert.Equal(CatalogCommandOutcome.Applied, (await _workspace.Services.Catalog.CreateCustomAsync(Guid.NewGuid(), "[CardioRunning] drills", MeasurementForm.Reps, TestWorkspace.Cancel)).Outcome);
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.OpenPickerCommand.ExecuteAsync();

        await active.Picker.SearchAsync("cardiorun");

        Assert.Equal(["[CardioRunning]", "[CardioRunning] drills"], active.Picker.Results.Select(static choice => choice.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AnEmptySearchKeepsTheCardioKindsOutOfTheResults()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.OpenPickerCommand.ExecuteAsync();

        await active.Picker.SearchAsync(string.Empty);

        Assert.DoesNotContain(active.Picker.Results, static choice => choice.Name.StartsWith("[Cardio", StringComparison.Ordinal));
        Assert.Equal(4, active.Picker.CardioChoices.Count);
    }

    [Fact]
    public async Task TheActivityListShowsTheStateOfACardioBlock()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        Assert.Equal("[CardioNotStarted]", active.Activities[0].Detail);

        await active.StartCardioCommand.ExecuteAsync();

        Assert.Equal("[CardioRunningState]", active.Activities[0].Detail);
    }

    [Fact]
    public async Task TheCardioValuesStayAfterARestart()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(10));
        active.Cardio.DistanceText = "2";
        await active.SaveCardioCommand.ExecuteAsync();

        _workspace.Restart();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await Assert.IsType<TrainViewModel>(navigator.Current).ResumeCommand.ExecuteAsync();
        ActiveWorkoutViewModel resumed = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);

        Assert.True(resumed.IsCardioSelected);
        Assert.True(resumed.Cardio.IsRunning);
        Assert.Equal("10:00", resumed.Cardio.ElapsedText);
        Assert.Equal("2 km", resumed.Cardio.DistanceShown);
        Assert.Equal("2", resumed.Cardio.DistanceText);
    }

    private async Task<ActiveWorkoutViewModel> StartFreeAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
    }

    private async Task<ActiveWorkoutViewModel> StartCardioAsync()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync().ConfigureAwait(false);
        await active.AddCardioAsync(CardioType.Running).ConfigureAwait(false);
        return active;
    }

    private async Task<WorkoutSession> SessionAsync(ActiveWorkoutViewModel active)
    {
        return (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
    }
}
