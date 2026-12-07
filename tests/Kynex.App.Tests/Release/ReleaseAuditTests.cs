using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Kynex.App.Tests.Brand;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Release;

/// <summary>
/// AC-036 and AC-028 on the source of the release: Kynex asks only for the permissions that a feature needs, talks only
/// to GitHub for updates, and writes no raw log line outside its logger and the smoke report. The merged manifest of a device build is a
/// separate record in docs/evidence/release-evidence.md.
/// </summary>
public sealed partial class ReleaseAuditTests
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    /// <summary>Each permission of the app and the feature that needs it. A new permission needs a new row and a reason.</summary>
    private static readonly Dictionary<string, string> Permissions = new(StringComparer.Ordinal)
    {
        ["android.permission.INTERNET"] = "update check and APK download from GitHub (R-044, R-046)",
        ["android.permission.ACCESS_NETWORK_STATE"] = "the download job waits for a network (R-046)",
        ["android.permission.RUN_USER_INITIATED_JOBS"] = "the user-initiated download job (R-046)",
        ["android.permission.REQUEST_INSTALL_PACKAGES"] = "the user installs a verified update (R-048)",
        ["android.permission.POST_NOTIFICATIONS"] = "the workout, reminder and update notifications (R-019, R-023, R-045)",
        ["android.permission.RECEIVE_BOOT_COMPLETED"] = "the reminders survive a restart (R-023)",
        ["android.permission.SCHEDULE_EXACT_ALARM"] = "a reminder at the chosen time (R-023)",
        ["android.permission.FOREGROUND_SERVICE"] = "recording with the screen off (R-018)",
        ["android.permission.FOREGROUND_SERVICE_CONNECTED_DEVICE"] = "the foreground service type of the sensor recording (R-018)",
        ["android.permission.BLUETOOTH_SCAN"] = "find a heart rate sensor, never for location (R-014)",
        ["android.permission.BLUETOOTH_CONNECT"] = "connect to the heart rate sensor (R-014)",
        ["android.permission.health.READ_EXERCISE"] = "read the workouts in Health Connect (R-031, R-032)",
        ["android.permission.health.WRITE_EXERCISE"] = "write a workout to Health Connect (R-030)",
        ["android.permission.health.READ_HEART_RATE"] = "read the heart rate records in Health Connect (R-031, R-032)",
        ["android.permission.health.WRITE_HEART_RATE"] = "write the heart rate of a workout (R-030)",
    };

    private static readonly string[] AllowedHosts = ["https://github.com", "https://api.github.com"];

    [Fact]
    public void TheAppAsksOnlyForTheListedPermissions()
    {
        XElement manifest = XDocument.Load(Path.Combine(BrandFiles.Host, "AndroidManifest.xml")).Root!;
        string[] asked = [.. manifest.Elements("uses-permission").Select(static permission => (string)permission.Attribute(Android + "name")!).Order(StringComparer.Ordinal)];

        Assert.Equal(Permissions.Keys.Order(StringComparer.Ordinal), asked, StringComparer.Ordinal);
        Assert.DoesNotContain(asked, static name => name.Contains("LOCATION", StringComparison.Ordinal));
    }

    [Fact]
    public void TheBluetoothScanNeverDerivesALocation()
    {
        XElement scan = XDocument.Load(Path.Combine(BrandFiles.Host, "AndroidManifest.xml")).Root!
            .Elements("uses-permission")
            .Single(static permission => string.Equals((string?)permission.Attribute(Android + "name"), "android.permission.BLUETOOTH_SCAN", StringComparison.Ordinal));

        Assert.Equal("neverForLocation", (string?)scan.Attribute(Android + "usesPermissionFlags"));
    }

    [Fact]
    public void OnlyTheUpdaterMakesANetworkClient()
    {
        string[] clients = [.. SourceFiles().Where(static file => NetworkClient.IsMatch(File.ReadAllText(file))).Select(Relative).Order(StringComparer.Ordinal)];

        Assert.All(clients, static file => Assert.StartsWith("src/Kynex.Infrastructure/Updates/", file, StringComparison.Ordinal));
        Assert.NotEmpty(clients);
    }

    [Fact]
    public void EachWebAddressIsAGitHubHost()
    {
        string[] hosts = [.. SourceFiles()
            .SelectMany(static file => WebAddress.Matches(File.ReadAllText(file)).Select(static match => match.Groups["host"].Value))
            .Where(static host => !host.StartsWith("http://schemas.", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

        Assert.Equal(AllowedHosts.Order(StringComparer.Ordinal), hosts, StringComparer.Ordinal);
    }

    /// <summary>
    /// The Android logger writes the app events, which carry no health values. The smoke report writes only the check
    /// outcomes and the PERF-001 times of the smoke build. No other file writes a log line.
    /// </summary>
    [Fact]
    public void OnlyTheLoggerAndTheSmokeReportWriteARawLogLine()
    {
        string[] writers = [.. SourceFiles().Where(static file => RawLog.IsMatch(File.ReadAllText(file))).Select(Relative).Order(StringComparer.Ordinal)];

        Assert.Equal(["src/Kynex.Android/Platform/AndroidLogger.cs", "src/Kynex.Android/Smoke/SmokeReport.cs"], writers);
    }

    private static IEnumerable<string> SourceFiles()
    {
        string source = Path.Combine(RepositoryFiles.Root, "src");
        return Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(static file => (file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".axaml", StringComparison.Ordinal))
                && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    private static string Relative(string file)
    {
        return Path.GetRelativePath(RepositoryFiles.Root, file).Replace(Path.DirectorySeparatorChar, '/');
    }

    [GeneratedRegex(@"new\s+(HttpClient|SocketsHttpHandler|HttpClientHandler)\b|HttpURLConnection|Java\.Net\.URL\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NetworkClient { get; }

    [GeneratedRegex("\"(?<host>https?://[^\"/]+)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebAddress { get; }

    [GeneratedRegex(@"Console\.(Write|WriteLine|Error|Out)\b|Debug\.Write|Trace\.Write|Android\.Util\.Log\b|\bLog\.(Info|Debug|Warn|Error|Verbose|Wtf|WriteLine|Println)\s*\(", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RawLog { get; }
}
