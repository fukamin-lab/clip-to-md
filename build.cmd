@echo off
rem ============================================================
rem  MdSave Release Candidate 3 builder
rem  1) Publishes self-contained single-file exes (x64 / ARM64)
rem  2) Assembles ONE distribution package containing BOTH
rem     architectures + installer/uninstaller + arch checker
rem     + acceptance docs + SHA256SUMS.txt
rem  Output: dist\package\, dist\MdSave-RC3-win.zip,
rem          dist\MdSave-RC3-win.zip.sha256
rem ============================================================
setlocal EnableExtensions
cd /d "%~dp0"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"

echo [1/5] Publishing win-x64 ...
dotnet publish src\MdSave\MdSave.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -o dist\MdSave-win-x64
if errorlevel 1 goto :fail

echo [2/5] Publishing win-arm64 ...
dotnet publish src\MdSave\MdSave.csproj -c Release -r win-arm64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -o dist\MdSave-win-arm64
if errorlevel 1 goto :fail

echo [3/5] Assembling package ...
if exist dist\package rmdir /s /q dist\package
mkdir dist\package\win-x64 >nul || goto :fail
mkdir dist\package\win-arm64 >nul || goto :fail
mkdir dist\package\docs >nul || goto :fail
mkdir dist\package\third_party\dotnet >nul || goto :fail
copy /y dist\MdSave-win-x64\MdSave.exe   dist\package\win-x64\MdSave.exe   >nul || goto :fail
copy /y dist\MdSave-win-arm64\MdSave.exe dist\package\win-arm64\MdSave.exe >nul || goto :fail
copy /y setup\install.cmd        dist\package\install.cmd        >nul || goto :fail
copy /y setup\uninstall.cmd      dist\package\uninstall.cmd      >nul || goto :fail
copy /y setup\check-arch.cmd     dist\package\check-arch.cmd     >nul || goto :fail
copy /y setup\check-arch.ps1     dist\package\check-arch.ps1     >nul || goto :fail
copy /y setup\PACKAGE_README.txt dist\package\README.txt         >nul || goto :fail
copy /y README.md                dist\package\README.md          >nul || goto :fail
copy /y WORKLOG.md               dist\package\WORKLOG.md         >nul || goto :fail
copy /y docs\ACCEPTANCE_TEST.md  dist\package\docs\ACCEPTANCE_TEST.md >nul || goto :fail
copy /y docs\ARM64-verification.md dist\package\docs\ARM64-verification.md >nul || goto :fail
copy /y third_party\dotnet\NETCoreApp-MIT.txt dist\package\third_party\dotnet\NETCoreApp-MIT.txt >nul || goto :fail
copy /y third_party\dotnet\NETCoreApp-THIRD-PARTY-NOTICES.txt dist\package\third_party\dotnet\NETCoreApp-THIRD-PARTY-NOTICES.txt >nul || goto :fail
copy /y third_party\dotnet\WindowsDesktop-MIT.txt dist\package\third_party\dotnet\WindowsDesktop-MIT.txt >nul || goto :fail
copy /y third_party\dotnet\NET-LIBRARY-LICENSE.txt dist\package\third_party\dotnet\NET-LIBRARY-LICENSE.txt >nul || goto :fail
copy /y third_party\dotnet\README.md dist\package\third_party\dotnet\README.md >nul || goto :fail

echo [4/5] Writing SHA256SUMS.txt ...
"%PS%" -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference='Stop'; function Get-Sha256Hex([string]$p) { $sha=[Security.Cryptography.SHA256]::Create(); try { return ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($p)))).Replace('-','') } finally { $sha.Dispose() } }; $root='dist\package'; Get-ChildItem $root -Recurse -File | Where-Object { $_.Name -ne 'SHA256SUMS.txt' } | ForEach-Object { $h=Get-Sha256Hex $_.FullName; $rel=$_.FullName.Substring((Resolve-Path $root).Path.Length+1); '{0}  {1}' -f $h, $rel } | Set-Content -LiteralPath (Join-Path $root 'SHA256SUMS.txt') -Encoding UTF8"
if errorlevel 1 goto :fail

echo [5/5] Creating zip ...
if exist dist\MdSave-RC3-win.zip del dist\MdSave-RC3-win.zip
"%PS%" -NoProfile -Command "$ErrorActionPreference='Stop'; Compress-Archive -Path 'dist\package\*' -DestinationPath 'dist\MdSave-RC3-win.zip'"
if errorlevel 1 goto :fail
"%PS%" -NoProfile -Command "$ErrorActionPreference='Stop'; $sha=[Security.Cryptography.SHA256]::Create(); try { $h=([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes('dist\MdSave-RC3-win.zip')))).Replace('-','') } finally { $sha.Dispose() }; $h + '  MdSave-RC3-win.zip' | Set-Content 'dist\MdSave-RC3-win.zip.sha256' -Encoding ASCII"

echo.
echo Done. Zip: dist\MdSave-RC3-win.zip
type dist\MdSave-RC3-win.zip.sha256
exit /b 0

:fail
echo BUILD FAILED
exit /b 1
