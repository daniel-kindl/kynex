using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// A question before an action that ends or removes something (AC-063). The confirm button names the action, and
/// cancel changes nothing.
/// </summary>
/// <param name="Title">The question.</param>
/// <param name="Message">What the action does.</param>
/// <param name="ConfirmLabel">The name of the action, for the confirm button.</param>
/// <param name="CancelLabel">The text of the cancel button.</param>
/// <param name="IsDestructive">True when the action removes data. The confirm button then uses the danger color.</param>
/// <param name="ConfirmCommand">Does the action.</param>
/// <param name="CancelCommand">Closes the question.</param>
internal sealed record Confirmation(
    string Title,
    string Message,
    string ConfirmLabel,
    string CancelLabel,
    bool IsDestructive,
    AsyncCommand ConfirmCommand,
    AsyncCommand CancelCommand);
