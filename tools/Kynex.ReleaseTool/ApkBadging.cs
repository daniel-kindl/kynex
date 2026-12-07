using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kynex.ReleaseTool;

/// <summary>The APK facts that "aapt2 dump badging" prints.</summary>
/// <param name="PackageName">The application ID.</param>
/// <param name="VersionCode">The Android version code.</param>
/// <param name="VersionName">The version name.</param>
/// <param name="MinSdk">The minimum SDK level.</param>
/// <param name="Abis">The ABIs of the native code, in ordinal order.</param>
internal sealed partial record ApkBadging(string PackageName, long VersionCode, string VersionName, int MinSdk, IReadOnlyList<string> Abis)
{
    /// <summary>Reads the output of "aapt2 dump badging".</summary>
    /// <param name="text">The output.</param>
    /// <returns>The facts, or null when a fact is missing.</returns>
    public static ApkBadging? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Match package = PackagePattern.Match(text);
        Match minSdk = MinSdkPattern.Match(text);
        Match abis = AbiLinePattern.Match(text);
        if (!package.Success || !minSdk.Success || !abis.Success
            || !long.TryParse(package.Groups["code"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out long versionCode)
            || !int.TryParse(minSdk.Groups["sdk"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int sdk))
        {
            return null;
        }

        string[] names = [.. AbiPattern.Matches(abis.Groups["abis"].Value).Select(static abi => abi.Groups["abi"].Value).Order(StringComparer.Ordinal)];
        return names.Length == 0 ? null : new ApkBadging(package.Groups["name"].Value, versionCode, package.Groups["version"].Value, sdk, names);
    }

    [GeneratedRegex(@"^package: name='(?<name>[^']+)' versionCode='(?<code>[^']*)' versionName='(?<version>[^']+)'", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PackagePattern { get; }

    [GeneratedRegex(@"^minSdkVersion:'(?<sdk>[0-9]+)'", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MinSdkPattern { get; }

    [GeneratedRegex(@"^native-code:(?<abis>.*)$", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AbiLinePattern { get; }

    [GeneratedRegex(@"'(?<abi>[^']+)'", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AbiPattern { get; }
}
