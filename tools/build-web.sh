#!/usr/bin/env bash
# ブラウザ版を Builds/WebGL に作る（Git Bash 用）。公開は tools/publish-web.sh。
set -u; cd "$(dirname "$0")/.."; ROOT="$(pwd -W)"; mkdir -p Logs
U="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.6.3f1/Editor/Unity.exe}"
"$U" -batchmode -quit -projectPath "$ROOT" -buildTarget WebGL -logFile "$ROOT/Logs/build-web.log" -executeMethod DigitalWorld.EditorTools.ProjectSetup.BuildWebGL >/dev/null 2>&1; code=$?
grep -E "error CS|Shader error|^\[DW\]" Logs/build-web.log | sort -u | head -40; echo "build exit $code"; [ $code = 0 ] && ls -l Builds/WebGL/Build; exit $code
