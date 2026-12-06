using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Kynex.Tests.Updates;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>Finds the requests for the APK of the synthetic release 1.2.0 on the fake GitHub.</summary>
internal static class ApkRequests
{
    private static string Download => FakeGitHub.DownloadUri("v1.2.0", MetadataFixtures.ApkName("1.2.0"));

    private static string Asset => FakeGitHub.ASSET_HOST + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Download)));

    public static bool IsApk(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return string.Equals(request.RequestUri!.AbsoluteUri, Download, StringComparison.Ordinal) || IsAsset(request);
    }

    public static bool IsAsset(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.RequestUri!.AbsoluteUri.StartsWith(Asset, StringComparison.Ordinal);
    }
}
