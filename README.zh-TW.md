# QuotaDesk 4.5.0

[English](README.md) · **繁體中文**

在 Windows 桌面查看 AI 剩餘額度，讓不同模型分工，把完成的文件存到自己的電腦。

**[下載 Windows 安裝程式 · x64](https://github.com/KevinQianjin/QuotaDesk/releases/download/v4.5.0/QuotaDesk-4.5.0-Setup.exe)** · [更新說明](https://github.com/KevinQianjin/QuotaDesk/releases/tag/v4.5.0) · [快速上手](#get-started) · [完整功能](#contents) · [60 秒宣傳片](#film)

<picture>
  <source media="(max-width: 600px)" srcset="docs/media/readme/mobile-zh-TW.png">
  <img src="docs/media/readme/hero-zh-TW.png" width="100%" alt="QuotaDesk 的 3D 團隊正在審閱發表簡報，旁邊是額度總覽和桌面懸浮窗">
</picture>

**同一個專案，三種看法。** 在[工作台](#workspace)寫簡報，到 [3D 會議室](#studio)看團隊審稿，再從[文件](#files)開啟 Word 成品。開啟[監測中心](#monitor)可逐筆檢視已記錄的請求。

<a name="film"></a>

**60 秒認識 QuotaDesk** · 3.0 原版宣傳片 · [1080p 英文有聲版](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.mp4) · [720p](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en-720p.mp4) · [英文字幕](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.srt)

<details>
<summary>展開觀看無聲預覽</summary>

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

</details>

<a name="contents"></a>

## 功能導覽

| 我想要… | 功能入口 |
| --- | --- |
| 安排工作時間 | [01 額度總覽](#quota) · [02 桌面懸浮窗](#widget) |
| 分工合作 | [03 工作台](#workspace) · [04 討論與團隊分工](#team) · [05 3D 會議室](#studio) |
| 延續工作進度 | [06 工作交接](#handoff) · [07 本機文件](#files) · [08 記憶中心](#memory) |
| 檢查執行狀況 | [09 監測中心](#monitor) · [10 自動化與費用](#automation) |
| 調整設定 | [11 外觀與個人化](#appearance) · [12 隱私與儲存](#privacy) |

[安裝](#get-started) · [平台支援](#providers) · [實作範例](#examples) · [快捷鍵](#shortcuts) · [常見問題](#faq) · [編譯](#build) · [版本與授權](#releases)

<a name="get-started"></a>

## 快速上手

**Windows 10 或 11 x64** · .NET Framework 4.7.2 以上 · 玻璃介面需安裝 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。

1. **升級前**先存檔，從系統匣結束舊版並[備份資料](#privacy)。本版未經數位簽署，請將安裝檔的 SHA-256 與隨附的校驗碼比對。
2. **執行安裝程式**。首次安裝可沿用預設位置、輸入路徑（如 `D:\Apps\QuotaDesk`）或按「瀏覽」。按「下一步」確認位置，再按「安裝」。桌面捷徑和登入時自動啟動都可選。之後從開始功能表開啟 **QuotaDesk**。首次使用可選繁體中文、主題、連線和懸浮窗，也可略過。升級會沿用現有資料。
3. 到「總覽」按平台卡片上的 **…** 設定連線。想先在本機試用，可在「工作台」建立專案，然後到「文件 → 新增文件」建立空白 Word 檔，全程不用發送模型請求。

**設定 → 應用程式與更新** 可重新執行引導、查看程式與資料位置、開啟診斷及檢查更新。預設只手動檢查正式版。自動檢查和測試版可分別開啟，下載與安裝都要自己確認。

<details>
<summary>首次引導預覽、安裝位置、修復、移除與免安裝版</summary>

<img src="docs/media/readme/setup-zh-TW.png" width="100%" alt="繁體中文首次引導，可逐一設定 Codex、Antigravity、DeepSeek 或 Kimi，也可略過">

- 程式預設安裝在 `%LOCALAPPDATA%\Programs\QuotaDesk`，個人設定與專案仍在 `%LOCALAPPDATA%\QuotaDesk`。請先確認新版本能開啟舊專案，再自行整理舊版解壓資料夾。
- 更新與修復會沿用安裝位置。如需換位置，請先移除程式並保留資料，再重新安裝。從 Windows「設定 → 應用程式」移除時，預設保留個人資料。程式會暫停接收並解除可安全辨識的整合，自訂 Hooks 需自行檢查。
- 若要清理，先勾選類別並查看清單，再確認刪除。工作文件和另存的成果不列入清理。刪除專案索引後，需從檔案總管開啟保留的文件。
- [免安裝 ZIP](https://github.com/KevinQianjin/QuotaDesk/releases/download/v4.5.0/QuotaDesk-4.5.0-Windows-x64.zip) 供進階使用。完整解壓後執行 `QuotaDesk.exe`。同一 Windows 帳戶下的安裝版與免安裝版共用資料，一次只執行一份。

</details>

*以下畫面使用現行介面及示範專案、額度與型號。實際可用型號與上限依帳戶而定。點截圖可放大檢視，點動圖可重播。*

<a name="providers"></a>

## 各平台支援哪些功能？

**Codex、Antigravity 與 DeepSeek** 可單獨工作、組隊、雙向交接及逐筆監測。**Kimi** 支援餘額查詢和付費 API 接手。

| 平台 | 連線方式與可查資料 |
| --- | --- |
| **Codex** | 登入官方 CLI 後可工作。支援本機額度回報與帳戶查詢，可檢視本機請求型號和輪次設定。 |
| **Antigravity** | 官方 CLI 狀態列回報 Gemini 額度。Hooks 和本機步驟提供型號與推理檔位資訊。 |
| **DeepSeek** | 用 API 金鑰工作和查餘額。可另查其他金鑰，啟用監測後可查看 QuotaDesk 發出的新請求。 |
| **Kimi** | 選擇建立 Moonshot API 金鑰的地區。中國站以人民幣計，國際站以美元計，無逐筆監測。 |

Gemini 聊天版與 Antigravity 其他模型的額度也可手動記錄。聊天訂閱與 API 餘額分開計算。

<a name="quota"></a>

## 01 · 額度總覽

**額度重設前，還夠完成一次審稿嗎？** 點圓環看剩餘量、時段、重設時間和資料來源。用箭頭切換時段，例如 Codex 有回報時可在五小時與每週額度間切換。

<p align="center">
  <a href="docs/media/readme/overview-zh-TW.png"><img src="docs/media/readme/overview-zh-TW.png" width="100%" alt="四張平台卡片並列，分別顯示兩組百分比額度與兩組 API 餘額"></a>
</p>

按「管理卡片」選擇要顯示的平台及順序。平台有提供明細時，可分別查看儲值與贈送餘額。餘額圓環的參考金額與提醒門檻分開設定，參考值設為零時只顯示中性外框。

<details>
<summary>同步頻率、額度回放與開工模式</summary>

- **查更新時間。**「同步診斷」分開顯示最近檢查與最新回報。Codex 監看本機紀錄，每十秒補查一次。Antigravity 每三秒檢查有沒有新的狀態列回報。已連線的餘額 API 在啟動、手動重新整理和約每五分鐘查詢一次，仍受平台限制。
- **回顧用量。** 開啟「額度回放」，拖動時間軸檢視最近 24 小時或七天內收到的回報。也可詢問人物最近的變化和下次重設時間。
- **規劃開工時段。** 選擇要追蹤的額度，設定 15 至 240 分鐘，將組合存成範本，比較同類工作的消耗。每項額度在該次開工期間首次跌破門檻時提醒一次。日常提醒還能分級設定，例如 30%、15%、5%。

</details>

<a name="widget"></a>

## 02 · 桌面懸浮窗

開啟「設定 → 懸浮窗 → 顯示懸浮窗」。滑鼠移入可展開額度，停在型號上可看摘要，點一下便能進入該平台的監測頁。

<p align="center">
  <a href="docs/media/readme/widget-zh-TW.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/widget-zh-TW.png">
      <source type="image/webp" srcset="docs/media/readme/widget-zh-TW.webp">
      <img src="docs/media/readme/widget-zh-TW.png" width="88%" alt="精簡圓環展開後顯示餘額、Codex 對話摘要與 Antigravity 暫時關聯">
    </picture>
  </a>
</p>

**看懂標記。** 綠勾表示型號和記錄的推理強度符合比對條件。即使用量不全或只有暫時關聯，也可能出現綠勾。藍色代表剛開始，紅色提醒參數異常，灰色代表資料不足。[了解核對方式](#monitor)。

<details>
<summary>尺寸、位置與透明度</summary>

可選 S、M、L、XL 與橫向或直向排列。自由模式可拖曳圓點移動，也能靠近工作列或系統匣。可調整透明度、霧面效果、淡出、人物和點擊穿透。透明表面直接透出下方視窗，無須擷取桌面。要關閉點擊穿透，請回主視窗設定。

</details>

<a name="workspace"></a>

## 03 · 工作台

從專案側欄建立「週五發表會」。選擇 Codex，附上試行結果，請它整理成一頁簡報，為每項行動列出負責人和期限。按 **Ctrl + Enter** 送出。按「閱讀與儲存」看全文，複製段落追問，或直接存成文件。

<p align="center">
  <a href="docs/media/readme/workspace-zh-TW.png"><img src="docs/media/readme/workspace-zh-TW.png" width="100%" alt="週五發表會專案中的簡報，附負責人與期限表格"></a>
</p>

| 下一步想做什麼？ | 選擇 |
| --- | --- |
| 請同一個模型修改一段文字 | 在原專案直接追問 |
| 聽取多方意見，再整理結論 | [模型討論](#team) |
| 分派研究、撰寫與驗核任務 | [團隊 → 分工](#team) |
| 換另一個平台接著做 | [預覽交接內容](#handoff) |

<details>
<summary>選型號、推理強度和工作資料夾</summary>

按平台旁的型號設定，重新讀取可用型號。可沿用預設值，或指定型號與平台支援的推理強度。採用建議前可以先看理由。本機表現推薦需有同一型號至少三次同類工作的紀錄。

<p align="center">
  <a href="docs/media/readme/model-zh-TW.png"><img src="docs/media/readme/model-zh-TW.png" width="77%" alt="Codex 型號、推理強度與建議理由"></a>
</p>

從側欄搜尋專案，在專案的 **…** 選單中重新命名或移除。「選擇工作資料夾」會改變本機工具可操作的範圍，分享工作前請核對路徑和寫入權限。單獨使用 Codex 時，輸入文字可預先準備本機 CLI 連線，按下送出前草稿仍留在電腦。

</details>

<a name="team"></a>

## 04 · 模型討論與團隊分工

**要做決定時**，開啟「任務卡 → 模型討論」，邀請 2 至 3 位成員討論 1 至 3 輪。同一平台也可以選不同型號，最後另選未參與討論的模型總結。先預覽共享文字與呼叫次數，討論後可把總結帶回單一模型追問。這個模式只產生文字。

**要交付文件時**，選「團隊 → 分工」，安排 2 至 6 個席位。以週五發表會為例，請 DeepSeek 整理研究資料、授權 Codex 寫入文件，再由 Antigravity 對照試行報告逐項核對數據。

<p align="center">
  <a href="docs/media/readme/team-zh-TW.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/team-zh-TW.png">
      <source type="image/webp" srcset="docs/media/readme/team-zh-TW.webp">
      <img src="docs/media/readme/team-zh-TW.png" width="94%" alt="切換研究員、執行者和驗核者，查看各自的任務與權限">
    </picture>
  </a>
</p>

每席可選型號、推理強度、人物、任務與權限。鎖定的分工會在套用模板時保留。執行中可補充下一步指示，或在當前步驟完成後暫停。

<details>
<summary>團隊模板、並行研究與驗收規則</summary>

- 從文件製作、軟體開發、學術研究、深度辯論或自主工作開始。可先看本機建議，或另行確認「AI 拆解」。後者會送出選定資料並可能消耗額度。常用分工可另存成團隊模板。
- 調整席位順序，讓符合條件的唯讀研究員並行工作，再選固定輪數或持續進行。可隨時介入，遇到平台錯誤、待授權或未處理的問題時可能暫停。
- 啟用「驗收通過即結束」時，最後一席須為唯讀驗核者。先寫明驗收條件，再檢視退件引文並交回執行者修正。自動修訂有次數上限，只有摘要時無法自動判定全文通過。

</details>

<a name="studio"></a>

## 05 · 3D 會議室

在同一個專案打開「會議室」。你是前方專席的主管，點主管可下達指示，點成員可檢視分工，點發言氣泡可閱讀全文，點牆上螢幕可查看議程。

<p align="center">
  <a href="docs/media/readme/studio-zh-TW.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/day-zh-TW.jpg">
      <source type="image/webp" srcset="docs/media/readme/studio-zh-TW.webp">
      <img src="docs/media/readme/day-zh-TW.jpg" width="100%" alt="主管下達指示，成員輪流發言、打字、驗核與歸檔">
    </picture>
  </a>
</p>

成員會依思考、打字和驗核切換動作。成功存檔後，人物會把文件送到檔案櫃。點**檔案櫃**可開啟本機文件，點**書架**或按 **M** 可查閱記憶。

<details>
<summary>鏡頭、人物與夜間燈光</summary>

按 **F6 → 視角 → 跟隨發言者**，讓鏡頭跟著發言席位。可選六種人物，調整動畫與日間、黃昏、夜間或跟隨 Windows 的光線。自動畫質會隨視窗調整，手動畫質最高可選 3840 × 2160。

<p align="center">
  <a href="docs/media/readme/night-zh-TW.jpg"><img src="docs/media/readme/night-zh-TW.jpg" width="88%" alt="同一間會議室切換為夜間燈光"></a>
</p>

</details>

[回到功能導覽](#contents)

<a name="handoff"></a>

## 06 · 工作交接

交接時會更換下一位接手者，專案繼續保留。你可以選擇對方會收到的內容。連線設定完成後，Codex、Antigravity 和 DeepSeek 彼此都能雙向交接。

1. 在工作台更換平台，或用「匯入工作」選擇本機 Codex 對話或 Antigravity 資料夾。完整交接設定也支援匯入 Markdown 交接單。
2. 檢查工作目標、近期對話、所選檔案、變更與驗證結果，移除不該交給下一個平台的內容。
3. 核對接手者後送出。若想先留在本機，可以免費匯出 Markdown 交接單。付費 API 交接也可以指定已設定金鑰的 Kimi。

<p align="center">
  <a href="docs/media/readme/handoff-zh-TW.png"><img src="docs/media/readme/handoff-zh-TW.png" width="86%" alt="從 Codex 交給 Antigravity 前，預覽簡報和試行結果兩份檔案"></a>
</p>

<details>
<summary>匯入既有工作與查看進度</summary>

<p align="center">
  <a href="docs/media/readme/import-zh-TW.png"><img src="docs/media/readme/import-zh-TW.png" width="76%" alt="工作交接可選 Codex 對話或開啟 Antigravity 資料夾"></a>
</p>

按 **Ctrl + K** 搜尋「工作交接」。從準備、回覆、檔案變更、本機驗證追蹤到最後結果，再追問或要求修改草稿。更換接手者時會再次顯示共享預覽。下一個模型取得選定的上下文，原平台的私人工作階段不會一併轉移。

</details>

<a name="files"></a>

## 07 · 本機文件與版本

**只想建立空白 Word 文件？** 選「文件 → 新增文件」即可在本機建立，不消耗模型額度。也可以把回覆另存為 Word、Markdown 或純文字檔。

<p align="center">
  <a href="docs/media/readme/files-zh-TW.png"><img src="docs/media/readme/files-zh-TW.png" width="100%" alt="專案文件列出完整 Windows 路徑，可開啟、定位、重新命名或移到資源回收筒"></a>
</p>

可直接開啟文件、在檔案總管中定位、重新命名或移到資源回收筒。每一列都顯示實際路徑。新檔預設存到 `%LOCALAPPDATA%\QuotaDesk\records.workspace\work-files\<工作識別碼>\`。更換資料夾後，舊檔保留在原處。

<details>
<summary>檢視修改與還原版本</summary>

套用修改前可先對照草稿與原文。若其他程式改動檔案，請重新核對差異。可依專案或檔名搜尋成果，比較前後版本，將舊版還原成新檔。若已收到回覆但寫入失敗，選「只重存檔案」即可沿用原回覆，避免重送請求。

</details>

<a name="memory"></a>

## 08 · 專案記憶

打開「工作台 → 記憶中心」，查看專案留下的紀錄。以週五簡報為例，可以固定「先小規模推出」這項決策，再給驗核者一則「逐項核對數據」的筆記。可依來源搜尋、修改、設為私人或忘記。

<p align="center">
  <a href="docs/media/readme/roles-zh-TW.png"><img src="docs/media/readme/roles-zh-TW.png" width="82%" alt="記憶中心裡的角色與專屬筆記"></a>
</p>

| 模式 | 新請求可以帶入哪些內容 |
| --- | --- |
| **專案隔離** | 預設模式。送出時不附加整理過的筆記及跨專案偏好，近期對話另有開關。 |
| **智慧記憶** | 經同意後，附上相關的非私人專案記憶及角色筆記。跨專案偏好須另行確認。 |
| **無記憶對話** | 以 Codex 臨時對話或 DeepSeek API 單獨提問，不附加專案文件、記憶或對話歷史。仍保留必要帳目。 |

<details>
<summary>決策、經驗與保存期限</summary>

可查看文件版本、先前退件原因及型號表現。本機規則能在電腦上整理筆記。AI 整理會使用所選服務，需另行同意，每十輪自動整理也須獨立啟用。

任務卡對話可依容量輪替、重啟後清除已完成的對話，或保留 7、30、90、365 天。記憶、專案進度、另存文件和平台紀錄分開管理。

</details>

<a name="monitor"></a>

## 09 · 監測中心

按「文件」旁的「監測中心」，再按「獨立開啟」 開啟可置頂的獨立視窗。選擇平台並連接來源。總覽顯示最近活動、記錄的型號與推理強度，歷史頁則解釋每筆資料的關聯依據。

<p align="center">
  <a href="docs/media/readme/monitor-zh-TW.png"><img src="docs/media/readme/monitor-zh-TW.png" width="100%" alt="Codex、Antigravity 和 DeepSeek 的監測總覽"></a>
</p>

**相符能證明什麼？** QuotaDesk 核對記錄中的參數。Codex 與 Antigravity 提供本機證據，DeepSeek 還可能傳回 API 型號標籤。這些資料都無法證實伺服器實際執行的模型權重或思考深度。

<details>
<summary>Codex · 從對話查到單筆請求</summary>

選「連接雙來源」，比對本機工作階段和官方 Hooks。啟用前先在 Codex 的「設定 → Hooks」核對兩個命令。在監測頁的「設定 → 資料來源」可選「雙來源比對」、「官方 Hooks」或「本機記錄」。`QuotaDesk.exe --monitor-codex` 可直接開啟此頁。

打開「歷史 → 對話」，展開輪次再點選請求。精確關聯需要對話、輪次和回覆識別碼都相符。缺回覆識別碼時，唯一相容的配對可暫時關聯，新資料抵達後可能重新分列。推理強度取自對應的本機輪次，單靠 Hooks 無法取得。

<p align="center">
  <a href="docs/media/readme/trace-zh-TW.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/history-zh-TW.png">
      <source type="image/webp" srcset="docs/media/readme/trace-zh-TW.webp">
      <img src="docs/media/readme/history-zh-TW.png" width="77%" alt="展開 Codex 對話與輪次，檢視兩筆請求和推理強度變化">
    </picture>
  </a>
</p>

「收到新請求」提示最多顯示五秒。「閒置」表示近期沒有開始訊號，長任務仍可能執行中。這個讀取器無法查看 Codex 雲端任務。

</details>

<details>
<summary>Antigravity · 看懂步驟、呼叫與暫時關聯</summary>

可單用本機記錄、官方 Hooks 或同時啟用兩者。雙來源比對時，讀取器接續讀取本機 `transcript.jsonl` 的完整資料列，與已授權的 PreInvocation 和 PostInvocation 事件比對。呼叫序號歸零時仍保留起始步驟。僅憑序號同為零或時間相近無法建立關聯。

若起點是 **219**，唯一符合條件的回覆在 **220**，這筆可先列在「歷史 → 暫時關聯」，待下一個起點確認範圍。雙來源開啟時會自動重查保留的紀錄。若候選不唯一或缺少邊界，可在「未合併」查看原因。

明確記錄的推理強度優先。若只能從 `-medium` 等後綴辨識，會標為「型號分級」。啟用行為分析後，可在資料齊全時查看耗時、快取命中、思考欄位長度及工具次數。執行 `Tools\AntigravityCheck.exe` 可在不安裝 Hooks 的情況下檢查本機相容性。

</details>

<details>
<summary>DeepSeek · 查詢多把金鑰與追蹤 API 請求</summary>

「DeepSeek → API 金鑰」可再加入最多 16 把查詢用金鑰。可命名、逐把或全部查詢，展開一列便能查看餘額、可用型號、時間與連線錯誤。部分成功表示其中一個端點可用。同帳戶金鑰可能共用餘額，請勿加總。

查詢用金鑰不會更換工作台金鑰。另行啟用 API 監測後，才能記錄 QuotaDesk 發出的新請求，包括串流、授權交接和本機腳本。可依專案分組，有資料時比對請求與回傳型號。串流中斷可能缺少結果。官網、手機與其他用戶端不在監測範圍內。

</details>

<details>
<summary>預期設定、行為異常與提醒</summary>

可依平台及其支援的專案或對話範圍設定預期型號和推理強度。只讀單一來源時，填齊兩項預期值才能完整比對。可選擇監測變更、衝突、降檔及來源中斷。行為分析可另外開關，異常延遲、快取用量或上下文變化與型號核對分開呈現。

提醒分為關閉、輕柔、標準和強烈。依序從只留歷史、程式內提示、Windows 通知，到懸浮窗脈動與選用提示音。可調整靜音時段、重複間隔及全螢幕靜音。Codex 與 Antigravity 可另行啟用本機摘要，查看對話標題、專案和子代理關係。標題只留在記憶體中，顯示於懸浮窗需再授權。

</details>

[回到功能導覽](#contents)

<a name="automation"></a>

## 10 · 自動化與費用

按 **Ctrl + K**，選「預算與輸出上限」調整目前專案。達到預算提醒額會顯示通知，工作仍可繼續並產生額外費用。每筆請求的輸出上限與平台限制依然有效。

<p align="center">
  <a href="docs/media/readme/budget-zh-TW.png"><img src="docs/media/readme/budget-zh-TW.png" width="74%" alt="人民幣預算提醒額與獨立的單次輸出 Token 上限"></a>
</p>

「核對用量」可查各次嘗試、Token、快取輸入及估算費用。斷線後先核對預留金額與平台用量，再決定是否重送。可對單一專案暫停付費，阻止新的付費請求。已送出的請求仍可能計費。

<details>
<summary>自動交接、驗證與付費續寫</summary>

- **自動交接**預設關閉。先授權一個接手平台與分享範圍。收到明確的額度耗盡訊號後可觸發一次交接。外部 Codex 工作須有近期結束的輪次，Antigravity 則須確認已停筆。僅有低額度警示或到達重設時間時不會送出。
- **自動審核**可套用符合條件且通過檢查的草稿，其餘留待人工核對。驗證命令在本機以你的 Windows 帳戶執行，即使用工作副本也只應執行可信命令。
- **DeepSeek 付費續寫**需另外開啟。平台明確回報長度截斷且已有部分正文時，最多可再送出兩筆另計費的請求。

</details>

<details>
<summary>連接自己的本機腳本</summary>

到交接進階設定的「帳目與腳本」啟用本機入口，儲存後發給腳本識別碼。用畫面上的本機位址呼叫 `POST /v1/chat/completions`，支援文字和串流，可用 `X-QuotaDesk-Step` 標示步驟。可依腳本、步驟及型號追蹤用量，限制重複失敗次數並單獨撤銷識別碼。

</details>

<a name="appearance"></a>

## 11 · 外觀與個人化

在「設定 → 外觀」切換英文或繁體中文、跟隨系統或選擇淺色與深色，調整介面字體和動態效果。懸浮窗的主題與透明度可獨立設定。

<p align="center">
  <a href="docs/media/readme/appearance-zh-TW.png"><img src="docs/media/readme/appearance-zh-TW.png" width="87%" alt="深色模式下的玻璃效果、動態、語言、字體與額度人物設定"></a>
</p>

「平衡」依顯示能力調整效果，「輕量」使用靜態表面並減少動態，「Liquid Glass」啟用完整效果。調整視窗時若不夠流暢，建議先試輕量模式，並將會議室畫質設為自動。

<details>
<summary>額度人物、提醒與經典介面</summary>

可選額度人物和互動方式，配對兩位人物表演重設動畫，並在「提醒與工具」調整低餘額提醒。雙人劇場會等新回報確認進入下一週期才播放，也可關閉動態。

經典介面位於「設定 → 應用程式與更新 → 切換至經典介面」。從系統匣可返回玻璃介面。兩者共用同一份專案資料。玻璃介面包含輕量模式在內都需要 WebView2。

</details>

<a name="privacy"></a>

## 12 · 隱私與本機資料

到「設定 → 進階設定 → 本機資料 → 查看」開啟 `%LOCALAPPDATA%\QuotaDesk`。要找個別成品，請看「文件」列出的完整路徑。送出前請核對接收平台與工具權限，依組織規範及平台條款，只分享已獲授權的資料。呼叫模型可能產生費用。

<p align="center">
  <a href="docs/media/readme/privacy-zh-TW.png"><img src="docs/media/readme/privacy-zh-TW.png" width="95%" alt="進階設定顯示本機資料位置與完整控制項入口"></a>
</p>

| 資料 | 儲存與使用方式 |
| --- | --- |
| 任務卡與專案記憶 | 儲存於本機 SQLite，使用目前 Windows 帳戶的 DPAPI 加密。工作文件、版本、匯出檔、交接紀錄和帳目不在此加密範圍。 |
| DeepSeek 和 Kimi API 金鑰 | 儲存於 Windows 認證管理員。Codex 和 Antigravity 使用各自的 CLI 登入狀態。 |
| 監測中心 | `Inspector` 資料夾存放設定與有限的中繼資料。事件不保存訊息、推理原文、金鑰或原始對話識別碼。監測不攔截網路流量，也不連接私有服務連接埠。 |

<details>
<summary>官方對話歷史與臨時模式</summary>

從「記憶中心」進入「對話與隱私」。預設優先使用臨時對話。「嚴格臨時模式」要求先確認 Codex 已建立臨時工作階段，並停用可能留下歷史的 Antigravity。DeepSeek 使用 API。若需在支援的情況下續接工作，也可以選擇保留官方對話。

<p align="center">
  <a href="docs/media/readme/policy-zh-TW.png"><img src="docs/media/readme/policy-zh-TW.png" width="73%" alt="官方對話模式、近期上下文與保存期限"></a>
</p>

選項套用於新請求。平台仍可能依各自政策保留用量或其他紀錄，臨時對話中斷後可能無法續接。

</details>

<details>
<summary>備份、清理與停止監測</summary>

- **備份。** 從系統匣結束程式後，複製完整本機資料夾，含可能存在的 SQLite `-journal`、`-wal`、`-shm` 檔案。另存的工作資料夾也要備份，還原時請保留原 Windows 帳戶。
- **清理。** 在「清理程式檔案」先檢查路徑和大小，再選暫存與已結束的工作、目前專案交接資料或完整重設。重設可能移除金鑰和已登記的另存檔。清理本機資料不會刪除平台歷史。
- **監測。** 關閉視窗後監測仍留在系統匣。暫停、解除來源連線、清除快取和移除 Hooks 是不同操作。結束程式後已核准的 Hooks 仍可能執行，詳見[移除說明](glass/Model-Inspector.md#本機檔案與停止監測)。

</details>

[回到功能導覽](#contents)

<a name="examples"></a>

## 三個實作範例

### 做一份發表簡報

> 請用附上的試行結果寫一頁簡報。每個數字都要標明來源，每項行動都要列出負責人和日期。

```mermaid
flowchart LR
  R["DeepSeek · 整理資料"] --> W["Codex · 撰寫 Word"] --> V{"Antigravity · 驗核"}
  V -->|待修正| W
  V -->|通過| F["從文件開啟"]
```

只授權執行者寫入，驗核者保持唯讀。交付前，檢查成品路徑及驗核引用的來源。

### 找出軟體錯誤

> 比較兩種可能造成匯入失敗的原因，選出改動最小的修正方式，列出可以捕捉問題的回歸測試。

```mermaid
flowchart LR
  A["討論成因"] --> B["整理結論"] --> C["單一模型提出修訂"] --> D["核對差異與測試"]
```

討論只附上相關檔案。把總結帶回單一模型，檢查修改建議，再用可信的測試命令驗證工作副本。

### 額度用盡時繼續專案

> 從上次已核對的草稿繼續，保留已確認的數字，列出仍須核對的項目。

```mermaid
flowchart LR
  A["查看額度"] --> B{"已用盡？"}
  B -->|否| C["繼續原工作"]
  B -->|是| D["預覽交接"] --> E["確認接手模型"]
```

先確認已停止寫入。移除無關檔案，核對接手平台與費用後送出。若請求曾中斷，請先查用量再決定是否重送。

<a name="shortcuts"></a>

## 快捷鍵與啟動方式

| 快捷鍵 | 操作 |
| --- | --- |
| **Ctrl + K** | 搜尋工作交接、核對用量、預算與輸出上限等命令 |
| **Ctrl + ,** | 開啟設定 |
| **Ctrl + Enter** | 送出工作台訊息 |
| **F6** / **F11** / **M** | 顯示會議室工具列、切換全螢幕、開啟記憶中心 |
| **Esc** | 關閉對話框、離開全螢幕或展開精簡監測視窗 |

開始功能表只需一個 **QuotaDesk** 捷徑。從「監測中心」可另開視窗，在「設定 → 應用程式與更新」可直達 Codex 監測與 Antigravity 診斷。進階工具位於「設定 → 進階設定 → 完整工作台控制項」。

<a name="faq"></a>

## 常見問題

<details>
<summary>為什麼重新整理後仍在等候額度？</summary>

重新整理會檢查已連接的來源。Codex 請確認工作階段資料夾，或使用帳戶查詢。Antigravity 請確認 CLI 已送出 Gemini 狀態列回報。API 餘額請核對金鑰與地區。「同步診斷」會列出最後一次成功回報。

</details>

<details>
<summary>團隊為什麼停下來？為什麼無法刪除專案？</summary>

點失敗回覆旁的「處理問題」，查看中斷席位與原因，檢查連線、型號、權限或退件草稿。有待核對帳目時，按 **Ctrl + K → 核對用量 → 原因與用量**。對照平台紀錄後再選「核對費用」。刪除專案前請先處理未結草稿與帳目。

</details>

<details>
<summary>模型已回覆，文件在哪裡？</summary>

到「文件」檢查儲存路徑。純文字回覆可按「閱讀與儲存」。團隊工作請確認執行者已獲選定資料夾的寫入權限。若檔案已另存他處，先開啟清單中的位置，避免重複建立。

</details>

<details>
<summary>頁面載入慢或記憶庫無法開啟，怎麼復原？</summary>

載入超過五秒後若出現「重試」，可重載畫面，無須重送工作。遇到儲存錯誤，先退出並備份整個資料夾，再用原 Windows 帳戶重開專案。請將資料庫與附屬檔案一起保留，詳見[中斷存檔復原說明](docs/guide.md#繁體中文快速上手)。

</details>

<a name="build"></a>

## 編譯與測試

在 Windows 上備妥 Node.js 24、Windows PowerShell 與 .NET Framework 4.7.2 以上版本，從儲存庫根目錄執行下列命令。

```powershell
node glass/version.mjs
powershell -File glass\build.ps1 -Test
```

在 Windows 上另裝 Inno Setup 6.7 後，執行 `powershell -File installer\package.ps1 -Test`，即可在 `bin\distribution` 取得安裝程式、免安裝 ZIP 與 SHA-256 校驗碼。詳見[打包說明](installer/README.md)。經典介面仍可用 `build.cmd` 編譯。

[快速開始](glass/Quick-start.txt) · [使用指南](docs/guide.md#繁體中文快速上手) · [監測與隱私](glass/Model-Inspector.md#開啟監測中心) · [編譯說明](glass/README.md#building) · [Windows 驗證清單](glass/Windows-verification.md)

<a name="releases"></a>

## 版本與授權

| 版本 | 主要變化 |
| --- | --- |
| **4.5.0** | Windows 單檔安裝、首次引導、更新檢查、修復與選擇性清理 |
| **4.4.0** · 正式版 | 對話與輪次歷史、暫時關聯和更清楚的懸浮窗核對標記 |
| **4.3.0** · 預覽版 | Codex、Antigravity、DeepSeek 共用的監測中心 |
| **4.0.0** · 正式版 | Liquid Glass 桌面介面 |

[所有版本](https://github.com/KevinQianjin/QuotaDesk/releases) · [回報問題](https://github.com/KevinQianjin/QuotaDesk/issues) · [回到功能導覽](#contents)

© 2026 CHEN Qianjin。QuotaDesk 程式碼與原創素材採用 [MIT 授權](LICENSE)。[Liquid Glass](https://github.com/bilalgursen/liquid-glass)、[會議室素材](assets/studio/CREDITS.md) 與[平台品牌圖示](assets/brands/SOURCES.md) 依各自授權及權利歸屬使用。
