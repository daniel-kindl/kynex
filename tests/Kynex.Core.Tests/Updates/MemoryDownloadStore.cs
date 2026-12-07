using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>An in-memory download store. It can report little free space and fail its writes.</summary>
internal sealed class MemoryDownloadStore : IUpdateDownloadStore
{
    private List<byte>? _partial;

    public DownloadRecord? Record { get; set; }

    public byte[]? Verified { get; private set; }

    public byte[] Partial => _partial is null ? [] : [.. _partial];

    public bool HasPartial => _partial is not null;

    public long FreeBytes { get; set; } = long.MaxValue / 2;

    public bool FailWrites { get; set; }

    public bool FailRecordSave { get; set; }

    public int Deletes { get; private set; }

    public bool OrphanFile { get; set; }

    public void SeedPartial(byte[] bytes)
    {
        _partial = [.. bytes];
    }

    public void SeedVerified(byte[] bytes)
    {
        Verified = bytes;
    }

    public Task<DownloadRecord?> ReadRecordAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Record);
    }

    public Task SaveRecordAsync(DownloadRecord record, CancellationToken cancellationToken)
    {
        if (FailRecordSave)
        {
            throw new UpdateDownloadStoreException("synthetic failure");
        }

        Record = record;
        return Task.CompletedTask;
    }

    public Task<long> GetPartialLengthAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult((long)(_partial?.Count ?? 0));
    }

    public Task SetPartialLengthAsync(long length, CancellationToken cancellationToken)
    {
        _partial ??= [];
        if (length > _partial.Count)
        {
            throw new InvalidOperationException("The store cannot make a file longer.");
        }

        _partial.RemoveRange((int)length, _partial.Count - (int)length);
        return Task.CompletedTask;
    }

    public Task<Stream> OpenPartialForAppendAsync(CancellationToken cancellationToken)
    {
        _partial ??= [];
        return Task.FromResult<Stream>(new AppendStream(this));
    }

    public Task<Stream> OpenPartialForReadAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<Stream>(new MemoryStream(Partial, writable: false));
    }

    public Task PromoteAsync(CancellationToken cancellationToken)
    {
        Verified = Partial;
        _partial = null;
        return Task.CompletedTask;
    }

    public Task<Stream> OpenVerifiedForReadAsync(CancellationToken cancellationToken)
    {
        return Verified is null
            ? Task.FromException<Stream>(new FileNotFoundException("No verified file."))
            : Task.FromResult<Stream>(new MemoryStream(Verified, writable: false));
    }

    public Task<long?> GetVerifiedLengthAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<long?>(Verified?.Length);
    }

    public Task<bool> HasFilesAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Record is not null || _partial is not null || Verified is not null || OrphanFile);
    }

    public Task DeleteAllAsync(CancellationToken cancellationToken)
    {
        Deletes++;
        Record = null;
        _partial = null;
        Verified = null;
        OrphanFile = false;
        return Task.CompletedTask;
    }

    public Task<long> GetFreeBytesAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(FreeBytes);
    }

    private sealed class AppendStream(MemoryDownloadStore store) : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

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
            throw new NotSupportedException();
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
            if (store.FailWrites)
            {
                throw new IOException("The synthetic disk is full.");
            }

            store._partial!.AddRange(buffer.AsSpan(offset, count).ToArray());
        }
    }
}
