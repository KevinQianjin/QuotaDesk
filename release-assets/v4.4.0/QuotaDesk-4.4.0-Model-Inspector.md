# QuotaDesk 4.4.0 · Model Monitor

## Open Monitor on Windows

1. Quit the previous copy in the system tray. Back up your data and extract the full ZIP to a new folder. Keep the four EXEs and three DLLs together. This unsigned Windows x64 build requires .NET Framework 4.7.2 or later and Microsoft Edge WebView2 Runtime.
2. Launch **QuotaDesk.exe**. Choose **Monitor** in the same row as Overview, Workspace, Studio and Files. The Glass and Lite interfaces both support this page. Select a platform, then **Settings → Data sources**. Existing Codex permissions are preserved. The two new platforms start disconnected.
3. On the All page, select a card or a recent event. **Changes only** filters the combined feed. Narrow windows show the cards and each platform has its own **History** tab. **Display** sets card order, visibility and separate-window opacity. Hiding a card leaves its access unchanged.
4. Choose **Open window**, use the tray, or run **ModelMonitor.exe**. Pin the window, use the diagonal arrows for compact mode or press **Esc** to expand it. **CodexMonitor.exe** opens the Codex tab. The same background process handles both windows.

## Follow a conversation

Select a platform. The overview separates the parameter check, recent activity, and how the records were linked. Open a request for its evidence. **Advanced details** shows short identifiers and available timing fields. Missing values appear as a dash.

In **History**, switch from **Requests** to **Conversations**. Expand a conversation to see recent turns in Codex or runs grouped by their starting step in Antigravity. Expand a turn to see its individual requests. The numbers and totals cover only the visible history. A partial total skips missing or potentially overlapping counts. **DeepSeek → History → Projects** groups API calls by their local project identifier.

## Widget check mark

A green check compares the model and recorded effort. It can appear during a start signal, with missing usage or on a provisional link. A blue outline signals a recent start. A red exclamation indicates conflicting or unexpected parameters. A gray dot means more information is needed. Separate notifications cover errors and unusual behavior.

For a single source, set both values under **Settings → Expected settings**. Without a complete target the check needs supporting evidence. Codex combines matching request labels with the effort from that turn. Antigravity checks both local sources, including recognized model tiers. DeepSeek uses the API model ID and outgoing effort. The check cannot confirm server execution.

## Antigravity

- **History → Provisional** shows calls with one eligible planner reply beyond the starting step and no known end. For example, a call at 219 can display step 220 before another request. Longer gaps require intervening tool or system steps. A new prompt, another candidate, a conflicting identifier or a different client can prevent the link. The monitor briefly checks for late writes after completion.
- A provisional row counts the local reply once. QuotaDesk recomputes it after each refresh and restart. It may become a confirmed range or split back into separate rows. A provisional projection in `activity.json` has the label `provisional` and never creates a receipt in `step-links.json`. The first scan after upgrading rebuilds the step index. It stores up to 4,096 non-model step positions and type codes per transcript. Keep the existing Hooks cache.

**AntigravityCheck.exe** is a separate read-only check. Click **Check locally** for recent file counts, model labels, switches and errors. It does not install hooks, send requests or save a report. The optional `--report` flag writes a summary to standard output. Redact even short IDs before sharing.

- **Local records** reads recent `brain\<conversation>\.system_generated\logs\transcript.jsonl` files under `%USERPROFILE%\.gemini\antigravity`, `antigravity-cli` and `antigravity-ide`. It also records QuotaDesk's own Antigravity CLI call settings. File changes and a ten-second fallback trigger updates. QuotaDesk reads complete JSON lines incrementally, with a saved byte position per file. It scans files modified in the selected history window and processes up to 16 MiB of new bytes per background pass. Large records can span passes. The next pass resumes automatically and an unfinished line waits for its newline. A detected replacement or truncation rebuilds that file.
- **Compare both** also enables Hook metadata. Installation requires a separate review. If your version and policies support it, review PreInvocation and PostInvocation before enabling them. The user-level file is `%USERPROFILE%\.gemini\config\hooks.json`. An existing custom file stays untouched. Merge only the displayed entry if appropriate. A file alone does not establish support. Verify a new event after setup.
- **Hook timing** uses conversation, generation start, initial step count and invocation number. A reset to zero starts another generation. Only a unique pair in the same generation can supply an elapsed interval from zero to less than six hours. This includes local overhead. A missing start count, negative interval or ambiguous pair has no duration.
- **Local evidence** uses a unique shared invocation and start count in the same conversation when available. Otherwise a unique planner response at the first step can be linked. A consecutive start also defines the exclusive upper bound for a range. A new sequence at 0 keeps the earlier starting step or a single unambiguous planner response in the bounded range. A repeated number alone is never sufficient. The completion hook has no guaranteed end step. QuotaDesk never pairs by proximity in time or by model name.
- **History → Unlinked** filters calls which could not be linked. Select a row to see the reason, starting step, next invocation and next start. **Settings → Data sources → Pairing diagnostics** counts saved links and links across resets in visible history. A local match does not verify the model on the server. The monitor keeps an existing link when the next number resets and checks the original evidence again after restart. Missing or conflicting source data can leave a row unlinked.
- Explicit effort takes priority. Otherwise a recognized terminal suffix supplies the **model tier**. For example, `gemini-4-neon-medium` shows Medium and `model-tier`. CLI selections remain separate. With behavior analysis on, the monitor can also count thinking field length in UTF-16 units, tool calls and cache hits. Tool calls are excluded from alerts about shorter thinking. Behavior cannot establish effort.
- **Settings → Data sources → Local conversation summaries** is off by default. When permitted, the monitor checks `%USERPROFILE%\.gemini\antigravity\conversation_summaries.db` for titles, project labels, parent links and a local status. Titles may contain private text. Search history by title or project. Activity reflects the local snapshot of the latest conversation. Subagent alerts are off by default.
- Summary queries use Windows SQLite in read-only mode and a private in-memory image of committed WAL pages when needed. The main file is limited to 32 MiB, WAL to 8 MiB, and the query to 4,096 summaries. Unavailable or unsupported databases leave the other sources running. Titles and workspace paths are not persisted.
- While both sources are connected, QuotaDesk rechecks retained events, including older hooks. A linked completion in `activity.json` includes available counts, elapsed milliseconds, local effort and its source. `reported` stays null. Behavior analysis must be on to record cache hits, thinking length, tool count and elapsed time. Only totals with complete data are calculated. Optional project and workspace references use hashed identifiers. An older receiver can omit derived fields until the next refresh.
- The Antigravity cache includes `step-links.json` for confirmed links and `step-index` for per-file positions and local step metadata. The index retains the most recent 2,048 steps per file plus older starting steps protected by retained hooks. No message, reasoning text, tool arguments, raw conversation IDs or source paths are written to the index. **Settings → Local history → Clear cache** removes these files and the local event history. When local reading is enabled, the index rebuilds from the remaining source files. Clearing deletes past Hooks, so leave the cache intact during an upgrade.

## DeepSeek

Open **Monitor → DeepSeek → API keys** or **Overview → DeepSeek → Connection → Check other keys**. Request monitoring can be off. Keep your Overview credential and add up to 16 lookup keys with optional labels. These keys stay in Windows Credential Manager under `QuotaDesk/DeepSeek/Lookup/<number>`. Removing one deletes its local credential only.

Adding a key, checking one key or choosing **Check all** uses DeepSeek's official [balance](https://api-docs.deepseek.com/api/get-user-balance) and [model list](https://api-docs.deepseek.com/api/list-models) endpoints. Select a row for the model list, timestamp and errors. Results stay in memory. Opening the page sends no query. A partial result means one endpoint worked. Lookup keys are saved after at least one successful check and never used for chat. Keys on the same account share funds. Do not total their balances.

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

## Codex links and titles

| History label | What it means |
| --- | --- |
| Exact link | Both sources share the same conversation, turn and response IDs. Check the parameter verdict separately. |
| Provisional link | A response ID is missing and exactly one compatible hook and local usage record remain in the same turn. A hook missing a response ID also needs a unique matching start. |
| Turn only | A turn setting or older usage record supplies context. It cannot match the individual requests in that turn. |
| Single source or unlinked | Only one source was found, or conflicting IDs, multiple candidates, partial records or retries prevent a unique link. |

Refresh rechecks the retained records automatically. A new candidate can split a provisional link. A shared response ID can confirm it. Matching model names or nearby timestamps alone never create a link. Hook duration and whole-turn duration are separate. The latter can include multiple calls and tool waits.

**Settings → Data sources → Local conversation summaries** is off by default. Enable it to add titles, project names and subagent links. The reader checks session headers, the last 4 MiB of `session_index.jsonl` and the highest numbered `state_*.sqlite` beside the selected sessions directory. It reads title fields only for names and never builds a summary from message text. A title can contain sensitive text. The app keeps these names in memory. The widget has its own opt-in under **Settings → Show conversation titles in widget**. Turning summaries off also turns widget titles off.

The SQLite reader uses read-only access, with a private snapshot for a live database and its committed WAL. Limits are 32 MiB for the database and 8 MiB for the WAL. The reader can skip a busy, unsupported or oversized database. Missing names fall back to a project label or abbreviated hash. Use **Data sources** to inspect coverage. A subagent has a separate history. When both sides are available, select its parent or child link to navigate.

## Read the display

- **Parameters match** requires a model and effort. A provisional link may carry this mark. Check the link status for evidence quality.
- **New request** briefly marks a new PreModelRequest event. The indicator clears when matching activity ends or after at most five seconds. A start on its own creates no history entry or change alert. Starting or resuming monitoring skips older start signals.
- **Idle** means there is no recent start signal. A long request may still be running. The last recorded request or turn setting remains visible if available. A successful PostModelRequest or local usage record can provide a request label. A single source stays identified as such.
- **Turn settings only** means no usable request label. Effort comes from unambiguous `turn_context` metadata for the same turn. Hooks alone cannot establish effort. Conflicts and missing data stay visible. Select a record for source values, time, a shortened thread identifier and any changes.
- This feature reads local metadata only. It does not access remote tasks, query a model, read Codex diagnostic databases or inspect response model fields. It cannot verify network delivery, the model that executed the request or the actual amount of reasoning.

## Choose notifications

**Settings → Expected settings** lets you copy the latest request or enter a model ID and effort for a thread, project or the whole platform. Thread settings take priority over project settings. Empty fields are ignored. These choices do not change Codex.

**Settings → Notifications** has four levels. Off retains history. Gentle adds an in-app indicator. Standard also requests a Windows notification. Strong adds a widget pulse and an optional chime with its own volume. Windows settings determine notification delivery and system sounds. **Test notification** previews the selected level, including during quiet hours.

Choose source conflicts, unexpected settings, model changes, lower or higher effort, a change to or from Persistent, source interruptions and recovery. Adjust the delay, repeat interval, full-screen mute and quiet hours. Model and effort changes compare observations in the same thread. The first scan establishes a baseline. Requests already in history do not cause a burst of change alerts.

**Behavior analysis** can be switched off. It can flag a context window shrink of more than 20% or three successive outliers against the median of 20 earlier usable samples for the same client, request model, effort and work mode. Reasoning counts or cache hit rates must fall to half or less, or durations or time to first output must at least double. A zero cache hit rate is valid. Missing recent counts cannot establish this signal. Hook timing includes scheduling delay. Turn duration can include tools and waits. The two timings have separate baselines. These signals cannot identify a model or infer effort.

**Show in floating widget** adds a status mark to the Codex ring when the existing widget and Codex card are visible. Hover to expand. Click the quota row for Overview or the model line for Codex Monitor. The ring still shows quota. With click-through enabled, use the tray instead.

## Local data and removal

- The suggested sessions folder uses your existing Codex quota folder or the sessions directory under CODEX_HOME or `%USERPROFILE%\.codex`. Other local clients sharing that folder may appear. Only explicit desktop metadata gets the Desktop label. The reader skips known child sessions unless summaries are enabled. It excludes network paths, links, unfinished writes and lines over 256 KiB.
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

## 追蹤對話

在監測中心選擇平台，總覽會分開顯示參數核對、活動與關聯方式。點一筆請求可查看依據，「進階診斷」有短碼與可取得的時間資料。缺值顯示「—」。

在「歷史」切換到「按對話」，展開 Codex 輪次或 Antigravity 的執行起點，就能逐筆檢查請求。輪次序號和加總僅涵蓋畫面中的近期記錄，部分用量會略過可能重複或缺漏的數值。DeepSeek 使用「按專案」，依照本機專案識別碼整理 API 呼叫。

## 懸浮窗勾號

綠勾表示型號與記錄到的推理設定符合。剛收到請求、用量缺漏或尚在暫時關聯時也可以顯示。藍色外圈表示剛收到開始訊號，紅色驚嘆號表示來源衝突或設定不符，灰點表示資料不足。錯誤和行為異常另行提醒。

若只用一個來源，請在「設定 → 預期設定」填入型號和推理強度。沒有完整預期值時，Codex 依據兩邊的請求型號和本輪推理設定，Antigravity 比對兩個本機來源及可辨認的型號後綴，DeepSeek 依據 API 回傳型號和本程式送出的推理設定。綠勾或已定案的配對都無法驗證伺服器實際執行的模型及強度。

## Antigravity

- **歷史 → 暫時關聯** 可查看尚未取得結束範圍、起點之後只有一筆合格規劃回覆的呼叫。例如呼叫從 219 開始，步驟 220 已有回覆，就能先顯示在同一列。若相距多步，需要中間的工具或系統步驟作依據。遇到新提問、多筆候選、識別碼衝突或不同用戶端時會保留分列。結束事件抵達後會自動補查晚寫入的記錄。
- 暫時關聯的用量只計一次，每次更新及重新啟動都重新核對。後續證據可讓它轉為已定案或拆回兩列。暫時結果在 `activity.json` 標記為 `provisional`，不會寫入已定案清單。首次升級會重建步驟索引，每份檔案另保留最多 4,096 個非模型步驟的編號和類型代碼。請保留原有的 Hooks 快取。

- 先用 **AntigravityCheck.exe → 開始本機檢查** 查看近期記錄、型號切換及錯誤統計。此工具不安裝 Hooks、不發送請求、不保存報告。
- 「本機記錄」會檢查 `%USERPROFILE%\.gemini` 下的 `antigravity`、`antigravity-cli` 和 `antigravity-ide` 內的 `brain\<對話>\.system_generated\logs\transcript.jsonl`，另記錄 QuotaDesk 自己呼叫 CLI 的設定。檔案變動時更新，每十秒備查。依照保留天數選取近期更新的檔案，逐檔記住位元組位置。背景每輪處理最多 16 MiB 新資料，未完成會自動續讀。超長行可跨多輪，未寫完的行會等到換行後才解析。偵測到截斷或替換時，只重新建立該檔索引。
- 「雙來源比對」會另啟用 Hooks 資料，安裝需再次確認。僅在客戶端及組織政策支援時，審閱 PreInvocation 與 PostInvocation。若 `%USERPROFILE%\.gemini\config\hooks.json` 已自訂，原檔會保留，需自行決定是否合併畫面顯示的項目。要收到新事件才能確認可用。
- **耗時**依對話、世代起點、起始步數與呼叫序號核對前後 Hooks。序號歸零時另起一個世代。僅計算唯一配對且大於等於零、少於六小時的間隔，包含本機處理時間。缺少起點、前後倒置或有歧義時不計算。
- **本機證據**優先使用同一對話內唯一相同的呼叫序號和起始步數。其餘可依唯一起始步驟或明確區間關聯。區間包含此次起點，不含下一個連續呼叫的起點。下一次序號為 0 時保留原本的起始步驟，或在明確區間內僅關聯唯一的規劃回覆。PostInvocation 未保證提供結束步數。單靠序號、時間接近或相同型號均不足以配對。
- **歷史 → 未合併**可篩出未配對的呼叫，點開可看原因、起始步數、下個序號及下一起點。**設定 → 資料來源 → 配對診斷**顯示畫面中的定案數與跨重置關聯數。重新開啟程式會再次查驗原始依據。新序號歸零不會拆散已定案的配對，來源消失或衝突時可能分列。本機配對無法驗證服務端實際型號。
- 思考強度以明確欄位為優先。若缺少欄位，會辨識型號最末的檔位。例如 `gemini-4-neon-medium` 顯示「中」，來源為「型號後綴 · model-tier」。未知檔位留空，CLI 狀態列選擇獨立顯示。可開啟強度降低提醒。
- 「行為分析」可顯示思考欄位字數（UTF-16 單位）、工具呼叫數及快取命中率，不從這些數字推測強度。工具呼叫不參與字數下降警報。關閉後略過這些欄位。
- **設定 → 資料來源 → 本機對話摘要**預設關閉。開啟後可唯讀檢視 `%USERPROFILE%\.gemini\antigravity\conversation_summaries.db`，搜尋專案或標題，檢視父對話與活動狀態。標題可能含私人資訊，只在記憶體中使用。畫面反映最近對話的本機摘要。預設不為子代理發通知。
- 資料庫上限 32 MiB，WAL 上限 8 MiB，只在記憶體合併已提交的變動，最多查 4,096 筆摘要。資料庫正變動、格式不支援或 Windows SQLite 缺少所需功能時，其他來源仍可用。
- 啟用雙來源後自動重查保留期間內的事件，包括舊版 Hooks。`activity.json` 的結束事件會補入可取得的用量、毫秒耗時、檔位及來源。`reported` 保持 null。快取命中、思考欄位字數、工具數及耗時需啟用行為分析。各步驟都提供的指標才會加總。專案和工作區僅保留雜湊識別碼。舊版接收器寫入後，部分衍生欄位會在下一次刷新補回。
- Antigravity 的 `step-links.json` 保存配對依據，`step-index` 保存逐檔讀取位置及本機步驟摘要。每檔保留最近 2,048 個步驟及仍有 Hooks 對應的更早起點。索引不存對話、思考原文、工具參數、原始對話 ID 或來源路徑。**設定 → 本機記錄 → 清除快取**會移除這些檔案和事件歷史。開啟本機讀取時會重新建立索引。清除也會刪掉過去的 Hooks，升級時請保留快取。

## DeepSeek

從**監測中心 → DeepSeek → API 金鑰**，或**總覽 → DeepSeek → 連線設定 → 多金鑰查詢**進入。此功能可獨立使用，不需啟用請求監測。保留原本總覽金鑰，另可新增 16 把具名查詢金鑰。金鑰存入 Windows 認證管理員 `QuotaDesk/DeepSeek/Lookup/<序號>`。移除只刪除本機認證，不撤銷平台端金鑰。

新增、單筆重新整理及「全部查詢」只使用官方 `GET /user/balance` 及 `GET /models`，不發送聊天。點選一列檢視型號、查詢時間和個別錯誤。至少一項查詢成功才保存金鑰。僅一項成功會標為「部分可用」。開啟頁面不會自動查詢，結果只在記憶體中保留。查詢金鑰不會用於工作台或自動切換。若多把金鑰屬於同一帳戶，請勿重複加總餘額。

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

## Codex 關聯與對話摘要

| 歷史標籤 | 判斷依據 |
| --- | --- |
| 精確關聯 | 兩個來源的對話、輪次與回覆 ID 都相同。型號或強度有沒有差異會另行顯示。 |
| 暫時關聯 | 缺少回覆 ID，同一輪只有一組相容的 Hooks 與本機用量記錄。若 Hooks 缺回覆 ID，還必須有唯一對應的開始記錄。 |
| 輪次關聯 | 只有本輪設定或較早格式的用量資料，可以查看輪次，無法據此合併個別請求。 |
| 單一來源或未合併 | 僅收到一個來源，或因 ID 不同、多筆候選、記錄不全、重試而無法唯一配對。 |

重新整理時自動核對保留範圍內的記錄。若出現第二筆候選，暫時關聯可拆開。補齊相同回覆 ID 後可轉為精確關聯。時間接近或同名型號都不足以配對。Hooks 量到的單次耗時和整輪耗時分開列出，整輪可能包含多個請求及工具等待。

「設定 → 資料來源 → 本機對話摘要」預設關閉。開啟後，程式從工作階段標頭、所選 sessions 資料夾旁的 `session_index.jsonl` 末尾 4 MiB 及編號最大的 `state_*.sqlite` 取得標題、專案和子代理關係。標題只取已有的名稱欄位，可能含私人資訊。程式不從對話正文生成摘要，名稱只留在記憶體。懸浮窗另有「設定 → 懸浮窗顯示對話標題」開關，預設關閉，停用摘要也會關閉此開關。

資料庫採唯讀方式取用。使用中的資料庫和已提交的 WAL 會在記憶體中建立私人快照。主檔上限 32 MiB，WAL 上限 8 MiB。遇到忙碌、格式不支援或超出上限時可略過，缺少標題會顯示專案名稱或雜湊短碼。「資料來源」可檢查讀取狀態。子代理獨立列出，父子對話都在歷史範圍時可點擊跳轉。

## 如何看懂結果

- **參數符合** 需要有型號及強度。暫時關聯也可能打勾，請另看關聯方式。
- **收到新請求** 代表剛收到 PreModelRequest。提示最多顯示五秒，若先讀到對應的結束事件則提早清除。單獨的開始事件不會新增歷史列或觸發型號變更提醒。啟動或恢復監測時會略過之前的開始訊號。
- **閒置** 代表監測器近期沒有新的開始訊號，長時間的任務仍可能執行中。畫面會保留最近一筆請求或本輪設定。成功的 PostModelRequest 或本機用量記錄可提供請求型號標籤，只有一邊有資料時會標示來源。
- **僅有本輪設定** 表示沒有足夠的請求型號資料。思考強度只取同一輪明確的 `turn_context` 設定。只用 Hooks 時無法確認強度。點開任一筆可查看兩個來源、時間、對話短碼和變化。
- 僅監測本機記錄，不連接遠端工作，不發送額外模型請求，不開啟 Codex 診斷資料庫，也不讀取回覆型號。無法證實請求已傳送到伺服器、實際執行模型或實際推理強度。

## 管理提醒

- **設定 → 預期設定** 可套用最近一次請求，或自行輸入型號及強度。可套用整個平台、專案或個別對話，個別對話的設定優先。留空的欄位會略過，不更動 Codex 設定。
- **設定 → 異常提醒** 可選「關閉」「輕柔」「標準」「強烈」。關閉後仍保留歷史。輕柔提供視窗和懸浮窗提示，標準再加 Windows 通知，強烈另有懸浮窗脈衝、提示音及音量。系統通知與系統音效受 Windows 設定影響。手動測試會略過勿擾限制。
- 可分別設定來源衝突、與預期不同、型號變更、強度升降、持續模式切換、來源中斷或恢復。可調整延遲、重複提醒間隔、全螢幕靜音及勿擾時段。初次掃描用作基準，不會重播歷史變化。型號及強度變更只比較同一對話。
- **行為分析** 可單獨關閉。上下文縮小超過 20% 會標記。若同一用戶端、請求型號、思考強度和工作模式下，最近三次推理 Token 或快取命中率都降至先前 20 筆有效記錄中位數的一半以下或相等，或耗時、首次輸出時間都達兩倍以上，也會標記。快取命中率為零有效，缺漏時不據此判定異常。Hooks 耗時含排程延遲，整輪耗時可能含工具執行，兩者分別比較。這些訊號無法判定實際執行模型或強度。
- **在懸浮窗顯示** 會在現有 Codex 額度環加上狀態標記。先開啟懸浮窗並顯示 Codex 卡片。滑鼠停留展開後，點額度列回總覽，點型號列開啟監測。已開啟滑鼠穿透時可用系統匣。

## 本機檔案與停止監測

- 工作階段預設沿用 Codex 額度同步資料夾，或 CODEX_HOME、`%USERPROFILE%\.codex` 下的 sessions。共用資料夾的其他本機用戶端可能出現。只有明確標示桌面版才會顯示 Desktop。預設略過已識別的子工作階段，啟用摘要後可納入。略過網路及連結路徑、未完成行及超過 256 KiB 的單行。
- 檔案異動時背景更新，每 10 秒補查。初次最多讀取 24 個近期檔案的首行及各自末尾 1.5 MiB，之後沿用已解析的資料。歷史最多 180 筆。較早或過大的輪次可能缺值。
- 預設目錄為 `%LOCALAPPDATA%\QuotaDesk\Inspector`，包含 settings.json、window.json、鎖定檔、samples.json 與選用的 QuotaDesk.CodexHook.exe。快取僅保留雜湊識別碼、型號、時間、嘗試次數與用量等資料，不保存提示詞、回覆內文或憑證。請妥善保管。懸浮窗只接收摘要。
- **設定 → 本機記錄** 可選 1、3、7、14、30 天，預設 7 天。Hooks 快取最多 512 筆，讀取時略過過期資料，下次寫入或調整天數時清理。清除 Hooks 快取不影響 Codex 原始記錄，重新整理後本機歷史仍可能出現。
- 完全退出 QuotaDesk 會停止通知。已核准的 Hooks 仍可能在退出後執行和保存事件。選 **暫停監測** 可停止讀取和擷取。選 **中斷來源連線** 可取消讀取權限，已安裝的指令會保留。
- 如要移除，先在「資料來源」移除未經修改的 QuotaDesk Hooks。手動合併者請先移除自己加入的兩項指令。中斷連線、清除快取並退出後，才移除 Inspector 資料夾。請保留其他 Codex 檔案。
