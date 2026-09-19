@echo off
rem ============================================================
rem  MdSave installer (Release Candidate)
rem  - Detects the NATIVE Windows architecture (emulation-proof)
rem  - Copies ONLY the matching binary; never falls back silently
rem  - Registers HKCU Run autostart for the placed exe (no admin)
rem  Usage:  install.cmd            (auto-detect)
rem          install.cmd x64        (explicit override)
rem          install.cmd arm64      (explicit override)
rem ============================================================
setlocal EnableExtensions
cd /d "%~dp0"

rem --- 1) Native architecture detection -----------------------
rem The registry value reflects the real OS architecture even when
rem this script runs under an emulated (x86/x64) process on ARM64.
set "NATIVE_ARCH="
for /f "tokens=3" %%a in ('reg query "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment" /v PROCESSOR_ARCHITECTURE 2^>nul ^| findstr /i "PROCESSOR_ARCHITECTURE"') do set "NATIVE_ARCH=%%a"

set "FOLDER="
if /i "%~1"=="x64"   set "FOLDER=x64"
if /i "%~1"=="arm64" set "FOLDER=arm64"

if not defined FOLDER (
  if /i "%NATIVE_ARCH%"=="AMD64" set "FOLDER=x64"
  if /i "%NATIVE_ARCH%"=="ARM64" set "FOLDER=arm64"
)

if not defined FOLDER (
  echo [ERROR] Could not determine the native CPU architecture ^(detected: "%NATIVE_ARCH%"^).
  echo         No fallback will be performed.
  echo         Run explicitly:  install.cmd x64    or    install.cmd arm64
  exit /b 1
)

rem Normalize: folder name used inside the package
set "RID=%FOLDER%"

rem --- 2) Locate the matching binary (package or repo dist) ----
set "SRC="
if exist "%~dp0win-%RID%\MdSave.exe"              set "SRC=%~dp0win-%RID%\MdSave.exe"
if not defined SRC if exist "%~dp0MdSave-win-%RID%\MdSave.exe" set "SRC=%~dp0MdSave-win-%RID%\MdSave.exe"
if not defined SRC if exist "%~dp0dist\MdSave-win-%RID%\MdSave.exe" set "SRC=%~dp0dist\MdSave-win-%RID%\MdSave.exe"

if not defined SRC (
  echo [ERROR] Binary for the selected architecture was not found:
  echo         looked for: win-%RID%\MdSave.exe ^(or dist\MdSave-win-%RID%\MdSave.exe^)
  echo         NO fallback to another architecture will be performed.
  echo         Re-run build.cmd to produce the full package.
  exit /b 1
)

rem --- 3) Install ----------------------------------------------
set "DEST=%LOCALAPPDATA%\Programs\MdSave"
mkdir "%DEST%" >nul 2>&1

taskkill /IM MdSave.exe /F >nul 2>&1
copy /y "%SRC%" "%DEST%\MdSave.exe" >nul
if errorlevel 1 (
  echo [ERROR] Copy failed: "%SRC%" -^> "%DEST%\MdSave.exe"
  exit /b 1
)

reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v MdSave /t REG_SZ /d "\"%DEST%\MdSave.exe\"" /f >nul
if errorlevel 1 (
  echo [ERROR] Autostart registration failed ^(HKCU ...\Run /v MdSave^).
  echo         The binary is installed but will not start at login.
  exit /b 1
)

rem --- 4) Install log (UTF-8, quote-safe via env vars) ---------
set "_MS_LOG=%DEST%\install-log.txt"
set "_MS_SRC=%SRC%"
set "_MS_EXE=%DEST%\MdSave.exe"
set "_MS_ARCH=%NATIVE_ARCH%"
set "_MS_RID=%RID%"
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$l=@('MdSave installation log',('date-time : '+(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')),('native-os : '+$env:_MS_ARCH),('selected  : '+$env:_MS_RID),('source    : '+$env:_MS_SRC),('installed : '+$env:_MS_EXE),'autostart : HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v MdSave'); $l | Set-Content -LiteralPath $env:_MS_LOG -Encoding UTF8"
set "_MS_LOG="
set "_MS_SRC="
set "_MS_EXE="
set "_MS_ARCH="
set "_MS_RID="

echo Installed : %DEST%\MdSave.exe
echo Selected  : %RID% build  ^(native OS: %NATIVE_ARCH%^)
echo Autostart : HKCU ...\Run /v MdSave
echo Verify    : run check-arch.cmd in this folder
echo.
start "" "%DEST%\MdSave.exe"
exit /b 0
