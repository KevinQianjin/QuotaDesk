# QuotaDesk for Windows

Run Setup as the intended Windows user. The installer creates one Start menu entry.
Desktop and sign-in shortcuts are optional. On first install, choose **Browse** or
enter a writable local folder such as `D:\Apps\QuotaDesk`. Setup defaults to
`%LOCALAPPDATA%\Programs\QuotaDesk` and keeps settings and projects in
`%LOCALAPPDATA%\QuotaDesk`. A portable copy shares the same profile.

Confirm the destination on the next screen. Use **Back** to change it.
Unattended first installs also accept `"/DIR=D:\My Apps\QuotaDesk"`.
Repairs and updates reuse the registered installation path. To move the
program, remove it from Windows Settings, keep your data and run Setup again.

## Build

Use Windows x64 with PowerShell, Node.js 24, .NET Framework 4.7.2 or newer and
[Inno Setup 6.7](https://jrsoftware.org/isinfo.php). WebView2 is required for the
Glass interface. From the repository root, run

```powershell
powershell -File installer\package.ps1 -Test
```

The script builds the frontend, embeds it in QuotaDesk, checks the version
and stages only the application, WebView2 loader and assemblies, diagnostic tool,
notices and local guides. Output goes to `bin\distribution\<version>`.

| Option | Purpose |
| --- | --- |
| `-Iscc <path>` | Use a specific ISCC.exe |
| `-Test` | Run native contract, UI, crew and workbench checks |
| `-IncludeSource` | Add a Git archive from a clean commit, excluding historical release binaries |
| `-Nightly` | Produce a date-stamped portable build in a separate folder |
| `-SigningThumbprint <thumbprint>` | Sign QuotaDesk, diagnostics and Setup with a certificate in the current user’s certificate store |

The package script makes no release or tag. Verify `SHA256SUMS.txt` before
distribution and follow [Windows checks](../glass/Windows-verification.md).
For browser tests, set `CHROMIUM` to a Chromium executable, then run
`node checks.mjs` in `glass`. Set `DESKTOP_ONLY=1` to test onboarding and updates.
Set `RENDER=1` as well to exercise the glass renderer.

## Updates and removal

- Publish a release under `vX.Y.Z` or `vX.Y.Z-beta.N` with the asset
  `QuotaDesk-X.Y.Z-Setup.exe` or its beta equivalent. A stable release must not
  be marked as a prerelease. The update client expects GitHub's SHA-256 asset digest.
- Automatic checking is off by default. When enabled it checks the official
  GitHub releases feed when the main Glass window first opens. Beta releases
  require a separate opt-in. Checks send no provider keys, project data or activity history.
- The user chooses when to download and when to start Setup. Size and digest
  are checked after download and again before execution. A signed installation
  requires a trusted update with the same certificate. For unsigned builds,
  the user must accept a separate warning. A checksum alone cannot establish publisher identity.
- Running the same Setup again repairs the installed files. During replacement
  Setup backs up the previous binaries and guides in its temporary folder and
  tries to restore them if installation fails. This does not roll back project data
  or guarantee recovery from a power failure. Back up working data before upgrades.
- Remove QuotaDesk from Windows Settings under Apps. Installation and removal
  wait for the desktop application to close. Uninstall pauses the local receivers
  and detaches recognized, unmodified integrations. Review any custom hook commands
  separately. Silent removal keeps the profile. Interactive removal offers a file
  preview and separate opt-in for QuotaDesk entries in Windows Credential Manager.
  Working documents, exported files and custom project folders are excluded.
- `QuotaDesk.exe --monitor`, `--monitor-codex` and `--classic` provide direct launch
  options. Exit from the tray before switching interface from the command line.
  Open diagnostics under **Settings → App & updates** or run
  `Tools\AntigravityCheck.exe` directly.
