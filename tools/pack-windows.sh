#!/usr/bin/env bash
# 配布用の zip を作る（Git Bash 用）：bash tools/pack-windows.sh 出力.zip
# DLL に残る「ビルドしたPCのフォルダ」（デバッグ用のパス。動作には不要）は、同じ長さの文字で消す。
set -eu; cd "$(dirname "$0")/.."; OUT="$1"; W="$(mktemp -d)"; trap 'rm -rf "$W"' EXIT
cp -r Builds/Windows "$W/g"; rm -rf "$W"/g/*DontShipItWithYourGame*
node -e '
const fs=require("fs"),path=require("path"),dir=process.argv[1];
for(const f of fs.readdirSync(dir,{recursive:true})){const p=path.join(dir,f);if(!/^DW\..*\.dll$/.test(path.basename(p)))continue;const b=fs.readFileSync(p);let i=-1,n=0;while((i=b.indexOf(":\\Users\\",i+1))>0){const e=b.indexOf(0,i);b.fill(95,i-1,b.lastIndexOf(92,e)+1);n++}fs.writeFileSync(p,b);console.log(path.basename(p),n)}' "$(cygpath -w "$W/g")"
if grep -rlaE ':\\Users\\' "$W/g" --include='DW.*.dll'; then echo "パスが残っている"; exit 1; fi
rm -f "$OUT"; /c/Windows/System32/tar.exe -a -c -f "$(cygpath -w "$OUT")" -C "$(cygpath -w "$W/g")" .; unzip -tq "$OUT"; ls -l "$OUT"
