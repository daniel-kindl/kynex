using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>Workouts: start a routine or a free workout.</summary>
internal sealed class WorkoutsViewModel : Screen
{

    /// <summary>Initializes a new instance of the <see cref="WorkoutsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public WorkoutsViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = new AsyncCommand(async () => Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.StartAsync(ScreenContext.NoCancel), Context).ConfigureAwait(true));
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets the routines in name order.</summary>
    public ObservableCollection<RoutineItem> Routines { get; } = [];

    /// <summary>Gets a value indicating whether the user has no routine.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command that starts a free workout.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            IReadOnlyList<Routine> routines = await Context.Services.Routines.ListAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Routines.Clear();
            foreach (Routine routine in routines)
            {
                Guid routineId = routine.Id;
                Routines.Add(new RoutineItem(
                    routineId,
                    routine.Name,
                    Context.Formatter.Format(TextKey.ROUTINE_SIZE, Context.Formatter.Count(routine.Activities.Count)),
                    new AsyncCommand(async () => Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.StartFromRoutineAsync(routineId, ScreenContext.NoCancel), Context).ConfigureAwait(true))));
            }

            IsEmpty = Routines.Count == 0;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }
}
