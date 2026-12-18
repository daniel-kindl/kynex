using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>Gives some bytes, then fails as a dropped connection does.</summary>
/// <param name="start">The bytes before the failure.</param>
internal sealed class BreakingStream(byte[] start) : MemoryStream(start)
{
    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = base.Read(buffer, offset, count);
        return read > 0 ? read : throw new IOException("connection reset");
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int read = await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        return read > 0 ? read : throw new IOException("connection reset");
    }
}
