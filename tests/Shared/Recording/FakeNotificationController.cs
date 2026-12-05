using System.Collections.Generic;
using Kynex.Core.Recording;
using Kynex.Core.Training;

namespace Kynex.Tests;

/// <summary>Collects what the recording shows in the notification. Null stands for a hidden notification.</summary>
internal sealed class FakeNotificationController : IWorkoutNotificationController
{
    private readonly System.Threading.Lock _gate = new();
    private readonly List<WorkoutSessionState?> _shown = [];

    public bool IsBlocked { get; set; }

    public IReadOnlyList<WorkoutSessionState?> Shown
    {
        get
        {
            lock (_gate)
            {
                return [.. _shown];
            }
        }
    }

    public void Show(WorkoutSession session)
    {
        lock (_gate)
        {
            _shown.Add(session.State);
        }
    }

    public void Hide()
    {
        lock (_gate)
        {
            _shown.Add(null);
        }
    }
}
