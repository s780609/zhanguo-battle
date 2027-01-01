#!/bin/bash
# 不開 Unity 看大地圖的畫面：貼圖和模型由 Look.cs 倒出來，著色器由 hlsl.js 轉成網頁看得懂的，用沒有視窗的 Chromium 畫成圖。
# 只給開發用，改著色器或地形時不用每次等打包；和遊戲裡的畫面幾乎一樣，但最後還是以打包後的截圖為準。
# 用法：tools/look/look.sh [-r] 寬x高 鏡頭…
#   -r 先重算立體地形（改過 tools/campaign 的 Relief.cs 時）
#   鏡頭是「名字:城名:往東:往南:多遠:轉向:仰角」或「名字:X:Z:多遠:轉向:仰角」，後面的可以省略
#   季節用環境變數 SEASON=0 到 3（春夏秋冬），開局用 YEAR=350 或 286
# 例：SEASON=2 tools/look/look.sh 1280x720 guan:735:785:110:.5 xianyang:咸陽:0:10:60
# 圖存在 tools/look/png。需要 .NET 8、Node、Playwright 和 Chromium。
set -e
cd "$(dirname "$0")"
repo=$(cd ../.. && pwd)
if [ "$1" = -r ]; then shift; dotnet run --project ../campaign -c Release -- relief "$repo/Assets/Resources/Art/realm.bytes"; fi
size=$1; shift
mkdir -p out png
dotnet build --nologo -v q -c Release -o bin/out
dotnet bin/out/look.dll "$repo" out "${SEASON:-0}" "$@"
names=(); for a in "$@"; do names+=("${a%%:*}"); done
node shoot.js "$repo" "$size" "${names[@]}"
