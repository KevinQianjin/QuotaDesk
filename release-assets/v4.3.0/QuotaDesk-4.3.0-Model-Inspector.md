# QuotaDesk 4.3.0 · Model Monitor

## Open Monitor on Windows

1. Quit the previous copy in the system tray. Back up your data and extract the full ZIP to a new folder. Keep the four EXEs and three DLLs together. This unsigned Windows x64 build requires .NET Framework 4.7.2 or later and Microsoft Edge WebView2 Runtime.
2. Launch **QuotaDesk.exe**. Choose **Monitor** in the same row as Overview, Workspace, Studio and Files. The Glass and Lite interfaces both support this page. Select a platform, then **Settings → Data sources**. Existing Codex permissions are preserved. The two new platforms start disconnected.
3. On the All page, select a card or a recent event. **Changes only** filters the combined feed. Narrow windows show the cards and each platform has its own **History** tab. **Display** sets card order, visibility and separate-window opacity. Hiding a card leaves its access unchanged.
4. Choose **Open window**, use the tray, or run **ModelMonitor.exe**. Pin the window, use the diagonal arrows for compact mode or press **Esc** to expand it. **CodexMonitor.exe** opens the Codex tab. The same background process handles both windows.

## Antigravity

**AntigravityCheck.exe** is a separate read-only check. Click **Check locally** for recent file counts, model labels, switches and errors. It does not install hooks, send requests or save a report. The optional `--report` flag writes a summary to standard output. Redact even short IDs before sharing.

- **Local records** reads recent `brain\<conversation>\.system_generated\logs\transcript.jsonl` files under `%USERPROFILE%\.gemini\antigravity`, `antigravity-cli` and `antigravity-ide`. It also records QuotaDesk's own Antigravity CLI call settings. File changes and a ten-second fallback trigger updates. The reader checks up to 32 files, the last MiB per file, 12 MiB per scan and complete lines up to 256 KiB. It can miss older or unusually large events. Absence of a field does not prove the activity did not occur.
- **Compare both** also enables Hook metadata. Installation requires a separate review. If your version and policies support it, review PreInvocation and PostInvocation before enabling them. The user-level file is `%USERPROFILE%\.gemini\config\hooks.json`. An existing custom file stays untouched. Merge only the displayed entry if appropriate. A file alone does not establish support. Verify a new event after setup.
- A match requires a unique shared conversation, invocation and initial step count. A transcript step number alone is insufficient. When IDs are unavailable, the sources remain separate. The model fields describe local records and do not verify a server model. Subagent alerts are off by default.
- The optional CLI Status Line records the selected model and explicit effort separately. Reconnect the quota receiver from Overview if upgrading. Missing effort stays unknown. The presence of a thinking field cannot establish its intensity.

## DeepSeek

Select **Enable API monitoring** to record future DeepSeek chat completions that QuotaDesk already sends, including authorized handoffs and local scripts. The monitor sends no test prompt. It excludes balance checks, other clients, the website and mobile app. It does not import past usage.

A completed JSON response or stream with consistent response IDs can supply an API model label. A different label can reflect a provider alias. It cannot prove which weights ran. Missing labels, conflicting IDs, cancelled calls and incomplete streams do not get a match. Effort describes the explicit outgoing setting. Optional measurements include time to first output, elapsed time, usage and cache hits.

## Controls and privacy

Choose **Settings** within each platform for expected model and effort, minimum effort, notifications, behavior analysis, floating status and retention. Project or thread overrides use short local identifiers. Every provider has its own alert baseline. Model changes compare related records. Behavior alerts are separate from label comparisons. A fall in cache hit rate or a slower first output requires three outliers against 20 earlier usable samples. Three consecutive failures after at most four in the preceding 20 can flag a higher error rate.

The monitor reads local file or hook payload bytes to extract selected fields. It does not save message or reasoning text, API keys or raw conversation IDs in monitor events. It neither intercepts network traffic nor reads private service ports. There is no Codex Cloud integration. Original conversations and QuotaDesk workspace history follow their own settings.

The new caches are under `%LOCALAPPDATA%\QuotaDesk\Inspector\Antigravity` and `...\DeepSeek`. Each has access.json and up to 512 events in activity.json. History shows up to 180 per platform, with a default seven-day window. Expired entries are filtered on read and pruned on writes or a retention change. Clear a cache to delete it now. Local transcript records can reappear while access is enabled. To stop capture, pause or disconnect. User-level hooks can run after the window closes. Remove unchanged QuotaDesk hooks in **Data sources** or undo just your manual additions.

## Connect Codex

1. Open **Codex** in Monitor or use the Codex waveform from Overview.
2. Check the paths and your local policy.
3. Select **Connect both sources**. Check the paths before allowing access. An upgrade keeps existing choices. To switch between **Compare both**, **Official Hooks** and **Local records**, open **Settings → Data sources**.
4. In **Data sources**, review the hook configuration. Where policy permits, select **Install Hooks** or **Update receiver** if offered. Approve the two commands yourself in **Codex Settings → Hooks**. If you already maintain a hooks file, use **Install receiver only** and merge only the two supplied handlers into your existing configuration. QuotaDesk never grants trust or overwrites custom handlers.
5. Complete a new turn in local Codex. If necessary, restart Codex after reviewing the commands. Hooks cannot supply historical events. If your client does not offer these hooks, you can keep using local records.

## Read the display

- **Request models match** requires identical model labels and matching thread, turn and response IDs across both sources. An ID is only a pairing key. Timestamps are never used to match different sources.
- **New request** briefly marks a new PreModelRequest event. The indicator clears when matching activity ends or after at most five seconds. A start on its own creates no history entry or change alert. Starting or resuming monitoring skips older start signals.
- **Idle** means there is no recent start signal. A long request may still be running. The last recorded request or turn setting remains visible if available. A successful PostModelRequest or local usage record can provide a request label. A single source stays identified as such.
- **Turn settings only** means no usable request label. Effort comes from unambiguous `turn_context` metadata for the same turn. Hooks alone cannot establish effort. Conflicts and missing data stay visible. Select a record for source values, time, a shortened thread identifier and any changes.
- This feature reads local metadata only. It does not access remote tasks, query a model, read Codex diagnostic databases or inspect response model fields. It cannot verify network delivery, the model that executed the request or the actual amount of reasoning.

## Choose notifications

**Settings → Expected settings** lets you copy the latest request or enter a model ID and effort for all threads or one thread. Empty fields are ignored. These choices do not change Codex.

**Settings → Notifications** has four levels. Off retains history. Gentle adds an in-app indicator. Standard also requests a Windows notification. Strong adds a widget pulse and an optional chime with its own volume. Windows settings determine notification delivery and system sounds. **Test notification** previews the selected level, including during quiet hours.

Choose source conflicts, unexpected settings, model changes, lower or higher effort, a change to or from Persistent, source interruptions and recovery. Adjust the delay, repeat interval, full-screen mute and quiet hours. Model and effort changes compare observations in the same thread. The first scan establishes a baseline. Requests already in history do not cause a burst of change alerts.

**Behavior analysis** can be switched off. It can flag a context window shrink of more than 20% or three successive outliers against the median of 20 earlier usable samples for the same client, request model, effort and work mode. Reasoning counts must fall to half or less, or durations must at least double. Zero or missing recent counts cannot establish this signal. Hook timing includes scheduling delay. Turn duration can include tools and waits. The two timings have separate baselines. These signals cannot identify a model or infer effort.

**Show in floating widget** adds a status mark to the Codex ring when the existing widget and Codex card are visible. Hover to expand. Click the quota row for Overview or the model line for Codex Monitor. The ring still shows quota. With click-through enabled, use the tray instead.

## Local data and removal

- The suggested sessions folder uses your existing Codex quota folder or the sessions directory under CODEX_HOME or `%USERPROFILE%\.codex`. Other local clients sharing that folder may appear. Only explicit desktop metadata gets the Desktop label. The reader skips known child sessions, network paths, links, unfinished writes and lines over 256 KiB.
- File changes trigger a background refresh with a ten-second fallback. Initial reads cover up to 24 recent rollout files, their first line and up to 1.5 MiB per tail. Later reads reuse parsed metadata. The scan is bounded. Older or very large turns can have missing fields. History shows up to 180 records.
- The default local directory is `%LOCALAPPDATA%\QuotaDesk\Inspector`. It holds settings.json, window.json, a lock file, samples.json and the optional QuotaDesk.CodexHook.exe. Only a limited set of identifiers in hashed form, model labels, timestamps, attempt numbers and usage counts are cached by the receiver. It does not save prompts, reply text or credentials. Treat the files as private. The widget receives a summary only.
- **Settings → Local history** selects 1, 3, 7, 14 or 30 days. The default is 7. The cache holds at most 512 hook events. Expired events are excluded when read and trimmed on a new event or a retention change. **Clear Hooks cache** leaves original sessions intact, so local history can reappear.
- Closing the window leaves monitoring in the tray. Exiting QuotaDesk stops notifications. Approved hooks may still run and cache data while the app is closed. **Pause** suspends reading and capture. **Disconnect sources** revokes the app's data access without uninstalling hooks.
- To uninstall, remove unchanged QuotaDesk hooks under **Data sources**. For a manual merge, remove just the two QuotaDesk entries from your hooks file first. Disconnect, clear cached events and exit QuotaDesk before removing the Inspector folder. Keep other Codex files.

---

# 監測中心 · 繁體中文

## 開啟監測中心

1. 從系統匣退出舊版，備份資料，完整解壓到新資料夾。請保留四個 EXE 及三個 DLL。此 Windows x64 版本未簽署，需 .NET Framework 4.7.2 以上及 WebView2。
2. 執行 **QuotaDesk.exe**，點頂部與「總覽、工作台、會議室、文件」並列的 **監測中心**。選擇平台，再到該平台的「設定 → 資料來源」。沿用原本的 Codex 授權，新增的兩個平台預設未連接。
3. 「全部」提供三平台卡片，寬視窗另有「最近動態」及「只看變化」。點一筆可看明細。窄視窗可進入各平台「歷史」。右上角「顯示設定」可排序、隱藏及調整獨立視窗透明度。隱藏不會停止監測。
4. 點「獨立開啟」、系統匣入口或執行 **ModelMonitor.exe** 可另開視窗。按圖釘置頂，按斜箭頭縮小，按 **Esc** 展開。**CodexMonitor.exe** 可直達 Codex 分頁。

## Antigravity

- 先用 **AntigravityCheck.exe → 開始本機檢查** 查看近期記錄、型號切換及錯誤統計。此工具不安裝 Hooks、不發送請求、不保存報告。
- 「本機記錄」會檢查 `%USERPROFILE%\.gemini` 下的 `antigravity`、`antigravity-cli` 和 `antigravity-ide` 內的 `brain\<對話>\.system_generated\logs\transcript.jsonl`，另記錄 QuotaDesk 自己呼叫 CLI 的設定。檔案變動時更新，每十秒備查。每次最多掃描 32 份近期記錄，各取末尾 1 MiB，合計上限 12 MiB，每行上限 256 KiB。未完成行會等下一次更新。
- 「雙來源比對」會另啟用 Hooks 資料，安裝需再次確認。僅在客戶端及組織政策支援時，審閱 PreInvocation 與 PostInvocation。若 `%USERPROFILE%\.gemini\config\hooks.json` 已自訂，原檔會保留，需自行決定是否合併畫面顯示的項目。要收到新事件才能確認可用。
- 必須同時有對話、呼叫編號與初始步驟數且唯一配對，才比對兩份本機標籤。缺識別碼就分開顯示。步驟序號或相近時間不足以配對。本機標籤無法證實伺服器實際執行的模型。預設不為子代理發通知。
- CLI 狀態列的選擇可獨立啟用，升級時可從總覽重新連接新版接收程式。只顯示明確記載的強度，不從推理內容或用量推測。

## DeepSeek

點「啟用 API 監測」後，記錄日後經 QuotaDesk 發出的 DeepSeek API 請求，包含工作交接及已授權腳本。不會額外發出請求，不涵蓋查餘額、官網、手機版、其他程式或舊對話。一般與串流回覆都會檢查。回傳型號可能是別名，無法藉此驗證模型權重。缺型號、識別碼衝突、取消或回覆不完整時不顯示一致。思考強度只顯示送出設定。

## 共用控制與隱私

各平台可分別設定預期型號、最低思考強度、提醒、行為分析、懸浮窗狀態及保存天數。也可按專案或對話短碼另設條件。快取命中率下降及首個輸出變慢需連續三筆偏離先前二十筆有效樣本的中位數。之前二十筆至多四次失敗，之後連續三筆失敗，才提示錯誤率升高。行為提示不參與型號核對。

程式在本機解析記錄或 Hooks 的輸入，監測事件不保存對話、推理原文、金鑰及原始對話識別碼。不攔截連線、不讀取內部服務埠、不接入 Codex Cloud。工作台本身的對話與原始資料由各自的設定管理。

新增的快取放在 `%LOCALAPPDATA%\QuotaDesk\Inspector` 下的 Antigravity 和 DeepSeek 子目錄。access.json 保存設定，activity.json 最多 512 筆事件。各平台歷史最多顯示 180 筆，預設七天。過期資料讀取時排除，寫入或變更保存天數時清理。清除快取不會刪除原始對話。若仍允許讀取，原始記錄可能再次出現。暫停或中斷連線可停止擷取。退出程式後使用者層級的 Hooks 仍可能執行，可在「資料來源」移除未修改的項目，手動合併者請只撤回自行加入的項目。

## 連接 Codex

1. 選擇「監測中心 → Codex」，也可以從總覽的 Codex 波形按鈕開啟。
2. 先檢查路徑及組織政策。
3. 初次使用選 **連接雙來源**，確認顯示的路徑與權限。升級會保留舊設定。在 **設定 → 資料來源** 可改選 **雙來源比對**、**官方 Hooks** 或 **本機記錄**。
4. 在「資料來源」檢視 Hooks 設定。確認組織政策允許後，按需要選 **安裝 Hooks** 或 **更新接收程式**，再到 **Codex 設定 → Hooks** 自行審閱並允許兩個指令。已有自訂設定時，選 **僅安裝接收程式** 並手動合併顯示的兩項指令。程式不會自動授權或覆寫自訂內容。
5. 在本機 Codex 完成新一輪工作。若看不到 Hooks 記錄，可檢查核准狀態並重啟 Codex。Hooks 不會補錄過往請求。版本不支援時仍可使用本機記錄。

## 如何看懂結果

- **雙來源請求型號一致** 代表對話、輪次及回覆識別碼均能配對，且兩個來源的請求型號相同。識別碼只用來配對，不會以相近時間猜測。
- **收到新請求** 代表剛收到 PreModelRequest。提示最多顯示五秒，若先讀到對應的結束事件則提早清除。單獨的開始事件不會新增歷史列或觸發型號變更提醒。啟動或恢復監測時會略過之前的開始訊號。
- **閒置** 代表監測器近期沒有新的開始訊號，長時間的任務仍可能執行中。畫面會保留最近一筆請求或本輪設定。成功的 PostModelRequest 或本機用量記錄可提供請求型號標籤，只有一邊有資料時會標示來源。
- **僅有本輪設定** 表示沒有足夠的請求型號資料。思考強度只取同一輪明確的 `turn_context` 設定。只用 Hooks 時無法確認強度。點開任一筆可查看兩個來源、時間、對話短碼和變化。
- 僅監測本機記錄，不連接遠端工作，不發送額外模型請求，不開啟 Codex 診斷資料庫，也不讀取回覆型號。無法證實請求已傳送到伺服器、實際執行模型或實際推理強度。

## 管理提醒

- **設定 → 預期設定** 可套用最近一次請求，或自行輸入型號及強度。可套用所有對話或指定一個對話。留空的欄位會略過，不更動 Codex 設定。
- **設定 → 異常提醒** 可選「關閉」「輕柔」「標準」「強烈」。關閉後仍保留歷史。輕柔提供視窗和懸浮窗提示，標準再加 Windows 通知，強烈另有懸浮窗脈衝、提示音及音量。系統通知與系統音效受 Windows 設定影響。手動測試會略過勿擾限制。
- 可分別設定來源衝突、與預期不同、型號變更、強度升降、持續模式切換、來源中斷或恢復。可調整延遲、重複提醒間隔、全螢幕靜音及勿擾時段。初次掃描用作基準，不會重播歷史變化。型號及強度變更只比較同一對話。
- **行為分析** 可單獨關閉。上下文縮小超過 20% 會標記。若同一用戶端、請求型號、思考強度和工作模式下，最近三次推理 Token 都降至先前 20 筆有效記錄中位數的一半以下或相等，或耗時都達兩倍以上，也會標記。最近數值為零或缺漏時不據此判定異常。Hooks 耗時含排程延遲，整輪耗時可能含工具執行，兩者分別比較。這些訊號無法判定實際執行模型或強度。
- **在懸浮窗顯示** 會在現有 Codex 額度環加上狀態標記。先開啟懸浮窗並顯示 Codex 卡片。滑鼠停留展開後，點額度列回總覽，點型號列開啟監測。已開啟滑鼠穿透時可用系統匣。

## 本機檔案與停止監測

- 工作階段預設沿用 Codex 額度同步資料夾，或 CODEX_HOME、`%USERPROFILE%\.codex` 下的 sessions。共用資料夾的其他本機用戶端可能出現。只有明確標示桌面版才會顯示 Desktop。會略過已識別的子工作階段、網路及連結路徑、未完成行及超過 256 KiB 的單行。
- 檔案異動時背景更新，每 10 秒補查。初次最多讀取 24 個近期檔案的首行及各自末尾 1.5 MiB，之後沿用已解析的資料。歷史最多 180 筆。較早或過大的輪次可能缺值。
- 預設目錄為 `%LOCALAPPDATA%\QuotaDesk\Inspector`，包含 settings.json、window.json、鎖定檔、samples.json 與選用的 QuotaDesk.CodexHook.exe。快取僅保留雜湊識別碼、型號、時間、嘗試次數與用量等資料，不保存提示詞、回覆內文或憑證。請妥善保管。懸浮窗只接收摘要。
- **設定 → 本機記錄** 可選 1、3、7、14、30 天，預設 7 天。Hooks 快取最多 512 筆，讀取時略過過期資料，下次寫入或調整天數時清理。清除 Hooks 快取不影響 Codex 原始記錄，重新整理後本機歷史仍可能出現。
- 完全退出 QuotaDesk 會停止通知。已核准的 Hooks 仍可能在退出後執行和保存事件。選 **暫停監測** 可停止讀取和擷取。選 **中斷來源連線** 可取消讀取權限，已安裝的指令會保留。
- 如要移除，先在「資料來源」移除未經修改的 QuotaDesk Hooks。手動合併者請先移除自己加入的兩項指令。中斷連線、清除快取並退出後，才移除 Inspector 資料夾。請保留其他 Codex 檔案。
