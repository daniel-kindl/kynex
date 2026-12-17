using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;
using static Kynex.Infrastructure.Tests.Storage.AnalysisHistory;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class AnalysisTests
{
    [Fact]
    public async Task BrowserQueriesMatchTrainingHistory()
    {
        using TemporaryDatabase database = new();
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(database.Path, new CollectingLogger<SqliteWorkoutStore>());
        Day[] history = [.. Enumerable.Range(0, 108).Where(static week => week != 50).Select(static week => new Day(week))];
        _ = await store.UpdateAsync("analysis fixture", unit =>
        {
            foreach (Day day in history)
            {
                Save(unit, day);
            }

            Save(unit, new Day(110), discarded: true);
            return true;
        }, TestContext.Current.CancellationToken);

        Verify(database, history);
    }

    private static void Verify(TemporaryDatabase database, Day[] history)
    {
        Dictionary<string, IEnumerable<string>> expected = Expected(history);
        string directory = Path.GetFullPath("../../../../../docs/sql", AppContext.BaseDirectory);
        using SqliteConnection connection = database.OpenRaw();
        foreach (string file in Directory.EnumerateFiles(directory, "*.sql"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Assert.True(expected.Remove(name, out IEnumerable<string>? rows), name);
            using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // Only repository SQL files run against this temporary database.
            command.CommandText = File.ReadAllText(file);
#pragma warning restore CA2100
            _ = command.Parameters.AddWithValue(":as_of", history[^1].Date);
            _ = command.Parameters.AddWithValue(":kg", 80);
            _ = command.Parameters.AddWithValue(":key", "bench-press");
            using SqliteDataReader reader = command.ExecuteReader();
            List<string> actual = [];
            while (reader.Read())
            {
                actual.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(index => reader.GetString(index))));
            }

            Assert.Equal(rows, actual, StringComparer.Ordinal);
        }

        Assert.Empty(expected);
    }

    private static Dictionary<string, IEnumerable<string>> Expected(Day[] days)
    {
        Day best = days.Where(static day => day.Weight == 80).MaxBy(static day => day.Reps)!;
        long volume = days.Sum(static day => day.Weight * (day.Reps + 4));
        return new Dictionary<string, IEnumerable<string>>(StringComparer.Ordinal)
        {
            ["bench"] = days.Where(day => day.Time >= days[^1].Time.AddMonths(-6)).Select(static day => string.Create(CultureInfo.InvariantCulture, $"{day.Date}|{day.Weight}")),
            ["weekly"] = days.Select(static day => string.Create(CultureInfo.InvariantCulture, $"{day.Date}|{day.Weight * (day.Reps + 4)}")),
            ["frequency"] = [string.Create(CultureInfo.InvariantCulture, $"Bench press|{days.Length}")],
            ["best"] = [string.Create(CultureInfo.InvariantCulture, $"{best.Date}|{best.Reps}")],
            ["interval"] = days.Select(static day => string.Create(CultureInfo.InvariantCulture, $"{day.Date}|180|90|{day.Reps}|4")),
            ["active"] = days.Select(static day => day.Date + "|1800"),
            ["pace"] = days.Where(static day => day.HasDistance).Select(static day => string.Create(CultureInfo.InvariantCulture, $"{day.Date}|{1200000 / day.Metres}")),
            ["average"] = days.Where(static day => day.HasDistance).Select(static day => string.Create(CultureInfo.InvariantCulture, $"{day.Date}|{day.Metres}|{day.Pulse - 5}")),
            ["recovery"] = days.Where(static day => !day.Gap).Select(static day => day.Date + "|20"),
            ["gaps"] = days.Where(static day => day.Gap).Select(static day => day.Date),
            ["consistency"] = [days[0].Date + "|50", days[50].Date + "|57"],
            ["muscle"] = [string.Create(CultureInfo.InvariantCulture, $"Chest|{volume / 2}.0"), string.Create(CultureInfo.InvariantCulture, $"Triceps|{volume / 2}.0")],
        };
    }

}
