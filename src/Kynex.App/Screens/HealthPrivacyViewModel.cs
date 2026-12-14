using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// Health Connect: its state and action, and how Kynex uses it: what it writes, what it reads and how to remove the
/// access. Health Connect opens it from its permission screen, and Settings opens it from the Health Connect row.
/// </summary>
internal sealed class HealthPrivacyViewModel : Screen
{
    /// <summary>Initializes a new instance of the <see cref="HealthPrivacyViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HealthPrivacyViewModel(ScreenContext context)
        : base(context)
    {
        BackCommand = CreateBackCommand();
        HealthConnect = new HealthConnectPanel(context);
    }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the Health Connect state and its action.</summary>
    public HealthConnectPanel HealthConnect { get; }

    /// <inheritdoc/>
    public override void Tick()
    {
        HealthConnect.Refresh();
    }

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        HealthConnect.Refresh();
        return Task.CompletedTask;
    }
}
