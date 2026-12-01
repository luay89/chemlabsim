#!/usr/bin/env bash
# Real-device smoke test for the ChemLabSim Android build.
#
# What it does, in order:
#   1. (optional, --build) rebuilds Builds/Android/ChemLabSim.apk with the batch AndroidBuild method
#   2. installs the APK on the connected device (adb install -r)
#   3. launches the app and streams a Unity-filtered logcat to Builds/Android/device-logs/
#   4. after --seconds (default 120) of manual testing, takes a screenshot, stops the capture
#      and prints a summary: crashes, uncaught exceptions, shader/resource errors, ANRs
#
# Usage:
#   tools/android/device_test.sh [--build] [--seconds N] [--serial SERIAL]
#
# Requirements:
#   - adb on PATH, or ANDROID_SDK_ROOT / ANDROID_HOME set, or UNITY_EDITOR_DIR set
#     (the Unity-bundled SDK is used as a fallback)
#   - for --build: UNITY_EDITOR_DIR or unity-editor on PATH (Unity 2022.3.62f3 with Android support)
#   - a device connected over USB with USB debugging enabled (adb devices must list it as "device")

set -u

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APK="$REPO_ROOT/Builds/Android/ChemLabSim.apk"
APP_ID="com.chemlabsim.app"
LOG_DIR="$REPO_ROOT/Builds/Android/device-logs"
STAMP="$(date +%Y%m%d-%H%M%S)"

BUILD=0
SECONDS_TO_TEST=120
SERIAL=""
while [ $# -gt 0 ]; do
    case "$1" in
        --build)   BUILD=1 ;;
        --seconds) shift; SECONDS_TO_TEST="$1" ;;
        --serial)  shift; SERIAL="$1" ;;
        *) echo "Unknown option: $1"; exit 2 ;;
    esac
    shift
done

# ---------- locate adb ----------
find_adb() {
    command -v adb && return 0
    for root in "${ANDROID_SDK_ROOT:-}" "${ANDROID_HOME:-}" \
                "$HOME/Android/Sdk" \
                "${UNITY_EDITOR_DIR:-}/Data/PlaybackEngines/AndroidPlayer/SDK"; do
        [ -n "$root" ] && [ -x "$root/platform-tools/adb" ] && { echo "$root/platform-tools/adb"; return 0; }
    done
    return 1
}
ADB="$(find_adb)" || { echo "ERROR: adb not found. Install platform-tools or set ANDROID_SDK_ROOT / UNITY_EDITOR_DIR."; exit 1; }
[ -n "$SERIAL" ] && ADB="$ADB -s $SERIAL"

# ---------- optional fresh build ----------
if [ "$BUILD" = 1 ]; then
    UNITY="${UNITY_EDITOR_DIR:+$UNITY_EDITOR_DIR/Unity}"
    [ -x "${UNITY:-/nonexistent}" ] || UNITY="$(command -v unity-editor || true)"
    [ -x "${UNITY:-/nonexistent}" ] || { echo "ERROR: Unity editor not found; set UNITY_EDITOR_DIR."; exit 1; }
    echo "== Building APK (this takes a while) =="
    "$UNITY" -batchmode -quit -nographics \
        -projectPath "$REPO_ROOT" \
        -buildTarget Android \
        -executeMethod ChemLabSimV3.Editor.AndroidBuild.BuildApk \
        -logFile "$REPO_ROOT/Builds/Android/build-$STAMP.log" || {
            echo "BUILD FAILED — see Builds/Android/build-$STAMP.log"; exit 1; }
fi

[ -f "$APK" ] || { echo "ERROR: $APK not found. Run with --build or build from the Unity menu."; exit 1; }

# ---------- device ----------
DEVICE_STATE="$($ADB get-state 2>/dev/null || true)"
if [ "$DEVICE_STATE" != "device" ]; then
    echo "ERROR: no device in 'device' state. Output of adb devices:"
    $ADB devices -l
    exit 1
fi
MODEL="$($ADB shell getprop ro.product.model | tr -d '\r')"
ANDROID_VER="$($ADB shell getprop ro.build.version.release | tr -d '\r')"
echo "== Device: $MODEL (Android $ANDROID_VER), APK: $(du -h "$APK" | cut -f1) =="

# ---------- install & launch ----------
echo "== Installing =="
$ADB install -r "$APK" || { echo "ERROR: install failed."; exit 1; }

mkdir -p "$LOG_DIR"
LOG="$LOG_DIR/logcat-$STAMP.txt"
$ADB logcat -c
echo "== Launching $APP_ID; capturing logcat to $LOG =="
$ADB shell monkey -p "$APP_ID" -c android.intent.category.LAUNCHER 1 >/dev/null
$ADB logcat -v time > "$LOG" &
LOGCAT_PID=$!

echo "== Test by hand for $SECONDS_TO_TEST s (mix reactions, Learn tab, titration, periodic table, heating lab) =="
sleep "$SECONDS_TO_TEST"

$ADB exec-out screencap -p > "$LOG_DIR/screen-$STAMP.png" 2>/dev/null && \
    echo "Screenshot: $LOG_DIR/screen-$STAMP.png"
kill "$LOGCAT_PID" 2>/dev/null
wait "$LOGCAT_PID" 2>/dev/null

# ---------- summary ----------
echo
echo "== Summary ($LOG) =="
PROBLEMS=0
report() {  # report <label> <grep-pattern>
    local n
    n=$(grep -c -E "$2" "$LOG" || true)
    if [ "$n" -gt 0 ]; then
        PROBLEMS=1
        echo "-- $1: $n line(s); first 5:"
        grep -E "$2" "$LOG" | head -5
    else
        echo "-- $1: none"
    fi
}
report "Native crashes"        "FATAL EXCEPTION|SIGSEGV|SIGABRT|tombstone"
report "Uncaught C# exceptions" "Unity.*(Exception|Error):|AndroidRuntime.*Error"
report "ANRs"                   "ANR in $APP_ID"
report "Missing shaders/resources" "Shader.*not found|not supported on this platform|Resources\\.Load.*null|WARNING: Shader"
echo
if [ "$PROBLEMS" = 0 ]; then
    echo "RESULT: no crashes, exceptions, ANRs or shader errors in the captured window."
else
    echo "RESULT: problems found — read $LOG and fix before release."
fi
