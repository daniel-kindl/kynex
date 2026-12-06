using System;
using System.IO;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>
/// AC-023 on the Android host without a device: the manifest declares what the reminders need after a restart, and the
/// receiver listens to each broadcast after which the alarms of the platform are gone or wrong. The device check of a real
/// restart is a separate record.
/// </summary>
public sealed class ReminderManifestTests
{
    [Theory]
    [InlineData("android.permission.POST_NOTIFICATIONS")]
    [InlineData("android.permission.RECEIVE_BOOT_COMPLETED")]
    [InlineData("android.permission.SCHEDULE_EXACT_ALARM")]
    public void TheManifestDeclaresThePermissionThatRemindersNeed(string permission)
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));

        Assert.Contains($"<uses-permission android:name=\"{permission}\" />", manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void TheManifestDoesNotClaimTheAlarmClockPermission()
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));

        Assert.DoesNotContain("USE_EXACT_ALARM", manifest, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Intent.ActionBootCompleted")]
    [InlineData("Intent.ActionMyPackageReplaced")]
    [InlineData("Intent.ActionTimeChanged")]
    [InlineData("Intent.ActionTimezoneChanged")]
    [InlineData("AlarmManager.ActionScheduleExactAlarmPermissionStateChanged")]
    public void TheReceiverListensToEachBroadcastThatLosesOrChangesTheAlarms(string action)
    {
        string source = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ReminderReceiver.cs"));

        Assert.Contains($"        {action},", source, StringComparison.Ordinal);
        Assert.True(source.Split(action, StringSplitOptions.None).Length > 2, $"{action} has a filter but no trigger.");
    }

    [Fact]
    public void TheReceiverHasOneFilterWithFiveActionsAndTheExactAlarmBroadcastRunsTheLaunchCheck()
    {
        string source = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ReminderReceiver.cs"));

        Assert.Equal(1, Count(source, "[IntentFilter("));
        Assert.Contains("AlarmManager.ActionScheduleExactAlarmPermissionStateChanged => ReminderTrigger.Launch", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHostHasOneRequesterForTheNotificationPermissionAndItRefreshesTheWorkoutNotification()
    {
        string platform = Path.Combine(BrandFiles.Host, "Platform");
        string requester = File.ReadAllText(Path.Combine(platform, "ActivityNotificationAccess.cs"));

        Assert.False(File.Exists(Path.Combine(platform, "ActivityReminderAccess.cs")));
        Assert.Contains("IReminderAccess", requester, StringComparison.Ordinal);
        Assert.Equal(1, Count(requester, "RequestPermissions("));
        Assert.Contains("RunOnUiThread", requester, StringComparison.Ordinal);
        Assert.Contains("RecordingService.Running?.Refresh()", requester, StringComparison.Ordinal);
        Assert.Equal(1, Count(File.ReadAllText(Path.Combine(platform, "AppHost.cs")), "ActivityNotificationAccess.REQUEST_CODE"));
    }

    [Fact]
    public void TheNotifierCountsABlockedRemindersChannelAsBlockedBeforeTheDecisionIsStored()
    {
        string notifier = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ReminderNotifier.cs"));
        int blocked = notifier.IndexOf("public bool IsBlocked", StringComparison.Ordinal);
        int show = notifier.IndexOf("public ReminderShowOutcome Show", StringComparison.Ordinal);
        int channel = notifier.IndexOf("private bool ChannelBlocked", StringComparison.Ordinal);

        Assert.InRange(blocked, 0, show);
        Assert.Contains("ChannelBlocked(manager)", notifier[blocked..show], StringComparison.Ordinal);
        Assert.Contains("if (IsBlocked)", notifier[show..channel], StringComparison.Ordinal);
        Assert.Contains("NotificationImportance.None", notifier[channel..], StringComparison.Ordinal);
    }

    [Fact]
    public void TheActivityHasNoEmptyBranchForAnsweredPermissionRequests()
    {
        string activity = File.ReadAllText(Path.Combine(BrandFiles.Host, "MainActivity.cs"));

        Assert.DoesNotContain("A permission request of the app is answered", activity, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReceiverIsNotExportedSoNoOtherAppCanSendTheAlarm()
    {
        string source = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ReminderReceiver.cs"));

        Assert.Contains("Exported = false", source, StringComparison.Ordinal);
        Assert.Contains("PendingIntentFlags.Immutable", source, StringComparison.Ordinal);
    }

    private static int Count(string text, string part)
    {
        return text.Split(part, StringSplitOptions.None).Length - 1;
    }
}
