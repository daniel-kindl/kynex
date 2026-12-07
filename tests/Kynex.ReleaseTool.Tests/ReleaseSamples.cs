using System.Globalization;
using System.Linq;
using System.Text;

namespace Kynex.ReleaseTool.Tests;

/// <summary>Synthetic output of aapt2 and apksigner, in the form of build tools 36.</summary>
internal static class ReleaseSamples
{
    public static string Badging(string packageName, long versionCode, string versionName, int minSdk = 36, string abis = "'arm64-v8a' 'x86_64'")
    {
        string package = string.Create(CultureInfo.InvariantCulture, $"package: name='{packageName}' versionCode='{versionCode}' versionName='{versionName}'");
        string sdk = string.Create(CultureInfo.InvariantCulture, $"minSdkVersion:'{minSdk}'");
        return package + " platformBuildVersionName='17' platformBuildVersionCode='37' compileSdkVersion='37' compileSdkVersionCodename='17'\n"
            + sdk + "\n"
            + "targetSdkVersion:'37'\n"
            + "uses-permission: name='android.permission.INTERNET'\n"
            + "application-label:'Kynex'\n"
            + "native-code: " + abis + "\n";
    }

    public static string Signers(params string[] certificates)
    {
        StringBuilder text = new();
        foreach ((string certificate, int index) in certificates.Select(static (certificate, index) => (certificate, index + 1)))
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"Signer #{index} certificate DN: CN=Kynex Test, O=Synthetic\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"Signer #{index} certificate SHA-256 digest: {certificate}\n");
            _ = text.Append(CultureInfo.InvariantCulture, $"Signer #{index} certificate SHA-1 digest: {new string('1', 40)}\n");
        }

        return text.ToString();
    }
}
