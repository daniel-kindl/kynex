#!/usr/bin/env bash
# Runs the Kynex verification checks locally and in CI.
#
# Usage: scripts/verify.sh [--repo | --fast | --full | --android] [--base SHA]
#
#   --repo     Run every repository Node check and Node test suite (fast).
#   --fast     Run --repo plus the Core and ReleaseTool unit test suites (no build).
#   --full     Run the complete portable gate: restore, build, test, format,
#              repository checks, and ADR/title checks (default).
#   --android  Run the Android host restore, build, and format checks.
#   --base SHA Base commit for ADR and commit-title checks in --full mode.
#
# Full logs go to artifacts/verify/. On failure, the failing command, the tail
# of its log, and the full log path are printed.
set -euo pipefail

MODE="full"
BASE_SHA=""

need_value() {
  if [[ $# -lt 2 || -z "$2" || "$2" == --* ]]; then
    echo "Option $1 needs a value." >&2
    exit 2
  fi
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --repo) MODE="repo"; shift ;;
    --fast) MODE="fast"; shift ;;
    --full) MODE="full"; shift ;;
    --android) MODE="android"; shift ;;
    --base) need_value "$@"; BASE_SHA="$2"; shift 2 ;;
    -h|--help)
      sed -n '2,16p' "$0" | sed 's/^# \{0,1\}//'
      exit 0
      ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"

export DOTNET_NOLOGO=true
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export AVALONIA_TELEMETRY_OPTOUT=1

LOG_DIR="$ROOT/artifacts/verify"
mkdir -p "$LOG_DIR"

# Serialize .NET commands under the host lock when present and not already held.
run_dotnet() {
  local lock_file="${HOME}/.cache/dotnet-build.lock"
  if [[ "${DOTNET_BUILD_LOCK_HELD:-0}" != "1" ]] && [[ -f "$lock_file" || -d "${HOME}/.cache" ]] && command -v flock >/dev/null 2>&1; then
    DOTNET_BUILD_LOCK_HELD=1 flock -o "$lock_file" dotnet "$@"
  else
    dotnet "$@"
  fi
}

run_step() {
  local name="$1"
  local log="$LOG_DIR/${name}.log"
  shift
  local start=$SECONDS
  local status=0
  set +e
  (
    set -euo pipefail
    "$@"
  ) >"$log" 2>&1
  status=$?
  set -e
  local elapsed=$((SECONDS - start))
  if (( status == 0 )); then
    printf 'PASS %-24s (%ds)\n' "$name" "$elapsed"
  else
    printf 'FAIL %-24s (%ds, exit %d)\n' "$name" "$elapsed" "$status" >&2
    printf 'Command: %s\n' "$*" >&2
    printf 'Log:     %s\n' "$log" >&2
    echo "--- tail ($log) ---" >&2
    tail -n 40 "$log" >&2
    return "$status"
  fi
}

run_repo_checks() {
  node scripts/check-maps.mjs || return 1
  node scripts/check-context.mjs || return 1
  node scripts/check-dashes.mjs || return 1
  node scripts/check-project-writing.mjs || return 1
  node scripts/check-links.mjs || return 1
  node scripts/check-consumer.mjs --tag kynex-bootstrap || return 1
  node scripts/check-release-workflow.mjs || return 1
  node scripts/check-evidence-ledger.mjs || return 1
  node --test \
    scripts/check-release-workflow.test.mjs \
    scripts/perf-001-summary.test.mjs \
    scripts/perf-001.test.mjs \
    scripts/check-evidence-ledger.test.mjs \
    scripts/verify.test.mjs || return 1
}

resolve_base_sha() {
  if [[ -n "$BASE_SHA" ]] && git cat-file -e "${BASE_SHA}^{commit}" 2>/dev/null; then
    echo "$BASE_SHA"
    return 0
  fi
  if git rev-parse --verify origin/main >/dev/null 2>&1; then
    local mb
    mb=$(git merge-base origin/main HEAD 2>/dev/null || true)
    if [[ -n "$mb" && "$mb" != "$(git rev-parse HEAD)" ]]; then
      echo "$mb"
      return 0
    fi
  fi
  if git rev-parse --verify main >/dev/null 2>&1; then
    local mb
    mb=$(git merge-base main HEAD 2>/dev/null || true)
    if [[ -n "$mb" && "$mb" != "$(git rev-parse HEAD)" ]]; then
      echo "$mb"
      return 0
    fi
  fi
  git rev-parse HEAD~1
}

run_adrs_and_titles() {
  local base
  base=$(resolve_base_sha) || return 1
  node scripts/check-adrs.mjs --base "$base" || return 1
  git log --format=%s "${base}..HEAD" |
    while IFS= read -r title; do
      node scripts/check-title.mjs -- "$title" || exit 1
    done || return 1
}

case "$MODE" in
  repo)
    run_repo_checks
    ;;
  fast)
    run_step "repo-checks" run_repo_checks
    run_step "test-core" run_dotnet test --project tests/Kynex.Core.Tests --configuration Release --no-build --no-restore
    run_step "test-releasetool" run_dotnet test --project tests/Kynex.ReleaseTool.Tests --configuration Release --no-build --no-restore
    ;;
  full)
    run_step "restore" run_dotnet restore Kynex.slnx --locked-mode
    run_step "build" run_dotnet build Kynex.slnx --configuration Release --no-restore -warnaserror /nodeReuse:false
    run_step "test" run_dotnet test --solution Kynex.slnx --configuration Release --no-build --no-restore
    run_step "format" run_dotnet format Kynex.slnx --verify-no-changes --no-restore --severity info
    run_step "repo-checks" run_repo_checks
    run_step "adrs-and-titles" run_adrs_and_titles
    echo "Logs: $LOG_DIR"
    ;;
  android)
    run_step "android-restore" run_dotnet restore src/Kynex.Android/Kynex.Android.csproj --locked-mode -p:Configuration=Release
    run_step "android-build" run_dotnet build src/Kynex.Android/Kynex.Android.csproj --configuration Release --no-restore -warnaserror /nodeReuse:false -p:KynexAndroidRids=android-arm64
    run_step "android-format" run_dotnet format src/Kynex.Android/Kynex.Android.csproj --verify-no-changes --no-restore --severity info
    echo "Logs: $LOG_DIR"
    ;;
esac
