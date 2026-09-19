@echo off
rem ============================================================
rem  MdSave uninstaller (identical on x64 and ARM64)
rem  Removes: running process, HKCU Run entry, settings,
rem           installed files, the dedicated install folder.
rem  Verifies each removal; reports [ERROR] if anything survives.
rem ============================================================
setlocal EnableExtensions

echo [1/5] Stopping MdSave process ...
taskkill /IM MdSave.exe /F >nul 2>&1
timeout /t 1 /nobreak >nul

echo [2/5] Removing autostart entry (HKCU Run /v MdSave) ...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v MdSave /f >nul 2>&1

echo [3/5] Removing settings (%APPDATA%\MdSave) ...
if exist "%APPDATA%\MdSave" rmdir /s /q "%APPDATA%\MdSave"

echo [4/5] Removing installed files and folder (%LOCALAPPDATA%\Programs\MdSave) ...
if exist "%LOCALAPPDATA%\Programs\MdSave" rmdir /s /q "%LOCALAPPDATA%\Programs\MdSave"
if exist "%LOCALAPPDATA%\Programs\MdSave" (
  timeout /t 1 /nobreak >nul
  rmdir /s /q "%LOCALAPPDATA%\Programs\MdSave"
)

set "FAILED=0"

tasklist /FI "IMAGENAME eq MdSave.exe" 2>nul | findstr /i "MdSave.exe" >nul
if not errorlevel 1 (
  echo [ERROR] MdSave process is still running.
  set "FAILED=1"
)

reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v MdSave >nul 2>&1
if not errorlevel 1 (
  echo [ERROR] HKCU Run entry still exists.
  set "FAILED=1"
)

if exist "%APPDATA%\MdSave" (
  echo [ERROR] Settings folder still exists: %%APPDATA%%\MdSave
  set "FAILED=1"
)

if exist "%LOCALAPPDATA%\Programs\MdSave" (
  echo [ERROR] Install folder still exists: %%LOCALAPPDATA%%\Programs\MdSave
  set "FAILED=1"
)

echo [5/5] Verification finished.
if not "%FAILED%"=="0" (
  echo RESULT: UNINSTALL INCOMPLETE - see [ERROR] lines above.
  exit /b 1
)

echo RESULT: Uninstall complete. Saved Markdown files were not touched.
exit /b 0
