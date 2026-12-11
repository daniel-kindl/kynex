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
        [TextKey.SCHEDULE_REMINDER_AT] = "Reminder at {0}",
        [TextKey.SCHEDULE_NO_REMINDER] = "No reminder",
        [TextKey.SCHEDULE_NEXT] = "Next: {0}",
        [TextKey.SCHEDULE_SKIPPED] = "Skipped on {0}",
        [TextKey.SCHEDULE_DONE] = "Done on {0}",
        [TextKey.SCHEDULE_SKIP] = "Skip next",
        [TextKey.SCHEDULE_UNSKIP] = "Undo skip",
        [TextKey.SCHEDULE_CHOOSE_ROUTINE] = "Choose a routine for {0}",
        [TextKey.SCHEDULE_CHOOSE_DAY] = "Move {0} to",
        [TextKey.SCHEDULE_SET_TIME] = "Reminder time of {0}",
        [TextKey.SCHEDULE_REMOVE_TITLE] = "Remove {0} from the schedule?",
        [TextKey.REMINDERS_ON] = "Reminders are on",
        [TextKey.REMINDERS_OFF] = "Reminders are off",
        [TextKey.REMINDERS_TURN_ON] = "Turn reminders on",
        [TextKey.REMINDERS_TURN_OFF] = "Turn reminders off",
        [TextKey.REMINDERS_BLOCKED] = "Notifications are off for Kynex.",
        [TextKey.REMINDERS_ALARM_REJECTED] = "The alarm of the next reminder was not set.",
        [TextKey.SCHEDULE_ADD_NAME] = "Add routine on {0}",
        [TextKey.SCHEDULE_MOVE_NAME] = "Move {0}",
        [TextKey.SCHEDULE_TIME_NAME] = "Time of the reminder for {0}",
        [TextKey.SCHEDULE_SKIP_NAME] = "Skip next {0} on {1}",
        [TextKey.SCHEDULE_UNSKIP_NAME] = "Undo skip of {0} on {1}",
        [TextKey.SCHEDULE_REMOVE_NAME] = "Remove {0} from {1}",
        [TextKey.SCHEDULE_TIME_INVALID] = "Type a time from 00:00 to 23:59.",
        [TextKey.SCHEDULE_DUPLICATE] = "This routine is already on this weekday.",
        [TextKey.SCHEDULE_REMOVE_MESSAGE] = "Kynex keeps the routine and your workouts.",
        [TextKey.SCHEDULE_CONFIRM_REMOVE] = "Remove",
        [TextKey.TIME_RANGE] = "{0} to {1}",
        [TextKey.TIME_NEXT_DAY] = "{0} (next day)",
        [TextKey.DELETE_WORKOUT_TITLE] = "Delete the workout of {0} at {1}?",
        [TextKey.SET_NUMBER_WARM_UP] = "Set {0}, warm-up",
        [TextKey.ZONE_LIMIT_START] = "Zone {0} starts at",
        [TextKey.ZONE_LIMIT_TOP] = "Zone {0} ends at",
        [TextKey.ZONES_ENTERED] = "Maximum {0} bpm, entered",
        [TextKey.ZONES_ESTIMATED] = "Maximum {0} bpm, estimated",
        [TextKey.ZONE_NAME] = "Zone {0}",
        [TextKey.HEART_RATE_RANGE] = "{0} to {1} bpm",
        [TextKey.COVERAGE_VALUE] = "{0} of {1} ({2}%)",
        [TextKey.ZONES_FROM_START] = "From the start, maximum {0} bpm",
        [TextKey.ZONES_RECALCULATED] = "Recalculated on {0}, maximum {1} bpm",
        [TextKey.PROGRESS_SUMMARY] = "{0} workouts, {1}",
        [TextKey.VOLUME_KILOGRAMS] = "{0} kg × reps",
        [TextKey.VOLUME_POUNDS] = "{0} lb × reps",
        [TextKey.CHART_SUMMARY] = "{0}, workouts {1}, lowest {2} on {3}, highest {4} on {5}, newest {6}",
        [TextKey.CHART_MISSING] = "{0} workouts have no value",
        [TextKey.CHART_BAR_NAME] = "{0}: {1}",
        [TextKey.RECORD_VALUE] = "{0} on {1}",
        [TextKey.RECORD_HEAVIEST_FOR_REPETITIONS] = "Heaviest for {0} reps",
        [TextKey.RECORD_LEAST_ASSISTANCE] = "Least assistance for {0} reps",
        [TextKey.RECORD_HEAVIEST_FOR_REPETITIONS_ONE] = "Heaviest for {0} rep",
        [TextKey.RECORD_LEAST_ASSISTANCE_ONE] = "Least assistance for {0} rep",
        [TextKey.MUSCLE_SHARE] = "{0} ({1}%)",
        [TextKey.PROGRESS_COMPARISON] = "Newest {0}, before {1}",
        [TextKey.PROGRESS_ZONE_COVERAGE] = "Workouts with zone times: {0} of {1}",
        [TextKey.CONFLICT_ROUTINE] = "Routine: {0}",
        [TextKey.UPDATE_INSTALLED_REVOKED_OFFER] = "Withdrawn, download {0}",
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
