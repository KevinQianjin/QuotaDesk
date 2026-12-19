# Windows release checks

Use a clean test profile and isolated projects. Run the unpacked Windows build
as a standard user. Use test fixtures for balances and local CLI reports, keep
network calls disabled, and leave live credentials and projects untouched.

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
extracted executable, plus Classic.cmd after exiting from the tray. Compare
the native and glass window titles, tray text and Settings → Advanced with
the package version. A stable release displays only the three-part version.
