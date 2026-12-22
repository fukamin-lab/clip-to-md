$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$out = Join-Path $PSScriptRoot 'dist/fd-win-x64'
New-Item -ItemType Directory -Path $out -Force | Out-Null
& dotnet publish src/MdSave/MdSave.csproj -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -o $out
if ($LASTEXITCODE -ne 0) { throw "Publish failed: framework-dependent win-x64" }
Get-Item (Join-Path $out 'clip-to-md.exe') | Select-Object FullName, Length
Write-Output "BUILD-FD PASS: $out"
