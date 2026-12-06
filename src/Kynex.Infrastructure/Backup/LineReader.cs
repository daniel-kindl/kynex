using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.Backup;

namespace Kynex.Infrastructure.Backup;

/// <summary>Reads the lines of a stream as UTF-8 bytes, with a limit for one line. An empty line is left out.</summary>
internal static class LineReader
{
    private const int BUFFER_BYTES = 64 * 1024;
    private const byte NEW_LINE = (byte)'\n';

    /// <summary>Reads each line.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="maximumBytes">The largest line.</param>
    /// <returns>The lines, without the line end.</returns>
    /// <exception cref="BackupException">A line is larger than the limit.</exception>
    public static IEnumerable<byte[]> Read(Stream stream, int maximumBytes)
    {
        byte[] buffer = new byte[BUFFER_BYTES];
        ArrayBufferWriter<byte> line = new();
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            int start = 0;
            while (start < read)
            {
                int end = Array.IndexOf(buffer, NEW_LINE, start, read - start);
                int stop = end < 0 ? read : end;
                if (line.WrittenCount + (stop - start) > maximumBytes)
                {
                    throw new BackupException(BackupFailure.TooLarge, "A backup workout is larger than the limit.");
                }

                line.Write(buffer.AsSpan(start, stop - start));
                if (end < 0)
                {
                    break;
                }

                if (line.WrittenCount > 0)
                {
                    yield return line.WrittenSpan.ToArray();
                }

                line.ResetWrittenCount();
                start = end + 1;
            }
        }

        if (line.WrittenCount > 0)
        {
            yield return line.WrittenSpan.ToArray();
        }
    }
}
