using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>UPD-001 step 5: the APK request and the resume with a strong validator.</summary>
public sealed class GitHubApkSourceTests : IAsyncDisposable
{
    private readonly ApkSourceHarness _h = new();

    public ValueTask DisposeAsync()
    {
        return _h.DisposeAsync();
    }

    [Fact]
    public async Task AFullRequestFollowsTheRedirectAndStreamsTheBodyAsync()
    {
        ApkResponse response = await _h.OpenAsync();

        Assert.Equal(ApkResponseStatus.Full, response.Status);
        Assert.Equal(_h.EntityTag, response.Headers.EntityTag);
        Assert.True(response.Headers.HasStrongEntityTag);
        Assert.Equal(_h.Apk.Length, response.Headers.Length);
        Assert.Equal(_h.Apk, await ApkSourceHarness.ReadAllAsync(response.Body!));
        Assert.Equal(2, _h.GitHub.Requests.Count);
        Assert.All(_h.GitHub.Requests, request =>
        {
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.Null(request.Headers.Range);
            Assert.Equal("application/octet-stream", request.Headers.Accept.Single().MediaType);
        });
    }

    [Fact]
    public async Task AResumeSendsTheRangeAndTheValidatorOnEachHopAsync()
    {
        ApkResponse response = await _h.OpenAsync(new ApkRange(40_000, _h.EntityTag));

        Assert.Equal(ApkResponseStatus.Partial, response.Status);
        Assert.Equal(40_000, response.Headers.RangeStart);
        Assert.Equal(_h.Apk.Length - 1, response.Headers.RangeEnd);
        Assert.Equal(_h.Apk.Length, response.Headers.RangeTotal);
        Assert.Equal(_h.Apk[40_000..], await ApkSourceHarness.ReadAllAsync(response.Body!));
        Assert.Equal(2, _h.GitHub.Requests.Count);
        Assert.All(_h.GitHub.Requests, request =>
        {
            Assert.Equal(40_000, request.Headers.Range!.Ranges.Single().From);
            Assert.Null(request.Headers.Range.Ranges.Single().To);
            Assert.Equal(_h.EntityTag, request.Headers.IfRange!.EntityTag!.ToString());
        });
    }

    [Fact]
    public async Task AChangedFileAnswersWithTheFullBodyAsync()
    {
        ApkResponse response = await _h.OpenAsync(new ApkRange(40_000, "\"old\""));

        Assert.Equal(ApkResponseStatus.Full, response.Status);
        Assert.Equal(_h.Apk, await ApkSourceHarness.ReadAllAsync(response.Body!));
    }

    [Fact]
    public async Task ARangeAfterTheEndIsNotSatisfiableAsync()
    {
        ApkResponse response = await _h.OpenAsync(new ApkRange(_h.Apk.Length, _h.EntityTag));

        Assert.Equal(ApkResponseStatus.RangeNotSatisfiable, response.Status);
        Assert.Null(response.Body);
    }
}
