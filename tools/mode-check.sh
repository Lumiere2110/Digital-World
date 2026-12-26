#!/usr/bin/env bash
# トレーニングとオンライン対戦の自動確認（Git Bash 用）。手元のサーバーを立て、ゲームを何個か起動して対戦させる。先に play-check.sh でビルドしておく。 ゲームは見えないデスクトップで動く（run-hidden.ps1）ので、画面もマウスも奪わない。
set -u; cd "$(dirname "$0")/.."; ROOT="$(pwd -W)"; S="$ROOT/Logs/modes"; rm -rf Logs/modes; mkdir -p Logs/modes; PORT="${PORT:-8791}"
LAG="${LAG:-40}" node Server/local.js "$PORT" > Logs/server.log 2>&1 & SERVER=$!; sleep 0.6
run() { powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 60 Builds/Windows/DigitalWorld.exe -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile "$ROOT/Logs/mode-$2.log" -dw-autoshot "$S" -dw-net "$1" -dw-server "ws://127.0.0.1:$PORT" >/dev/null; echo "$2 exit $?"; }
run train train & A=$!; run host host & B=$!; run guest guest & C=$!; wait $A $B $C
run random random1 & A=$!; run random random2 & B=$!; wait $A $B; kill $SERVER; cat Logs/modes/{train,host,guest}.txt Logs/modes/random*.txt
