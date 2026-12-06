using System;
using System.Collections.Generic;

namespace Kynex.Tests.Updates;

/// <summary>The fields of a test revocation ledger.</summary>
/// <param name="Sequence">The ledger sequence.</param>
/// <param name="IssuedAt">The issue time.</param>
internal sealed record LedgerFields(long Sequence, DateTimeOffset IssuedAt)
{
    public IReadOnlyList<string> ApkSha256 { get; init; } = [];

    public string Repository { get; init; } = MetadataFixtures.Repository;

    public int SchemaVersion { get; init; } = 1;

    public IReadOnlyList<string> Versions { get; init; } = [];
}
