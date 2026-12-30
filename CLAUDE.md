# 戰國會戰

- 平台是 Windows PC（Unity 6000.7.1f1，滑鼠鍵盤）。不再做瀏覽器版；根目錄的網頁版只留作規則測試的對照。
- 每一版都要有可執行檔：推到 `main` 會由 `.github/workflows/release.yml` 自動打包並發到 Releases。推完要確認那一版真的發佈成功，失敗就修到好。
- 推之前先跑 `dotnet test Tests/Core.Tests`。改過介面文字要重跑 `python3 tools/build_text.py`，不然新字會變成別的字型。
- 改規則時要同步改 `sim.js` 並重跑 `tools/golden.js`，或明確更新測試。
- 註解、文件、commit 訊息用繁體中文。
