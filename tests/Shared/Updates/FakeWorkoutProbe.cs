using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Tests;

internal sealed class FakeWorkoutProbe : IOpenWorkoutProbe
{
    public bool Open { get; set; }

    public Task<bool> IsWorkoutOpenAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Open);
    }
}
