using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Threading;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>
/// The view of Backup and restore. Save backup file is in the bottom bar, so the code scrolls an export message into
/// view when it shows, even when the user scrolled down to the restore.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class BackupView : UserControl
{
    private BackupViewModel? _screen;

    /// <summary>Initializes a new instance of the <see cref="BackupView"/> class.</summary>
    public BackupView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as BackupViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(BackupViewModel.HasInputStatus), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(BackupViewModel.HasStatus), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(ShowMessage, DispatcherPriority.Loaded);
        }
    }

    /// <summary>Scrolls the export message into view.</summary>
    private void ShowMessage()
    {
        Control? message = _screen switch
        {
            { HasInputStatus: true } => ExportInputStatus,
            { HasStatus: true } => ExportStatus,
            _ => null,
        };
        message?.BringIntoView();
    }
}
