using System;

namespace Kynex.Core.Updates;

/// <summary>
/// The cached release list for a conditional request (AC-044): the entity tag and the response body. The body is in the
/// format of the release source. Kynex stores it and gives it back. It holds only public release data.
/// </summary>
/// <param name="EntityTag">The entity tag of the response.</param>
/// <param name="Body">The response body.</param>
public sealed record ReleaseListCache(string EntityTag, ReadOnlyMemory<byte> Body);
