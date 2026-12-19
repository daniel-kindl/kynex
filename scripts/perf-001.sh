#!/usr/bin/env bash
# Runs the PERF-001 benchmark of Kynex on a connected Android device (issue #25).
#
# Usage: scripts/perf-001.sh [--serial SERIAL] [--out DIR] [--only OPERATION] [--reconnect] [--keep]
#
# The device must run Android 15 (API 35) or later on ARM64. On another device
# the script changes nothing, writes the device record and reports NOT RUN.
#
# The script builds a clean Release APK with the smoke app ID, so it never
# touches a real Kynex install. It seeds the PERF-001 data set (1,000 workouts,
# 20,000 sets, 250,000 heart rate samples, all synthetic) into the smoke app,
# then times:
#   cold-start  30 trials: force-stop, launch, end at "Fully drawn" (Train has its data)
#   setsave     100 trials: change a working set, end at the durable commit
#   navigation  20 rounds of five screen transitions (100 trials)
#   reconnect   30 trials, only with --reconnect: from the lost link to the
#               issued connect attempt. It needs a standard heart rate sensor
#               that a person or a script turns off and on 30 times.
# The script writes each raw sample, the logcat captures, the device record and
# a memory baseline to the output folder, and the summary from
# scripts/perf-001-summary.mjs. The memory baseline has no pass limit.
# --only times one operation: cold-start, setsave or navigation. The others
# are NOT RUN.
# --keep keeps the smoke app and its data set after the run.
# The device must stay unlocked. Android starts an app behind the lock screen,
# but the app does not draw, so each timed launch would fail. The script checks
# the lock screen before the build, before and after each mode, and before each
# cold start. When the device is locked at a check, the script stops. It keeps
# no trial of the mode that ran when the lock showed.
# Exit status: 0 each operation passes, 1 an operation fails, 2 usage or build
# error or a locked device, 3 no failure but an operation is NOT RUN.
set -euo pipefail

FRAMEWORK=net11.0-android
PACKAGE=dev.danielkindl.kynex.smoke
ACTIVITY=dev.danielkindl.kynex.MainActivity
PROJECT=src/Kynex.Android/Kynex.Android.csproj
SERIAL=""
OUT_DIR=""
RECONNECT=false
KEEP=false
ONLY=""
USAGE="Usage: scripts/perf-001.sh [--serial SERIAL] [--out DIR] [--only cold-start|setsave|navigation] [--reconnect] [--keep]"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --serial) SERIAL=$2; shift 2 ;;
    --out) OUT_DIR=$2; shift 2 ;;
    --reconnect) RECONNECT=true; shift ;;
    --keep) KEEP=true; shift ;;
    --only)
      [[ $# -ge 2 && -n "$2" ]] || { echo "$USAGE" >&2; exit 2; }
      ONLY=$2; shift 2 ;;
    *) echo "$USAGE" >&2; exit 2 ;;
  esac
done
case "$ONLY" in
  "" | cold-start | setsave | navigation) ;;
  *) echo "$USAGE" >&2; exit 2 ;;
esac

ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"
OUT_DIR=${OUT_DIR:-"$ROOT/artifacts/perf-001/$(date -u +%Y%m%dT%H%M%SZ)"}
mkdir -p "$OUT_DIR"
SAMPLES="$OUT_DIR/samples.tsv"
printf 'operation\ttrial\tmilliseconds\n' > "$SAMPLES"

ADB=(adb)
[[ -n "$SERIAL" ]] && ADB+=(-s "$SERIAL")
INSTALLED=false
cleanup() {
  if [[ "$KEEP" != true && "$INSTALLED" == true ]]; then
    "${ADB[@]}" uninstall "$PACKAGE" >/dev/null 2>&1 || true
    INSTALLED=false
  fi
}
trap cleanup EXIT
prop() { "${ADB[@]}" shell getprop "$1" | tr -d '\r'; }
setting() { "${ADB[@]}" shell settings get global "$1" | tr -d '\r'; }

# True when the operation runs: no --only, or --only names it.
runs() { [[ -z "$ONLY" || "$ONLY" == "$1" ]]; }

# Stop the run when the lock screen shows. A launch behind the lock screen
# does not draw, so it is not a failure of the app. Remove the smoke app first,
# unless --keep. The samples so far stay in the output folder.
# Read the whole output first: with pipefail, "grep -q" on a pipe can end the
# writer early, and the pipe then fails although the line was found.
require_unlocked() {
  local windows
  windows=$("${ADB[@]}" shell dumpsys window | tr -d '\r')
  if [[ "$windows" == *"isKeyguardShowing=true"* ]]; then
    echo "STOPPED: the device is locked. Unlock it, set the screen lock to a time longer than the run, and run the script again." >&2
    if [[ "$KEEP" != true && "${INSTALLED:-false}" == true ]]; then
      "${ADB[@]}" uninstall "$PACKAGE" >/dev/null 2>&1 || true
      INSTALLED=false
    fi
    echo "Evidence so far: $OUT_DIR" >&2
    exit 2
  fi
}

summarize() {
  echo "== Summary"
  set +e
  node scripts/perf-001-summary.mjs "$SAMPLES" | tee "$OUT_DIR/summary.tsv" | column -t -s $'\t'
  local status=${PIPESTATUS[0]}
  set -e
  echo "Evidence: $OUT_DIR"
  return "$status"
}

echo "== Device"
sdk=$(prop ro.build.version.sdk)
abi=$(prop ro.product.cpu.abi)
{
  echo "date_utc=$(date -u +%Y-%m-%dT%H:%M:%SZ)"
  echo "model=$(prop ro.product.manufacturer) $(prop ro.product.model)"
  echo "soc=$(prop ro.soc.manufacturer) $(prop ro.soc.model)"
  echo "ram=$("${ADB[@]}" shell grep MemTotal /proc/meminfo | tr -d '\r' | awk '{print $2" kB"}')"
  echo "release=$(prop ro.build.version.release)"
  echo "sdk=$sdk"
  echo "abi=$abi"
  echo "build=$(prop ro.build.id) $(prop ro.build.version.incremental)"
  echo "airplane_mode=$(setting airplane_mode_on)"
  echo "bluetooth=$(setting bluetooth_on)"
  echo "battery_saver=$(setting low_power)"
  echo "battery=$("${ADB[@]}" shell dumpsys battery | tr -d '\r' | awk -F': ' '/^  (level|AC powered|USB powered|temperature):/ {printf "%s=%s ", $1, $2}' | sed 's/^ *//; s/  */ /g')"
  echo "thermal=$("${ADB[@]}" shell dumpsys thermalservice | tr -d '\r' | grep -m1 'Thermal Status' | sed 's/^ *//')"
  echo "dotnet_sdk=$(dotnet --version)"
  echo "avalonia=$(sed -n 's/.*Include="Avalonia" Version="\([^"]*\)".*/\1/p' Directory.Packages.props)"
  echo "commit=$(git rev-parse HEAD)"
} | tee "$OUT_DIR/device.txt"

if [[ ! "$sdk" =~ ^[0-9]+$ ]] || (( sdk < 35 )) || [[ "$abi" != arm64-v8a ]]; then
  echo "NOT RUN: PERF-001 needs Android 15 (API 35) or later on ARM64. This device has API ${sdk:-unknown} and ABI ${abi:-unknown}." | tee "$OUT_DIR/not-run.txt"
  summarize || exit $?
  exit 0
fi
[[ "$(setting airplane_mode_on)" == 1 ]] || echo "WARN: airplane mode is off. PERF-001 asks for airplane mode, with Bluetooth on only for the reconnect."
require_unlocked

echo "== Build ($FRAMEWORK, Release, clean)"
# The smoke build has its own output folders, so a later build of the app does not reuse its app ID. They are
# environment variables, not -p: properties, so the SDK still adds the framework and runtime folders.
OutputPath="bin/Release-smoke/" IntermediateOutputPath="obj/Release-smoke/" \
  dotnet build "$PROJECT" --configuration Release --framework "$FRAMEWORK" --no-incremental \
  -warnaserror -p:ApplicationId="$PACKAGE" > "$OUT_DIR/build.log" 2>&1 || { tail -20 "$OUT_DIR/build.log" >&2; exit 2; }
APK=$(find "src/Kynex.Android/bin/Release-smoke/$FRAMEWORK" -name "$PACKAGE-Signed.apk" | head -1)
[[ -f "$APK" ]] || { echo "FAIL build: signed APK not found" >&2; exit 2; }
tools=$(ls -d "${ANDROID_HOME:?set ANDROID_HOME}"/build-tools/* | sort -V | tail -1)
"$tools/aapt2" dump badging "$APK" > "$OUT_DIR/badging.txt"
grep -q "^package: name='$PACKAGE'" "$OUT_DIR/badging.txt" || { echo "FAIL build: the APK does not have the smoke app ID" >&2; exit 2; }
if grep -q "^application-debuggable" "$OUT_DIR/badging.txt"; then echo "FAIL build: the APK is debuggable" >&2; exit 2; fi
{
  echo "apk_sha256=$(sha256sum "$APK" | cut -d' ' -f1)"
  echo "apk_version=$(sed -n "s/.*versionName='\([^']*\)'.*/\1/p" "$OUT_DIR/badging.txt" | head -1)"
} | tee -a "$OUT_DIR/device.txt"

echo "== Clean install"
"${ADB[@]}" uninstall "$PACKAGE" >/dev/null 2>&1 || true
"${ADB[@]}" install "$APK" >/dev/null
INSTALLED=true
# Grant the prompts that the app shows at launch, so no dialog covers a timed screen.
for permission in android.permission.POST_NOTIFICATIONS android.permission.BLUETOOTH_SCAN android.permission.BLUETOOTH_CONNECT; do
  "${ADB[@]}" shell pm grant "$PACKAGE" "$permission"
done

# Wait for "KynexPerf: DONE <mode>" or "KynexPerf: ERROR <mode>". Return 1 on an error or a timeout.
run_mode() {
  local mode=$1 timeout=$2 log="$OUT_DIR/logcat-$1.txt"
  "${ADB[@]}" shell am force-stop "$PACKAGE"
  "${ADB[@]}" logcat -c
  "${ADB[@]}" shell am start -n "$PACKAGE/$ACTIVITY" --es perf "$mode" > /dev/null
  local deadline=$((SECONDS + timeout))
  while (( SECONDS < deadline )); do
    "${ADB[@]}" logcat -d -s KynexPerf:I | tr -d '\r' > "$log"
    grep -q "KynexPerf: DONE $mode" "$log" && return 0
    grep -q "KynexPerf: ERROR $mode" "$log" && { grep "ERROR" "$log" >&2; return 1; }
    sleep 2
  done
  echo "TIMEOUT: $mode did not finish in ${timeout}s" >&2
  return 1
}

samples_of() {
  sed -n 's/.*KynexPerf: SAMPLE \([a-z-]*\) \([0-9]*\) \([0-9.]*\|FAIL\)$/\1\t\2\t\3/p' "$OUT_DIR/logcat-$1.txt" >> "$SAMPLES"
}

# Run a mode and keep its samples. When the device is locked after the mode,
# stop and keep no trial of the mode. When the mode stops with an error or a
# timeout, write an ABORTED line: the summary then counts each trial that the
# mode did not report as a failure, not as NOT RUN.
samples_of_run() {
  local mode=$1 timeout=$2 status=0
  run_mode "$mode" "$timeout" || status=$?
  require_unlocked
  if (( status == 0 )); then
    samples_of "$mode"
  else
    echo "FAIL $mode" >&2
    samples_of "$mode"
    printf '%s\t-\tABORTED\n' "$mode" >> "$SAMPLES"
  fi
}

# Print the "Fully drawn" time of the last launch in milliseconds, or nothing.
# With no line yet, grep fails the pipe under pipefail. Return 0 then, so that
# set -e does not end the script.
fully_drawn() {
  "${ADB[@]}" logcat -d -s ActivityTaskManager:I ActivityManager:I | tr -d '\r' \
    | grep "Fully drawn $PACKAGE/" | tail -1 \
    | sed -n 's/.*: +\(\([0-9]*\)s\)\?\([0-9]*\)ms.*/\2 \3/p' \
    | awk '{ if (NF == 2) print $1 * 1000 + $2; else print $1 }' || true
}

launch_once() {
  "${ADB[@]}" shell am force-stop "$PACKAGE"
  sleep 3
  "${ADB[@]}" logcat -c
  "${ADB[@]}" shell am start -W -n "$PACKAGE/$ACTIVITY" | tr -d '\r' >> "$OUT_DIR/launch.txt"
  local deadline=$((SECONDS + 15)) drawn=""
  while (( SECONDS < deadline )); do
    drawn=$(fully_drawn)
    [[ -n "$drawn" ]] && break
    sleep 1
  done
  echo "$drawn"
}

echo "== Seed the data set"
require_unlocked
run_mode seed 900 || { echo "FAIL seed" >&2; exit 2; }
grep -m1 "SEEDED" "$OUT_DIR/logcat-seed.txt" || true

if runs cold-start; then
  echo "== Warm-up: three launches, not timed"
  for _ in 1 2 3; do
    require_unlocked
    drawn=$(launch_once)
    # A launch that did not draw because the lock screen showed stops the run.
    [[ -n "$drawn" ]] || require_unlocked
  done

  echo "== Cold start: 30 trials"
  : > "$OUT_DIR/launch.txt"
  for trial in $(seq 0 29); do
    require_unlocked
    drawn=$(launch_once)
    # A launch that did not draw because the lock screen showed is no trial.
    [[ -n "$drawn" ]] || require_unlocked
    printf 'cold-start\t%s\t%s\n' "$trial" "${drawn:-FAIL}" | tee -a "$SAMPLES"
  done
fi

if runs setsave; then
  echo "== Set save: 100 trials"
  require_unlocked
  samples_of_run setsave 600
fi

if runs navigation; then
  echo "== Navigation: 20 rounds of five transitions"
  require_unlocked
  samples_of_run navigation 900

  echo "== Memory baseline after the navigation run (no pass limit)"
  "${ADB[@]}" shell dumpsys meminfo "$PACKAGE" | tr -d '\r' > "$OUT_DIR/meminfo.txt"
  grep -m1 -E "TOTAL PSS|TOTAL:" "$OUT_DIR/meminfo.txt" || true
fi

if [[ "$RECONNECT" == true && -z "$ONLY" ]]; then
  echo "== Reconnect: 30 trials"
  "${ADB[@]}" shell am force-stop "$PACKAGE"
  "${ADB[@]}" logcat -c
  "${ADB[@]}" shell am start -n "$PACKAGE/$ACTIVITY" > /dev/null
  echo "On the device, start a workout and connect the heart rate sensor."
  echo "Then make the sensor lose the link 30 times, and wait for each reconnect."
  read -r -p "Press Enter when the 30 disconnects are done. " _
  "${ADB[@]}" logcat -d -s Kynex:I | tr -d '\r' > "$OUT_DIR/logcat-reconnect.txt"
  sed -n 's/.*HeartRateReconnectAttempt .*delayMilliseconds=\([0-9.]*\).*/\1/p' "$OUT_DIR/logcat-reconnect.txt" \
    | awk '{ printf "reconnect\t%d\t%s\n", NR - 1, $1 }' >> "$SAMPLES"
  # A disconnect with no reported attempt is a failed trial.
  printf 'reconnect\t-\tABORTED\n' >> "$SAMPLES"
fi

if [[ "$KEEP" != true && "$INSTALLED" == true ]]; then
  "${ADB[@]}" uninstall "$PACKAGE" >/dev/null 2>&1 || true
  INSTALLED=false
fi

summarize
