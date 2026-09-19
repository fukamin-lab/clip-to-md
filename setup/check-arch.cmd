@echo off
rem ============================================================
rem  MdSave installed-architecture checker
rem  Verifies which native binary (x64 / ARM64) is actually placed
rem  in the install folder by reading its PE header.
rem
rem  Usage:  check-arch.cmd              (checks the installed exe)
rem          check-arch.cmd <path-to-exe>
rem ============================================================
setlocal EnableExtensions

set "EXE=%~1"
if not defined EXE set "EXE=%LOCALAPPDATA%\Programs\MdSave\MdSave.exe"

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0check-arch.ps1" "%EXE%"
exit /b %errorlevel%
