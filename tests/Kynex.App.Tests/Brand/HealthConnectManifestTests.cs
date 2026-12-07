using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>
/// HC-001 and AC-032 on the Android host without a device: the manifest declares only the Health Connect permissions that
/// the specification allows, Health Connect can open the privacy rationale, and the adapter changes only the records of
/// Kynex. A call keeps its receiver until Health Connect answers. With no permission prompt, the access opens the Health
/// Connect permissions of Kynex. The device read-back checks are a separate record.
/// </summary>
public sealed partial class HealthConnectManifestTests
{
    private static readonly string[] s_allowed =
    [
        "android.permission.health.READ_EXERCISE",
        "android.permission.health.WRITE_EXERCISE",
        "android.permission.health.READ_HEART_RATE",
        "android.permission.health.WRITE_HEART_RATE",
    ];

    [Fact]
    public void TheManifestDeclaresOnlyTheAllowedHealthConnectPermissions()
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));

        string[] declared = [.. HealthPermission.Matches(manifest).Select(static match => match.Groups["name"].Value).Order(StringComparer.Ordinal)];

        Assert.Equal(s_allowed.Order(StringComparer.Ordinal), declared, StringComparer.Ordinal);
    }

    [Fact]
    public void HealthConnectCanOpenThePrivacyRationaleOfTheApp()
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));
        string activity = File.ReadAllText(Path.Combine(BrandFiles.Host, "MainActivity.cs"));
        string request = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityRequests.cs"));

        Assert.Contains("android:permission=\"android.permission.START_VIEW_PERMISSION_USAGE\"", manifest, StringComparison.Ordinal);
        Assert.Contains("<category android:name=\"android.intent.category.HEALTH_PERMISSIONS\" />", manifest, StringComparison.Ordinal);
        Assert.Contains("\"android.intent.action.VIEW_PERMISSION_USAGE\"", request, StringComparison.Ordinal);
        Assert.Contains("app.RequestHealthPrivacy();", request, StringComparison.Ordinal);
        Assert.Contains("ActivityRequests.IsHealthPrivacy(Intent)", activity, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePrivacyRationaleAndTheHealthConnectScreensStayOutOfTheKynexTask()
    {
        string activity = File.ReadAllText(Path.Combine(BrandFiles.Host, "MainActivity.cs"));
        string request = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityRequests.cs"));
        string access = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityHealthConnectAccess.cs"));

        // Issue #71: a launch from the launcher clears the task down to Home.
        Assert.Contains("ClearTaskOnLaunch = true,", activity, StringComparison.Ordinal);

        // The alias that Health Connect starts shows only the privacy screen and closes on Back. It never becomes the
        // activity of the permission requests, and Android does not restore it after a process end.
        Assert.Matches(PrivacyOnlyStart, activity);
        Assert.Matches(RestoredPrivacyFinishes, activity);
        Assert.Contains("app.Left += (_, _) => activity.Finish();", request, StringComparison.Ordinal);
        Assert.Matches(AttachOnResume, activity);

        // The Health Connect settings open in the task of Health Connect.
        Assert.Contains("_ = intent.AddFlags(ActivityFlags.NewTask);", access, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHealthConnectRequestShowsInItsOwnTaskThatIsNotInRecents()
    {
        string access = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityHealthConnectAccess.cs"));
        string host = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "HealthPermissionActivity.cs"));

        // Issue #71: Android puts a permission request in the task of the activity that asks. After a force-stop, the
        // request then became the root of the Kynex task. The access asks through its own activity in a separate task.
        Assert.Matches(RequestInOwnTask, access);
        Assert.DoesNotContain("RequestPermissions(", access, StringComparison.Ordinal);

        Assert.Contains("TaskAffinity = \":health\",", host, StringComparison.Ordinal);
        Assert.Contains("ExcludeFromRecents = true,", host, StringComparison.Ordinal);
        Assert.Contains("Exported = false,", host, StringComparison.Ordinal);
        Assert.Matches(AskOnlyOnFirstCreate, host);
        Assert.Matches(AnswerThenFinish, host);
        Assert.Matches(FinishWhenNothingWaits, host);
    }

    [Fact]
    public void ARequestThatTheUserLeftEndsWhenTheAppComesToTheFrontAgain()
    {
        string access = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityHealthConnectAccess.cs"));
        string requests = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityRequests.cs"));

        // Issue #71: the request task is not in the recent apps. When the user leaves the request and opens Kynex again,
        // or the process of the request activity ends, no answer comes. The waiting request then ends with the answer
        // that the permission states give, so Connect works again, and the next request clears the old request task.
        Assert.Contains("HealthConnectHost.Access.Returned();", OnResumed.Match(requests).Value, StringComparison.Ordinal);
        Assert.Matches(ReturnedAnswers, access);
    }

    [Fact]
    public void TheAdapterChangesOnlyRecordsOfKynexByTheirClientRecordId()
    {
        string platform = Path.Combine(BrandFiles.Host, "Platform");
        string adapter = string.Concat(Directory.GetFiles(platform, "Health*.cs").Order(StringComparer.Ordinal).Select(File.ReadAllText));

        Assert.Contains("RecordIdFilter.FromClientRecordId(", adapter, StringComparison.Ordinal);
        Assert.DoesNotContain("RecordIdFilter.FromId(", adapter, StringComparison.Ordinal);
        Assert.DoesNotContain(".UpdateRecords(", adapter, StringComparison.Ordinal);
        Assert.Equal(1, Count(adapter, ".DeleteRecords("));
        Assert.DoesNotContain("TimeRangeFilter, ", adapter, StringComparison.Ordinal);
    }

    [Fact]
    public void AReceiverStaysAliveUntilHealthConnectAnswersAndCanTakeALateAnswer()
    {
        string call = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "HealthConnectCall.cs"));

        // A wait that ends by its timeout must not release the receiver, because Health Connect can still answer.
        Assert.DoesNotContain("using Receiver", call, StringComparison.Ordinal);
        Assert.Equal(1, Count(call, "Dispose();"));
        Assert.Contains("private sealed class Receiver : Java.Lang.Object, IOutcomeReceiver", call, StringComparison.Ordinal);
        Assert.Contains("public Receiver(IntPtr handle, JniHandleOwnership transfer)", call, StringComparison.Ordinal);
        Assert.Equal(3, Count(call, "Release();"));

        // A Java exception of the call itself also becomes a failure category, and each exception releases the receiver.
        Assert.Matches(StartInsideTry, call);
        Assert.Matches(ReleaseOnEachException, call);
    }

    [Fact]
    public void WithNoPromptTheAccessOpensTheHealthConnectHomeSettingsAndSurvivesARefusal()
    {
        string access = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityHealthConnectAccess.cs"));

        // MANAGE_HEALTH_PERMISSIONS needs GRANT_RUNTIME_PERMISSIONS on Android 15 and later, which no normal app holds. The
        // exported Health Connect activity for HEALTH_HOME_SETTINGS needs no permission.
        Assert.DoesNotContain("ActionManageHealthPermissions", access, StringComparison.Ordinal);
        Assert.Contains("\"android.health.connect.action.HEALTH_HOME_SETTINGS\"", access, StringComparison.Ordinal);
        Assert.Contains("catch (Java.Lang.Exception)", access, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAccessDecidesTheNoPromptCaseBeforeTheRequestAndNeverAfterIt()
    {
        string access = File.ReadAllText(Path.Combine(BrandFiles.Host, "Platform", "ActivityHealthConnectAccess.cs"));

        // Issue #72: a deny removes the rationale, so the answer after a request must not read it. The access asks the rule
        // before the request, and keeps the record of each permission that had a rationale across a process end.
        Assert.Matches(NoPromptBeforeRequest, access);
        Assert.Contains("HealthPermissionRule.AnswerAfterRequest(ReadStates(activity))", access, StringComparison.Ordinal);
        Assert.DoesNotContain("HealthPermissionAnswer.NoPrompt", Answered.Match(access).Value, StringComparison.Ordinal);
        Assert.Contains("GetSharedPreferences(", access, StringComparison.Ordinal);
        Assert.Equal(1, Count(access, "ShouldShowRequestPermissionRationale("));

        // The record is read, changed only by the rule and saved, before and after each request.
        Assert.Contains("preferences?.GetBoolean(RATIONALE_BEFORE + permission, defValue: false) == true", access, StringComparison.Ordinal);
        Assert.Contains("PutBoolean(RATIONALE_BEFORE + permission, HealthPermissionRule.Record(state))", access, StringComparison.Ordinal);
        Assert.Contains("editor?.Apply();", access, StringComparison.Ordinal);
        Assert.Equal(2, Count(access, "ReadStates(activity)"));
    }

    [Fact]
    public void TheHealthConnectRequestHasItsOwnRequestCode()
    {
        string platform = Path.Combine(BrandFiles.Host, "Platform");
        int[] codes =
        [
            .. Directory.GetFiles(platform, "Activity*Access.cs")
                .Select(File.ReadAllText)
                .Select(static source => int.Parse(RequestCode.Match(source).Groups["code"].Value, System.Globalization.CultureInfo.InvariantCulture)),
        ];

        Assert.Equal(3, codes.Length);
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    private static int Count(string text, string part)
    {
        return text.Split(part, StringSplitOptions.None).Length - 1;
    }

    [GeneratedRegex("<uses-permission android:name=\"(?<name>android\\.permission\\.health\\.[A-Z_]+)\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HealthPermission { get; }

    [GeneratedRegex("REQUEST_CODE = (?<code>[0-9]+);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RequestCode { get; }

    [GeneratedRegex(@"try\s*\{\s*Task<ReceivedOutcome> outcome = Receiver\.Start\(call\);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex StartInsideTry { get; }

    [GeneratedRegex(@"catch\s*\{\s*receiver\.Release\(\);\s*throw;", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReleaseOnEachException { get; }

    [GeneratedRegex(@"if \(privacyOnly\)\s*\{\s*ActivityRequests\.LaunchHealthPrivacy\(this, app\);\s*\}\s*else\s*\{\s*AppHost\.Attach\(this\);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PrivacyOnlyStart { get; }

    [GeneratedRegex(@"if \(privacyOnly && savedInstanceState is not null\)\s*\{\s*Finish\(\);\s*return;\s*\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RestoredPrivacyFinishes { get; }

    [GeneratedRegex(@"protected override void OnResume\(\)[\s\S]*?if \(_app is not null && !_privacyOnly\)\s*\{\s*(?://[^\n]*\s*)*AppHost\.Attach\(this\);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AttachOnResume { get; }

    [GeneratedRegex(@"using Intent intent = new\(activity, typeof\(HealthPermissionActivity\)\);\s*_ = intent\.AddFlags\(ActivityFlags\.NewTask \| ActivityFlags\.ClearTask\);\s*activity\.StartActivity\(intent\);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RequestInOwnTask { get; }

    [GeneratedRegex(@"if \(savedInstanceState is null\)\s*\{\s*_asked = true;\s*RequestPermissions\(HealthConnectPermissions\.Requested, ActivityHealthConnectAccess\.REQUEST_CODE\);\s*\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AskOnlyOnFirstCreate { get; }

    [GeneratedRegex(@"OnRequestPermissionsResult\([\s\S]*?_ = HealthConnectHost\.Answered\(requestCode\);\s*Finish\(\);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AnswerThenFinish { get; }

    [GeneratedRegex(@"protected override void OnResume\(\)\s*\{\s*base\.OnResume\(\);\s*if \(!_asked\)\s*\{\s*Finish\(\);\s*\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FinishWhenNothingWaits { get; }

    [GeneratedRegex(@"public static void OnResumed\([\s\S]*?\n    \}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OnResumed { get; }

    [GeneratedRegex(@"public void Returned\(\)\s*\{\s*if \(_pending is not null\)\s*\{\s*Answered\(\);\s*\}\s*\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReturnedAnswers { get; }

    [GeneratedRegex(@"if \(!HealthPermissionRule\.ShowsRequest\(ReadStates\(activity\)\)\)\s*\{\s*return Task\.FromResult\(HealthPermissionAnswer\.NoPrompt\);\s*\}[\s\S]*?typeof\(HealthPermissionActivity\)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NoPromptBeforeRequest { get; }

    [GeneratedRegex(@"public void Answered\(\)[\s\S]*?\n    \}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Answered { get; }
}
