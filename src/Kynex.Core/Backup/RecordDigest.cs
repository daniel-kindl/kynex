using System;

namespace Kynex.Core.Backup;

/// <summary>
/// The identity and the content of one record that a restore compares: a routine or a custom exercise. Two records with
/// the same content checksum are the same.
/// </summary>
/// <param name="Id">The stable identifier.</param>
/// <param name="Name">The name that the preview shows.</param>
/// <param name="Content">The SHA-256 of the canonical content.</param>
public sealed record RecordDigest(Guid Id, string Name, string Content);
