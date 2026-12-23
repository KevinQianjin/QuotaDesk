# Windows release checks

Use a clean test profile and isolated projects. Run the unpacked Windows build
as a standard user. Use test fixtures for balances and local CLI reports, keep
network calls disabled, and leave live credentials and projects untouched.

## Installer and upgrade

Use a disposable Windows profile. Try both installer languages at 100%, 150% and 200% scaling.
Test the default folder and a writable folder on another local drive. Use **Browse**,
go back, enter a different path with spaces and Chinese characters, then verify the
confirmation page, Start shortcut, optional desktop shortcut, sign-in entry and
**App & updates** all use the final path. Check that the data folder is rejected.
Skip first run and relaunch. Repair and update without giving a destination and
check that no copy appears in the default folder. A conflicting `/DIR` must fail.
After a keep-data uninstall, install to a new folder and check the profile again.
Reopen the guide in App & updates. Confirm that no provider was connected without consent.
Install over a 4.4.0 fixture and verify its existing projects, language and approved hooks.
Run repair after removing one staged DLL. Check that an active task blocks update installation.
Try the default uninstall and the selective cleanup in separate profiles. Check that documents
survive both. Modified hook configuration and files edited after preview must survive cleanup.

## Model Monitor

### Local conversation checks in 4.4.0

- Use the offline CodexConversationTests fixtures with matching, absent and
  different response IDs. Confirm that adding another candidate separates
  a provisional pair, while a shared response ID confirms it. Reopen the
  window. Compare the visible totals after filtering by project or thread.
- Enable local summaries with a test session index and state database.
  Check renamed titles, subagent navigation, project and thread expectations,
  a live committed WAL and a corrupt database. Check the source files are
  unchanged. No title should appear in the widget until separately enabled.
  Disable summaries and confirm that titles vanish from both displays.
- Use Chinese and English at 100%, 150% and 200% scaling. Hover a model in
  the expanded widget, then simulate a fresh start and a quiet period. Check
  that the new start never inherits the previous title. Under History, use
  Conversations for Codex and Antigravity and Projects for DeepSeek.

### Integration and upgrade

1. With fresh settings, check the top row contains Overview, Workspace, Studio,
   Files and Monitor. Verify that Monitor opens in place, keeps the title in
   sync and leaves the workspace draft intact. Repeat with Traditional Chinese
   and a separate compact window already open. Test narrow and high-DPI views.
2. Open `QuotaDesk.exe --monitor`, then `QuotaDesk.exe --monitor-codex`. Confirm a single standalone
   window changes view and neither launch changes the inline page. Reorder and
   hide platforms, test opacity, pin, Esc and an alert click while compact.
3. Use an isolated Windows test profile. Start `Tools\AntigravityCheck.exe` with
   synthetic app, CLI and IDE transcripts. Check partial writes, missing model,
   subagents and repeated invocation numbers. Only shared IDs qualify for
   exact matches. Check bounded step links, unique first-step links, explicit
   effort versus suffix tiers, ambiguous rows and read-only summary access. Confirm custom hooks are preserved on install and
   removal, and that pause, clear and disconnect leave transcripts untouched.
   Replay the 13 synthetic calls with three resets in AntigravityRecoveryTests.
   Verify the three links survive restart. Add a second start at an unresolved
   step and check History > Unlinked. Append a large tool output, a partial
   UTF-8 line and the newline. Check one step per completed record, cache
   privacy, bounded elapsed time and a zero-byte idle pass.
   Replay AntigravityOpenTests with start 219 and planner reply 220. Check
   that History shows one provisional row with 239,689 input and 75 output
   tokens and 10.04 seconds. Restart, then add a second reply without a
   boundary and confirm the projection is removed. A new start at 221 should
   restore 220 only. Confirm the widget check still requires model and
   effort, independent of a missing token count or a pending link.
4. Use the mock DeepSeek transport in the Glass tests. Check JSON, SSE,
   mismatched and absent labels, mixed response IDs, incomplete responses
   and a non-DeepSeek call. Ensure no additional requests or message text
   appear in monitor data. Test the per-provider widget and alerts separately.
   From API keys, verify a separate lookup key, partial replies, rate limiting
   and removal. Check the Overview key stays unchanged.

## Codex Monitor

1. Launch `QuotaDesk.exe --monitor-codex` first. Check for one monitor in the taskbar and no
   visible dashboard or balance requests. Launch it again while minimized.
   Check that the same window is restored. Toggle compact mode with an alert
   visible. Close, reopen and check that the layout persists. Press Esc to
   expand. Launch QuotaDesk.exe and verify it shows the dashboard. Open the
   monitor from the Codex waveform and the tray. Confirm that it is a
   single independent window, keeps its bounds and pin state, and restores to
   the visible screen after removing a monitor. Close it with a workspace draft
   open. The draft and main window must be unchanged.
2. Check consent cancellation, an existing 4.1.1 profile, a fresh profile,
   a managed or modified hooks file and all three source modes. Use an isolated
   CODEX_HOME. Inspect the displayed commands. Leave trust approval to Codex.
3. In the test profile, use synthetic local metadata and feed synthetic hook
   events directly to the bundled receiver. Confirm a match requires identical
   IDs, one missing side remains visible and a context-only record cannot
   assert a request match. No response model or diagnostics should appear.
   Send a PreModelRequest without a PostModelRequest. At nine seconds check
   for Idle, the previous stable model and effort, and no extra history row,
   widget pulse or change alert. Repeat with a duplicate, a retry, a late
   start after a turn end, cancellation, pause and resume, minimizing the
   window, and a restart while an unmatched start is less than five seconds old.
4. Change the request model and effort. Check delay, cooldown, notification
   routing, test sound, quiet hours, full-screen mute and disabled alerts.
   Check status while the monitor is closed and QuotaDesk is in the tray.
   Hover over the widget. The quota and request lines must open different views.
5. Pause, disconnect and clear the cache. Confirm no new events are cached
   while disconnected. Original sessions and custom hooks must be unchanged.

## Work commands

1. Run the Windows build with `-Test` to check the actual WebView2 renderer.
   Open a test project with a draft. In the workspace, use Ctrl+K.
   Verify at least five complete commands at 200% on a 1920 × 1080 screen.
   Use both arrow keys, Enter and Escape. Verify IME composition does not
   trigger a command. Search for 交接, 接手, 移交, handoff, budget and usage.
2. Open Work handoff from the sidebar and command picker. Select a local
   conversation or Antigravity folder. Cancel in the preview. Verify the draft
   survives and no request is sent. Repeat with no project selected.
3. In Review usage, test empty history, pending, in-flight and failed fixtures.
   Verify the correct project, model, cost, reserved amount, reason and history.
   Cancel the charge prompt and check the original receipt is unchanged.
4. In Budget & output limit, save the two values, reopen and verify them.
   Check invalid amounts and limits, stale jobs and active work. Confirm
   model, script and payment permissions did not change.
5. Delay the first render beyond five seconds. Test retry, close, Escape and
   Classic view independently. Verify retry never repeats a model request.
   Also test the recommendation, project manager, model performance, CLI sync
   and API key dialogs with dummy data.

## Display and accessibility

- Exercise 100%, 125%, 150%, 175%, 200%, and mixed-DPI monitor moves while
  restoring and resizing. Compare the client rectangle with WebView2 bounds.
  Inspect dark and light caption, edges, window title and click targets.
- Test English and Traditional Chinese. At 800 × 550 and 788 × 510 logical
  pixels verify three through six cards, long labels, footer and widget button.
  Test smaller windows for pagination. Check currency references, real zero,
  unknown and failed balances. Change the quota cycle and restart.
- While reading an older message during streaming, select the last line and
  check the jump control in the composer. Test long code, tables and IME input.
- With mouse, keyboard and Narrator independently, open Settings → Quota cards,
  reorder and toggle, then return with Escape. Check the active gear and focus.
  Inspect the UI Automation tree for covered controls. Ensure native passwords,
  data grids and the 3D surface remain available when needed.
- Check light and dark widget edges on a desktop and on other windows. Test
  opacity, hover, drag, click-through and restoration, tray menu, restore, quit,
  and absence of remaining processes. Repeat with WebView2 unavailable.

## Performance

Compare against the previous release on the same hardware, OS, WebView2 runtime, profile
and DPI. Run each mode three times, cold and warm. Measure time to first
usable controls, private working set across the process tree, CPU and GPU.
Record after 60 seconds idle, five minutes in tray and 20 repeated dialog
open/close cycles. Repeat the last cycle to check retained resources.
Report medians separately for full glass, Lite and Classic. Check a running
task, draft preservation, widget updates and local sync across minimization.
Shared working-set pages can appear in multiple processes.

## Package

Check the ZIP file list against the quick start and third-party licenses.
Verify application file and product versions, company, copyright, DLL
signatures and SHA-256 checksums against the release manifest. Launch the
extracted executable, plus `QuotaDesk.exe --classic` after exiting from the tray. Compare
the native and glass window titles, tray text and Settings → Advanced with
the package version. A stable release displays only the three-part version.
