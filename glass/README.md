# QuotaDesk 4.5.0

The Windows x64 application hosts a local React interface in Microsoft Edge WebView2.
The host and the classic interface share one dashboard, one workspace controller
and the existing project store. See [Quick start](Quick-start.txt) for setup, data
locations, accessibility controls and rollback.

## Model Monitor

[Monitor](Model-Inspector.md) is a top-level Glass page. It shares a native
reader and notification queue with the dedicated window. Only the monitor
page and its separate window receive history. The widget gets a small
summary. Model requests and workspace snapshots receive no monitor history.

The Start menu opens QuotaDesk. Use `QuotaDesk.exe --monitor` for the combined
window or `QuotaDesk.exe --monitor-codex` for Codex. In **Settings → App & updates**,
open Antigravity diagnostics for an offline compatibility check. Source access and hook
installation require separate decisions. Existing custom configurations
are preserved. Exiting the app does not uninstall external hooks.

Codex uses approved PreModelRequest and PostModelRequest metadata and local
sessions. The reader groups by conversation and turn, then links requests by
response ID. A unique compatible pair with missing IDs stays provisional.
Optional Codex summaries use the local session index and a read-only state
database. Only the selected monitoring view and an explicitly enabled widget
can display titles. History groups Antigravity calls by conversation and
execution start, and DeepSeek API requests by project.

Antigravity supports optional PreInvocation and PostInvocation
hooks and an incremental transcript reader. For an open interval, the last
eligible step can be grouped provisionally and is rechecked on every pass. Step ranges and suffix-derived model tiers
are labeled separately from shared IDs and explicit settings. Local summaries
are opt-in. DeepSeek API keys can query balances and models independently
without changing the workspace credential.
DeepSeek measures existing RelayApi responses including SSE. Missing or
ambiguous API evidence cannot confirm a returned model. The widget can
separately compare both outgoing parameters with a complete user target. Start signals last at most five seconds.

After building, use `CENTER_ONLY=1 node checks.mjs` for top-level navigation,
provider details, responsive layouts and the compact window. Use
`INSPECTOR_ONLY=1 node checks.mjs` for Codex-specific checks. Add `RENDER=1`
for WebGL. The native `--glass` suite covers provider fixtures, opt-in,
partial records, alert timing and file preservation.

## Workspace and quota controls

The workspace routes WorkImport, WorkBudget and WorkLedger each have a dedicated
dialog projection. The only data a budget save can change is the current job's
reminder amount and output limit. The currency stays fixed. Review usage uses
the same receipt validation as the project removal flow. The native loading
panel waits for a rendered frame and offers recovery after five seconds.

A monetary balance has a neutral outline until the user specifies a display
reference for the currency in Alerts & tools. The reference is independent of
limits and alert thresholds. The quota cycle key is stored per service in
WebView2 local storage under the app profile. The main window suppresses idle
state serialization and tries to suspend a hidden view with no active edits
or model work. Lite still requires WebView2. Classic avoids starting it.

## Building

Use Windows with Node.js 24, Windows PowerShell and .NET Framework 4.7.2 or later.
Run `powershell -File glass\build.ps1 -Test` from the repository root. The script
checks the WebView2 SDK download against its pinned SHA-256, installs packages from
the lockfile, creates notices, embeds the local bundle and builds into
`bin\glass-x64`. Use the [packaging script](../installer/README.md) to stage
only the runtime, tools and notices. Development launchers and tests stay out of the installer. Running the root `build.cmd` still builds
the classic interface with the same product version.

Use the version in `glass/package.json`. After changing it with npm version, run
`node glass/version.mjs --write` from the repository root. The build checks
the lockfile, both application manifests, assembly versions and quick-start heading.
For a stable release the product and interface use the three-part package
version. Windows assembly and file versions add a fourth component of zero.

The new C# code is compiled under `LIQUID`. GlassBrowser serves a fixed allowlist
of embedded resources under an isolated origin, blocks external navigation and
downloads, and accepts only messages from the loaded page. The floating view has a
separate command handler. It receives visible readings and display preferences
without the workspace, file paths, or provider credentials. The original native
confirmation step still gates transfers. Document operations check membership in
the current project's exports before calling WorkspaceDocuments. A deletion still
requires Windows confirmation and a digest check.

## UI verification

In this folder, run `npm ci --ignore-scripts`, `npm run build` and `npm run check`.
Set `CHROMIUM` to the browser executable. Setting `RENDER=1` also checks the upstream
WebGL renderer on both the dashboard and the floating widget. The checks use
isolated local fixtures. Their contents are excluded from the desktop bundle.
Set `REGRESSION_ONLY=1` to run the 200% fixture suite, including 3–6 cards,
English and Traditional Chinese, compact windows, keyboard and work commands.
Use `RENDER=1` with it for the complete glass material. See
[Windows verification](Windows-verification.md) before distribution.
The desktop test switch `--glass` checks the native state projection, boundaries,
settings, workspace and scene attachment. On Windows it also loads the packaged
dashboard and widget in the installed runtime.

## Design and licensing

The upstream [Liquid Glass](https://github.com/bilalgursen/liquid-glass/tree/eb79ea775ff7f099145a2731c4468dc756337fbf)
components are vendored unchanged in `src/vendor/liquid-glass` with their MIT license.
The original engine draws the surfaces, buttons, segmented lens and switches.
A static path is available for reduced motion, Lite and devices without hardware
acceleration.

## Floating widget and secondary windows

A windowless WebView2 composition controller presents a transparent lens on
a DirectComposition visual. The normal path uses a no-redirection window and
no opaque DWM backdrop. The widget never reads or captures the desktop. Windows
composites the real windows and wallpaper underneath. Lens optics apply to
the widget's own highlights, not the pixels of other applications. **Frosted
glass** raises the lens tint. Turn it off for a clearer appearance. Click-through
and devices where transparent composition fails use a regular window with
adjustable opacity. High contrast can override transparency.

The S, M, L and XL short sides measure 32, 40, 46 and 54 logical pixels.
M is the default. With three services and a character, L measures 190 × 46
logical pixels or 380 × 92 physical pixels at 200% scale. Hover mode uses
46 logical pixels per row and pages the readings when the screen is too short.

Team setup, model selection and character selection share the same renderer
when opened from Studio or Workspace. Team setup separates member permissions,
workflow and templates. The workspace command picker and secondary action
menus reuse the original enabled actions. The handoff and versions views
keep the running project selected. Existing forms supply the data for the
other dialogs. Each dialog issues temporary control IDs for its own actions.
The app hides the widget during dialogs and restores it after the last one closes.

Windows file pickers, confirmation prompts, tray icons, the 3D renderer and
specialized controls such as grids and password inputs remain native. Password
values are never included in the dialog state. If WebView2 startup fails the
native interface remains available. The packaging script includes third-party
notices for the SDK and production dependencies. No npm, Node.js or development
server is needed at runtime.
