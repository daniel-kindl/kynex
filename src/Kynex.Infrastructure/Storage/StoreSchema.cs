using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Kynex.Infrastructure.Storage;

/// <summary>The schema steps of the workout store, in order. Each step is an embedded SQL file.</summary>
internal static class StoreSchema
{
    /// <summary>Gets the schema steps, in order.</summary>
    public static IReadOnlyList<StoreMigration> Migrations { get; } =
    [
        new StoreMigration(1, ReadStep("0001-workout-sessions.sql")),
        new StoreMigration(2, ReadStep("0002-measurement-forms.sql")),
        new StoreMigration(3, ReadStep("0003-custom-exercises.sql")),
        new StoreMigration(4, ReadStep("0004-exercise-snapshots.sql")),
        new StoreMigration(5, ReadStep("0005-favorite-exercises.sql")),
        new StoreMigration(6, ReadStep("0006-routines.sql")),
        new StoreMigration(7, ReadStep("0007-session-targets.sql")),
        new StoreMigration(8, ReadStep("0008-cardio-activities.sql")),
        new StoreMigration(9, ReadStep("0009-rest-timers.sql")),
        new StoreMigration(10, ReadStep("0010-rest-defaults.sql")),
        new StoreMigration(11, ReadStep("0011-display-units.sql")),
        new StoreMigration(12, ReadStep("0012-heart-rate.sql")),
        new StoreMigration(13, ReadStep("0013-heart-rate-interruption.sql")),
        new StoreMigration(14, ReadStep("0014-workout-corrections.sql")),
        new StoreMigration(15, ReadStep("0015-workout-tombstones.sql")),
        new StoreMigration(16, ReadStep("0016-weekly-schedule.sql")),
        new StoreMigration(17, ReadStep("0017-heart-rate-zones.sql")),
        new StoreMigration(18, ReadStep("0018-routine-cardio.sql")),
        new StoreMigration(19, ReadStep("0019-health-connect-sync.sql")),
        new StoreMigration(20, ReadStep("0020-backup-restore.sql")),
        new StoreMigration(21, ReadStep("0021-heart-rate-summary.sql")),
        new StoreMigration(22, ReadStep("0022-remove-weekly-schedule.sql")),
        new StoreMigration(23, ReadStep("0023-catalog.sql")),
        new StoreMigration(24, ReadStep("0024-set-rest.sql")),
        new StoreMigration(25, ReadStep("0025-analysis.sql")),
        new StoreMigration(26, ReadStep("0026-bodyweight-exercises.sql")),
        new StoreMigration(27, ReadStep("0027-timed-sets.sql")),
        new StoreMigration(28, ReadStep("0028-timer-alerts.sql")),
    ];

    private static string ReadStep(string fileName)
    {
        string name = "Kynex.Infrastructure.Storage.Schema." + fileName;
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("The schema step " + fileName + " is not embedded.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
