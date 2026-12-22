param(
    [Parameter(Position = 0)][ValidateSet('auto', 'x64', 'arm64')][string]$Architecture = 'auto',
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'start-menu-shortcut.ps1')
$native = (Get-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Environment').PROCESSOR_ARCHITECTURE
$selected = $Architecture
if ($selected -eq 'auto') {
    $selected = switch ($native) { 'AMD64' { 'x64' } 'ARM64' { 'arm64' } default { throw "Unsupported native architecture: $native" } }
}
$source = Join-Path $PSScriptRoot "win-$selected/clip-to-md.exe"
if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing $selected executable; no fallback is permitted" }
$noticeNames = @('README.md', 'NETCoreApp-MIT.txt', 'NETCoreApp-THIRD-PARTY-NOTICES.txt', 'WindowsDesktop-MIT.txt', 'NET-LIBRARY-LICENSE.txt')
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -PathType Leaf)) { throw 'Missing ClipToMd LICENSE' }
foreach ($name in $noticeNames) {
    if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot "third_party/dotnet/$name") -PathType Leaf)) { throw "Missing .NET notice: $name" }
}
$bytes = [IO.File]::ReadAllBytes($source)
if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) { throw 'Invalid executable header' }
$offset = [BitConverter]::ToInt32($bytes, 0x3C)
$expectedMachine = if ($selected -eq 'x64') { 0x8664 } else { 0xAA64 }
if ($offset -lt 64 -or $offset -gt $bytes.Length - 6 -or
    [BitConverter]::ToUInt32($bytes, $offset) -ne 0x4550 -or
    [BitConverter]::ToUInt16($bytes, $offset + 4) -ne $expectedMachine) { throw 'Executable architecture mismatch' }
$destination = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs/ClipToMd'))
$exe = Join-Path $destination 'clip-to-md.exe'
    # Mode and hotkey come from the app settings when present (the
    # ClipToMd settings folder first, then the legacy MdSave one whose
    # settings the app migrates on first run). Defaults: on-demand
    # mode with Ctrl+M.
    $residentMode = $false
    $hotkeyString = 'Ctrl+M'
    foreach ($settingsPath in @((Join-Path $env:APPDATA 'ClipToMd/settings.json'), (Join-Path $env:APPDATA 'MdSave/settings.json'))) {
        if (Test-Path -LiteralPath $settingsPath -PathType Leaf) {
            try {
                $sj = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
                if ($sj.ResidentMode) { $residentMode = $true }
                $mods = [uint32]$sj.HotkeyModifiers; $vk = [uint32]$sj.HotkeyKey
                if (($mods -band 0x8) -ne 0) { $hotkeyString = '' } # Win key cannot be a shortcut key
                else {
                    $keyName = $null
                    if ($vk -ge 0x41 -and $vk -le 0x5A) { $keyName = [string][char]$vk }
                    elseif ($vk -ge 0x30 -and $vk -le 0x39) { $keyName = [string][char]$vk }
                    elseif ($vk -ge 0x70 -and $vk -le 0x7B) { $keyName = 'F' + ($vk - 0x70 + 1) }
                    if ($null -eq $keyName) { $hotkeyString = '' }
                    else {
                        $parts = @()
                        if (($mods -band 0x2) -ne 0) { $parts += 'Ctrl' }
                        if (($mods -band 0x1) -ne 0) { $parts += 'Alt' }
                        if (($mods -band 0x4) -ne 0) { $parts += 'Shift' }
                        $parts += $keyName
                        $hotkeyString = $parts -join '+'
                    }
                }
            } catch { }
            break
        }
    }
Get-ClipToMdStartMenuShortcutState -ExecutablePath $exe | Out-Null
    Get-ClipToMdStartMenuShortcutState -ExecutablePath $exe -Name 'ClipToMd Settings.lnk' | Out-Null
# Do not follow a redirected install directory, including any existing ancestor.
$ancestor = [IO.Path]::GetFullPath($destination)
while ($ancestor) {
    if ((Test-Path -LiteralPath $ancestor) -and
        ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Install path contains a reparse point' }
    $ancestor = [IO.Path]::GetDirectoryName($ancestor)
}
if (Test-Path -LiteralPath $destination) {
    foreach ($item in @(Get-ChildItem -LiteralPath $destination -Force -Recurse)) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Existing installation contains a reparse point' }
    }
}
$fileTargets = @('clip-to-md.exe', 'LICENSE', 'install-log.txt') + @($noticeNames | ForEach-Object { "third_party/dotnet/$_" })
foreach ($name in $fileTargets) {
    if (Test-Path -LiteralPath (Join-Path $destination $name) -PathType Container) { throw "A directory occupies an installation file path: $name" }
}
Write-Output "Preflight PASS: selected=$selected native=$native destination=$destination"
if ($CheckOnly) { return }
# Exit normally before updating so an in-flight capture can restore the clipboard.
if (Get-Process -Name clip-to-md -ErrorAction SilentlyContinue) { throw 'Exit ClipToMd from its tray menu, then run install.cmd again. No running process was stopped.' }
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$temporary = Join-Path $destination ([Guid]::NewGuid().ToString('N') + '.exe.tmp')
$temporaryCreated = $false
try {
    # Exclusive staging, verified before touching the executable currently installed.
    $inputStream = [IO.File]::OpenRead($source)
    try {
        $outputStream = [IO.File]::Open($temporary, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
        $temporaryCreated = $true
        try { $inputStream.CopyTo($outputStream); $outputStream.Flush($true) } finally { $outputStream.Dispose() }
    } finally { $inputStream.Dispose() }
    if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $temporary).Hash) { throw 'Staged executable hash mismatch' }
    $notices = Join-Path $destination 'third_party/dotnet'
    New-Item -ItemType Directory -Path $notices -Force | Out-Null
    foreach ($name in $noticeNames) {
        [IO.File]::Copy((Join-Path $PSScriptRoot "third_party/dotnet/$name"), (Join-Path $notices $name), $true)
    }
    if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'LICENSE')) {
        [IO.File]::Copy((Join-Path $PSScriptRoot 'LICENSE'), (Join-Path $destination 'LICENSE'), $true)
    }
    if (Test-Path -LiteralPath $exe) { [IO.File]::Replace($temporary, $exe, [NullString]::Value) }
    else { [IO.File]::Move($temporary, $exe) }
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    if (!(Test-Path -LiteralPath $runKey)) { New-Item -Path $runKey | Out-Null }
    if ($residentMode) {
        Install-ClipToMdStartMenuShortcut -ExecutablePath $exe
        New-ItemProperty -LiteralPath $runKey -Name ClipToMd -Value ('"' + $exe + '"') -PropertyType String -Force | Out-Null
        if ((Get-ItemPropertyValue -LiteralPath $runKey -Name ClipToMd) -ne ('"' + $exe + '"')) { throw 'Autostart readback mismatch' }
    } else {
        Install-ClipToMdStartMenuShortcut -ExecutablePath $exe -Arguments '--capture' -Hotkey $hotkeyString
        # On-demand mode needs no autostart: drop entries that point at
        # this install or at the legacy MdSave install it replaces.
        $legacyExe = Join-Path (Join-Path $env:LOCALAPPDATA 'Programs/MdSave') 'MdSave.exe'
        foreach ($pair in @(@('ClipToMd', ('"' + $exe + '"')), @('MdSave', ('"' + $legacyExe + '"')))) {
            $value = Get-ItemPropertyValue -LiteralPath $runKey -Name $pair[0] -ErrorAction SilentlyContinue
            if ($null -ne $value -and $value -eq $pair[1]) { Remove-ItemProperty -LiteralPath $runKey -Name $pair[0] }
        }
    }
    Install-ClipToMdStartMenuShortcut -ExecutablePath $exe -Name 'ClipToMd Settings.lnk' -Description 'ClipToMd Settings'
    $modeLabel = if ($residentMode) { 'resident' } else { 'on-demand' }
    @('ClipToMd installation log', "native-os : $native", "selected : $selected", "installed : $exe", "mode : $modeLabel",
      "sha256 : $((Get-FileHash -LiteralPath $exe).Hash)") | Set-Content -LiteralPath (Join-Path $destination 'install-log.txt') -Encoding UTF8
    Write-Output "Installed: $exe; selected=$selected; mode=$modeLabel"
    if ($residentMode) { Start-Process -FilePath $exe -WindowStyle Hidden }
} finally {
    if ($temporaryCreated -and (Test-Path -LiteralPath $temporary)) { Remove-Item -LiteralPath $temporary -ErrorAction Stop }
}
