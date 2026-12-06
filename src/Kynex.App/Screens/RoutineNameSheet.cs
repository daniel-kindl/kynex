using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;

namespace Kynex.App.Screens;

/// <summary>
/// The sheet that asks for the name of a routine: for a new routine, for a finished workout to save as a routine, or for
/// a new name. Kynex removes the spaces at the start and the end. An empty name shows an error and saves nothing.
/// </summary>
/// <param name="context">The screen context.</param>
/// <param name="openChanged">Tells the screen that the sheet opens or closes.</param>
internal sealed class RoutineNameSheet(ScreenContext context, Action openChanged) : ObservableObject
{
    private Func<string, Task<string?>>? _save;

    /// <summary>Gets a value indicating whether the sheet shows.</summary>
    public bool IsOpen
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                openChanged();
            }
        }
    }

    /// <summary>Gets the title of the sheet.</summary>
    public string Title
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the label of the save button.</summary>
    public string SaveLabel
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed name. A change takes the error away.</summary>
    public string NameText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                NameError = null;
            }
        }
    } = string.Empty;

    /// <summary>Gets the text that says why the name was not saved, or null.</summary>
    public string? NameError
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasNameError));
            }
        }
    }

    /// <summary>Gets a value indicating whether the name was not saved.</summary>
    public bool HasNameError => NameError is not null;

    /// <summary>Gets the command that closes the sheet and saves nothing.</summary>
    public RelayCommand CloseCommand => field ??= new RelayCommand(() => _ = Close());

    /// <summary>Gets the command that saves the typed name. The sheet stays open when the save fails.</summary>
    public AsyncCommand SaveCommand => field ??= new AsyncCommand(SaveAsync);

    /// <summary>Shows the sheet.</summary>
    /// <param name="title">The title.</param>
    /// <param name="saveLabel">The label of the save button.</param>
    /// <param name="name">The name in the box when the sheet opens.</param>
    /// <param name="save">Saves the name. It gives null when the store saved it, else the text of the error.</param>
    public void Show(string title, string saveLabel, string name, Func<string, Task<string?>> save)
    {
        ArgumentNullException.ThrowIfNull(save);
        _save = save;
        Title = title;
        SaveLabel = saveLabel;
        NameText = name;
        NameError = null;
        IsOpen = true;
    }

    /// <summary>Closes the sheet.</summary>
    /// <returns>True when the sheet showed and now closes.</returns>
    public bool Close()
    {
        bool wasOpen = IsOpen;
        IsOpen = false;
        return wasOpen;
    }

    private async Task SaveAsync()
    {
        if (_save is not { } save)
        {
            return;
        }

        string name = NameText.Trim();
        if (name.Length == 0)
        {
            NameError = context.Formatter.Format(TextKey.ROUTINE_NAME_REQUIRED);
            return;
        }

        string? error = await save(name).ConfigureAwait(true);
        if (error is null)
        {
            _ = Close();
            return;
        }

        NameError = error;
    }
}
