namespace Kynex.Core.HealthSync;

/// <summary>What an entry of the sync queue asks Health Connect to do.</summary>
public enum HealthQueueOperation
{
    /// <summary>Write the records of the current revision of a completed workout.</summary>
    Upsert = 0,

    /// <summary>Delete each record of a deleted workout.</summary>
    Delete = 1,
}
