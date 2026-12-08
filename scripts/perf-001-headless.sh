#!/usr/bin/env bash
# Runs the explicit headless PERF-001 stage measurement (AC-039) on this machine and prints its table.
# It seeds the full data set into a temporary store, so it takes about a minute. The times are for the workstation,
# not the phone: use them to compare before and after a change. scripts/perf-001.sh measures the phone.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

dotnet build tests/Kynex.App.Tests --configuration Release -warnaserror --verbosity quiet
dotnet test --project tests/Kynex.App.Tests --configuration Release --no-build -- \
  --filter-class "Kynex.App.Tests.Screens.NavigationStageMeasurement" --explicit only
cat tests/Kynex.App.Tests/bin/Release/net11.0/perf-001-headless.md
