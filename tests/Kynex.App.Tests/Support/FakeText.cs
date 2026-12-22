using System.Collections.Generic;
using Kynex.App.Text;

namespace Kynex.App.Tests.Support;

/// <summary>English text for presentation tests that run without the Avalonia resources.</summary>
internal sealed class FakeText : ITextSource
{
    private static readonly Dictionary<string, string> s_text = new(System.StringComparer.Ordinal)
    {
        [TextKey.WEIGHT_KILOGRAMS] = "{0} kg",
        [TextKey.WEIGHT_POUNDS] = "{0} lb",
        [TextKey.DISTANCE_KILOMETRES] = "{0} km",
        [TextKey.DISTANCE_MILES] = "{0} mi",
        [TextKey.VALUE_ABSENT] = "Not recorded",
        [TextKey.SET_WEIGHT_REPS] = "{0} × {1}",
        [TextKey.SET_NUMBER] = "Set {0}",
        [TextKey.HEART_RATE_BPM] = "{0} bpm",
        [TextKey.HEART_RATE_FROM] = "From {0}",
        [TextKey.HEART_RATE_CONNECTING] = "Connecting to {0}",
        [TextKey.HEART_RATE_WAITING] = "Waiting for {0}",
        [TextKey.HEART_RATE_NO_CONTACT] = "No contact on {0}",
        [TextKey.HEART_RATE_STALE] = "No recent reading from {0}",
        [TextKey.HEART_RATE_RECONNECTING] = "Reconnecting to {0}",
        [TextKey.SENSOR_USE] = "Use {0}",
        [TextKey.RECOVERY_STOPPED_AT] = "Kynex stopped recording at {0}.",
        [TextKey.ADD_ACTIVITY_NAME] = "Add {0}",
        [TextKey.SELECT_ACTIVITY_NAME] = "Select {0}",
        [TextKey.HEART_RATE_GAP] = "No heart rate from {0} to {1}. Kynex was not recording.",
        [TextKey.TIME_RANGE] = "{0} to {1}",
        [TextKey.TIME_NEXT_DAY] = "{0} (next day)",
        [TextKey.DELETE_WORKOUT_TITLE] = "Delete the workout of {0} at {1}?",
        [TextKey.COMPLETE_SET] = "Complete set",
        [TextKey.TIMED_START_NO_TIME] = "Start set {0}",
        [TextKey.TIMED_START] = "Start set {0} · {1}",
        [TextKey.TIMED_STOP] = "Stop set {0}",
        [TextKey.TIMED_CANCEL] = "Cancel set {0}",
        [TextKey.TIMED_GET_READY] = "Get ready",
        [TextKey.TIMED_LEFT] = "left",
        [TextKey.TIMED_PAST_TARGET] = "Past the target",
        [TextKey.TIMED_PAUSED] = "Paused",
        [TextKey.TIMED_HELD] = "{0} held",
        [TextKey.TIMED_OVER] = "+{0}",
        [TextKey.TIMED_RING_LEFT] = "{0} seconds left",
        [TextKey.TIMED_RING_LEFT_ONE] = "{0} second left",
        [TextKey.TIMED_RING_OVER] = "{0} seconds over",
        [TextKey.TIMED_RING_OVER_ONE] = "{0} second over",
        [TextKey.TIMED_RING_LEAD_IN] = "Starts in {0} seconds",
        [TextKey.TIMED_RING_LEAD_IN_ONE] = "Starts in {0} second",
        [TextKey.TIMED_NOT_SAVED] = "Set {0} was not saved",
        [TextKey.LEAD_IN_VALUE] = "{0} s",
        [TextKey.SAVING_SET] = "Saving set {0}",
        [TextKey.SAVE_SET] = "Save set {0}",
        [TextKey.SET_IN_PROGRESS] = "{0} · in progress",
        [TextKey.PLANNED_SET_NAME] = "{0}, planned, {1}",
        [TextKey.CHANGED_FROM] = "Changed from {0}",
        [TextKey.CHANGED_FROM_NONE] = "Changed from none",
        [TextKey.UNIT_KILOGRAMS] = "kg",
        [TextKey.UNIT_POUNDS] = "lb",
        [TextKey.EXERCISE_POSITION] = "Exercise {0} of {1}",
        [TextKey.NEXT_ACTIVITY] = "Next: {0}",
        [TextKey.PROGRESS_SETS] = "{0} of {1} sets",
        [TextKey.PROGRESS_SETS_ONE] = "{0} of {1} set",
        [TextKey.CORRECT_SET_NAME] = "Edit {0}, {1}",
        [TextKey.SET_NUMBER_WARM_UP] = "Set {0}, warm-up",
        [TextKey.ZONE_LIMIT_START] = "Zone {0} starts at",
        [TextKey.ZONE_LIMIT_TOP] = "Zone {0} ends at",
        [TextKey.ZONES_ENTERED] = "Maximum {0} bpm, entered",
        [TextKey.ZONES_ESTIMATED] = "Maximum {0} bpm, estimated",
        [TextKey.ZONE_NAME] = "Zone {0}",
        [TextKey.ZONE_OF] = "Zone {0} of {1}",
        [TextKey.ZONE_SHARE] = "{0}%",
        [TextKey.HEART_RATE_DROP] = "−{0} bpm since the set",
        [TextKey.HEART_RATE_RISE] = "+{0} bpm since the set",
        [TextKey.CHART_MINUTES] = "{0} min",
        [TextKey.HEART_RATE_CHART] = "Heart rate chart, {0}",
        [TextKey.HEART_RATE_RANGE] = "{0} to {1} bpm",
        [TextKey.COVERAGE_VALUE] = "{0} of {1} ({2}%)",
        [TextKey.ZONES_FROM_START] = "From the start, maximum {0} bpm",
        [TextKey.ZONES_RECALCULATED] = "Recalculated on {0}, maximum {1} bpm",
        [TextKey.CONFLICT_ROUTINE] = "Routine: {0}",
        [TextKey.LAST_TIME] = "Last time · {0}",
        [TextKey.SET_REPS] = "{0} reps",
        [TextKey.EXERCISE_LATEST] = "Latest · {0}",
        [TextKey.EXERCISE_BEST] = "Best · {0}",
        [TextKey.EXERCISE_RECORD] = "{0} reps · {1}",
        [TextKey.LAST_TIME_GROUP] = "{0} sets of {1}",
        [TextKey.LAST_TIME_GROUP_ONE] = "1 set of {0}",
        [TextKey.LAST_TIME_MORE] = "+{0} more",
        [TextKey.UPDATE_AVAILABLE] = "Kynex {0} is available.",
        [TextKey.UPDATE_TO] = "Update to {0}",
        [TextKey.UPDATE_DOWNLOADING] = "Downloading {0}%",
    };

    public string Get(string key)
    {
        return s_text.TryGetValue(key, out string? value) ? value : "[" + key + "]";
    }

    public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? text)
    {
        return s_text.TryGetValue(key, out text);
    }
}
