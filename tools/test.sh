#!/usr/bin/env bash
# ルールのテスト（CPU 同士の試合を含む）。試合は互いに独立なので並列に回す。失敗と件数、試合の要約だけを表示する。
cd "$(dirname "$0")/../Tests.DotNet" && timeout "${LIMIT:-100}" dotnet test --nologo -v q --logger "console;verbosity=detailed" "$@" < /dev/null 2>&1 | sed 's/^ *//' | grep -vE "^成功 |^Passed " | grep -E "error|勝者|Message|Expected|But was|Failed|失敗|Exception|例外|合計数|成功:|Total|Passed:" | sort -u | head -70
