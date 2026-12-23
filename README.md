# QuotaDesk 4.5.0

**English** · [繁體中文](README.zh-TW.md)

Check your remaining AI quota, give each model a job and save the finished work on your Windows PC.

**[Download Windows Setup · x64](https://github.com/KevinQianjin/QuotaDesk/releases/download/v4.5.0/QuotaDesk-4.5.0-Setup.exe)** · [Release notes](https://github.com/KevinQianjin/QuotaDesk/releases/tag/v4.5.0) · [Quick start](#get-started) · [Features](#contents) · [60s film](#film)

<picture>
  <source media="(max-width: 600px)" srcset="docs/media/readme/mobile-en.png">
  <img src="docs/media/readme/hero-en.png" width="100%" alt="QuotaDesk’s 3D team reviewing a launch brief, with quota cards and a compact desktop widget">
</picture>

**One project, three views.** Draft a launch brief in [Workspace](#workspace), watch the review in [Studio](#studio) and open the Word document in [Files](#files). [Monitor](#monitor) lets you inspect individual requests along the way.

<a name="film"></a>

**QuotaDesk in 60 seconds** · Original 3.0 film · [1080p with sound](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.mp4) · [720p](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en-720p.mp4) · [English subtitles](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.srt)

<details>
<summary>Watch the silent preview here</summary>

<p>
<a href="https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en-720p.mp4">
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/film.jpg">
    <source media="(max-width: 600px)" type="image/webp" srcset="docs/media/readme/film-mobile.webp">
    <source type="image/webp" srcset="docs/media/readme/film.webp">
    <img src="docs/media/readme/film.jpg" width="100%" alt="QuotaDesk in 60 seconds. Download the original English film with sound at 720p.">
  </picture>
</a>
</p>

</details>

<a name="contents"></a>

## Explore QuotaDesk

| I want to… | Jump to |
| --- | --- |
| Plan a session | [01 Quota overview](#quota) · [02 Floating widget](#widget) |
| Work with AI | [03 Workspace](#workspace) · [04 Discussion & teams](#team) · [05 3D Studio](#studio) |
| Keep progress | [06 Work handoff](#handoff) · [07 Local files](#files) · [08 Memory](#memory) |
| Check a run | [09 Model Monitor](#monitor) · [10 Automation & costs](#automation) |
| Adjust settings | [11 Appearance](#appearance) · [12 Privacy & storage](#privacy) |

[Install](#get-started) · [Providers](#providers) · [Examples](#examples) · [Shortcuts](#shortcuts) · [Troubleshooting](#faq) · [Build](#build) · [Releases](#releases)

<a name="get-started"></a>

## Get started

**Windows 10 or 11 x64** · .NET Framework 4.7.2 or later · [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) for the glass interface.

1. **Upgrading?** Save your work, quit the old copy from the system tray and [back up your data](#privacy). This build is unsigned. Compare the installer’s SHA-256 with the supplied checksum.
2. **Run Setup**. Keep the default, enter a path such as `D:\Apps\QuotaDesk` or click **Browse**. Select **Next**, confirm the folder and choose **Install**. Desktop and sign-in shortcuts are optional. Open **QuotaDesk** from Start. On first launch, choose your language, theme, services and widget, or skip the guide. Existing profiles keep their settings.
3. In **Overview**, open **…** on a provider card to connect it. To try it offline, create a project in **Workspace**, then choose **Files → New document** and create a blank Word file.

In **Settings → App & updates**, reopen the guide, see where files live, run diagnostics or check for updates. Manual checks use the stable channel by default. Startup checks and beta versions are separate opt-ins. You decide when to download and install.

<details>
<summary>Preview setup, find local files or use the portable edition</summary>

<img src="docs/media/readme/setup-en.png" width="100%" alt="First launch with a choice of language, light, dark or system theme, and an option to skip setup">

- The default program folder is `%LOCALAPPDATA%\Programs\QuotaDesk`. Your existing profile stays in `%LOCALAPPDATA%\QuotaDesk`. Check your projects before tidying up any older extracted copies.
- Repairs and updates use your chosen folder. To move the app, uninstall it, keep your data and run Setup again. Remove QuotaDesk in **Windows Settings → Apps**. By default your data stays on the PC. QuotaDesk pauses receivers and detaches integrations it can safely identify. Review customized hooks separately.
- To erase data, select categories, review the file list and confirm. Working documents and exported files stay in place. If you remove the project index, use File Explorer to open those documents.
- For the [portable ZIP](https://github.com/KevinQianjin/QuotaDesk/releases/download/v4.5.0/QuotaDesk-4.5.0-Windows-x64.zip), extract the entire folder and open `QuotaDesk.exe`. Installed and portable copies share one profile per Windows account. Run one at a time.

</details>

*The tour uses the current interface with sample projects, quotas and model names. Available models and limits depend on your account. Select a screenshot to enlarge it or a demo to play it again.*

<a name="providers"></a>

## Which services can I use?

**Codex, Antigravity and DeepSeek** support solo work, teams, two-way handoffs and request monitoring. **Kimi** supports balance checks and paid API handoffs.

| Provider | Connection and coverage |
| --- | --- |
| **Codex** | Sign in to the official CLI for work. Read local quotas or query the account. Inspect local request labels and turn settings. |
| **Antigravity** | The official CLI Status Line reports Gemini quota. Hooks and local steps provide model and tier information. |
| **DeepSeek** | Use an API key for work and balance checks. Monitor new calls through QuotaDesk after opt-in. You can check other keys separately. |
| **Kimi** | Choose the Moonshot API region where you created the key. China reports CNY and global reports USD. No request monitoring. |

You can also log Gemini chat and other Antigravity model quotas manually. Chat subscriptions and API funds have separate balances.

<a name="quota"></a>

## 01 · Quota overview

**Can I finish a review before my quota resets?** Click a ring to check the remaining amount, reporting period, reset time and data source. Use the arrows to switch periods, including Codex’s five-hour and weekly windows when available.

<p align="center">
  <a href="docs/media/readme/overview-en.png"><img src="docs/media/readme/overview-en.png" width="100%" alt="Four quota cards with two percentage rings and two API balances"></a>
</p>

Use **Manage cards** to show, hide and reorder providers. Check paid and bonus balances where available. Set warning levels independently of the amount used to scale a money ring. A reference of zero gives the ring a neutral outline.

<details>
<summary>Refresh timing, history and work sessions</summary>

- **Check freshness.** Sync diagnostics separates the last check from the last report. Codex watches local records with a ten-second fallback. Antigravity checks for new Status Line reports every three seconds. Connected balance APIs refresh at startup, on demand and roughly every five minutes, subject to provider limits.
- **Replay usage.** Enable replay and scrub through 24 hours or seven days of locally observed reports. Ask a character about recent changes or the next reset.
- **Plan a work session.** Select the quotas to watch for 15–240 minutes, save the setup as a template and compare consumption across similar sessions. Each tracked quota warns once when it crosses its session threshold. Set up several warning levels for everyday use, such as 30%, 15% and 5%.

</details>

<a name="widget"></a>

## 02 · Floating widget

Turn on **Settings → Floating widget → Show widget**. Hover to expand the rings. Hover over a model line for context or click it to open that platform in Monitor.

<p align="center">
  <a href="docs/media/readme/widget-en.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/widget-en.png">
      <source type="image/webp" srcset="docs/media/readme/widget-en.webp">
      <img src="docs/media/readme/widget-en.png" width="88%" alt="Compact rings expand to show balances, Codex context and a provisional Antigravity link">
    </picture>
  </a>
</p>

**Read the marks.** A green check means the model and recorded effort match the comparison settings. It can appear with missing usage or a provisional link. Blue marks a recent start, red flags a parameter problem and gray means there is too little information. [How Monitor checks requests](#monitor).

<details>
<summary>Size, position and transparency</summary>

Choose S, M, L or XL and a horizontal or vertical layout. Drag the dots in Free mode or position the widget near the taskbar or tray. Adjust opacity, frost, fading, character and click-through. The transparent surface shows windows underneath without capturing your desktop. To disable click-through, use the main Settings window.

</details>

<a name="workspace"></a>

## 03 · Workspace

Create **Friday launch** from the Projects sidebar. Select Codex, attach the pilot results and ask for a one-page brief with an owner and due date for each next step. Press **Ctrl + Enter** to send. Choose **Read & save** for the full answer. Copy a passage for a follow-up or save the reply as a file.

<p align="center">
  <a href="docs/media/readme/workspace-en.png"><img src="docs/media/readme/workspace-en.png" width="100%" alt="Friday launch project with a one-page brief and a table of owners and dates"></a>
</p>

| What do you want to do next? | Choose |
| --- | --- |
| Refine a paragraph with the same model | Keep typing in this project |
| Get several opinions and a summary | [Model discussion](#team) |
| Assign research, writing and review | [Team → Roles](#team) |
| Let another provider pick up the work | [Review a handoff](#handoff) |

<details>
<summary>Choose a model, reasoning effort and work folder</summary>

Click the model setting beside the provider. Refresh the available models, keep the platform default or choose a specific ID and a supported reasoning level. Review the suggestion and its rationale before applying it. Local performance recommendations need at least three comparable records for the same model.

<p align="center">
  <a href="docs/media/readme/model-en.png"><img src="docs/media/readme/model-en.png" width="77%" alt="Codex model and reasoning selection with an optional recommendation"></a>
</p>

Find a project in the sidebar and open its **…** menu to rename or remove it. **Choose work folder** changes the area available to local tools. Check the folder and write permissions before sharing work. For a solo Codex task, typing can prepare the local CLI connection. The draft stays on your PC until you send it.

</details>

<a name="team"></a>

## 04 · Discussion and role-based teams

**For a decision**, open **Discussion** on a task card. Invite 2–3 participants to discuss a question for 1–3 rounds. They can use different models from the same provider. Pick a separate summarizer, even one outside the discussion. Preview the shared text and call count, then take the summary back to a single model. Discussion produces text only.

**For a deliverable**, select **Team → Roles** and assign 2–6 seats. For Friday’s launch, give DeepSeek the research, let Codex write the file and ask Antigravity to check every figure against the pilot report.

<p align="center">
  <a href="docs/media/readme/team-en.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/team-en.png">
      <source type="image/webp" srcset="docs/media/readme/team-en.webp">
      <img src="docs/media/readme/team-en.png" width="94%" alt="Switch between the researcher, writer and reviewer to see their tasks and permissions">
    </picture>
  </a>
</p>

Set a model, effort, character, task and permissions for each seat. Lock assignments to keep them when applying a template. While the team works, add guidance for the next step or pause after the current one.

<details>
<summary>Templates, parallel research and acceptance rules</summary>

- Start with writing, software, research, debate or autonomous work. Use local suggestions or explicitly request an AI plan. AI planning shares the selected material and may use quota. Save reusable assignments as a team template.
- Reorder the seats, let eligible read-only researchers work in parallel and choose fixed rounds or continuous work. You can intervene at any time. Provider errors, approvals and unresolved tasks can pause the run.
- To stop on acceptance, place a read-only reviewer last. Specify what counts as done. Review rejected passages and send them back to the writer. Automatic revision respects the retry limit. A summary alone cannot establish that a full document passed review.

</details>

<a name="studio"></a>

## 05 · 3D Studio

Open **Studio** on the same project. You are the supervisor at the front desk. Click the supervisor to give instructions, a teammate to inspect their assignment, a speech bubble to read the full reply or the wall display to check the agenda.

<p align="center">
  <a href="docs/media/readme/studio-en.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/day-en.jpg">
      <source type="image/webp" srcset="docs/media/readme/studio-en.webp">
      <img src="docs/media/readme/day-en.jpg" width="100%" alt="A supervisor guides the team as members speak, type, review and file their work">
    </picture>
  </a>
</p>

Members change posture as they think, type and review. After a successful save, the character brings the file to the cabinet. Click the **cabinet** to open the local files. Use the **bookshelf** or **M** to inspect memory.

<details>
<summary>Camera, characters and night lighting</summary>

**F6 → View → Follow speaker** moves the camera to the active seat. Choose among six characters, adjust motion and switch between daylight, dusk, night and Windows lighting. Automatic quality adapts to the window. Manual quality goes up to 3840 × 2160.

<p align="center">
  <a href="docs/media/readme/night-en.jpg"><img src="docs/media/readme/night-en.jpg" width="88%" alt="The same meeting room with night lighting"></a>
</p>

</details>

[Back to features](#contents)

<a name="handoff"></a>

## 06 · Work handoff

A handoff changes who works next. Keep the project and choose exactly what the recipient receives. Codex, Antigravity and DeepSeek can pass work in either direction when their connections are ready.

1. Switch providers in Workspace, or use **Import work** to select a local Codex conversation or an Antigravity folder. The full handoff controls also support Markdown import.
2. Review the goal, recent conversation, selected files, changes and verification results. Remove anything the next provider should not receive.
3. Confirm the recipient and send. To keep the handoff offline, export the Markdown package for free. A paid API handoff can also use a configured Kimi key.

<p align="center">
  <a href="docs/media/readme/handoff-en.png"><img src="docs/media/readme/handoff-en.png" width="86%" alt="Reviewing a Codex to Antigravity handoff with the brief and pilot results selected"></a>
</p>

<details>
<summary>Import existing work and check progress</summary>

<p align="center">
  <a href="docs/media/readme/import-en.png"><img src="docs/media/readme/import-en.png" width="76%" alt="Work handoff with options to choose a Codex conversation or open an Antigravity folder"></a>
</p>

Press **Ctrl + K** and find **Work handoff**. Follow preparation, the reply, proposed changes, local verification and the final result. Continue with a question or ask for a revised draft. Changing the recipients brings up the sharing preview again. A transfer gives the next model the selected context, without access to the original provider’s private session.

</details>

<a name="files"></a>

## 07 · Local files and versions

**Need an empty Word document?** Select **Files → New document**. QuotaDesk creates it locally without a model call. You can also save a reply as a Word, Markdown or plain text file.

<p align="center">
  <a href="docs/media/readme/files-en.png"><img src="docs/media/readme/files-en.png" width="100%" alt="Project files with full Windows paths and actions to open, locate, rename and recycle a file"></a>
</p>

Open a document, reveal it in Explorer, rename it or move it to the Recycle Bin. Each row shows the actual path. New files normally go to `%LOCALAPPDATA%\QuotaDesk\records.workspace\work-files\<job-id>\`. Changing folders leaves earlier files where they were.

<details>
<summary>Review edits and recover a saved version</summary>

Review a proposed change against the original before applying it. If another program edits the file, recheck the differences. Search saved work by project or file, compare versions and restore an earlier one as a new file. When a reply succeeds but saving fails, choose **Save again** to avoid a second request.

</details>

<a name="memory"></a>

## 08 · Project memory

Open **Workspace → Memory** to see what the project remembers. For Friday’s brief, pin the decision to start with a limited release. Give the reviewer a note to check every figure. Search by source, edit a note, mark it private or forget it.

<p align="center">
  <a href="docs/media/readme/roles-en.png"><img src="docs/media/readme/roles-en.png" width="82%" alt="The memory center showing project roles and their notes"></a>
</p>

| Mode | What a new request can use |
| --- | --- |
| **Isolated project** | The default. Organized notes and cross-project preferences stay out of requests. Recent chat has a separate switch. |
| **Smart memory** | With permission, include relevant non-private project and role notes. Confirm shared preferences separately. |
| **Private chat** | Ask a one-off question via a temporary Codex chat or the DeepSeek API without project files, memory or chat history. Required usage records remain. |

<details>
<summary>Decisions, lessons and retention</summary>

Inspect document versions, past review failures and model performance. Local rules can organize notes on your PC. AI summaries use the chosen service and require separate consent, including the optional ten-round schedule.

Rotate chat by size, clear completed chats after restarting or keep them for 7, 30, 90 or 365 days. This controls task-card chat. Memory, project progress, saved documents and provider records have separate lifetimes.

</details>

<a name="monitor"></a>

## 09 · Model Monitor

Open **Monitor** beside Files and choose **Open window** to keep a separate, pinnable window. Select a platform to connect its sources. The overview shows recent activity, the recorded model and effort. History explains how individual records were linked.

<p align="center">
  <a href="docs/media/readme/monitor-en.png"><img src="docs/media/readme/monitor-en.png" width="100%" alt="Combined monitoring view for Codex, Antigravity and DeepSeek"></a>
</p>

**What does a match prove?** QuotaDesk compares recorded parameters. Codex and Antigravity provide local evidence. DeepSeek may also return an API model label. None of these checks can establish which model weights ran or how much reasoning occurred on a server.

<details>
<summary>Codex · Trace a conversation to one request</summary>

Choose **Connect both sources** to compare local sessions with official Hooks. Review both commands in **Codex Settings → Hooks** before approving them. In **Settings → Data sources**, choose **Compare both**, **Official Hooks** or **Local records**. `QuotaDesk.exe --monitor-codex` opens this view directly.

Open **History → Conversations**, expand a turn and choose a request. An exact link needs the same conversation, turn and response IDs. A unique compatible pair with a missing response ID can be provisional. New data can split it. Reasoning effort comes from the matching local turn. Hooks alone cannot supply it.

<p align="center">
  <a href="docs/media/readme/trace-en.webp">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/media/readme/history-en.png">
      <source type="image/webp" srcset="docs/media/readme/trace-en.webp">
      <img src="docs/media/readme/history-en.png" width="77%" alt="Expand a Codex conversation, then a turn to inspect two requests and an effort change">
    </picture>
  </a>
</p>

**New request** clears within five seconds. **Idle** means there is no recent start signal. A long task may still be running. This reader has no access to Codex Cloud tasks.

</details>

<details>
<summary>Antigravity · Understand steps, runs and provisional links</summary>

Choose local records, approved Hooks or both. The reader follows complete lines in local `transcript.jsonl` files and, with both sources on, compares them with PreInvocation and PostInvocation events. It keeps the starting step when the invocation number resets. A repeated zero or a matching timestamp alone cannot link two records.

If a run starts at **219** and the only eligible reply appears at **220**, it can appear under **History → Provisional** until the next starting step clarifies the range. With both sources on, retained calls are checked again. See **Unlinked** for competing candidates or missing boundaries.

Explicit effort takes priority. Otherwise a recognized suffix such as `-medium` is labeled **model tier**. Enable behavior analysis for elapsed time, cache hits, thinking-field length and tool counts when available. `Tools\AntigravityCheck.exe` checks local compatibility without installing hooks.

</details>

<details>
<summary>DeepSeek · Check multiple keys and inspect API calls</summary>

**DeepSeek → API keys** supports up to 16 additional lookup keys. Name them, check one or all, then open a row for the balance, available models, time and connection errors. A partial result means one endpoint succeeded. Keys on the same account can share funds. Never add those balances together.

Lookup keys leave the workspace credential unchanged. Opt in separately to monitor new QuotaDesk API calls, including streams, authorized handoffs and local scripts. Group calls by project and compare requested and returned labels when available. Incomplete streams may lack a result. The website, phone app and other clients are outside this view.

</details>

<details>
<summary>Expected settings, anomalies and notifications</summary>

Set an expected model and effort per platform, project or conversation where supported. For a single source, set both expected values to enable a complete comparison. Choose alerts for changes, conflicts, lower effort and source interruptions. Optional behavior analysis reports unusual latency, cache use or context changes separately from model comparisons.

Select **Off**, **Gentle**, **Standard** or **Strong**. The levels progress from history only to in-app indicators, Windows notifications, then a widget pulse and optional sound. Adjust quiet hours, repeats and full-screen muting. Optional local summaries add conversation titles, projects and parent or subagent links for Codex and Antigravity. Titles remain in memory. Showing them on the widget requires a second opt-in.

</details>

[Back to features](#contents)

<a name="automation"></a>

## 10 · Automation and costs

Press **Ctrl + K** and choose **Budget & output limit** for the current project. The budget amount triggers a reminder. Work can continue beyond it and incur further charges. The per-request output limit and provider restrictions still apply.

<p align="center">
  <a href="docs/media/readme/budget-en.png"><img src="docs/media/readme/budget-en.png" width="74%" alt="Budget reminder in CNY and a separate token limit per request"></a>
</p>

**Review usage** shows each attempt, tokens, cached input and estimated costs. After a disconnection, check any reserved amount and the provider’s usage before trying again. Pause paid work for one project to prevent new paid calls. Requests already sent can still be billed.

<details>
<summary>Automatic handoff, verification and paid continuation</summary>

- **Automatic handoff** starts off. Authorize one next provider and a sharing scope. A clear exhaustion signal can trigger one transfer. For external work, Codex needs a recently finished turn and Antigravity needs confirmation that editing has stopped. A low quota warning or reset time alone sends nothing.
- **Automatic review** can apply eligible drafts that pass checks. Others wait for review. Only run trusted verification commands. They run locally under your Windows account, even when the project is a working copy.
- **DeepSeek continuation** is optional. A confirmed length cutoff with partial text can trigger up to two additional billed requests.

</details>

<details>
<summary>Connect your own local scripts</summary>

Open **Usage & scripts** in the advanced handoff controls. Enable the local endpoint, save and issue a script credential. Use the displayed base URL with `POST /v1/chat/completions` for text or streaming. Label steps with `X-QuotaDesk-Step`. Track usage by script, step and model, limit repeated failures and revoke individual credentials.

</details>

<a name="appearance"></a>

## 11 · Appearance and accessibility

In **Settings → Appearance**, choose English or Traditional Chinese, follow the system theme or select light or dark, change the interface font and adjust motion. The widget has its own theme and transparency settings.

<p align="center">
  <a href="docs/media/readme/appearance-en.png"><img src="docs/media/readme/appearance-en.png" width="87%" alt="Dark appearance settings for the glass effect, motion, language, font and quota characters"></a>
</p>

**Balanced** adapts to graphics support. **Lite** uses static surfaces and reduces motion. **Liquid Glass** requests the full effect. If resizing feels slow, try Lite and automatic Studio quality first.

<details>
<summary>Quota characters, reminders and the classic interface</summary>

Choose quota characters and interactions, pair two characters for the reset animation and adjust low-balance reminders under **Alerts & tools**. The two-character scene waits for a fresh report confirming a new cycle. You can turn animations off.

Choose **Settings → App & updates → Switch to classic view**. Use the tray menu to return to Glass. Both interfaces share your projects. Glass requires WebView2, including in Lite mode.

</details>

<a name="privacy"></a>

## 12 · Privacy and data on this PC

**Settings → Advanced → Local data → Show** opens `%LOCALAPPDATA%\QuotaDesk`. For a specific deliverable, use the full path in Files. Before sending, check the recipient and tool permissions. Only share material you are authorized to send under your organization’s rules and the provider’s terms. Model calls may incur charges.

<p align="center">
  <a href="docs/media/readme/privacy-en.png"><img src="docs/media/readme/privacy-en.png" width="95%" alt="Advanced settings with the local data folder and shortcuts to the full controls"></a>
</p>

| Data | Where it goes |
| --- | --- |
| Task cards and project memory | Local SQLite, encrypted with Windows DPAPI for the current user. Documents, versions, exports, handoff records and usage receipts are outside this protection. |
| DeepSeek and Kimi API keys | Windows Credential Manager. Codex and Antigravity use their own CLI sign-ins. |
| Monitor | The `Inspector` folder holds settings and limited metadata. Events exclude messages, reasoning text, keys and raw conversation IDs. Monitoring does not intercept traffic or contact private service ports. |

<details>
<summary>Official conversation history and temporary mode</summary>

Open **Memory → Chat & privacy**. The default prefers temporary conversations. **Strict temporary mode** requires a confirmed temporary Codex session and blocks Antigravity because its CLI may leave history. DeepSeek uses its API. You can choose to keep official conversations for supported resumptions.

<p align="center">
  <a href="docs/media/readme/policy-en.png"><img src="docs/media/readme/policy-en.png" width="73%" alt="Official history preferences, recent context and retention controls"></a>
</p>

These choices apply to new requests. Providers may retain usage or other records under their own policies. Temporary sessions may be impossible to resume after interruption.

</details>

<details>
<summary>Back up, clean up or turn off monitoring</summary>

- **Backup.** Exit from the tray. Copy the entire local data directory with any SQLite `-journal`, `-wal` and `-shm` files, plus external work folders. Keep the original Windows account for recovery.
- **Cleanup.** In **Clean up app files**, preview paths and sizes before removing temporary data, a project’s handoff data or performing a full reset. A reset can remove credentials and registered exports. Deleting local data leaves provider history intact.
- **Monitoring.** Closing the window leaves monitoring in the tray. Pausing, disconnecting a source, clearing its cache and uninstalling Hooks are separate actions. Approved hooks can still run after you quit. Follow the [removal instructions](glass/Model-Inspector.md#local-data-and-removal).

</details>

[Back to features](#contents)

<a name="examples"></a>

## Three ways to use QuotaDesk

### Prepare a launch brief

> Use the attached pilot results. Keep the brief to one page. Cite each figure and give every action an owner and date.

```mermaid
flowchart LR
  R["DeepSeek · Research"] --> W["Codex · Draft DOCX"] --> V{"Antigravity · Verify"}
  V -->|Revise| W
  V -->|Pass| F["Open in Files"]
```

Grant write access to the writer and leave the reviewer read-only. Check the saved path and the reviewer’s sources before sharing the brief.

### Investigate a software bug

> Compare two explanations for the import failure. Pick the smallest fix and name the regression test that would catch it.

```mermaid
flowchart LR
  A["Discuss causes"] --> B["Summarize"] --> C["One model drafts a fix"] --> D["Review diff and tests"]
```

Run the discussion with only the relevant files. Bring the summary back to one model, review the proposed edits and run a trusted test on the working copy.

### Continue when a quota runs out

> Continue from the last verified draft. Keep approved figures unchanged and list what still needs checking.

```mermaid
flowchart LR
  A["Check quota"] --> B{"Exhausted?"}
  B -->|No| C["Keep working"]
  B -->|Yes| D["Preview handoff"] --> E["Confirm next model"]
```

Check that edits have stopped. Remove unrelated files, verify the recipient and price, then send. If the request was interrupted, check usage before repeating it.

<a name="shortcuts"></a>

## Shortcuts and launchers

| Shortcut | Action |
| --- | --- |
| **Ctrl + K** | Find Work handoff, Review usage, Budget & output limit and other commands |
| **Ctrl + ,** | Open Settings |
| **Ctrl + Enter** | Submit a Workspace message |
| **F6** / **F11** / **M** | Show Studio controls, toggle full screen or open memory |
| **Esc** | Close a dialog, exit full screen or expand the compact monitor |

Use the single **QuotaDesk** shortcut in Start. Open a separate window from **Monitor**, or go to **Settings → App & updates** for Codex Monitor and Antigravity diagnostics. Find advanced tools in **Settings → Advanced → Full workspace controls**.

<a name="faq"></a>

## Troubleshooting

<details>
<summary>Why is a quota card waiting after refresh?</summary>

Refresh checks the connected source. For Codex, confirm the sessions folder or use the optional account query. For Antigravity, confirm that the CLI has emitted a Gemini Status Line report. For API balances, check the key and region. **Sync diagnostics** shows the last successful report.

</details>

<details>
<summary>Why did a team stop, or why can’t I remove a project?</summary>

Select **Resolve** beside the failed reply to see the affected seat and cause. Check the connection, requested model, permissions or rejected draft. For an unsettled charge, press **Ctrl + K → Review usage → Usage & reason**. Compare the provider record before choosing **Check charge**. Resolve outstanding drafts and receipts before project removal.

</details>

<details>
<summary>The model replied, but where is my file?</summary>

Check **Files** for a saved path. For a text reply, select **Read & save**. For team work, check that a writer has permission to write in the selected folder. If the file already exists elsewhere, open its listed location before generating another copy.

</details>

<details>
<summary>The page is slow or the memory store won’t open. How do I recover?</summary>

If the loading page offers **Retry** after five seconds, use it to reload the view without resending work. For a storage error, exit and back up the whole folder first. Reopen the project under the original Windows account. Keep the database and its sidecar files together. See [interrupted saves](docs/guide.md#reopen-a-project-after-an-interrupted-save).

</details>

<a name="build"></a>

## Build and test

On Windows, install Node.js 24, Windows PowerShell and .NET Framework 4.7.2 or later. Run these commands from the repository root.

```powershell
node glass/version.mjs
powershell -File glass\build.ps1 -Test
```

With Inno Setup 6.7 installed, `powershell -File installer\package.ps1 -Test` produces the installer, portable ZIP and SHA-256 checksums in `bin\distribution`. See the [packaging guide](installer/README.md). Run `build.cmd` for the classic interface.

[Quick start](glass/Quick-start.txt) · [User guide](docs/guide.md) · [Monitoring & privacy](glass/Model-Inspector.md) · [Build notes](glass/README.md#building) · [Windows verification](glass/Windows-verification.md)

<a name="releases"></a>

## Releases and credits

| Milestone | Highlights |
| --- | --- |
| **4.5.0** | Windows installer, first-run guide, update checks, repair and selective cleanup |
| **4.4.0** · Stable | Conversation and turn history, provisional links and clearer widget checks |
| **4.3.0** · Preview | One monitoring center for Codex, Antigravity and DeepSeek |
| **4.0.0** · Stable | Liquid Glass desktop interface |

[All releases](https://github.com/KevinQianjin/QuotaDesk/releases) · [Report an issue](https://github.com/KevinQianjin/QuotaDesk/issues) · [Back to features](#contents)

© 2026 CHEN Qianjin. QuotaDesk code and original assets use the [MIT license](LICENSE). [Liquid Glass](https://github.com/bilalgursen/liquid-glass), [Studio assets](assets/studio/CREDITS.md) and [provider marks](assets/brands/SOURCES.md) retain their respective licenses and rights.
