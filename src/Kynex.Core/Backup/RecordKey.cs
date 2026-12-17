using System;
using System.Runtime.InteropServices;

namespace Kynex.Core.Backup;

/// <summary>The identity of one record of a restore.</summary>
/// <param name="Kind">The record kind.</param>
/// <param name="Id">The identifier. The settings use <see cref="Guid.Empty"/>.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RecordKey(RestoreKind Kind, Guid Id);
