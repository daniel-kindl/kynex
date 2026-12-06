namespace Kynex.Core.HealthSync;

/// <summary>
/// The identity of a Health Connect record that Kynex owns (HC-001 step 4): its kind and its stable client record ID.
/// Kynex writes, corrects and deletes a record only through this key. It never uses the record ID of another app.
/// </summary>
/// <param name="Kind">The kind of the record.</param>
/// <param name="ClientRecordId">The client record ID. It starts with "kynex-".</param>
public sealed record OwnedRecordKey(HealthRecordKind Kind, string ClientRecordId);
