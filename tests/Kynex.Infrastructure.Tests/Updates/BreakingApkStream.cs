using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>An APK body that throws an <see cref="IOException"/> after a number of bytes, as a lost connection does.</summary>
/// <param name="bytes">The APK.</param>
/// <param name="limit">The bytes to send before the failure.</param>
internal sealed class BreakingApkStream(byte[] bytes, int limit) : Stream
{
    private int _position;

    public static HttpResponseMessage Response(byte[] apk, int limit)
    {
        ArgumentNullException.ThrowIfNull(apk);
        HttpResponseMessage response = new(HttpStatusCode.OK) { Content = new StreamContent(new BreakingApkStream(apk, limit)) };
        response.Headers.ETag = EntityTagHeaderValue.Parse(FakeGitHub.StrongTag(apk));
        response.Content.Headers.ContentLength = apk.Length;
        return response;
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_position >= limit)
        {
            throw new IOException("synthetic connection reset");
        }

        int read = Math.Min(count, limit - _position);
        Array.Copy(bytes, _position, buffer, offset, read);
        _position += read;
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
