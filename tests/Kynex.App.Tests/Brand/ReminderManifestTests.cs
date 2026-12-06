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
    public void TheReceiverIsNotExportedSoNoOtherAppCanSendTheAlarm()
    {
        string source = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ReminderReceiver.cs"));

        Assert.Contains("Exported = false", source, StringComparison.Ordinal);
        Assert.Contains("PendingIntentFlags.Immutable", source, StringComparison.Ordinal);
    }
}
