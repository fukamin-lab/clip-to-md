$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$stage = Join-Path $PSScriptRoot ('dist/build-' + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $stage 'package'
New-Item -ItemType Directory -Path $package -Force | Out-Null
foreach ($rid in @('win-x64', 'win-arm64')) {
    & dotnet publish src/MdSave/MdSave.csproj -c Release -r $rid --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -o (Join-Path $stage $rid)
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $rid" }
    New-Item -ItemType Directory -Path (Join-Path $package $rid) | Out-Null
    Copy-Item -LiteralPath (Join-Path $stage "$rid/clip-to-md.exe") -Destination (Join-Path $package "$rid/clip-to-md.exe")
}
foreach ($dir in @('docs', 'third_party/dotnet')) {
    New-Item -ItemType Directory -Path (Join-Path $package $dir) -Force | Out-Null
}
foreach ($name in @('install.cmd', 'install.ps1', 'uninstall.cmd', 'uninstall.ps1', 'start-menu-shortcut.ps1', 'check-arch.cmd', 'check-arch.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "setup/$name") -Destination (Join-Path $package $name)
}
Copy-Item -LiteralPath setup/PACKAGE_README.txt -Destination (Join-Path $package 'README.txt')
foreach ($name in @('README.md', 'WORKLOG.md', 'docs/ACCEPTANCE_TEST.md', 'docs/ARM64-verification.md',
    'third_party/dotnet/README.md', 'third_party/dotnet/NETCoreApp-MIT.txt',
    'third_party/dotnet/NETCoreApp-THIRD-PARTY-NOTICES.txt', 'third_party/dotnet/WindowsDesktop-MIT.txt',
    'third_party/dotnet/NET-LIBRARY-LICENSE.txt')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $package $name)
}
if (Test-Path -LiteralPath LICENSE) { Copy-Item -LiteralPath LICENSE -Destination $package }
# Stable manifest ordering; only the assembled allowlist is shipped.
Get-ChildItem -LiteralPath $package -File -Recurse | Sort-Object FullName | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash, $_.FullName.Substring($package.Length + 1).Replace('\','/')
} | Set-Content -LiteralPath (Join-Path $package 'SHA256SUMS.txt') -Encoding UTF8
$zip = Join-Path $stage 'clip-to-md-win.zip'
Compress-Archive -LiteralPath (Get-ChildItem -LiteralPath $package).FullName -DestinationPath $zip
'{0}  clip-to-md-win.zip' -f (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash | Set-Content -LiteralPath "$zip.sha256" -Encoding ASCII
& (Join-Path $PSScriptRoot 'setup/verify-package.ps1') -PackagePath $zip
# Promote only a completely verified candidate; previous package survives build failures.
foreach ($suffix in @('', '.sha256')) {
    $destination = Join-Path $PSScriptRoot ("dist/clip-to-md-win.zip" + $suffix)
    if (Test-Path -LiteralPath $destination) { [IO.File]::Replace(($zip + $suffix), $destination, [NullString]::Value) }
    else { [IO.File]::Move(($zip + $suffix), $destination) }
}
& (Join-Path $PSScriptRoot 'setup/verify-package.ps1')
Write-Output "BUILD PASS: dist/clip-to-md-win.zip; expanded candidate: $package"
