namespace Kynex.Infrastructure.Storage;

/// <summary>One schema step. The store runs the SQL and sets the schema version in one transaction.</summary>
/// <param name="Version">The schema version after the step.</param>
/// <param name="Sql">The SQL statements of the step.</param>
internal sealed record StoreMigration(int Version, string Sql);
