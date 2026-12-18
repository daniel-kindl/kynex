using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Tests;

internal sealed class FakeReleaseFeed : IReleaseFeed
{
    public PublishedRelease? Latest { get; set; }

    public bool Fails { get; set; }

    public int Calls { get; private set; }

    public Task<PublishedRelease?> GetLatestAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Fails ? throw new UpdateSourceException("offline") : Task.FromResult(Latest);
    }
}
