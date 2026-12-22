# QuotaDesk 4.4.0

[English](README.md) · **繁體中文**

在 Windows 桌面查看 AI 額度，讓多個模型分工完成同一個專案，並逐筆追蹤請求。

**[下載 Windows x64 正式版 ↗](https://github.com/KevinQianjin/QuotaDesk/releases/download/v4.4.0/QuotaDesk-4.4.0-Windows-x64.zip)** · [更新說明與校驗碼](https://github.com/KevinQianjin/QuotaDesk/releases/tag/v4.4.0) · [快速上手](#快速上手) · [監測中心](#監測中心)

<p>
<a href="https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en-720p.mp4">
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/film.jpg">
    <source media="(max-width: 600px)" type="image/webp" srcset="docs/media/readme/film-mobile.webp">
    <source type="image/webp" srcset="docs/media/readme/film.webp">
    <img src="docs/media/readme/film.jpg" width="100%" alt="60 秒認識 QuotaDesk，點圖下載 720p 英文有聲宣傳片">
  </picture>
</a>
</p>

**60 秒認識 QuotaDesk** · 3.0 原版宣傳片 · [1080p 英文有聲版](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.mp4) · [720p](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en-720p.mp4) · [英文字幕](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.srt)

## 快速上手

1. **升級前**請先存檔，從系統匣結束 QuotaDesk，備份 `%LOCALAPPDATA%\QuotaDesk` 和另外存放的專案資料夾。
2. 將 ZIP **完整解壓縮至新資料夾**，開啟 **QuotaDesk.exe**。此版本未經數位簽署，適用於 Windows 10／11 x64，需有 .NET Framework 4.7.2 以上版本，玻璃介面另需 [Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/)。
3. 初次使用可到 **Settings → Appearance → Language** 選「繁體中文」。在「總覽」按卡片上的 **…** 設定連線，點圓環看詳情，或到「設定 → 懸浮窗」讓額度常駐桌面。

[![QuotaDesk 4.4.0 總覽，顯示 Codex 和 Antigravity 額度、DeepSeek 和 Kimi 餘額](docs/media/readme/overview-zh-TW.png)](docs/media/readme/overview-zh-TW.png)

*本頁截圖使用新版介面與示例資料。*

## 一個專案，三種分工

在「工作台」選擇專案，可以直接和一個模型對話，也能開啟「團隊」指派角色。以產品發表簡報為例，讓 DeepSeek 提出切入角度、Codex 撰寫初稿、Antigravity 核對內容。到「會議室」跟進討論，在「文件」開啟成品。

交接給其他服務前，可以先確認要轉交的內容。送出任務會將選定的資料傳給該服務，並可能產生費用。

## 監測中心

[![監測中心並列三個平台的型號、推理設定與最近動態](docs/media/readme/monitor-zh-TW.png)](docs/media/readme/monitor-zh-TW.png)

- **Codex** · 在「歷史 → 按對話」展開每一輪，逐筆查看請求與推理強度變化。
- **Antigravity** · 查看 Hook 對應的本機步驟，了解哪些是暫時關聯，哪些尚未合併及原因。
- **DeepSeek** · 分別查詢各把 API 金鑰的餘額和可用模型。啟用監測後，可比對經 QuotaDesk 發出的新請求與 API 回傳的型號。

<details>
<summary>展開範例，追蹤一段包含兩輪請求的 Codex 對話</summary>

[![第一輪有兩筆請求，記錄的推理強度由低調整至中](docs/media/readme/history-zh-TW.png)](docs/media/readme/history-zh-TW.png)

點選任一筆請求即可查看關聯依據。新資料抵達後，暫時關聯可能改變。「本機對話摘要」與「懸浮窗顯示標題」可分別開啟，預設皆關閉。

</details>

懸浮窗的勾號表示型號與推理設定相符。Codex 和 Antigravity 的本機紀錄無法證明伺服器實際使用的模型。想獨立查看監測中心，可直接開啟 **ModelMonitor.exe**。

[使用指南](docs/guide.md#繁體中文快速上手) · [監測與隱私](glass/Model-Inspector.md#開啟監測中心) · [自行編譯](glass/README.md#building) · [素材來源](assets/studio/CREDITS.md) · [MIT 授權](LICENSE)
