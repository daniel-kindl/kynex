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
/// On the source of the release: Kynex asks only for the permissions that a feature needs, makes network requests only
/// in the updater and only to GitHub (R23), and writes no raw log line outside its logger and the smoke report. The merged manifest of a device build is a
/// separate record in docs/evidence/release-evidence.md.
/// </summary>
public sealed partial class ReleaseAuditTests
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    /// <summary>Each permission of the app and the feature that needs it. A new permission needs a new row and a reason.</summary>
    private static readonly Dictionary<string, string> Permissions = new(StringComparer.Ordinal)
    {
        ["android.permission.POST_NOTIFICATIONS"] = "the workout notification (R16)",
        ["android.permission.FOREGROUND_SERVICE"] = "recording with the screen off (R16)",
        ["android.permission.VIBRATE"] = "the vibration of the timer alerts (R6, R24)",
        ["android.permission.WAKE_LOCK"] = "a partial wake lock while a timer counts with the screen off (R16, R24)",
        ["android.permission.FOREGROUND_SERVICE_CONNECTED_DEVICE"] = "the foreground service type of the sensor recording (R16)",
        ["android.permission.FOREGROUND_SERVICE_SPECIAL_USE"] = "the foreground service type of the timers in a workout without a sensor (R16)",
        ["android.permission.BLUETOOTH_SCAN"] = "find a heart rate sensor, never for location (R13)",
        ["android.permission.BLUETOOTH_CONNECT"] = "connect to the heart rate sensor (R13)",
        ["android.permission.INTERNET"] = "the update check and the APK download, only to GitHub (R20, R21, R23)",
        ["android.permission.REQUEST_INSTALL_PACKAGES"] = "hand a verified update to the Android installer, which asks the user (R22)",
    };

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

    /// <summary>Only the composition of the updater makes a network client (R23).</summary>
    [Fact]
    public void OnlyTheUpdaterMakesANetworkClient()
    {
        string[] clients = [.. SourceFiles().Where(static file => NetworkClient.IsMatch(File.ReadAllText(file))).Select(Relative).Order(StringComparer.Ordinal)];

        Assert.Equal(["src/Kynex.Android/Platform/UpdateHost.cs"], clients);
    }

    /// <summary>The only web addresses in the code are the GitHub API and the release download host, in the updater (R23).</summary>
    [Fact]
    public void OnlyTheUpdaterHasAWebAddressAndItIsGitHub()
    {
        // The AXAML files have the XML namespace addresses, so only the code files are checked.
        (string File, string Host)[] addresses = [.. SourceFiles()
            .Where(static file => file.EndsWith(".cs", StringComparison.Ordinal))
            .SelectMany(static file => WebAddress.Matches(File.ReadAllText(file)).Select(match => (File: Relative(file), Host: match.Groups["host"].Value)))
            .Where(static address => !address.Host.StartsWith("http://schemas.", StringComparison.Ordinal))
            .Distinct()
            .Order()];

        Assert.Equal(
            [("src/Kynex.Infrastructure/Updates/GitHubUpdateSource.cs", "https://api.github.com")],
            addresses);
    }

    /// <summary>
    /// The Android logger writes the app events, which carry no health values. The smoke report writes only the check
    /// outcomes and the PERF-001 times of the smoke build. The timer files log the cue names, the ringer mode and the thread,
    /// with no set value, for the device run of R16. No other file writes a log line.
    /// </summary>
    [Fact]
    public void OnlyTheLoggerAndTheSmokeReportWriteARawLogLine()
    {
        string[] writers = [.. SourceFiles().Where(static file => RawLog.IsMatch(File.ReadAllText(file))).Select(Relative).Order(StringComparer.Ordinal)];

        Assert.Equal(
            [
                "src/Kynex.Android/Platform/AndroidLogger.cs",
                "src/Kynex.Android/Platform/AndroidTimerCues.cs",
                "src/Kynex.Android/Platform/TimerTicker.cs",
                "src/Kynex.Android/Smoke/SmokeReport.cs",
                "src/Kynex.Android/Smoke/TimerRun.cs",
            ],
            writers);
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

    [GeneratedRegex(@"new\s+(HttpClient|SocketsHttpHandler|HttpClientHandler)\b|\b(HttpClient|SocketsHttpHandler|HttpClientHandler)\s+\w+\s*=\s*new\s*\(|HttpURLConnection|Java\.Net\.URL\b", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NetworkClient { get; }

    [GeneratedRegex("\"(?<host>https?://[^\"/]+)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebAddress { get; }

    [GeneratedRegex(@"Console\.(Write|WriteLine|Error|Out)\b|Debug\.Write|Trace\.Write|Android\.Util\.Log\b|\bLog\.(Info|Debug|Warn|Error|Verbose|Wtf|WriteLine|Println)\s*\(", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RawLog { get; }
}
