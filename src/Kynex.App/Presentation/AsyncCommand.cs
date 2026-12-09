using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Kynex.App.Presentation;

/// <summary>
/// A command that runs asynchronous work. While the work runs, the command cannot run again, so a double tap does
/// not record a set twice.
/// </summary>
/// <param name="execute">The work.</param>
/// <param name="canExecute">Tells if the command can run, apart from a run that is in progress.</param>
/// <param name="blocksWhileRunning">
/// False for work that only reads and that shows only its newest result, such as a choice on Progress. The command can
/// then run again while it runs, and its control stays enabled, so the control keeps the keyboard focus (AC-060).
/// </param>
internal sealed class AsyncCommand(Func<Task> execute, Func<bool>? canExecute = null, bool blocksWhileRunning = true) : ICommand
{
    private bool _isRunning;

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc/>
    public bool CanExecute(object? parameter)
    {
        return !(blocksWhileRunning && _isRunning) && (canExecute?.Invoke() ?? true);
    }

    /// <inheritdoc/>
    public async void Execute(object? parameter)
    {
        await ExecuteAsync().ConfigureAwait(true);
    }

    /// <summary>Runs the work when the command can run.</summary>
    /// <returns>A task that completes when the work completes.</returns>
    public async Task ExecuteAsync()
    {
        if (!CanExecute(parameter: null))
        {
            return;
        }

        if (!blocksWhileRunning)
        {
            await execute().ConfigureAwait(true);
            return;
        }

        _isRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await execute().ConfigureAwait(true);
        }
        finally
        {
            _isRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>Tells the view to ask <see cref="CanExecute"/> again.</summary>
    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
