# Mutation testing evidence

This record gives the evidence for issue #29, "add mutation testing". It records the tool trial and the first baseline score.

- Date: 2026-12-04.
- Source revision: the code in `src` and the tests are the same as commit `1b72cac` on `main`. The branch changes only the test runner, the tool and the documentation.
- Run by: the agent on the owner's workstation.

## Summary

| Item | Result |
| --- | --- |
| Stryker.NET 5.2.0 with VSTest and `xunit.v3.mtp-off` 4.0.3 | FAIL. 0 of 120 core mutants killed |
| Stryker.NET 5.2.0 with its MTP runner and `xunit.v3.mtp-off` 4.0.3 | FAIL. The test server does not start |
| Stryker.NET 5.2.0 with its MTP runner and `xunit.v3` 4.0.3 | PASS |
| Run on .NET 11 with no .NET 10 runtime | PASS |
| Baseline, `Kynex.Core` | 88.33% |
| Baseline, `Kynex.Infrastructure` | 76.07% |
| Baseline, both projects | 81.27% |

## Tools

| Item | Version |
| --- | --- |
| .NET SDK | 11.0.100 |
| Stryker.NET (`dotnet-stryker`) | 5.2.0, a local tool in `.config/dotnet-tools.json` |
| Test framework | `xunit.v3` 4.0.3 on Microsoft.Testing.Platform |

The tool targets .NET 10. Its runtime configuration rolls forward to a newer major runtime, so it runs on the .NET 11 runtime alone. A run with only the .NET 11.0.0 runtime gave the same score.

The tool adds no package to `Kynex.Core` or `Kynex.Infrastructure`. Their `packages.lock.json` files do not change, and `PortableDependencyTests` passes.

## Trial

The first trial used the test runner of `main`: xunit v3 with the `xunit.v3.mtp-off` package on VSTest.

- With the Stryker VSTest runner, the coverage capture failed and no mutant was killed (0 of 120 in `Kynex.Core`). xunit v3 runs the tests in a separate process. Stryker switches a mutant on in its test host, so the tests always ran the code without the mutant.
- With the Stryker MTP runner, Stryker could not start a test server for an `mtp-off` test project.

The owner decided to move the tests to Microsoft.Testing.Platform in this issue. With the `xunit.v3` package and the Stryker MTP runner, the coverage capture and the mutant runs work. The same 90 tests run and pass with `dotnet test`. A failing test still makes `dotnet test` exit with code 2.

Stryker labels its MTP runner as a preview. Two mutations of the baseline repeat manual mutations of pull request #28, and the tests detect both. Stryker kills the removal of `CloseActivePeriod(at)` from a pause (`WorkoutSession.cs` line 220). A deferred write transaction (`SqliteWorkoutStore.cs` line 65) ends as a timeout, which counts as detected.

## Command

```sh
dotnet tool restore
dotnet stryker --output artifacts/mutation
```

`stryker-config.json` runs Stryker on `Kynex.slnx` with the MTP runner. The break threshold is 0, so a low score does not fail the command. One run takes about 1 minute 45 seconds on the workstation. Two runs gave the same score.

In a solution run, each test project can kill the mutants of each source project. The `Kynex.Infrastructure` tests also run code in `Kynex.Core`. For this reason the `Kynex.Core` score is higher than in a run of `Kynex.Core.Tests` alone (75.00%).

## Baseline

The score is the killed and timed out mutants, divided by the killed, timed out, surviving and not covered mutants. Stryker does not count the compile errors and the ignored mutants.

| Project | Killed | Timeout | Survived | No coverage | Compile error | Ignored | Score |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `Kynex.Core` | 105 | 1 | 11 | 3 | 16 | 34 | 88.33% |
| `Kynex.Infrastructure` | 120 | 4 | 32 | 7 | 9 | 47 | 76.07% |
| Total | 225 | 5 | 43 | 10 | 25 | 81 | 81.27% |

The compile errors are C# errors in the changed code, for example an unreachable switch arm. They are not analyzer findings. Stryker removes these mutants. The ignored mutants are in blocks that other mutants already cover.

The pull request for issue #29 lists the surviving mutants. There is no required score. A threshold is a later owner decision.

## Accepted mutants

The issues that follow the baseline decide which surviving mutants need a test. This section records each mutant that stays alive on purpose, and the reason. The line numbers are those of the baseline source, commit `1b72cac`.

| File and line | Mutant | Reason | Issue |
| --- | --- | --- | --- |
| `SqliteWorkoutStore.cs` line 117 | Remove `PRAGMA synchronous = FULL;` | Equivalent in this build. The bundled SQLite 3.53.4 already uses `synchronous = FULL` (2) by default, also in WAL mode. The pragma stays, so a SQLite build with another default cannot make a commit less durable. `StoreConnectionTests.AStoreConnectionWritesACommitDurably` checks the setting. | #33 |
| `SqliteWorkoutStore.cs` lines 105 and 193 | `migrations.Count == 0 ? 0 : ...` changed to `false ? 0 : ...` | The mutant differs only for an empty list of schema steps. An empty list is not a case to support: `StoreSchema.Migrations` always has step 1, and a step is never removed. Only tests pass another list. `StoreMigrationTests.ANewStoreHasTheCurrentSchemaVersion` reads the last step of the list. | #34 |
| `SessionActivity.cs` line 18, `WorkoutSession.cs` lines 66, 67 and 145, `WorkoutSessionCommands.cs` lines 29 and 30, `SqliteSessionUnit.cs` line 38, `SqliteWorkoutStore.cs` lines 44, 45 and 64 | Remove an `ArgumentNullException.ThrowIfNull` check | A null argument is a programming error, not a contract. The nullable annotations already refuse a null, and the build treats each warning as an error. The check only makes the failure early and clear. A test would test only the .NET check. | #35 |
| `SqliteWorkoutStore.cs` line 63 | Remove the check for a blank operation name | The operation name is a constant of the caller, for the log. A blank name is a programming error, not a contract. | #35 |
