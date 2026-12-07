using System;
using System.Threading;

namespace Kynex.Android.Platform;

/// <summary>
/// A value that the process makes once, at the first use. Unlike <see cref="Lazy{T}"/>, a failure is not kept: the next
/// use runs the factory again. The recovery view uses this to open the store again after the user freed space.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="factory">Makes the value.</param>
internal sealed class RetryLazy<T>(Func<T> factory)
    where T : class
{
    private readonly Lock _gate = new();

    /// <summary>Gets the value. It runs the factory when no value exists yet.</summary>
    public T Value
    {
        get
        {
            lock (_gate)
            {
                return field ??= factory();
            }
        }
    }
}
