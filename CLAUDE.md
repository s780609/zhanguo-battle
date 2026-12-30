# 戰國會戰

- 平台是 Windows PC（Unity 6000.7.1f1，滑鼠鍵盤）。不再做瀏覽器版；根目錄的網頁版只留作規則測試的對照。
- 每一版都要有可執行檔：推到 `main` 會由 `.github/workflows/release.yml` 自動打包並發到 Releases。推完要確認那一版真的發佈成功，失敗就修到好。
- 推之前先跑 `dotnet test Tests/Core.Tests`。改過介面文字要重跑 `python3 tools/build_text.py`，不然新字會變成別的字型。
- 規則以 C# 為準，`sim.js` 不再跟著改；它只用來對照編制、地形和模型。改規則要先寫測試，並用 `tools/arena` 重量七國平衡。
- 註解、文件、commit 訊息用繁體中文。
