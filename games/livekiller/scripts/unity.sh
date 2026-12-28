#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
mkdir -p builds
task=${1:-Prepare}
case "$task" in
 Android) set -- -quit -buildTarget Android;;
 IOS)
    "${UNITY_EDITOR:?Set path to Unity binary}" -batchmode -quit -buildTarget iOS -projectPath "$PWD/client" -logFile "$PWD/builds/IOS-Setup.log" -executeMethod BuildArena.Prepare
    set -- -quit -buildTarget iOS;;
 Prepare) set -- -quit;;
 Smoke) set -- ;;
 *) exit 2;;
esac
exec "${UNITY_EDITOR:?Set path to Unity binary}" -batchmode -projectPath "$PWD/client" -logFile "$PWD/builds/$task.log" -executeMethod "BuildArena.$task" "$@"
