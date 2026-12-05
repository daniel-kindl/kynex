using System.Threading.Tasks;

namespace Kynex.App.Presentation;

/// <summary>
/// Runs work that no caller awaits, for example a navigation that a property change or the Android back action starts.
/// A screen shows an expected store failure itself. Any other exception goes to the UI thread as an unhandled
/// exception, so it is not lost.
/// </summary>
internal static class Detached
{
    /// <summary>Lets the task run and gives its exception, if any, to the synchronization context of the caller.</summary>
    /// <param name="task">The work.</param>
    public static async void Run(Task task)
    {
        await task.ConfigureAwait(true);
    }
}
