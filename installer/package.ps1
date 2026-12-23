# Windows PowerShell 5.1 or PowerShell 7, Windows x64. Publishes nothing.
[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$IncludeSource,
    [switch]$Nightly,
    [string]$Iscc,
    [string]$SigningThumbprint
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    $version = (Get-Content glass\package.json -Raw | ConvertFrom-Json).version
    $base = "QuotaDesk-$version"
    $bin = Join-Path $root 'bin'
    $out = Join-Path $bin "distribution\$version"
    if ($Nightly) {
        $base += '-Nightly-' + [DateTime]::UtcNow.ToString('yyyyMMdd')
        $out = Join-Path $out 'nightly'
    } elseif (!$Iscc) {
        $Iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
            (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe')) |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (!$Iscc) { $Iscc = (Get-Command ISCC.exe -ErrorAction Stop).Source }
    }
    if ($SigningThumbprint) {
        if ($SigningThumbprint -notmatch '^[a-fA-F0-9]{40}$') {throw 'Invalid signing certificate thumbprint'}
        $cert = Get-Item "Cert:\CurrentUser\My\$SigningThumbprint"
        if (!$cert.HasPrivateKey) {throw 'Signing key is not available'}
    }
    function Protect-QuotaDeskArtifact([string]$Path) {
        if (!$SigningThumbprint) {return}
        $result = Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
        if ($result.Status -ne 'Valid') {throw "Signing failed for $Path"}
    }
    if ($IncludeSource) {
        $status = git status --porcelain
        if ($LASTEXITCODE -or $status) {throw 'Source archives require the exact committed release tree'}
    }
    & "$root\glass\build.ps1" -Test:$Test
    $from = Join-Path $bin 'glass-x64'
    $work = Join-Path $bin ("setup-" + [guid]::NewGuid().ToString('N'))
    $payload = Join-Path $work 'payload'
    New-Item -ItemType Directory -Force -Path $out,"$payload\Tools","$payload\Help" | Out-Null
    try {
        foreach ($file in 'QuotaDesk.exe','WebView2Loader.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll') {
            Copy-Item -LiteralPath "$from\$file" -Destination $payload
        }
        Copy-Item "$from\AntigravityCheck.exe" "$payload\Tools"
        foreach ($file in 'LICENSE','THIRD-PARTY.txt','Model-Inspector.md','Quick-start.txt') {
            Copy-Item -LiteralPath "$from\$file" -Destination "$payload\Help"
        }
        Protect-QuotaDeskArtifact "$payload\QuotaDesk.exe"
        Protect-QuotaDeskArtifact "$payload\Tools\AntigravityCheck.exe"
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $portable = "$work\$base-Windows-x64.zip"
        [IO.Compression.ZipFile]::CreateFromDirectory($payload, $portable)
        $assets = @($portable)
        if (!$Nightly) {
            Copy-Item "$PSScriptRoot\Setup.iss","$root\assets\quota.ico" $work
            & $Iscc /Q "/DAppVersion=$version" "$work\Setup.iss"
            if ($LASTEXITCODE) {throw 'Inno Setup failed'}
            $setup = "$work\output\$base-Setup.exe"
            Protect-QuotaDeskArtifact $setup
            $assets += $setup
        }
        if ($IncludeSource) {
            $source = "$work\$base-Source.zip"
            git archive --format=zip "--prefix=$base/" "--output=$source" HEAD -- . ':(exclude)release-assets'
            if ($LASTEXITCODE) {throw 'Source archive failed'}
            $assets += $source
        }
        $checks = foreach ($file in $assets) {
            $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
            $hash + '  ' + (Split-Path $file -Leaf)
        }
        Copy-Item -LiteralPath $assets -Destination $out -Force
        $checks | Set-Content -Encoding ascii "$out\SHA256SUMS.txt"
        Write-Output $out
    } finally {
        # Only remove the random staging directory created by this invocation.
        Remove-Item -LiteralPath $work -Recurse -Force
    }
} finally { Pop-Location }
