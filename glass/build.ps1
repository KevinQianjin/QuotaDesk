# Run from Windows PowerShell with Node.js 24 and .NET Framework 4.7.2 or later.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path $PSScriptRoot -Parent
$cache = Join-Path $PSScriptRoot '.cache'
$wv = Join-Path $PSScriptRoot '.webview2'
$out = Join-Path $root 'bin\glass-x64'
$version = '1.0.3537.50'
$sha = '5ea526bbd728adda0da4d31219267e96460494a427e4894c4e09d9f320f4b9aa'
New-Item -ItemType Directory -Force -Path $cache,$out | Out-Null
$archive = Join-Path $cache "webview2-$version.zip"
if (!(Test-Path $archive)) {
    Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $archive
}
if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $sha) {throw 'Unexpected WebView2 SDK checksum'}
Expand-Archive -LiteralPath $archive -DestinationPath $wv -Force
Push-Location $PSScriptRoot
try {
    npm.cmd ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE) {throw 'npm ci failed'}
    npm.cmd run build
    if ($LASTEXITCODE) {throw 'Frontend build failed'}
    node.exe licenses.mjs
    if ($LASTEXITCODE) {throw 'Third-party notices failed'}
} finally { Pop-Location }
Push-Location $root
try {
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $refs = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    foreach ($target in 'v4.8.1','v4.8','v4.7.2') {
        $candidate = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\$target"
        if (Test-Path "$candidate\System.Net.Http.dll") {$refs=$candidate}
    }
    if (!(Test-Path $csc)) {throw '.NET Framework x64 compiler not found'}
    $flags = @('/nologo','/optimize+','/codepage:65001',"/lib:$refs",'/r:System.dll,System.Core.dll,System.Runtime.Serialization.dll,System.Xml.dll')
    & $csc @flags /target:exe "/out:$cache\QuotaDesk.StatusLine.exe" /define:MODELWATCH glass\host\ActivityJournal.cs glass\host\InspectorHook.cs helper\StatusLine.cs src\AntigravityFeed.cs src\QuotaRecord.cs src\LocalFiles.cs
    if ($LASTEXITCODE) {throw 'Helper compilation failed'}
    & $csc @flags /target:exe "/out:$cache\QuotaDesk.CodexHook.exe" helper\CodexHook.cs glass\host\InspectorHook.cs src\LocalFiles.cs
    if ($LASTEXITCODE) {throw 'Codex hook compilation failed'}
    & $csc @flags /target:exe "/out:$cache\QuotaDesk.AntigravityHook.exe" helper\AntigravityHook.cs glass\host\ActivityJournal.cs glass\host\InspectorHook.cs src\LocalFiles.cs
    if ($LASTEXITCODE) {throw 'Antigravity hook compilation failed'}
    & $csc @flags /target:winexe /platform:x64 /r:System.Drawing.dll,System.Windows.Forms.dll /win32manifest:glass\app.manifest /win32icon:assets\monitor.ico "/out:$out\AntigravityCheck.exe" helper\AntigravityCheck.cs glass\host\AntigravityReader.cs glass\host\ActivityJournal.cs glass\host\InspectorHook.cs src\LocalFiles.cs
    if ($LASTEXITCODE) {throw 'Antigravity check compilation failed'}
    $flags += "/resource:$cache\QuotaDesk.AntigravityHook.exe,QuotaDesk.AntigravityHook.exe"
    $flags += "/resource:$cache\QuotaDesk.CodexHook.exe,QuotaDesk.CodexHook.exe"
    $flags += @('/platform:x64','/define:LIQUID','/r:System.Security.dll,System.IO.Compression.dll,System.Web.Extensions.dll,Accessibility.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Net.Http.dll',
        "/resource:$cache\QuotaDesk.StatusLine.exe,QuotaDesk.StatusLine.exe",'/resource:assets\quota.ico,QuotaDesk.ico','/resource:assets\studio\Alpine.png,QuotaDesk.Studio.Alpine')
    foreach ($part in 'Core','WinForms') {
        $file = "$wv\lib\net462\Microsoft.Web.WebView2.$part.dll"
        $flags += "/r:$file"
        Copy-Item $file $out -Force
    }
    Copy-Item "$wv\runtimes\win-x64\native\WebView2Loader.dll" $out -Force
    foreach ($id in 'Codex','Gemini','Antigravity','DeepSeek','Kimi') { $flags += "/resource:assets\brands\$id.png,QuotaDesk.$id.png" }
    foreach ($id in 'Einstein','Newton','Gauss','Bean','Oppenheimer','Turing') { $flags += "/resource:assets\actors\$id.png,QuotaDesk.Actor.$id.png" }
    foreach ($item in 'index.html','app.js','app.css') { $flags += "/resource:glass\dist\$item,QuotaDesk.Glass.$item" }
    & $csc @flags /target:winexe /win32icon:assets\quota.ico /win32manifest:glass\app.manifest "/out:$out\QuotaDesk.exe" 'src\*.cs' 'glass\host\*.cs'
    if ($LASTEXITCODE) {throw 'Desktop compilation failed'}
    $appVersion = (Get-Content -Raw 'glass\package.json' | ConvertFrom-Json).version
    $fileVersion = ([xml](Get-Content -Raw 'glass\app.manifest')).assembly.assemblyIdentity.version
    & $csc /nologo /target:winexe /optimize+ /codepage:65001 /platform:x64 /win32manifest:glass\app.manifest /win32icon:assets\monitor.ico /r:System.Windows.Forms.dll "/r:$out\QuotaDesk.exe" "/out:$out\CodexMonitor.exe" helper\MonitorLauncher.cs
    if ($LASTEXITCODE) {throw 'Codex Monitor entry compilation failed'}
    & $csc /nologo /define:CENTER /target:winexe /optimize+ /codepage:65001 /platform:x64 /win32manifest:glass\app.manifest /win32icon:assets\monitor.ico /r:System.Windows.Forms.dll "/r:$out\QuotaDesk.exe" "/out:$out\ModelMonitor.exe" helper\MonitorLauncher.cs
    if ($LASTEXITCODE) {throw 'Monitor entry compilation failed'}
    foreach ($program in 'QuotaDesk.exe','CodexMonitor.exe','ModelMonitor.exe','AntigravityCheck.exe') {
        $metadata = (Get-Item (Join-Path $out $program)).VersionInfo
        if ($metadata.ProductVersion -ne $appVersion -or $metadata.FileVersion -ne $fileVersion -or
            !$metadata.CompanyName -or !$metadata.LegalCopyright) {throw "Version metadata mismatch for $program"}
    }
    Copy-Item 'LICENSE','glass\.cache\THIRD-PARTY.txt','glass\Quick-start.txt','glass\Model-Inspector.md','glass\Classic.cmd' $out -Force
    if ($Test) {
        & $csc @flags /target:exe /main:QuotaDesk.Tests "/out:$out\QuotaDesk.Tests.exe" 'src\*.cs' 'glass\host\*.cs' 'tests\*.cs'
        if ($LASTEXITCODE) {throw 'Test compilation failed'}
        foreach ($mode in '--glass','--ui','--crew','--workbench') {
            & "$out\QuotaDesk.Tests.exe" $mode
            if ($LASTEXITCODE) {throw "Test failure $mode"}
        }
    }
    Write-Output "$out\QuotaDesk.exe"
} finally { Pop-Location }

