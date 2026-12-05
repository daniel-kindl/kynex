using System;
using System.Windows.Input;

namespace Kynex.App.Presentation;

/// <summary>A command that runs synchronous work, such as a stepper that changes a typed value.</summary>
/// <param name="execute">The work.</param>
/// <param name="canExecute">Tells if the command can run.</param>
internal sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc/>
    public bool CanExecute(object? parameter)
    {
        return canExecute?.Invoke() ?? true;
    }

    /// <inheritdoc/>
    public void Execute(object? parameter)
    {
        if (CanExecute(parameter))
        {
            execute();
        }
    }

    /// <summary>Tells the view to ask <see cref="CanExecute"/> again.</summary>
    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
