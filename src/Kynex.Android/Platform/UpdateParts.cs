using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;

namespace Kynex.Android.Platform;

/// <summary>The updater and its download log.</summary>
/// <param name="Center">The updater.</param>
/// <param name="Log">The download log.</param>
internal sealed record UpdateParts(UpdateCenter Center, UpdateDownloadLog Log);
