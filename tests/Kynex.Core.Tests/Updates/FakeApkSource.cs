using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// An in-memory APK server. With no script it acts as a correct server: a range with the current entity tag gets a 206,
/// any other request gets the whole file. A script answers the next requests in order.
/// </summary>
/// <param name="content">The file.</param>
internal sealed class FakeApkSource(byte[] content) : IApkSource
{
    public const string ENTITY_TAG = "\"apk-1\"";

    private readonly Queue<Func<ApkRange?, CancellationToken, ApkResponse>> _script = new();

    public byte[] Content { get; set; } = content;

    public string? EntityTag { get; set; } = ENTITY_TAG;

    public List<ApkRange?> Requests { get; } = [];

    public void Then(Func<ApkRange?, CancellationToken, ApkResponse> answer)
    {
        _script.Enqueue(answer);
    }

    public void ThenFail(RetryCategory failure, TimeSpan? retryAfter = null)
    {
        Then((_, _) => ApkResponse.Failed(failure, retryAfter));
    }

    public void ThenBreakAfter(long bytes, Action? atLimit = null)
    {
        Then((range, token) =>
        {
            ApkResponse correct = Answer(range);
            return Wrap(correct, new BreakingStream(correct.Body!, bytes, atLimit, token));
        });
    }

    /// <summary>The next answer sends the bytes up to a limit, signals <paramref name="reached"/>, and waits for <paramref name="release"/>.</summary>
    /// <param name="bytes">The bytes before the hold.</param>
    /// <param name="reached">Completes when the body holds.</param>
    /// <param name="release">Ends the hold.</param>
    public void ThenHoldAfter(long bytes, TaskCompletionSource reached, Task release)
    {
        Then((range, _) =>
        {
            ApkResponse correct = Answer(range);
            return Wrap(correct, new HoldingStream(correct.Body!, bytes, reached, release));
        });
    }

    public static ApkResponse Full(byte[] body, string? entityTag = ENTITY_TAG, long? length = null)
    {
        return ApkResponse.WithBody(ApkResponseStatus.Full, new MemoryStream(body), new ApkHeaders { EntityTag = entityTag, Length = length ?? body.Length });
    }

    public ApkResponse Partial(long start, long end, long total, string? entityTag = ENTITY_TAG)
    {
        byte[] slice = Content.AsSpan((int)start, (int)(Math.Min(end, Content.Length - 1) - start + 1)).ToArray();
        return ApkResponse.WithBody(
            ApkResponseStatus.Partial,
            new MemoryStream(slice),
            new ApkHeaders { EntityTag = entityTag, Length = slice.Length, RangeStart = start, RangeEnd = end, RangeTotal = total });
    }

    public Task<ApkResponse> OpenAsync(ReleaseAsset apk, ApkRange? range, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(range);
        return Task.FromResult(_script.TryDequeue(out Func<ApkRange?, CancellationToken, ApkResponse>? answer) ? answer(range, cancellationToken) : Answer(range));
    }

    private static ApkResponse Wrap(ApkResponse response, Stream body)
    {
        return ApkResponse.WithBody(response.Status, body, response.Headers);
    }

    private ApkResponse Answer(ApkRange? range)
    {
        return range is not null && EntityTag is not null && string.Equals(range.EntityTag, EntityTag, StringComparison.Ordinal) && range.Offset < Content.Length
            ? Partial(range.Offset, Content.Length - 1, Content.Length, EntityTag)
            : Full(Content, EntityTag);
    }

    /// <summary>A body that stops after a number of bytes. It throws an IOException, or a cancellation when the token is cancelled.</summary>
    /// <param name="inner">The real body.</param>
    /// <param name="limit">The bytes before the stop.</param>
    /// <param name="atLimit">Runs at the stop, or null.</param>
    /// <param name="token">A cancelled token makes the stop a cancellation.</param>
    private sealed class BreakingStream(Stream inner, long limit, Action? atLimit, CancellationToken token) : Stream
    {
        private long _read;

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
            if (_read >= limit)
            {
                atLimit?.Invoke();
                token.ThrowIfCancellationRequested();
                throw new IOException("The synthetic network stopped.");
            }

            int read = inner.Read(buffer, offset, (int)Math.Min(count, limit - _read));
            _read += read;
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_read >= limit)
            {
                atLimit?.Invoke();
                token.ThrowIfCancellationRequested();
                throw new IOException("The synthetic network stopped.");
            }

            int read = await inner.ReadAsync(buffer[..(int)Math.Min(buffer.Length, limit - _read)], cancellationToken).ConfigureAwait(false);
            _read += read;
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>A body that holds after a number of bytes until a release, as a slow network.</summary>
    /// <param name="inner">The real body.</param>
    /// <param name="limit">The bytes before the hold.</param>
    /// <param name="reached">Completes at the hold.</param>
    /// <param name="release">Ends the hold.</param>
    private sealed class HoldingStream(Stream inner, long limit, TaskCompletionSource reached, Task release) : Stream
    {
        private long _read;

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
            return ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None).AsTask().GetAwaiter().GetResult();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_read >= limit && !release.IsCompleted)
            {
                _ = reached.TrySetResult();
                await release.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            int allowed = release.IsCompleted ? buffer.Length : (int)Math.Min(buffer.Length, limit - _read);
            int read = await inner.ReadAsync(buffer[..allowed], cancellationToken).ConfigureAwait(false);
            _read += read;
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
