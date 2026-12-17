using System;
using System.Threading.Tasks;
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
    AsyncCommand CancelCommand)
{
    /// <summary>Creates a question before an action that removes data. Each button closes the question first.</summary>
    /// <param name="title">The question.</param>
    /// <param name="message">What the action does.</param>
    /// <param name="confirmLabel">The name of the action, for the confirm button.</param>
    /// <param name="cancelLabel">The text of the cancel button.</param>
    /// <param name="close">Closes the question.</param>
    /// <param name="action">Does the action after the question closed.</param>
    /// <returns>The question.</returns>
    public static Confirmation Destructive(string title, string message, string confirmLabel, string cancelLabel, Action close, Func<Task> action)
    {
        return Create(title, message, confirmLabel, cancelLabel, isDestructive: true, close, action);
    }

    /// <summary>Creates a question before an action that changes nothing in the app, such as an export. Each button closes the question first.</summary>
    /// <param name="title">The question.</param>
    /// <param name="message">What the action does.</param>
    /// <param name="confirmLabel">The name of the action, for the confirm button.</param>
    /// <param name="cancelLabel">The text of the cancel button.</param>
    /// <param name="close">Closes the question.</param>
    /// <param name="action">Does the action after the question closed.</param>
    /// <returns>The question.</returns>
    public static Confirmation Plain(string title, string message, string confirmLabel, string cancelLabel, Action close, Func<Task> action)
    {
        return Create(title, message, confirmLabel, cancelLabel, isDestructive: false, close, action);
    }

    private static Confirmation Create(string title, string message, string confirmLabel, string cancelLabel, bool isDestructive, Action close, Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(close);
        ArgumentNullException.ThrowIfNull(action);
        return new Confirmation(
            title,
            message,
            confirmLabel,
            cancelLabel,
            IsDestructive: isDestructive,
            new AsyncCommand(async () =>
            {
                close();
                await action().ConfigureAwait(true);
            }),
            new AsyncCommand(() =>
            {
                close();
                return Task.CompletedTask;
            }));
    }
}
