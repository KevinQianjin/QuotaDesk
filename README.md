# QuotaDesk 4.3.0 · Liquid Glass

[Download for Windows x64](https://github.com/KevinQianjin/QuotaDesk/releases/latest) · [Quick start](glass/Quick-start.txt) · [Build instructions](glass/README.md)

QuotaDesk brings your Codex, DeepSeek, Antigravity Gemini and Kimi balances into one Windows dashboard. Use the workspace to talk to one model, direct a team and open the files they produce.

Open [Monitor](glass/Model-Inspector.md) in the main navigation alongside Overview, Workspace, Studio and Files. Compare Codex request labels, review Antigravity local steps and check returned model labels for new DeepSeek API calls made by QuotaDesk. Each platform has its own permissions and alerts. Use **Open window** or **ModelMonitor.exe** for a separate window.

Press **Ctrl+K** to open Work handoff, Review usage, or Budget & output limit.
Use **Esc** to close a picker or return from Settings. Balance rings use an
optional reference under Settings → Alerts & tools. A neutral ring shows a
cash balance with no reference. Quota cards remember the selected period.

The title bar and **Settings → Advanced** show the installed version. To use the classic interface, exit QuotaDesk from the tray and open `Classic.cmd`.

[下載 Windows x64 正式版](https://github.com/KevinQianjin/QuotaDesk/releases/latest) · [安裝及使用說明](glass/Quick-start.txt)

[監測中心](glass/Model-Inspector.md) 與「總覽、工作台、會議室、文件」並列。可核對 Codex 請求標籤、查看 Antigravity 本機步驟，或比較經 QuotaDesk 發出的 DeepSeek API 請求與回傳型號。各平台可分別授權及設定提醒。按「獨立開啟」或執行 **ModelMonitor.exe** 即可另開視窗。

可在標題列或「設定 → 進階設定」核對版本。若要使用經典介面，請先從系統匣結束程式，再開啟 `Classic.cmd`。

## Quick start

1. Save any open work and quit the previous version from the Windows system tray. Back up the entire `%LOCALAPPDATA%\QuotaDesk` folder and any documents saved outside it. Older versions may be unable to read upgraded data.
2. Download the Windows x64 ZIP for Windows 10 or 11. Extract the entire archive into a new folder, keep all three DLLs beside `QuotaDesk.exe` and start it. This release requires .NET Framework 4.7.2 or later. The glass interface also needs [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
3. **English** is the default when no language preference is saved. Use **Settings → Appearance → Language** to switch between **繁體中文** and **English**. Changing the interface language preserves your conversations and file names.
4. Select a quota ring for details or use the **…** menu on a card to configure its data source. Open **Settings → Advanced → Local data** to find your data. Credentials for supported balance APIs use Windows Credential Manager.
5. Open **Workspace** to choose a project. Use **Chat** to give instructions, **Team** to assign roles, **Studio** to watch progress and **Files** to inspect results. The **+** menu includes local documents. Check your project, files and provider before sending. Provider usage may incur charges.
6. Press **Ctrl + K** to find a command. In Studio, **F6 → View → Follow speaker** tracks the active seat. **F11** toggles full screen and **Esc** exits it.

### Reopen a project after an interrupted save

1. Quit the old version from the Windows tray. Back up the **whole** `%LOCALAPPDATA%\QuotaDesk` folder before opening the new EXE. Keep any `-journal`, `-wal` and `-shm` files beside their databases. Keep copies of work files saved elsewhere.
2. Sign in to the same Windows account, launch QuotaDesk and choose the existing project. When SQLite reports that an interrupted transaction needs recovery, QuotaDesk lets SQLite roll it back to the last commit. Unsaved changes can be lost. A temporary lock gets a short retry.
3. If the project remains unavailable, autosave for that project pauses. **Retry** opens it again without sending a model request. **Database folder** opens its location. **Documents folder** appears if a local output folder is available. Choose another project or **New project** to continue separately.
4. For support, send only the diagnostic code shown above the path. Keep the database, path, account and keys private. Damaged or incomplete files may require a known good backup. Do not clear program data to troubleshoot a read error.

### Display and performance

New rooms use **Auto**. Under **Workspace → Settings → Personalization**, choose Auto, Light (720p), Standard (1080p), High (1440p) or Ultra (2160p). These are maximum render sizes. Actual resolution depends on the window and the rendering load. Rendering uses the CPU. Try Light or Auto if motion feels slow. When you resize, maximize or restore Studio, the last frame keeps its proportions. A lightweight preview appears while a background worker renders at the selected quality. A narrow Studio keeps the main navigation on one line. Click the speech bubble to read the full reply. Press **F6** to show the room controls.

When you start typing with Codex selected for a single-model chat, QuotaDesk can start the local official CLI in advance. The warm-up only initializes the app server. It does not send the draft or open a conversation. An unused connection expires after 25 seconds. Public reply fragments can appear as they arrive. Network and model response times still vary.

The interface supports English and Traditional Chinese, including team roles, discussion progress, quota alerts and recovery actions. User files, chat history, provider diagnostics and the exact content of a handoff retain their original language.

## 繁體中文快速上手

適用於 Windows 10 或 11 x64，需安裝 .NET Framework 4.7.2 或更新版本。玻璃介面另需 Microsoft Edge WebView2。將整個 Windows ZIP 解壓到新資料夾，保留三個 DLL，再開啟 `QuotaDesk.exe`。

初次啟動預設使用英文。點齒輪後，選擇 **Appearance → Language → 繁體中文** 即可切換。

**舊版顯示「無法讀取記憶庫結構」時**

1. 先從系統匣結束舊版，複製整個 `%LOCALAPPDATA%\QuotaDesk` 資料夾作備份，包含可能存在的 `-journal`、`-wal`、`-shm` 檔案。請勿刪除或單獨移動這些檔案。另存的工作文件也請備份。
2. 用原來的 Windows 帳戶開啟 QuotaDesk，在工作台選回原專案。若 SQLite 判定上次寫入中斷，會嘗試自動回復到最後一次成功儲存的狀態。尚未儲存的內容可能無法找回。
3. 若仍無法讀取，工作台會暫停該專案的自動儲存。選「重試開啟」只會重讀資料，不會重送任務。按「記憶庫位置」可找到資料庫，有可用的成果資料夾時可按「文件資料夾」。也可切換其他專案或新增工作。
4. 若需要協助，只需提供路徑上方的診斷代碼。請勿傳送帳戶、檔案路徑、金鑰或資料庫。如果資料庫已損壞或紀錄不完整，請保留原檔並查找可用的備份，避免清除程式資料。

工作台的對話、3D 場景和文件使用同一個專案。窄視窗會自動調整導覽列。場景內按 **F11** 切換全螢幕、**Esc** 退出，按 **F6 → 視角 → 跟隨發言者** 可追蹤發言席位。新會議室預設自動調整畫質，舊專案沿用已儲存的選擇。在「設定 → 個人化」可切換畫質，最高為 3840 × 2160，實際渲染尺寸依視窗及負載調整。

調整大小、最大化或還原會議室時，上一張畫面會保持人物與場景的比例。程式先顯示快速預覽，再於背景繪製所選畫質。小視窗會收起次要選項，點發言氣泡可讀全文，按 **F6** 可顯示會議室工具。

單模型選擇 Codex 後，開始輸入時會預先啟動本機官方 CLI。預備階段只初始化 app server，草稿不會送出，也不會建立對話。未使用的連線會在 25 秒後釋放。收到可以顯示的回覆片段時，工作台會直接更新。實際等待時間仍受網路和模型運算影響。

**更新前請先退出舊版並備份整個 `%LOCALAPPDATA%\QuotaDesk`。** 從 2.32 或更早版本升級時，儲存會將舊任務卡改成加密 SQLite 格式，較早的程式無法直接讀取。若要退回舊版，請在程式完全關閉後從升級前的備份還原。另存的工作文件請獨立備份。

### 三個常用入口

- **看額度**　按圓環看數值、重設時間與更新條件。啟用小劇場時，按中間的人物仍可互動。拖動卡片標題可直接排序，點標題或在卡片上按右鍵可管理同步、金鑰和手動記錄。
- **開始工作**　按「進入工作台」。用左上角「專案」新增工作或搜尋舊工作。輸入目標後，直接從輸入框下方選服務、團隊或「智慧推薦」。按「＋」可附加檔案、引用回覆、匯入工作或建立空白 Word。
- **找功能**　在首頁或工作台按 **Ctrl + K**，輸入「角色」「待核對」「字體」或「儲存位置」。用方向鍵選擇，按 Enter 開啟，按 Esc 關閉。設定分成一般、模型、工作、記憶與隱私、個人化五組，執行中部分功能會暫時停用。

[額度總覽範例](assets/guide/overview.png)　·　[3D 工作台範例](assets/guide/workbench.png)（測試資料）

### 文件存在哪裡

工作台上方的資料夾圖示與 **設定 → 一般 → 本機儲存位置** 可查看位置。選取一項後可複製完整路徑，已存在的資料夾可直接開啟。

| 想找的內容 | 查看方式或預設位置 |
|---|---|
| 已建立的本機文件 | 按回覆旁的「儲存位置」，或在「成果庫 → 文件」選取文件。下方會顯示完整路徑，可複製或按「顯示位置」在檔案總管選中它 |
| 新文件預設位置 | `%LOCALAPPDATA%\QuotaDesk\records.workspace\work-files\<工作識別碼>\`。選擇其他工作資料夾或另存時，以文件清單中的實際路徑為準 |
| 模型工作資料夾 | 工作台的「儲存位置 → 模型工作資料夾」。另存文件時，這個目錄可能和新文件的預設位置不同 |
| 額度、工作索引、專案記憶與工作暫存 | 在首頁選「設定 → 一般 → 本機儲存位置」查看設定及索引。在工作台選同一項可查看此專案的記憶和暫存。尚未建立的位置會標明狀態 |

更換資料夾不會搬動已建立的舊文件。工作台的「選擇本機工作資料夾」也會改變模型的工作範圍，請先核對授權。請在程式內管理記憶或清理資料，以免手動刪除索引影響舊專案。

## 工作台

從額度總覽按 **進入工作台**，上方只有 **工作** 和 **成果庫** 兩頁。在 **工作** 選一個模型或團隊，輸入目標即可開始。**對話** 和 **3D 場景** 顯示同一項工作，切換視角會保留進度與輸入。接手對象變更時，先核對交接內容再送出。

- **成員與分工** 可在填寫目標前直接編排 2 至 6 名成員。選左側席位，再從右側的角色選單選擇或輸入職稱。可為每人設定模型、型號、推理、人物、任務、寫入及驗核權限。點 3D 人物的 **編輯分工** 也可進入同一份設定。
- **團隊模板** 內有文件製作、軟件開發、學術研究、深度辯論和自主工作。勾選 **鎖定分工** 後，套用模板、建議和 AI 拆解會保留該席。另存團隊時會保留任務文字，請先移除敏感資訊。套用到其他工作會建立獨立的角色筆記。
- **儲存分工** 時會列出新增寫入權限的成員和資料夾。正在協作時，從人物編輯分工會安排在目前步驟結束後暫停。核對下一步再繼續。到 **設定 → 記憶與隱私 → 記憶中心與模式** 可查看進度、交付、偏好和決策。
- **設定 → 模型** 可調整單模型的型號與推理。尚未設定角色的團隊可在 **一般討論與總結模型** 選擇參與者和總結模型。
- **設定 → 工作 → 進階與自動化** 可開啟自動審核或調整預算。核對上一筆用量請選 **設定 → 工作 → 查看待核對用量**。遇到輸出長度限制，可在回覆下調整上限並重試中斷的席位。
- **設定 → 個人化 → 選擇人物** 會顯示六張實際模型的圖片卡，可切換席位後一起套用。這個選單也能關閉動態或選擇畫質。
- **設定 → 工作** 可從對話接手、管理本機資料夾或刪除工作。刪除畫面會列出需要處理的草稿與帳目，已存到本機的文件可以在 **成果庫** 開啟。

## 官方對話與本機記憶

在 **工作台 → 設定 → 記憶與隱私 → 進階隱私與保存期限** 選擇本項工作的模式。也可在記憶中心按 **對話與隱私**。要讓新工作沿用模式、近期對話和本機整理的選擇，請勾選下方的預設值選項。既有工作需分別設定。

| 模式 | Codex | Antigravity | DeepSeek |
|---|---|---|---|
| 優先使用臨時對話（預設） | 以官方 CLI 建立臨時對話，須確認成功才傳送 | 官方 CLI 仍可能在桌面端留紀錄 | 透過官方 API |
| 嚴格臨時模式 | 同上，未確認就停止送出 | 禁止送出，請更換團隊中的相關席位 | 透過官方 API |
| 保留官方對話 | 可保留並在支援的情境續接 | 可保留 CLI 紀錄 | 透過官方 API |

臨時 Codex 對話中斷後，無法用官方歷史還原該輪。請先看工作資料夾和本機進度，再決定是否重試。既有官方歷史不會被刪除。這些選項管控 QuotaDesk 發起的新對話，平台仍可能留存用量、安全日誌或 API 資料。服務的保留政策和帳戶設定仍然適用。選擇重用 Antigravity 同一角色對話時，該 CLI 可能保有更早的內容。預設不啟用此選項。

### 記憶中心

從 **設定 → 記憶與隱私 → 記憶中心與模式** 開啟。左下角可切換使用方式。

- **專案隔離** 預設不附加整理過的專案記憶或跨專案偏好。手動切回隔離會停用定時 AI 整理。近期對話和本機整理有獨立開關。
- **智慧記憶** 須先確認才會開啟本機整理及相關非私人記憶分享。付費 AI 整理與官方對話模式仍由你另行選擇。
- **無記憶對話** 開啟一次性獨立視窗。關閉後回到先前的模式，工作台後續訊息不會自動變成無記憶對話。
- 進階設定可分別管理保留天數、近期對話和已確認的跨專案偏好。自訂組合會顯示「進階自訂」。

| 分頁 | 可以做什麼 |
|---|---|
| 專案 | 查看目標、待辦和交付，編輯已確認的決策與格式偏好 |
| 角色 | 選特定席位新增筆記。在同一席位更換模型可接續該席筆記 |
| 文件 | 查看文件版本、對比前版、還原為新檔 |
| 經驗 | 查看需處理的回覆、驗核退回原因和各型號的本機表現 |
| 個人偏好 | 手動新增，或將專案中的記憶明確確認為跨專案偏好 |

在 3D 場景可點 **書架**、主管的電腦或按 **M**，也可以點人物後選 **查看記憶**。每頁可搜尋標題、內容與來源。選一條記憶可看來源、編輯，或在 **更多** 固定、設為私人及忘記。原文已輪替時可能只剩紀要。清除專案記憶會停止附加舊對話，保留原始對話、執行進度、個人偏好、文件與帳目。已經送出的內容無法收回。

- **附上本專案近期對話** 預設開啟。關閉後不會自動帶入一般舊對話。同一團隊工作在預覽確認後仍會交接已完成的步驟、主管指示、驗收要求與獲准交付的內容。你指定的文件和引用會按預覽傳送。
- **自動整理本機記憶與經驗** 預設開啟，使用本機規則提取重點。關閉後仍保留工作所需的對話、任務、交付和帳目。重複提出的偏好只會列為建議。清除或設為私人不會撤回交付文件中已經出現的資訊。
- **附上專案與該角色的相關記憶** 和 **允許附上我已確認的跨專案偏好** 預設都關閉。開啟後會用本機文字比對，優先選固定、相關及較新的非私人項目。除了工作概況，最多選 5 條專案記憶、4 條該角色筆記及 5 條個人偏好。更換目標時預設隔開先前的對話與專案記憶。
- **AI 整理** 可預覽最近至多 10 條可分享的紀要並選擇 Codex 臨時對話或 DeepSeek API。每 10 輪自動整理預設關閉，需另行確認，會使用服務額度。自動整理只用非私人專案紀要，不會帶入角色筆記。整理結果先保留為私人，請核對後再開放使用。
- **無記憶對話** 每次只問一個獨立問題。QuotaDesk 不附加工作歷史、記憶或文件，關閉後不把這組問答保存到任務卡。只提供 Codex 臨時對話和 DeepSeek API，必要用量與帳目仍然保留。
- **對話保留** 可選依容量輪替、重啟後清除已完成對話，或 7、30、90、365 天。期限在讀取或儲存時生效，待核對或執行中的內容需先處理。保留期只適用於任務卡對話，記憶、專案進度和另存文件分開管理。

## 一句話開始協作

**快速開始**　輸入目標再按 **智慧推薦**，查看角色、型號、推理、檔案權限及可能的付費用量。建議由本機規則產生，參考此專案同類型號至少三次的紀錄。按 **調整分工** 可改人選與任務。新團隊按 **儲存並預覽** 會保留分工，還須確認實際共享內容才會開始。已有團隊時先檢查要保留的角色。支援的空白文件和直接存檔要求可在本機完成。

**進階分工**

1. 在工作台輸入「比較兩種上市策略，分析成本、時程與風險，建立 Word 報告」。有參考文件時，按 **＋ → 附加檔案**，只勾選可以分享的檔案。
2. 開啟 **設定 → 模型 → AI 專案經理**。本機會先建議分工。點座位可調整任務、模型、推理與人物。選 **AI 拆解** 並確認後，所選服務會收到目標和角色名稱，只產生分工草稿。選 DeepSeek 會產生一次 API 用量。
3. 在 **驗收與資料…** 寫下「結論有數據來源、每個方案列出風險」。勾選 **驗收通過即結束** 時，最後一席須是唯讀驗核者。需要交付文件時先指定一名可寫入的執行者。勾選 **並行研究** 後，相鄰、來自不同服務的兩位獨立唯讀成員可同時開始。請把有依賴關係的任務分開。寫入和驗核依序進行。
4. **儲存分工** 後，按 **開始協作**。核對分工、資料夾、模型和共享原文，再按 **確認並開始**。預覽顯示即將送出的內容，後續席位還會收到前面已完成的工作。勾選附件或引用時，本次執行沿用確認過的版本，暫停後再次確認。取消保留輸入草稿，取消的指示不會加入待傳達清單。
5. 驗核退回時，按 **查看驗核** 或點退件氣泡。選問題可以反白原文中唯一相符的引文，找不到唯一位置時請對照全文。按 **交回執行者修正** 核對後再送出。自動驗收會在修訂上限內交回執行者，達上限時等候主管。固定輪數和持續討論仍可選，持續模式在連續三輪回覆相同時提醒，需自行暫停或停止。

**從舊版升級**　若曾在 2.28.0 取消角色指示，先到 **設定 → 模型 → 成員與分工 → 驗收與資料** 勾選 **清除先前的主管指導與待傳達指示**，套用後儲存分工。這會一起清除過往的主管指導，保留進度和對話。曾送出的文字仍可能出現在對話，請核對共享原文。

### 交付、記憶與費用

- **回覆和交付** 分開記錄。缺原文會停在「待補資料」，寫入失敗可按 **只重存檔案** 沿用原回覆。驗核紀錄會標明全文、節錄或僅摘要。未見完整正文或檔案已變更時，不會據此自動通過文件驗收。模型意見仍需用戶核對。
- **成果庫 → 搜尋** 可跨工作找專案或文件名稱。**成果庫 → 版本** 可讀取 Word、Markdown 或 TXT、比較前版、還原為新檔。版本存於本機，每份最多 8 MiB，每個工作保留最多 80 份、合計最多 32 MiB，超過就從最舊的版本開始移除。自動偵測 CLI 成果以本次磁碟工作前後的變更為準，為控制開銷，遇到超過 2,048 個項目或無法讀取的目錄會略過自動登記。建議選用專案專屬資料夾。
- **設定 → 模型 → 模型表現與推薦** 顯示最近 400 次本機紀錄的成功率、時間、交付、驗核和修訂次數，另列帳目估算。同類任務的同一型號有至少三次紀錄後才參與推薦。未指定型號的 CLI 回報會歸入「沿用預設」。
- **DeepSeek 付費續寫** 預設關閉。一般對話在 **設定 → 工作 → 進階與自動化** 開啟，角色團隊在 **驗收與資料** 開啟。僅在官方 API 明確回報長度截斷且有部分正文時，最多再請求兩次，每次另計用量。本機預算只提醒，平台拒絕、限流、驗證失敗或結果未確認時不會盲目重送。
- **資料分享**　工作模型可見本輪明列的內容和近期對話。工作資料夾中的 CLI 使用官方工具權限。由 CLI 直接產生的檔案，預設不自動附加正文給後續成員，可另在 **驗收與資料** 開啟。模型回覆本身可能引用原文，請使用只含可分享材料的資料夾。由 QuotaDesk 建立的交付文件會附給後續的執行和驗核席，超過 120,000 字或出現敏感資訊時會標記節錄或遮蔽。
- **額度卡 → 右鍵選單 → 同步診斷** 可分別查看上次實際檢查、平台資料時間、資料來源和下次檢查預估。計時器可能受休眠或網路狀況影響，檢查本機紀錄時不一定會有新額度。

## 3D 會議室

從 **進入工作台 → 工作 → 3D 場景** 打開湖景會議室。模型席沿弧形桌排列，左前方的主管專席留給你。點牆上的會議螢幕可閱讀完整議程、當前輪次和各席任務。點人物可看分工，點發言氣泡可閱讀全文。拖曳能旋轉，滾輪可縮放，**視角 → 主管席** 可近看主管。場景取得鍵盤焦點時，按 B 可寫指導，按 G 可開啟議程，按 P 或選 **視角 → 投影最新成果** 可跟看最新發言。點桌面文件可查看交付成果，點人物可切換至單獨交談。

- **主管** 是佩戴隊長帽和星徽的白金機器人。點主管或主管銘牌可寫指令，成功送出指導後會抬手示意。
- **成員** 可選法師、騎士、遊俠、山地冒險家、兜帽斥候和工作機器人。思考、打字、發言及驗核有各自姿勢。角色與家具直接包含在執行檔，場景可離線顯示。[場景素材說明](assets/studio/CREDITS.md)
- **交付文件** 後，人物會沿走道到檔案櫃歸檔，再空手返回座位。連續完成多份工作時會依序歸檔。點櫃子可開啟本機文件、顯示位置、重新命名或移至資源回收筒。桌面自動化與視覺動態可各自設定。
- **角色團隊** 可在 **設定 → 模型 → 成員與分工** 指派 2 到 6 個席位、可寫入的執行者及輪數。也可選持續進行，並在下一步開始前補充指示，或於本步後暫停。平台拒絕請求時，發言旁會顯示中斷原因與處理入口。

在 **設定 → 個人化 → 會議室光線** 選擇「跟隨 Windows」、「日間」、「黃昏」或「夜間」。同一選單可調整畫質與人物動畫。較舊的電腦可先試「省電畫質」。

把滑鼠移到場景頂部或按 **F6** 可顯示工具列。團隊欄預設收起。在寬視窗可用 **視角 → 團隊與工作資料夾** 展開，或直接點人物查看分工。選擇 **視角 → 檔案櫃** 可近看歸檔動作。

工作台會在背景讀取較長的紀錄。切到 3D 時可先操作工具列，場景完成繪製後會自動顯示。

### 協作停在某一輪時

在模型工作區點 **查看完整錯誤 → 前往中斷席位**，可回到同一專案的原輪次。若已選擇 **保留官方對話** 且留有識別碼，Codex 連線中斷時 QuotaDesk 會先用官方 CLI 讀取相同對話及該輪紀錄。如果已完成且有完整答覆，就接續原本的文件流程。新版保存了識別碼的席位也可按 **核對原回覆** 稍後再查一次。核對只讀取紀錄。臨時對話無法從官方歷史核對。

Codex 有回傳公開答覆片段時，模型工作區和任務卡會先顯示正在生成的文字。協作指揮室也會在發言席位顯示氣泡。完整答覆抵達後才存入對話或文件。

舊版 DeepSeek 驗核席若顯示「上次請求尚待核對」，開啟 **查看完整錯誤 → 前往中斷席位 → 繼續此步**。可稍後按 **核對上筆費用** 查閱帳目。工作區、任務卡、協作和內建交接達到預算提醒額或有舊帳待核對時，會顯示提醒並繼續。平台明確拒絕請求時會顯示原因。

在 **工作台 → 設定 → 工作 → 進階與自動化 → 自動審核操作** 或 **3D 場景 → 成員與分工** 可為該專案開啟自動審核。產生的文件會先讀回核對。選定檔案的修訂會檢查原檔版本、差異與驗證結果。可直接核對正文的 Word、Markdown 或文字文件支援免設驗證命令。通過的草稿自動套用，其他草稿留給你檢查。

舊版留下的「未確認完成」可能沒有本輪識別碼。先到 **檔案櫃** 查看文件。仍缺成果時，選 **重試此步 → 繼續協作**，確認後才會再次呼叫模型。先前完成的輪次與報告可在 **紀錄** 查看。

## 開啟面板

標題列與系統匣提示會顯示目前版本。如已在執行另一版本，啟動視窗會等候切換。先儲存舊版正在編輯的記錄，再到 Windows 系統匣對舊版圖示按右鍵，選「結束程式」，新版就會自動開啟。兩版共用本機記錄及 Windows 認證管理員中的 DeepSeek 與 Kimi 連線。

在 **設定 → 個人化 → 主題、字體與動畫 → 外觀** 可開關 **霧面玻璃外觀**。主頁頂欄、工作區模式切換和輸入區會透出柔和底色。淺色和深色主題各有配色，Windows 高對比或關閉透明效果時會使用實色。

按視窗右上角的關閉按鈕會收合至系統匣，已啟用的同步會繼續運作。點通知區的「天才雲集」圖示（牛頓、愛因斯坦和高斯）可開啟面板，右鍵選「結束程式」可完全退出。

## 在本機建立、編輯與管理文件

在模型工作區輸入「幫我把上面的日記存成『12月3日日記』.docx」，或在 **設定 → 模型** 選 **建立本機文件**。每項工作預設有專用的本機資料夾。按 **設定 → 工作 → 選擇本機工作資料夾** 可改用自己的資料夾。在普通工作區，Codex 使用官方 workspace-write 沙箱，Antigravity 使用官方 accept-edits 與沙箱，兩者都在持久的工作資料夾執行。DeepSeek 可交付文件動作，由 QuotaDesk 核對檔名並寫入 Word、Markdown 或 TXT。要用純文字討論，可在 **設定 → 工作** 勾選 **僅文字討論**。多模型協作會把最後的定稿寫入檔案。遇到同名檔時會使用新的名稱。輸入「建立空白 Word」、在詢問 Word 內容時回「空白的」，或選 **成果庫 → 本機文件 → 新增空白文件**，都會直接建檔，模型呼叫次數為零。已有正文可用 **閱讀全文 → 存成文件**，或輸入「把上一則回覆存成 Word」。

- **文件** 列出這項工作存到本機的成果。雙擊可閱讀全文，**開啟文件** 會使用 Windows 預設應用程式，**顯示位置** 會在檔案總管選中該檔。**更多** 可重新命名或移至資源回收筒。[文件清單](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-documents.png)
- 要修改已有的文件，選 **設定 → 工作 → 編輯既有本機文件**，或在文件的 **更多** 選 **用模型編輯這份文件**。輸入修改要求並送出，收到草稿後可檢查差異再套用到原檔。若目前工作的來源或待處理草稿不同，會另開一項文件工作，保留原工作進度。
- **設定 → 工作** 可以查看工作詳情與位置、重新命名或刪除工作。刪除工作會清掉對話及程式記錄，另外存出的本機文件會留在原處。
- 工作區先載入最近八輪，較早的對話可按需載入。可在原位展開長文，閱讀較早內容時可用新回覆提示跳回最新位置。按 **閱讀全文** 可放大閱讀完整原文、跳到文末、複製全文或另存。有表格或等寬圖文的回覆可開啟 **查看圖表**，在獨立的表格或可橫向捲動的圖文檢視器閱讀。[閱讀畫面](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-article.png)

## 主頁與多模型工作區

開啟程式會直接顯示 **額度總覽**。按 **進入工作台 → ☰ 專案 → 新增工作** 建立工作，或選 **設定 → 工作 → 從對話或其他專案接手** 接續工作。[主頁畫面](assets/guide/overview.png)

1. 在 **工作台 → 工作** 的模型選單選一個工具或 **團隊**，寫下目標。例如「幫我寫一份三天的試用計畫」。單模型可在輸入框下方直接選工具，在 **設定 → 模型** 選擇型號。多模型可選 **討論問題** 或 **一起做出成果**，由第一位模型起草、接下來的模型審閱，再由選定的模型定稿。
2. 在 **設定 → 模型** 可選擇發言順序、輪數、型號、推理強度和總結模型。「推理強度」會依所選型號顯示可用選項。Codex 採用本機 CLI 回報的層級，Antigravity 採用 CLI 清單中同系列的變體。DeepSeek Flash 與 V4 Pro 支援關閉、低、高、最高，其他型號可沿用平台預設。[Codex 官方介面](https://developers.openai.com/codex/app-server/) · [Antigravity 官方 CLI](https://antigravity.google/docs/cli/headless/) · [DeepSeek 官方推理參數](https://api-docs.deepseek.com/guides/thinking_mode/)
3. 按 **送出** 即可開始。沿用同一模型或同一團隊時可直接追問。單、多模型互換，更換型號、參與者或總結模型時，會先顯示前後接手對象與共享原文。取消會保留輸入內容。可在 **設定 → 模型 → 預覽本輪共享原文** 查看指示與費用。需要分享檔案時按 **＋ → 附加檔案**。
4. 在同一個輸入框繼續追問，或按回覆旁的 **追問** 帶入引用。對話中保留長文預覽，**閱讀全文** 可看完整文章並捲動到最後一段。標題、粗體、清單與程式碼會自動排版。另存 `.txt` 可取得排好的純文字，`.md` 保留原始 Markdown。**成果** 可打開或另存文字成稿。選擇工作檔案協作時，可在 **查看差異** 比較草稿，按 **檢查並套用** 後決定是否寫回原檔。[多模型工作區畫面](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-workspace.png)

## 工作交接

1. 在主畫面按 **進入工作台 → 設定 → 工作 → 從對話或其他專案接手**。從 Codex 開始可選 **選 Codex 對話** 並搜尋標題。從 Antigravity 開始可選 **選 Antigravity 專案** 並指定工作資料夾。已有工作時可從 **切換來源** 開啟這兩個入口。
2. 在 **交給** 選擇接手工具。上方會顯示來源、接手模型和檔案數。**交接預覽** 的目錄可點開工作目標、隨附對話、驗證紀錄、每個檔案的全文或差異，以及模型指示。點 **工作內容原文** 可核對整段交接文字。
3. 在 **選擇檔案** 可增減要傳送的檔案，也可關掉 **附上最近的對話文字**。程式先勾選有修改、讀取或明確引用紀錄的檔案。變更選擇會同步更新預覽。
4. 按 **免費匯出** 即可把交接單存為 Markdown。要讓模型接手，在同一畫面選 DeepSeek 或 Kimi，確認檔案與預算，再按 **確認付費交接**。需要連接帳戶時可直接在這裡操作。

下次可在「工作交接」按「任務對話」追問或轉交。如需重新選擇檔案，可從交接預覽調整。工作目標會先帶入，傳送前可修改，也可以取消「附上最近的對話文字」。腳本、驗證命令、儲存空間與自訂模型等選項收在「進階設定」。

| 原來在哪裡工作 | 如何帶入進度 |
|---|---|
| Codex 桌面版或 Windows CLI | 從目前帳戶選本機對話。程式向官方 CLI 逐頁讀取對話，辨識該工作目錄內的檔案。可附上最近五輪的對話文字。「進階設定 → 進度」也可貼上本機對話連結。另一個環境的對話可從原處匯出 Markdown 後匯入。[官方 App Server](https://developers.openai.com/codex/app-server/) |
| Antigravity 或其他桌面工具 | 從「選 Antigravity 專案」開啟資料夾。也可在「進階設定」選擇或新增專案，把官方 CLI 選取的回覆貼進「進度」，或拖入 Markdown。在 Antigravity 結束這次寫入後，可按「確認 Antigravity 已停筆」。此確認只適用於這一次進度，工作檔案變動後須重新確認。[Antigravity 對話管理](https://antigravity.google/docs/cli/conversations/) |

**從 Codex 新對話開啟的交接預覽預設免費匯出，從 Antigravity 專案開啟的首次預覽預選 Codex。** 選用 API 時會顯示這項工作的累計預算提醒額。已有自訂模型的工作會沿用其費率，新工作提供 DeepSeek Flash 與 Kimi K3.1 Pro 的發佈時參考費率。在「進階設定 → 模型與預算」可依帳戶調整模型、費率與接手順序。從對話自動找檔的工作，達到交接條件時會提醒你核對檔案再傳送。[DeepSeek 官方費率](https://api-docs.deepseek.com/quick_start/pricing/) · [Kimi 中國站費率](https://platform.kimi.com/docs/pricing/chat) · [Kimi 國際站費率](https://platform.kimi.ai/docs/pricing/chat)

- 開啟監看與自動接手後，Codex 需要有近期結束的一輪，以及官方額度用盡錯誤或新的零額度回報。Antigravity 需要有本次停筆確認和新的零額度回報。低額度、等待回報或單純到達重設時間時會繼續等候。付費模型若明確回報帳戶額度不足，才會嘗試下一個已授權的模型。
- 一般文字及 DOCX 產生修訂草稿，DOCX 以既有段落為單位。「查看修訂草稿」可看差異、另存或套用。程式專案可配置重現與驗收命令，在工作副本以目前 Windows 帳戶執行。請使用可信任的專案與命令。版控資料、憑證檔和常見相依套件目錄會略過，需要的工具可以由專案驗證命令自行準備。
- 套用前重新比對版本。如原檔已被編輯，保留原檔及草稿供比對。「進度與下一步」可看上一次本機驗證和原工具提供的工作紀錄。「暫停本項工作」會停用之後的付費呼叫。

### 任務對話與雙向交接

在 **工作交接 → 任務對話**，專案名稱旁的圖示和標題下方的文字會顯示目前的處理工具。你的指示靠右，工具的回覆靠左，同一天的訊息共用一個日期。輸入框上方的「本輪交給」並列 **Codex、Antigravity、DeepSeek** 三個按鈕。點選目的地後，輸入框上方會顯示交接方向，例如 **Codex → Antigravity**。按 **預覽交接** 核對檔案、下一步與帳戶額度，再按 **送給 Antigravity**。交回時點 **Codex** 即可。三組工具都支援雙向交接。

下列任務卡截圖來自 2.27.0。[淺色對話](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-task.png) · [深色對話](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-task-dark.png) · [交接確認](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-approval.png)

### 自選型號

在第一次交接按 **選型號**，或在任務卡選工具後按 **型號**。Codex 從本機 CLI 的 `model/list` 讀取可見型號，Antigravity 使用 `agy models`。你可選清單、填入 CLI 型號代號，或沿用預設。DeepSeek 提供專案已設費率的型號，以及 `deepseek-flash` 和 `deepseek-v4-pro`。**採用建議** 會依問答或修訂用途選出一個候選，顯示理由。付費問答會用同一組輸入、輸出 token 比較費用。確認後記住這項工作在該工具選的型號。[型號選擇畫面](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-models.png) · [DeepSeek 官方費率](https://api-docs.deepseek.com/quick_start/pricing/)

### 讓模型一起討論

1. 開啟 **任務卡 → 模型討論**，輸入一個議題。選 2 至 3 位參與者，可選不同工具，也可在同一工具指定不同型號。
2. 選 1 至 3 輪。每輪依畫面順序發言，下一位會看到前面的意見。「總結」預設沿用第 1 位，也可以另選工具與具體型號，包括未參加前面討論的模型。總結會整理共識、分歧和下一步。例如，兩位模型討論一輪，包含總結共呼叫三次。
3. **預覽討論** 顯示順序、最多呼叫次數、DeepSeek 預算及共享原文。預設只分享議題與本場發言。在單模型對話中可另勾選 **引用上則回覆**。對任一則已完成的單模型回覆按右鍵，選 **引用這則回覆開討論**，會直接勾選該段。勾選 **附上此任務的交接內容** 才加入工作資料。可在原文頁先核對所選檔案、草稿及歷史。按 **開始討論** 後，任務卡逐則顯示發言；按 **停止討論** 會取消當前請求及後續輪次。已送出的 API 請求依平台實際用量計費。[討論設定畫面](https://github.com/KevinQianjin/QuotaDesk/releases/download/v2.27.0/QuotaDesk-2.27.0-discussion.png)

總結下方的 **帶入交接對話** 會在同一張任務卡帶入這份總結全文，預選發起討論時的工具與型號。可以改選其他模型、寫追問或選「修改草稿」，預覽後再送出。也可從 **更多 → 移除帶入的討論總結** 撤回引用。

討論只產生文字。CLI 使用這場討論專屬的工作目錄與對話，任務原本綁定的對話可繼續交接。參與者要求停止、平台回報錯誤時，討論即結束，已完成的發言可繼續查看。跨模型只轉交可見回覆。模型的私有推理內容不會加入討論紀錄。

**舊對話需要處理時**，按訊息下方的 **查看完整錯誤**。Codex 現在只取得最近一輪的狀態及恢復對話所需的資料。若 CLI 指出原對話不可用，可到 **更多 → 接手設定 → Codex → 改用新對話 → 儲存**，再預覽下一輪。

第一次開啟可選 **選 Codex 對話** 或 **選 Antigravity 專案**。已有工作時，這兩個入口在 **切換來源**。從 Codex 對話開始，可在確認交接畫面按 **改選 Antigravity**。從 Antigravity 的專案資料夾開始，預覽預選 Codex。填寫工作目標即可問答，要修檔時在「選擇檔案」勾選工作檔。選資料夾會帶入你選定的檔案。若想帶入原本的 Antigravity 聊天內容，可從任務卡的 **更多 → 接手設定 → 從指定對話帶入摘要** 連結那段對話。

在同一張卡選「問一句」或「修改草稿」，輸入下一步。若切換工具且已有工作目標，留空可沿用目標，預覽會顯示實際指示。**更多** 收合了流程、草稿版本、排隊指示與接手設定。執行中可直接按 **暫停**，產生草稿的回覆會附上 **查看草稿**，點開可比對當時的版本。仍保留的舊版本也能從各自的回覆開啟。

- 在五步「交接流程」選取檔案差異後按 **問這段／任務對話**，可把選取文字帶入下一句。預覽畫面會列出目的地、指示與勾選檔案，按 **查看傳送詳情** 可查閱原文、完整模型指示和已綁定的對話識別碼。查閱已有紀錄在本機完成。
- 修改會疊加在目前的工作副本。**草稿版本** 可比較兩版、選為目前草稿，再按 **檢查並套用**。檔案在其他程式被改過時會要求重新核對。每項工作最多保留最近 80 筆對話與 12 份草稿版本。對話索引上限約為 3 MiB。超過 32,000 字的回覆另存本機全文，每項工作預設保留 24 MiB 全文（可設 1 至 64 MiB，單則回覆上限 16 MiB，最新一則優先保留），抵達保留上限時依時間移除最早紀錄。開啟附上近期對話時，下次要求可攜帶最近 12 筆有結果的紀錄摘要與已選檔案。
- 執行期間可排入一條給同一工具的下一步。**排隊指示** 可以取回修改或撤回。上一輪成功、原檔與授權範圍相符才會送出。重開程式、中斷、暫停或內容變動後，待辦保留供你確認。
- **接手設定** 可綁定本機 CLI 對話。續接 Codex 須保留官方對話並開啟附上近期對話。Antigravity 桌面版的對話可先在官方 CLI 的 `/resume` 選單切到 Other 並匯入，再貼上對話識別碼。用 **從指定對話帶入摘要** 可先讓該 CLI 整理一份摘要，在任務卡確認後再選下一個工具。清空識別碼後，下次由該工具建立新對話。DeepSeek 使用官方 API，後續內容保存在這張任務卡。[Antigravity 官方對話管理](https://antigravity.google/docs/cli/commands/resume) · [Codex App Server](https://developers.openai.com/codex/app-server/) · [DeepSeek 多輪對話](https://api-docs.deepseek.com/guides/multi_round_chat/)
- **自動交接** 預設關閉，每個來源可指定一個下一棒。確認範圍後，明確的額度耗盡回報可觸發一次接手。已綁定的外部 Codex 對話須有近期停筆紀錄，外部 Antigravity 工作須有本次停筆確認及近期額度回報。401、403、一般 429、逾時、帳目未明及專案預算不足會停止。排隊指示只送往當時確認的工具。範圍或預算變更後需要重新啟用。
- DeepSeek 沿用 Windows 認證管理員中的 API 金鑰，達到工作預算時提醒。Codex 和 Antigravity 使用各自官方 CLI 的登入狀態與額度，金額由各平台帳戶規則決定。Antigravity 經原版 headless 介面工作。模型工作區的執行者可在工作資料夾編輯檔案，討論的其他參與者及交接預覽使用唯讀模式。本機腳本入口僅支援原有的 API 平台。專案的回覆與版本可在 **清理程式檔案** 中一併檢查及刪除。
- 使用者應有權把選取的資料交給目的平台，並遵守帳戶與所屬組織的使用條件。Google 公開條款明列原版 CLI 整合的允許方式。各平台可更新條款與額度規則。[Google Antigravity 條款](https://antigravity.google/terms) · [OpenAI 使用條款](https://openai.com/policies/terms-of-use/) · [DeepSeek 開放平台條款](https://cdn.deepseek.com/policies/en-US/deepseek-open-platform-terms-of-service.html)

### 交接流程

手動確認付費後會直接顯示流程。背景接手或重新開啟程式時，可從 **工作交接 → 查看交接流程** 進入。上方五個步驟可點選，按 **跟隨目前步驟** 可回到最新進度。

- **準備交接、模型回覆** 可檢查目標、選取的檔案、實際送出的交接原文與模型指示。DeepSeek 傳回文字時，畫面會更新已接收的字元數。若回覆先帶有完整摘要，你可以先閱讀摘要，再等逐檔差異。用量來自平台回報，正在等待或中斷的請求可查看預留費用。[DeepSeek 官方串流回覆](https://api-docs.deepseek.com/api/create-chat-completion/)
- **檔案修訂** 可點選每個有變更的檔案，綠色加號代表新增，紅色減號代表移除。**本機驗證** 顯示是否有執行驗證命令和實際結果。**處理結果** 可查看草稿或已套用、另存、捨棄的紀錄。
- 進行中的工作可按 **暫停付費**，已發出的請求以平台實際用量為準。離開流程畫面後可再回來查看。這個畫面只顯示 QuotaDesk 能觀察到的交接和本機操作。
- 每項工作在本機保留最近一次流程、傳送原文及有限長度的差異預覽。可從 **清理程式檔案** 清除。舊版交接可查看當時保存的帳目。

### 選擇專案與管理檔案

在「工作交接」按 **工作專案**，可新增本機資料夾、從最近的 Codex 對話加入，或選既有專案繼續。清單優先列出有待看草稿的專案，再依最近開啟與更新排序。**移出清單** 會暫停該專案的監看與付費，原始資料夾與歷史仍保留。勾選 **顯示已移除** 可加回。

按 **查看程式檔案** 可看用途、大小、位置，並預覽文字檔。**清理程式檔案** 會先列出此次範圍，確認後才執行。

| 清理範圍 | 會清除的資料 |
|---|---|
| 暫存與已結束的工作 | 暫存、已封存的工作紀錄、帳目，以及閒置的工作副本。 |
| 目前專案的交接資料 | 此專案可辨識的交接歷史、帳目、草稿和清單中的另存檔。保留專案入口與原始檔，暫停監看與付費。 |
| 完整重設 | 清除清單中的所有程式資料，包含額度回放、顯示設定、工作專案和已登記的另存檔。移除 QuotaDesk 儲存的 API 金鑰，解除 Antigravity 同步，然後結束程式。 |

原始專案檔、Codex 對話、其他軟體的資料和手動改過的另存檔都保留。只有本版起由 QuotaDesk 新建、登記且內容仍相符的外部匯出檔會列入清理。舊版匯出到自選路徑的檔案可在原儲存位置管理。刪除本機帳目不影響供應商已計費的用量。

### API 記帳與本機腳本

交接失敗時，可在「工作交接」按 **查看失敗原因**。新紀錄會說明回覆截斷、未列出修改或原文比對失敗等原因。舊紀錄僅能顯示當時保存的資訊。「失敗（已標記處理）」表示這筆失敗已經核閱。再次開啟交接會預選免費匯出，需重新選用模型才會送出付費交接。

**暫停付費** 可直接從「工作交接」或「帳目與腳本」按下，對目前這一項工作立即生效。已送出的請求仍依平台實際用量計費，其他工作的設定各自獨立。從任何進階分頁按左上方 **返回交接** 即可回到簡潔畫面。

「帳目與腳本」依工作、腳本、步驟和模型記錄平台回傳的 token、快取、每次嘗試與估算費用。餘額卡按官方帳戶餘額刷新，未能對應到這裡的餘額變化會列為「未歸因差額」。[DeepSeek 回應格式](https://api-docs.deepseek.com/api/create-chat-completion/) · [Kimi 回應格式](https://platform.moonshot.cn/docs/api/chat)

| 條件 | 程式處理 |
|---|---|
| 已花費及預留達工作預算的 80% | 提醒一次。每次呼叫會先為輸入及輸出上限預留金額，並計入同期其他請求。跨模型沿用同一幣別與工作預算。 |
| 同一腳本、同一步驟連續三次出現相同錯誤 | 攔下第四次，可調次數或設為 0。其他腳本仍可工作。 |
| 已送出後斷線、串流中斷或缺少用量 | 保留預留金額並標示「待核對」。重新啟動後仍保留，可在帳目中核對再決定是否重送。 |

自己的腳本可啟用本機入口、儲存，再按「發給腳本識別碼」。用畫面中的本機位址作為 Base URL，腳本識別碼作為 Bearer 金鑰，使用已啟用的模型 ID。入口支援 HTTP/1.1 的 `POST /v1/chat/completions`、文字訊息、輸出上限、一般及串流回覆，步驟名稱可放在 `X-QuotaDesk-Step`。可單獨撤銷每個識別碼。平台金鑰沿用 Windows 認證管理員。

### 本機資源

「儲存空間」會顯示進行中工作、已完成紀錄和驗證暫存的大小。已完成紀錄預設保留 30 天、共 100 MB，任一限制先到就清最舊的紀錄。驗證暫存預設每項工作最多 1,024 MB，可更換資料夾及容量。在低記憶體或空間不足時會保存進度。程式專案同時執行一項驗證，文件草稿只複製已選檔案。工作資料位於 `%LOCALAPPDATA%\QuotaDesk\records.workspace`。

## 選擇卡片和順序

按右上角的「設定 → 一般 → 額度卡片與排序」，勾選要顯示的卡片，拖曳名稱或按「上移」「下移」，最後按「套用」。面板按先左後右、再往下的順序排列，重新開啟後沿用上次設定。即使取消勾選全部卡片，仍可從「設定 → 一般 → 額度卡片與排序」重新選擇。原有 Gemini 聊天版的記錄會保留。

預設顯示 Codex、DeepSeek、Antigravity 的 Gemini 與 Kimi。升級時若原有 Antigravity 其他模型的手動記錄，也會顯示該卡片。Gemini 聊天版及 DeepSeek 的美元餘額預設隱藏。可在「設定 → 一般 → 額度卡片與排序」或 DeepSeek 卡片的「右鍵選單 → 顯示美元餘額」切換 USD。Kimi 的幣別依所連接的平台顯示。

總覽中圓環下方的數值與金額明細都四捨五入至小數點後兩位，磁碟保留來源精度。例如 49.58894 會顯示 49.59，0.0031 會顯示 0.00，尚無資料時顯示「—」。

## 介面字體

開啟「設定 → 個人化 → 主題、字體與動畫 → 介面字體」。視窗會依 Windows 縮放和螢幕工作區調整，也能手動拉大或最大化。字體、主題與動畫在「外觀」。點「額度門檻」才會顯示提醒數值。選取字體後，預覽區會用「剩餘額度 · Codex」和「86.00%」展示中文、英文與數字。按「套用」會立即更新總覽的標題、額度數字和選單，並記住選擇。「取消」會保留原來的字體。

選單固定提供「QuotaDesk 預設」和「Windows 系統字體」。其他選項依電腦已安裝的字體列出，包括微軟正黑體、新細明體、標楷體、Segoe UI、Arial、思源黑體和思源宋體。若移除曾選用的字體，介面會暫用預設字體，選單仍會標示原來的選擇。

## 懸浮窗、外觀與低額度提示

開啟「設定 → 個人化 → 懸浮窗與工作列 → 顯示位置」，選擇位置後按「套用」。切換時可預覽效果，「取消」會恢復原先的位置及設定。新安裝預設關閉，從舊版升級會沿用原先的開關與自由浮動位置。

在「設定 → 個人化 → 懸浮窗與工作列 → 懸浮窗人物」選一位人物或「關閉」，再按「套用」。人物預設關閉。自由浮動、工作列上方與開工浮窗會在額度圖示旁加一個頭像。「時鐘旁」會加一個 Windows 通知區人物圖示。開工浮窗與時鐘圖示同時顯示時，人物只出現在一處。切換時可預覽，按「取消」會恢復原先的角色。六位角色的表情依正在顯示的額度變化，並沿用既有回報。

| 顯示位置 | 操作 |
|---|---|
| 時鐘旁（放進工作列） | 每項服務各有一個 Windows 通知區圖示。預設跟隨總覽勾選的服務。取消「跟隨總覽勾選的服務」可單獨選擇，例如只在時鐘旁顯示 Codex。 |
| 工作列上方 | 整排圖示固定在主螢幕可工作區的右下角，底部有工作列時會留出工作列的位置。服務順序跟隨總覽，數量改變時保持靠右。點一下可開啟總覽。 |
| 自由浮動 | 拖曳可移動整排，放開後會記住位置。連按兩下可開啟總覽。從固定位置切回時會回到先前的位置。 |
| 關閉 | 收起額度圖示。可從系統匣的「天才雲集」圖示重新開啟設定。 |

在「時鐘旁」模式，Windows 負責通知區的背景、排序與可見性。若服務圖示出現在隱藏區（⌃），可用滑鼠將它拖到時鐘旁。滑鼠停在圖示上可看額度，點一下開啟總覽，右鍵可進入「懸浮窗設定…」。[微軟工作列說明](https://support.microsoft.com/en-us/windows/experience/personalization/customize-the-taskbar-in-windows)

「工作列上方」與「自由浮動」顯示一排迷你品牌圖示。Windows 縮放 100% 時，四個服務合計約 134 × 34 像素。浮窗主題可選「跟隨總覽」（預設）、「淺色」或「深色」。透明度預設 12%，可從 0%（不透明）調至 100%（完全透明）。完全透明時可從「天才雲集」系統匣圖示的「懸浮窗設定…」調回。右鍵選單的「顯示懸浮窗」可快速關閉或重新開啟上次選用的位置。

| 浮窗圖形 | 意義 |
|---|---|
| 品牌圖示外的圓弧 | 剩餘百分比。有多個有效時段時，優先顯示剩餘比例最低的一個。 |
| 綠點 | 已顯示的幣別或次數有可用額度。 |
| 琥珀色 | 剩餘額度已達你設定的低額度門檻。 |
| 虛線圈、空心點 | 虛線圈表示在等候資料或重設後的新回報。空心點表示額度已用盡或平台回報餘額不足。 |
| 紅色菱形 | 額度來源有提示或錯誤。連按兩下浮窗可查看完整原因。 |

總覽、浮窗與時鐘旁的服務圖示共用同一筆額度回報。總覽的「色彩主題」預設跟隨 Windows，也可指定淺色或深色。「額度變動動畫」預設開啟，可在「設定 → 個人化 → 主題、字體與動畫」關閉，並遵循 Windows 動畫設定。

百分比提示預設為 20%，人民幣與美元的門檻預設為 0（關閉）。達到或低於門檻的額度會標示「偏低」。人民幣和美元各自依可用餘額判斷。總覽頂部顯示可見項目中偏低的數量與最近一次即將重設的時段。重設倒數到期後，卡片會標示「已到重設時間，待回報」，保留最後一次回報的數值。

卡片底部顯示資料來源、距今多久及本機時間。總覽、浮窗或時鐘旁的額度顯示啟用時，通常每 30 秒重算倒數，並在進入最後 10 分鐘和重設到點時更新畫面。這個顯示計時器只使用已收到的資料。

## 工作範本與多級提醒

從額度卡的選單開啟「開工模式」，選「範本與提醒…」。例如為 Codex 五小時設定 30%、15%、5%，為 DeepSeek 人民幣設定 10.00、3.00。每條提醒可指定顯示方式。一次回報跨過多級時，採用該項額度最嚴重的一級。工作範本可以保存時間、監看對象、人物和提醒設定。收到通知後可查看對應額度、延後 15 分鐘或將本次工作靜音。

## 額度小劇場

在「設定 → 個人化 → 額度小劇場」可選「關閉」「只顯示靜態表情」「只在事件時播放」或「持續動作」。持續模式會依已收到的額度微笑、書寫或擦淚，事件發生時會先播放一次對應反應。懸浮窗的「人物演出設定…」可另外選擇演出模式，以及點人物時是否回應目前狀態。隱藏視窗會暫停該處的演出，並尊重 Windows 減少動畫設定。在「套用範圍」選一個服務、模型或額度時段，再指定愛因斯坦、牛頓、高斯、憨豆先生、奧本海默或圖靈，按「套用」儲存。也可以在主頁的額度圈按右鍵，選「設定這個額度的人物…」直接開啟該項設定。

例如，Codex 的「5 小時」可選愛因斯坦，「每週」可選牛頓。個別額度優先採用自己的選擇，其次是該服務，最後是全部服務的預設人物。選「跟隨服務」可移除這個額度的指定。清單會列出已載入的模型、時段和幣別，以及之前指定過的人物。新安裝的角色模式預設關閉，升級會沿用已儲存的設定。

在主頁點一下額度圈旁的人物，奧本海默會扶帽致意，圖靈會亮出打孔紙帶。六位人物各有三種動作和對白，再點就換下一種。每次回應約 2.2 秒，接著回到該額度當下的表情。用鍵盤可按 Tab 選中人物，再按 Enter 或空白鍵。靜態模式與 Windows 的減少動畫設定會以定格動作和對話框回應。

人物在各自圓環的右下緣演出，空間較小時顯示頭像。跨過門檻時各圈可同時演出約 2.4 秒。愛因斯坦拋粉筆、牛頓拋蘋果、高斯埋首計算，憨豆先生帶著泰迪熊。重設時翻轉沙漏，收到新回報再更新表情。Windows 啟用減少動畫時會顯示靜態表情。

「外觀與提示」可設定百分比、人民幣和美元各自的偏低與充裕門檻。百分比預設為 20% 與 70%，等於門檻即屬該級。金額門檻預設關閉，依幣別填寫後就能顯示金額表情。填 0 可單獨關閉該門檻。

啟用「額度變動動畫」後，掉入低額度時圓環會亮一次。進入重設前 10 分鐘會顯示小時鐘，時間到時舊數值淡化，角色翻過沙漏等候新回報。收到新週期的額度後，圓弧會移到實際數值。圓環動畫與角色模式可以分別開關。

## 額度工具

在「設定 → 一般 → 額度工具與提醒」可以分別開關五項功能。首次使用或從舊版升級時，問人物、同步診斷與額度回放預設開啟。開工模式與雙人劇場由你啟用。按「套用」儲存選擇。

| 功能 | 使用方式 |
|---|---|
| 問人物 | 在額度圈按右鍵選「問這個額度…」。角色會用本機已收到的回報回答額度變化、資料時間與重設時間。百分比的變化以百分點表示。 |
| 同步診斷 | 點卡片底部的更新時間，或按卡片右鍵選「同步診斷…」。可以分開看本次開啟程式後的實際檢查時間、最新額度回報和來源狀態。已連接的 Antigravity 可直接測試本機接收器。 |
| 額度回放 | 點額度數字或在圈的右鍵選單選「額度回放…」，切換 24 小時或 7 天並拖動時間軸。圓環顯示所選回報的數值，已開啟單人劇場時也會顯示對應表情。超過 15 分鐘的缺口留白，新週期、儲值餘額增加或現金餘額增加另作標記。 |
| 開工模式 | 從卡片右鍵選單或系統匣開啟，勾選模型或時段，設定 15 至 240 分鐘。工作期間浮窗為每個選中的額度顯示一個圖形，滑鼠停留可看名稱與數值。每個額度每次工作首次跌破門檻時提醒一次。到時或手動結束後，浮窗回到原本的設定。 |
| 雙人劇場 | 在同一頁選兩位搭檔。自動同步的百分比額度到期時先等候，新回報確認新週期並有可用額度後，兩位人物會傳遞印有新數值的紙帶。單人劇場關閉時也可合演。Windows 減少動畫、靜態人物模式或關閉額度變動動畫時，會以一格插畫呈現。 |

回放只保存本機看到的報告。開啟時以卡片目前的回報作為起點，關閉時停止寫入回放。重開後可在七天範圍內讀取先前的資料。問人物在回放關閉時仍能比較本次執行收到的最近兩筆資料。

開工模式另外保存工作紀錄。近 30 天至少有三次同來源、同額度、同時長且回報足夠的完整工作後，才顯示最近最多十次的實際下降範圍。中途結束、跨過重設、餘額增加或資料中斷的工作會略過估算。工作模式可獨立於回放使用。

## 更新頻率

| 卡片 | 取得新數值的條件 |
|---|---|
| Codex | 啟用「本機同步」後，Codex 寫入新額度便會觸發更新，每 10 秒另做一次本機補查。臨時對話結束時會嘗試向 CLI 讀取帳戶額度，至少間隔 45 秒。也可從卡片的「右鍵選單 → 立即查詢帳戶額度」向官方 CLI 查詢目前帳戶。 |
| DeepSeek | 提供有效 API 金鑰。驗證連接時、啟動、按「重新整理」及每 5 分鐘查詢官方餘額。成功後更新金額與時間。 |
| Kimi · Moonshot API | 提供所選平台的有效 Moonshot 金鑰。驗證連接時、啟動、按「重新整理」及每 5 分鐘查詢中國站或國際站餘額。 |
| Antigravity · Gemini | 啟用「CLI 同步」。每 3 秒或按「重新整理」讀取本機回報。新數值來自已登入、在執行且有送出 Gemini 額度的 Windows CLI。 |
| Gemini 聊天版、Antigravity · 其他模型 | 儲存手動記錄時更新。 |

各卡片的「右鍵選單 → 何時更新額度？」可查看該來源的條件。「重新整理」會立即檢查已連接的來源。服務要求稍後再試時，面板會顯示下次可查詢的時間。隱藏卡片或收合到系統匣後，已啟用的同步仍按原頻率運作。從系統匣選「結束程式」會停止面板的定時檢查。

## 連接 Kimi 開放平台

在「Kimi · Moonshot API」按「連接金鑰」，選擇建立金鑰的中國站（CNY）或國際站（USD），輸入自己的 Moonshot API 金鑰，再按「驗證並連接」。卡片顯示官方回傳的可用餘額、現金與代金券，以及上次成功查詢時間。金鑰只傳至所選平台。兩地的金鑰分開核發。

中國站使用 `https://api.moonshot.cn/v1/users/me/balance`，國際站使用 `https://api.moonshot.ai/v1/users/me/balance`，均採用 GET 查詢。Moonshot 金鑰保存在目前使用者的 Windows 認證管理員中，項目名稱為 `QuotaDesk/Kimi`。可從「管理連線」更換金鑰、切換平台或解除連線。[中國站餘額文件](https://platform.kimi.com/docs/api/balance) · [國際站餘額文件](https://platform.kimi.ai/docs/api/balance)

## Antigravity 的 Gemini 自動同步

1. 使用已登入 Google 帳戶、支援自訂狀態列的 Windows 原生版 Antigravity CLI。舊版 QuotaDesk 已啟用的同步指令會在啟動新版時自動更新。
2. 第一次使用時，在「Antigravity · Gemini」卡片按「CLI 同步 → 啟用同步」。已經啟用的使用者可直接按「同步設定 → 開啟 CLI」。自訂安裝位置的使用者可在新終端機輸入 `agy`。
3. 在新開的 CLI 輸入 `/usage` 並按 Enter，看到額度後按 Esc 回到提示列。當卡片收到 Gemini 額度，圓環下方會出現數值，並標示「Antigravity CLI 回報」及本機接收時間。

### 卡片仍在等候時

在「同步設定」按「測試接收器」，會以測試訊號確認 Windows 能啟動接收程式、傳入資料並寫入本機資料夾。測試結果與最近一次 CLI 回報分開顯示。

| 代碼 | 意義與處理方式 |
|---|---|
| AG-01 | 面板尚未收到 CLI 狀態。測試接收器通過後，請用「開啟 CLI」啟動讀取新版設定的工作階段。 |
| AG-02 | CLI 已送出狀態，這次回報沒有額度。可在同一個新 CLI 以 `/usage` 確認帳戶目前顯示的額度。 |
| AG-03 | CLI 已回報額度，接收器沒有辨識到 Gemini 時段。 |
| AG-04 | 已辨識 Gemini 時段，該筆剩餘額度的格式無法讀取。 |
| AG-05 | 接收器已啟動，收到的狀態格式無法讀取。 |
| AG-06 | 本機接收器或 CLI 狀態列設定已變更。若要使用 QuotaDesk 接收回報，可按「重新連接」。 |
| AG-10 | 本機接收測試失敗。按「修復並測試」可重裝接收程式後再測一次。 |

回報問題時，提供代碼及「測試接收器」的結果即可。遇到缺少 Gemini 額度的回報時，面板會保留最後一次有效的數值和時間。

之後使用 CLI 時，狀態列會在狀態變更時將額度傳給本機接收程式。面板每 3 秒讀取本機最新記錄，在系統匣中也會更新。想立即請 CLI 重新向 Google 查詢時，可以再次輸入 `/usage`。只開啟 IDE 時，面板會保留上次的數值與時間。不同 Google 帳戶共用這份 CLI 設定時，面板顯示最近回報的 Gemini 額度。

每個 Gemini 時段各有一個圓環，以 CLI 提供的時段、剩餘比例和重設時間為準。若只提供剩餘數量，面板會直接顯示數量。停用的時段會標示「已停用」。首次回報前可繼續查看原有手動記錄，選「同步設定 → 停用同步」即可回到手動記錄。Gemini 聊天版的手動記錄獨立保存，可在「設定 → 一般 → 額度卡片與排序」重新顯示。

啟用時，程式會在 `%USERPROFILE%\.gemini\antigravity-cli\settings.json` 設定 Google 公開支援的 `statusLine`。CLI 的內建狀態列仍可使用。原有自訂狀態列會暫停，停用同步後會還原。如果你已自行更換狀態列指令，停用時會保留你的新指令。

## Codex 自動刷新

1. 在 Codex 卡片按「本機同步」。
2. 確認工作階段資料夾，通常是 `%USERPROFILE%\.codex\sessions`。若已設定 `CODEX_HOME`，程式會預填該位置下的 `sessions`。亦可按「瀏覽」選擇自己的位置。
3. 按「啟用同步」。面板先讀取現有回報，之後監看檔案變動，每約 0.25 秒合併一批通知，同時更新總覽與已開啟的浮窗。啟動、按「重新整理」及每 10 秒也會補查工作階段資料夾。

資料來自官方 Codex 寫入該資料夾的工作階段記錄。面板辨識記錄中的主要 Codex 額度，將各時段的已用比例換算成剩餘比例，並顯示事件中的重設時間。卡片最下方的「Codex 本機回報」是 Codex 寫下該筆資料的時間。

Codex 閒置、在另一台電腦使用，或重設時間剛過時，可按「Codex → 右鍵選單 → 立即查詢帳戶額度」。QuotaDesk 會啟動本機官方 CLI，透過 `account/rateLimits/read` 查詢已登入 ChatGPT 帳戶的額度。啟用本機同步後，QuotaDesk 的 Codex 臨時對話結束時也會嘗試補查，兩次自動補查至少相隔 45 秒。查詢無需發送對話。成功時卡片會標示「Codex 官方 CLI 查詢」與查詢時間。如果查詢失敗，卡片保留最後的額度與時間。[OpenAI 官方介面說明](https://developers.openai.com/codex/app-server/#rate-limits-chatgpt)

帳戶查詢可單獨使用。先在 Windows 的官方 Codex CLI 以 ChatGPT 帳戶登入。如果程式找不到 CLI，請在選檔視窗指定官方的 `codex.exe`。已啟用本機同步時，CLI 使用所選 `sessions` 的上一層作為設定檔位置，否則使用預設 Codex 設定檔。多帳戶請為各帳戶選擇專用的 sessions 資料夾。也可以在卡片的「右鍵選單」開啟官方用量頁，或把 CLI `/status` 顯示的數字填入「記錄額度」。

同步與手動記錄並存時，卡片顯示時間較新的一筆，並標示來源。「同步設定 → 停用同步」會清除同步來源與快取，先前的手動記錄仍可查看。

## 閱讀圓環

總覽會依視窗可用空間、顯示縮放和時段數量排列所有圓環，同一畫面即可看到各項數值與時間。拖曳視窗邊緣或最大化時，卡片和文字會一起調整。

品牌圖示顯示在圓環中央，剩餘數值顯示在下方。彩色圓弧的長度代表剩餘百分比。「—」代表還沒有數值。若只知道剩餘次數、點數或 tokens，卡片直接顯示數量。經過所記錄的重設時間後，面板會等候下一筆額度資料。

| 服務 | 來源與操作 |
|---|---|
| Codex | 可從本機額度回報自動更新，或按「右鍵選單 → 立即查詢帳戶額度」。也可手動記錄官方用量頁或 `/status` 的數值。 |
| Kimi 開放平台 | 按「連接金鑰」，選擇金鑰所屬地區。可在面板查看可用餘額、現金與代金券。 |
| Gemini 聊天版 | 在 Gemini 網頁的「設定 → 用量限制」查看當前時段和用量，再回到面板按「記錄額度」。 |
| Antigravity 的 Gemini | 按「CLI 同步」接收官方 Antigravity CLI 的額度。也可以按「記錄額度」，將該列的「模型系列」選為 Gemini。 |
| DeepSeek API | 在卡片按「連接金鑰」，輸入自己的 API 金鑰並按「驗證並連接」。程式會在連接時、啟動時及每 5 分鐘向官方查詢。也可隨時按「重新整理」。每個已選擇顯示的幣別各有一個圓環。 |

在 DeepSeek 卡片，圓環下方是該幣別的可用餘額。正餘額有完整明細時，深藍表示儲值所占比例，淺藍表示贈送所占比例，兩筆金額列在下方。查詢失敗時會顯示原因，並保留最近一次成功取得的金額及查詢時間。

按「記錄額度」可以逐列填寫官方實際顯示的時段或模型。百分比請填剩餘比例，例如已用 30% 時填 70。可只填額度或重設時間，時間採本機時區。Antigravity 的其他模型會顯示在獨立的「其他模型」卡片。升級時，舊記錄中名稱含 Gemini 的列會歸入「Antigravity · Gemini」卡片，其他舊列可在「編輯記錄」中指定系列。

## 資料與連線

每個工作將任務卡和記憶一起寫入 Windows 內建 SQLite。內容使用目前 Windows 帳戶的 DPAPI 加密。個人偏好、模板和新工作預設值使用獨立的加密檔案。舊任務卡及完整的舊長回覆會在儲存時轉換。請使用原 Windows 使用者帳戶，複製資料夾到其他帳戶或電腦可能無法解密。工作文件、版本、帳目、流程封包、匯出資料與第三方 CLI 紀錄另行保留，不在此加密範圍內。

每個專案保留最多 600 條記憶，正文及整理依據合計最多 24 萬字元，可固定最多 120 條。另有最多 120 則簡短紀要及 400 筆表現樣本。個人偏好與模板最多各 150 條、40 組。清除單個專案會保留個人偏好及模板，清除全部程式資料則包含這兩項。

顯示設定、手動記錄、Codex、DeepSeek 與 Kimi 的數值存於 `%LOCALAPPDATA%\QuotaDesk\records.json`。啟用 Codex 同步後，面板只在選擇的工作階段資料夾讀取 `rollout-*.jsonl`，在本機檔案中保存來源路徑、時段、剩餘百分比及時間。帳戶查詢成功後會記住官方 CLI 路徑。Codex 登入及向服務取得額度均由官方 CLI 處理。

Antigravity 的接收程式、原狀態列設定備份及最近一次同步的 Gemini 額度存於 `%LOCALAPPDATA%\QuotaDesk\Antigravity`。接收程式從 CLI 的標準輸入取得狀態，將 Gemini 額度與時間寫入額度檔。若資料無法辨識，診斷檔僅保存原因代碼和接收時間。Google 登入由官方 CLI 處理，面板無須 Google API 金鑰。

額度回放的最近七天資料保存在同一個 QuotaDesk 資料夾下的 `records.history`。開工模式的進度、已提醒的門檻及近 30 天的工作用量記錄保存在 `records.work.json`。兩項功能各自使用本機收到的額度回報。

DeepSeek 查詢使用官方 `GET https://api.deepseek.com/user/balance`。金鑰儲存在目前使用者的 Windows 認證管理員中，項目名稱是 `QuotaDesk/DeepSeek`。可透過「管理連線」更換或移除金鑰。解除連線會一併清除本機保存的 DeepSeek 餘額。

## 編譯與測試

請下載 Source ZIP 並解壓縮，在 QuotaDesk 資料夾按[編譯說明](glass/README.md)執行 `glass\build.ps1` 產生玻璃介面版。若要單獨編譯經典介面，執行 `build.cmd` 即可產生 `bin\QuotaDesk.exe`。接收程式內嵌在主程式中。`build.cmd test` 會在暫存資料夾內啟動接收程式，並使用官方格式的範例資料、合成的工作階段記錄、模擬 API 和記憶體憑證庫測試介面與同步流程。

建立測試程式後，可用 `bin\QuotaDesk.Tests.exe --automation` 測試分工、預覽、交付驗核、存檔衝突、版本及付費續寫。使用 `--crew`、`--workbench` 及 `--recovery` 可單獨驗證協作、工作台與復原介面。另可用 `bin\QuotaDesk.Tests.exe --workbench-perf` 測量含 75 輪對話的工作台與六個模型席位的 3D 場景。執行 `bin\QuotaDesk.Tests.exe --alpine preview` 會將會議室示範圖輸出至 preview 資料夾。這兩項測試使用本機範例資料。

執行 `bin\QuotaDesk.Tests.exe --memory-recovery` 或 `bin\QuotaDesk.Tests.exe --memory-recovery --english` 可測試交易中斷後的還原、檔案鎖定、解密失敗、缺失紀錄、保留原檔，以及重試和切換專案。測試使用暫存資料夾的合成資料。

執行 `bin\QuotaDesk.Tests.exe --english` 可檢查英文介面。執行 `bin\QuotaDesk.Tests.exe --resize --english` 會在六席會議室反覆切換 40 次視窗大小，記錄首張符合新尺寸的畫面與完成所選畫質的時間，再測試 5 次快速還原、20 次連續調整大小及全螢幕切換。Windows 上會切換最大化與還原，其他測試環境使用固定的兩種視窗尺寸。測量範圍到程式交出畫面為止，不包含桌面合成及螢幕顯示時間。

## 官方參考資料

- [Codex 官方用量頁](https://chatgpt.com/codex/settings/usage) · [官方工作階段記錄實作](https://github.com/openai/codex/blob/main/codex-rs/rollout/src/recorder.rs) · [額度事件格式](https://github.com/openai/codex/blob/main/codex-rs/protocol/src/protocol.rs)
- [Gemini 聊天版用量限制](https://support.google.com/gemini/answer/16275805?hl=zh-Hant)
- [Antigravity 官方 CLI 狀態列](https://antigravity.google/docs/cli/statusline) · [Antigravity 的 /usage 指令](https://antigravity.google/docs/cli/commands/usage)
- [DeepSeek 查詢餘額 API](https://api-docs.deepseek.com/zh-cn/api/get-user-balance/)

## 官方介面與使用條件

以下按 2026 年 12 月 3 日公開文件核對。QuotaDesk 是供本人在 Windows 上執行的開源工具。參與者可看到實際交給它的資料。請依自己的帳戶方案、組織規定及所在地的資料處理要求選擇接收平台。

| 服務 | QuotaDesk 的使用方式與範圍 |
| --- | --- |
| Codex | 使用本機官方 App Server。帳戶驗證由 CLI 處理。OpenAI 允許既有本機或開源應用繼續使用這種驗證方式，商業或託管服務須使用適用的授權途徑。平台條款限制批量擷取、規避限額及以輸出開發競爭模型。[App Server 驗證](https://developers.openai.com/codex/app-server/#authentication) · [使用條款](https://openai.com/policies/terms-of-use/) |
| Antigravity | 使用原版 CLI 及公開的狀態列、模型清單和 headless 介面。討論時委派具體的審閱或總結工作。帳戶憑證留在官方執行環境。第 6 條允許透過支援介面呼叫原版 CLI 或子代理，並禁止帳戶共用及把它改作外部的原始模型代理。本機腳本入口僅接受 API 平台。[服務條款](https://antigravity.google/terms) · [官方 FAQ](https://antigravity.google/docs/faq/) · [Headless 模式](https://antigravity.google/docs/cli/headless/) |
| DeepSeek | 以使用者自己的 API 金鑰查餘額和傳送確認的文字。金鑰儲存在 Windows 認證管理員。討論中的登入失敗、拒絕、限流及額度錯誤會停止後續呼叫。[開放平台條款](https://cdn.deepseek.com/policies/en-US/deepseek-open-platform-terms-of-service.html) · [官方 API](https://api-docs.deepseek.com/) |
| Kimi | 所選地區的 Moonshot API 金鑰只送往對應官方端點，內建工作流程依專案預算提醒。聊天訂閱和開放平台餘額分開處理。[中國站餘額 API](https://platform.kimi.com/docs/api/balance) · [國際站餘額 API](https://platform.kimi.ai/docs/api/balance) |

工作內容及討論紀錄可在 **清理程式檔案** 查看及清除。刪除本機檔案只影響這台電腦；各平台自行管理已收到的資料。MIT 涵蓋的範圍見下節。

## 授權

© 2026 CHEN Qianjin。QuotaDesk 的程式碼與原創素材採用 [MIT License](LICENSE)。第三方角色、名稱、商標與品牌圖示的相關權利屬於各自的權利人。[品牌圖示來源](assets/brands/SOURCES.md)
