using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// How Kynex uses Health Connect: what it writes, what it reads and how to remove the access. Health Connect opens it
/// from its permission screen, and Home opens it from the Health Connect line.
/// </summary>
internal sealed class HealthPrivacyViewModel : Screen
{
    /// <summary>Initializes a new instance of the <see cref="HealthPrivacyViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HealthPrivacyViewModel(ScreenContext context)
        : base(context)
    {
        BackCommand = CreateBackCommand();
    }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        return Task.CompletedTask;
    }
}
