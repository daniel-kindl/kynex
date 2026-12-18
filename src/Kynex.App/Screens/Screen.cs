using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A screen of the app. The navigator activates it each time it shows.</summary>
/// <param name="context">The screen context.</param>
internal abstract class Screen(ScreenContext context) : ObservableObject
{
    /// <summary>Gets a value indicating whether the screen is a top-level screen with the bottom navigation.</summary>
    public virtual bool IsTopLevel => false;

    /// <summary>Gets the message that tells the user why an action failed and what to do, or null.</summary>
    public string? Status
    {
        get;
        protected set
        {
            InputStatus = null;
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    /// <summary>
    /// Gets the message that tells why a typed value is not valid, or null. It shows next to the inputs, because the
    /// status at the top of the screen can be out of view. Any new status clears it.
    /// </summary>
    public string? InputStatus
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasInputStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether an input message shows.</summary>
    public bool HasInputStatus => InputStatus is not null;

    /// <summary>Gets a value indicating whether a status message shows.</summary>
    public bool HasStatus => Status is not null;

    /// <summary>Shows why a typed value is not valid, next to the inputs.</summary>
    /// <param name="message">The message.</param>
    protected void RejectInput(string message)
    {
        Status = null;
        InputStatus = message;
    }

    /// <summary>Hides the input message, for example when the user turns to other inputs.</summary>
    protected void ClearInputStatus()
    {
        InputStatus = null;
    }

    /// <summary>Gets the screen context.</summary>
    protected ScreenContext Context { get; } = context;

    /// <summary>Reads the data of the screen. The navigator calls it each time the screen shows.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public abstract Task ActivateAsync();

    /// <summary>Tells the screen that another screen now covers it. The screen comes back through <see cref="ActivateAsync"/>.</summary>
    public virtual void Cover()
    {
    }

    /// <summary>Tells the screen that the navigator dropped it, so it lets go of what outlives it. A screen under another one is not dropped.</summary>
    public virtual void Deactivate()
    {
    }

    /// <summary>
    /// Gets the item whose control gets the focus when the screen shows again after back, or null for the first control.
    /// </summary>
    public virtual object? FocusTarget => null;

    /// <summary>Gets a value indicating whether a question or a picker shows over the screen.</summary>
    public virtual bool HasOverlay => false;

    /// <summary>Closes a question or a picker that shows over the screen. Android back calls it first.</summary>
    /// <returns>True when something closed, so back stays on the screen.</returns>
    public virtual bool TryCloseOverlay()
    {
        return false;
    }

    /// <summary>Creates the command that starts a free workout and shows it, or shows why the start failed.</summary>
    /// <param name="canExecute">Tells if the command can run, or null when it always can.</param>
    /// <returns>The command.</returns>
    protected AsyncCommand CreateStartFreeCommand(Func<bool>? canExecute = null)
    {
        return new AsyncCommand(
            async () => Status = await TrainViewModel.StartAsync(() => Context.Services.Sessions.StartAsync(ScreenContext.NoCancel), Context).ConfigureAwait(true),
            canExecute);
    }

    /// <summary>Creates the command that goes back one step, as the Android back action does.</summary>
    /// <returns>The command.</returns>
    protected AsyncCommand CreateBackCommand()
    {
        return new AsyncCommand(async () => _ = await Context.Navigator.GoBackAsync().ConfigureAwait(true));
    }

    /// <summary>Reads the value that the clock changes, such as a rest countdown. It never writes.</summary>
    public virtual void Tick()
    {
    }
}
