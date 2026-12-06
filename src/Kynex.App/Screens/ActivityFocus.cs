using System;

namespace Kynex.App.Screens;

/// <summary>
/// The action of an activity row that takes the keyboard focus after the list shows again. A move or a select makes new
/// rows, so the button that had the focus is gone (AC-060).
/// </summary>
/// <param name="ActivityId">The activity.</param>
/// <param name="Action">The action whose button takes the focus.</param>
internal sealed record ActivityFocus(Guid ActivityId, ActivityAction Action);
