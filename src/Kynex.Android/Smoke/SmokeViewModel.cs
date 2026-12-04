using System.Collections.ObjectModel;
using Avalonia.Threading;

namespace Kynex.Android.Smoke;

/// <summary>Holds the smoke check results for the view.</summary>
internal sealed class SmokeViewModel
{
    /// <summary>Creates the view model with the results reported so far.</summary>
    public SmokeViewModel()
    {
        Results = [.. SmokeReport.Results];
        SmokeReport.Reported += result => Dispatcher.UIThread.Post(() => Results.Add(result));
    }

    /// <summary>The results in report order.</summary>
    public ObservableCollection<SmokeResult> Results { get; }
}
