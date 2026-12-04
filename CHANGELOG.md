# Changelog

## Unreleased

- Set up the portable .NET project and repository checks.
- Move all projects to .NET 11 (SDK 11.0.100) and the repository checks to Node.js 26.14.0 LTS.
- Add the Android host smoke harness and device evidence. The app ID is `dev.danielkindl.kynex`.
- Write the UI in AXAML and make the analyzers strict, with Meziantou.Analyzer and Roslynator, as in Folium.
- Build and check the Android host in CI.
- Group Dependabot updates for NuGet, the .NET SDK and GitHub Actions, with a 7-day cooldown.
- Add the heart rate measurement decoder and the portable dependency check to the core.
- Add the workout session lifecycle and save working sets in a local SQLite store with versioned migrations. The Android host builds with the store.
- Run the tests on Microsoft.Testing.Platform with the `xunit.v3` package. The test command is now `dotnet test --solution Kynex.slnx`.
- Add mutation tests for the core and the store with Stryker.NET 5.2.0. Run `dotnet stryker --output artifacts/mutation`.
- Add the `Mutation tests` CI workflow. It runs only on demand and is not a required check.
