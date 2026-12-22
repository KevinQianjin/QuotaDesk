# QuotaDesk 4.4.0

**English** · [繁體中文](README.zh-TW.md)

Track AI quotas, give models different roles on one project, and follow each request from your Windows desktop.

**[Download for Windows x64 ↗](https://github.com/KevinQianjin/QuotaDesk/releases/download/v4.4.0/QuotaDesk-4.4.0-Windows-x64.zip)** · [Release notes & checksums](https://github.com/KevinQianjin/QuotaDesk/releases/tag/v4.4.0) · [Get started](#get-started) · [Model Monitor](#model-monitor)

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

**QuotaDesk in 60 seconds** · Original 3.0 film · [1080p with sound](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.mp4) · [720p](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en-720p.mp4) · [English subtitles](https://github.com/KevinQianjin/QuotaDesk/releases/download/v3.0.0/QuotaDesk-3.0.0-promo-en.srt)

## Get started

1. **Upgrading?** Save your work, quit QuotaDesk from the system tray and back up `%LOCALAPPDATA%\QuotaDesk` plus any project folders stored elsewhere.
2. Extract the **entire ZIP** to a new folder and open **QuotaDesk.exe**. This unsigned build needs Windows 10 or 11 x64, .NET Framework 4.7.2+ and [Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) for the glass interface.
3. In **Overview**, open **…** on a card to connect a provider. Click a ring for details or enable **Settings → Floating widget** to keep balances in view.

[![QuotaDesk 4.4.0 overview with sample quotas for Codex and Antigravity and balances for DeepSeek and Kimi](docs/media/readme/overview-en.png)](docs/media/readme/overview-en.png)

*Screenshots show the current interface with sample data.*

## One project, three roles

Open **Workspace** and choose a project. Start with one model or open **Team** to assign roles. For a launch brief, ask DeepSeek to propose angles, Codex to draft the brief and Antigravity to review the claims. Follow the discussion in **Studio** and open the finished document in **Files**.

Review the context before handing work to another provider. Sending a task shares selected content with that provider and may incur charges.

## Model Monitor

[![Model Monitor showing model names, effort settings and recent activity across three providers](docs/media/readme/monitor-en.png)](docs/media/readme/monitor-en.png)

- **Codex** · Open **History → Conversations** to see each turn, its requests and changes in reasoning effort.
- **Antigravity** · See which local steps match a hook, why a link is provisional and what remains unlinked.
- **DeepSeek** · Check balances and available models per API key. Enable monitoring to compare requested and returned model labels for new calls through QuotaDesk.

<details>
<summary>Follow a Codex conversation across two turns</summary>

[![The first turn contains two requests. The recorded effort changes from Low to Medium.](docs/media/readme/history-en.png)](docs/media/readme/history-en.png)

Open a request to inspect the identifiers behind its link. A provisional link can change as new records arrive. Local conversation summaries and titles on the widget are separate options, both off by default.

</details>

The widget check means the model and effort settings match. Local Codex and Antigravity records cannot verify the model that ran on the server. Open **ModelMonitor.exe** to keep Monitor in a separate window.

[User guide](docs/guide.md) · [Monitoring & privacy](glass/Model-Inspector.md) · [Build from source](glass/README.md#building) · [Credits](assets/studio/CREDITS.md) · [MIT license](LICENSE)
