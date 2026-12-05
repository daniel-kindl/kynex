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

    /// <summary>Reads the value that the clock changes, such as a rest countdown. It never writes.</summary>
    public virtual void Tick()
    {
    }
}
