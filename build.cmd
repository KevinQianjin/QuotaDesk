@echo off
setlocal
pushd "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto :missing
if not exist bin mkdir bin
set "REFDIR=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
for %%V in (v4.8.1 v4.8 v4.7.2) do if exist "%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\%%V\System.Net.Http.dll" set "REFDIR=%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\%%V"
set "OPTS=/nologo /optimize+ /platform:anycpu /codepage:65001 /r:System.Security.dll,System.IO.Compression.dll,System.Web.Extensions.dll,Accessibility.dll,System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Net.Http.dll,System.Runtime.Serialization.dll,System.Xml.dll /resource:assets\quota.ico,QuotaDesk.ico /resource:assets\brands\Codex.png,QuotaDesk.Codex.png /resource:assets\brands\Gemini.png,QuotaDesk.Gemini.png /resource:assets\brands\Antigravity.png,QuotaDesk.Antigravity.png /resource:assets\brands\DeepSeek.png,QuotaDesk.DeepSeek.png /resource:assets\brands\Kimi.png,QuotaDesk.Kimi.png"
for %%A in (Einstein Newton Gauss Bean Oppenheimer Turing) do call set "OPTS=%%OPTS%% /resource:assets\actors\%%A.png,QuotaDesk.Actor.%%A.png"
set "OPTS=%OPTS% /resource:assets\studio\Alpine.png,QuotaDesk.Studio.Alpine"
set "HELPER=bin\QuotaDesk.StatusLine.exe"
"%CSC%" /nologo /optimize+ /platform:anycpu /codepage:65001 /lib:"%REFDIR%" /r:System.dll,System.Core.dll,System.Xml.dll,System.Runtime.Serialization.dll /target:exe /out:%HELPER% helper\StatusLine.cs src\AntigravityFeed.cs src\QuotaRecord.cs src\LocalFiles.cs
if errorlevel 1 goto :done
set "OPTS=%OPTS% /resource:%HELPER%,QuotaDesk.StatusLine.exe"
if /i "%~1"=="test" goto :tests
"%CSC%" /lib:"%REFDIR%" %OPTS% /target:winexe /win32icon:assets\quota.ico /win32manifest:assets\app.manifest /out:bin\QuotaDesk.exe src\*.cs
goto :done
:tests
"%CSC%" /lib:"%REFDIR%" %OPTS% /target:exe /main:QuotaDesk.Tests /out:bin\QuotaDesk.Tests.exe src\*.cs tests\*.cs
if errorlevel 1 goto :done
bin\QuotaDesk.Tests.exe --ui
if errorlevel 1 goto :done
bin\QuotaDesk.Tests.exe --english
if errorlevel 1 goto :done
bin\QuotaDesk.Tests.exe --layout --english
if errorlevel 1 goto :done
bin\QuotaDesk.Tests.exe --memory-recovery
goto :done
:missing
echo .NET Framework 4.7.2 or newer is required.
popd
exit /b 1
:done
set "BUILD_RESULT=%errorlevel%"
popd
exit /b %BUILD_RESULT%
