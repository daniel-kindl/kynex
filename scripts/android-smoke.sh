#!/usr/bin/env bash
# Runs the Kynex Android host smoke checks on a connected device (issue #6).
#
# Usage: scripts/android-smoke.sh [--serial SERIAL] [--out DIR] [--timeout SECONDS]
#                                 [--grant] [--keep]
#
# --grant grants the runtime permissions with "pm grant" after install, for
# devices without a person to answer the prompts (for example an emulator).
# Without it, a person answers the real permission prompts on the device.
# --keep keeps the smoke app installed after the run. Without it, the smoke
# package is removed on exit so the device stays clean.
#
# The script builds and installs a clean Release APK, launches the harness
# with the intent extra "smoke", and reads the harness results from logcat
# (tag KynexSmoke). Without the extra, the APK starts the workout app. The harness logs only
# check outcomes, never heart rate values or other health data.
# Exit status: 0 when every required check passes, 1 otherwise.
set -euo pipefail

FRAMEWORK=net11.0-android
SERIAL=""
OUT_DIR=""
TIMEOUT=240
GRANT=false
KEEP=false
INSTALLED=false
# Smoke builds use their own application ID, like a debug build. The clean
# install below can then never remove the data of a real Kynex install.
PACKAGE=dev.danielkindl.kynex.smoke
ACTIVITY=dev.danielkindl.kynex.MainActivity
PROJECT=src/Kynex.Android/Kynex.Android.csproj

# The harness must report each of these checks with PASS.
REQUIRED_CHECKS=(
  launch.activity
  clock.boottime
  permission.notifications
  permission.bluetooth
  service.foreground
  notification.posted
  notification.actions
  timer.notification
  timer.cues
  ble.scan
  ble.connect
  ble.subscribe
  ble.measurement
  service.stop
)

need_value() {
  if [[ $# -lt 2 || -z "$2" || "$2" == --* ]]; then
    echo "Option $1 needs a value." >&2
    exit 2
  fi
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --serial) need_value "$@"; SERIAL="$2"; shift 2 ;;
    --out) need_value "$@"; OUT_DIR="$2"; shift 2 ;;
    --timeout) need_value "$@"; TIMEOUT="$2"; shift 2 ;;
    --grant) GRANT=true; shift ;;
    --keep) KEEP=true; shift ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

if [[ ! "$TIMEOUT" =~ ^[0-9]+$ ]]; then
  echo "--timeout needs a whole number of seconds." >&2
  exit 2
fi

for tool in adb awk column dotnet find grep sha256sum stat; do
  command -v "$tool" >/dev/null || { echo "Required tool not found: $tool" >&2; exit 2; }
done

# Do not send Avalonia build telemetry.
export AVALONIA_TELEMETRY_OPTOUT=1

ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"
OUT_DIR=${OUT_DIR:-"$ROOT/artifacts/android-smoke/$FRAMEWORK"}
mkdir -p "$OUT_DIR"

ADB=(adb)
[[ -n "$SERIAL" ]] && ADB+=(-s "$SERIAL")

cleanup() {
  if [[ "$KEEP" != true && "$INSTALLED" == true ]]; then
    "${ADB[@]}" uninstall "$PACKAGE" >/dev/null 2>&1 || true
  fi
}
trap cleanup EXIT

if [[ ! -f "$PROJECT" ]]; then
  echo "FAIL build: $PROJECT does not exist" >&2
  exit 1
fi

if [[ "$("${ADB[@]}" get-state 2>/dev/null | tr -d '\r')" != "device" ]]; then
  echo "FAIL device: no authorized Android device found (use --serial when multiple devices are connected)" >&2
  exit 2
fi

echo "== Build ($FRAMEWORK, Release)"
# The smoke build has its own output folders, so a later build of the app does not reuse its app ID. They are
# environment variables, not -p: properties, so the SDK still adds the framework and runtime folders.
OutputPath="bin/Release-smoke/" IntermediateOutputPath="obj/Release-smoke/" \
  dotnet build "$PROJECT" --configuration Release --framework "$FRAMEWORK" \
  -warnaserror -p:ApplicationId="$PACKAGE" | tee "$OUT_DIR/build.log" | tail -3
APK=$(find "src/Kynex.Android/bin/Release-smoke/$FRAMEWORK" -name "$PACKAGE-Signed.apk" | head -1)
[[ -f "$APK" ]] || { echo "FAIL build: signed APK not found" >&2; exit 1; }

echo "== Device"
{
  echo "model=$("${ADB[@]}" shell getprop ro.product.model | tr -d '\r')"
  echo "release=$("${ADB[@]}" shell getprop ro.build.version.release | tr -d '\r')"
  echo "sdk=$("${ADB[@]}" shell getprop ro.build.version.sdk | tr -d '\r')"
  echo "abi=$("${ADB[@]}" shell getprop ro.product.cpu.abi | tr -d '\r')"
  echo "build=$("${ADB[@]}" shell getprop ro.build.id | tr -d '\r')"
  echo "apk_sha256=$(sha256sum "$APK" | cut -d' ' -f1)"
  echo "apk_bytes=$(stat -c %s "$APK")"
} | tee "$OUT_DIR/device.txt"

echo "== Clean install"
"${ADB[@]}" uninstall "$PACKAGE" >/dev/null 2>&1 || true
"${ADB[@]}" install "$APK" >/dev/null
INSTALLED=true

if [[ "$GRANT" == true ]]; then
  echo "== Grant runtime permissions (pm grant)"
  for permission in android.permission.POST_NOTIFICATIONS android.permission.BLUETOOTH_SCAN \
    android.permission.BLUETOOTH_CONNECT; do
    "${ADB[@]}" shell pm grant "$PACKAGE" "$permission"
  done
  echo "permissions=pm-grant" >> "$OUT_DIR/device.txt"
else
  echo "permissions=user-prompt" >> "$OUT_DIR/device.txt"
fi

echo "== Launch the harness"
"${ADB[@]}" logcat -c
"${ADB[@]}" shell am start -n "$PACKAGE/$ACTIVITY" --ez smoke true | tr -d '\r'

echo "== Waiting for the harness (up to ${TIMEOUT}s). Answer the permission prompts on the device."
LOG="$OUT_DIR/harness.log"
: > "$LOG"
deadline=$((SECONDS + TIMEOUT))
while (( SECONDS < deadline )); do
  "${ADB[@]}" logcat -d -s KynexSmoke:I | tr -d '\r' > "$LOG"
  grep -q "KynexSmoke: DONE" "$LOG" && break
  sleep 2
done
"${ADB[@]}" logcat -d -b crash | tr -d '\r' > "$OUT_DIR/crash.log" || true

echo "== Cold start of the workout app (no harness)"
"${ADB[@]}" shell am force-stop "$PACKAGE"
sleep 2
"${ADB[@]}" shell am start -W -n "$PACKAGE/$ACTIVITY" | tr -d '\r' | tee "$OUT_DIR/launch.txt"
"${ADB[@]}" shell am force-stop "$PACKAGE"

echo "== Results"
status=0
results="$OUT_DIR/results.tsv"
printf 'check\tresult\tdetail\n' > "$results"
for check in "${REQUIRED_CHECKS[@]}"; do
  line=$(grep -E "KynexSmoke: RESULT $check (PASS|FAIL|NOT_RUN)" "$LOG" | tail -1 || true)
  if [[ -z "$line" ]]; then
    result=MISSING; detail="no result reported"
  else
    rest=${line#*RESULT $check }
    result=${rest%% *}
    detail=${rest#"$result"}; detail=${detail# }
  fi
  [[ "$result" == PASS ]] || status=1
  printf '%s\t%s\t%s\n' "$check" "$result" "$detail" >> "$results"
done
cold=$(grep -E '^TotalTime:' "$OUT_DIR/launch.txt" | awk '{print $2}' || true)
measured=$(grep -E '^Activity:' "$OUT_DIR/launch.txt" | awk '{print $2}' || true)
if [[ "$measured" == "$PACKAGE/$ACTIVITY" || "$measured" == "$PACKAGE/.MainActivity" ]] \
  && grep -q '^LaunchState: COLD' "$OUT_DIR/launch.txt" && [[ "$cold" =~ ^[0-9]+$ ]] && (( cold <= 3000 )); then
  printf 'launch.cold_start\tPASS\tTotalTime=%s ms (target <= 3000 ms, D-022)\n' "$cold" >> "$results"
else
  printf 'launch.cold_start\tFAIL\tTotalTime=%s activity=%s\n' "${cold:-unknown}" "${measured:-unknown}" >> "$results"
  status=1
fi
grep -q "KynexSmoke: DONE" "$LOG" || { echo "Harness did not finish before the timeout." >&2; status=1; }
column -t -s $'\t' "$results"
echo "Evidence: $OUT_DIR"
exit $status
