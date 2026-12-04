namespace Kynex.Core.Training;

/// <summary>The outcome of a catalog command.</summary>
public enum CatalogCommandOutcome
{
    /// <summary>The store committed the change durably.</summary>
    Applied = 0,

    /// <summary>The catalog has no exercise with the given identifier. Nothing changed.</summary>
    NotFound = 1,

    /// <summary>The exercise is built in. Only an app update changes it. Nothing changed.</summary>
    ReadOnly = 2,

    /// <summary>An exercise already has the given identifier, for example after a retry. Nothing changed.</summary>
    DuplicateIdentifier = 3,

    /// <summary>The store could not save the change. Nothing changed, and the store reported the failure.</summary>
    StoreFailed = 4,
}
