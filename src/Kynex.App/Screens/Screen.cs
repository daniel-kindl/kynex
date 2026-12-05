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
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether a status message shows.</summary>
    public bool HasStatus => Status is not null;

    /// <summary>Gets the screen context.</summary>
    protected ScreenContext Context { get; } = context;

    /// <summary>Reads the data of the screen. The navigator calls it each time the screen shows.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public abstract Task ActivateAsync();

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

    /// <summary>Reads the value that the clock changes, such as a rest countdown. It never writes.</summary>
    public virtual void Tick()
    {
    }
}
