using System;
using System.IO;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>
/// The Android host asks for the notification permission for the workout notification only. Kynex has no reminder, so
/// the manifest has no boot permission and no alarm permission.
/// </summary>
public sealed class NotificationManifestTests
{
    [Fact]
    public void TheManifestDeclaresTheNotificationPermission()
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));

        Assert.Contains("<uses-permission android:name=\"android.permission.POST_NOTIFICATIONS\" />", manifest, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("RECEIVE_BOOT_COMPLETED")]
    [InlineData("SCHEDULE_EXACT_ALARM")]
    [InlineData("USE_EXACT_ALARM")]
    public void TheManifestHasNoBootOrAlarmPermission(string permission)
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));

        Assert.DoesNotContain(permission, manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHostHasOneRequesterForTheNotificationPermissionAndItRefreshesTheWorkoutNotification()
    {
        string platform = Path.Combine(BrandFiles.Host, "Platform");
        string requester = File.ReadAllText(Path.Combine(platform, "ActivityNotificationAccess.cs"));

        Assert.Equal(1, Count(requester, "RequestPermissions("));
        Assert.Contains("RunOnUiThread", requester, StringComparison.Ordinal);
        Assert.Contains("RecordingService.Running?.Refresh()", requester, StringComparison.Ordinal);
        Assert.Equal(1, Count(File.ReadAllText(Path.Combine(platform, "AppHost.cs")), "ActivityNotificationAccess.REQUEST_CODE"));
    }

    [Fact]
    public void TheActivityHasNoEmptyBranchForAnsweredPermissionRequests()
    {
        string activity = File.ReadAllText(Path.Combine(BrandFiles.Host, "MainActivity.cs"));

        Assert.DoesNotContain("A permission request of the app is answered", activity, StringComparison.Ordinal);
    }

    private static int Count(string text, string part)
    {
        return text.Split(part, StringSplitOptions.None).Length - 1;
    }
}
