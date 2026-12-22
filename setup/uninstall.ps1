$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'start-menu-shortcut.ps1')
$installRoot = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs/ClipToMd'))
$settingsRoot = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'ClipToMd'))
$exe = Join-Path $installRoot 'clip-to-md.exe'
if (Get-Process -Name clip-to-md -ErrorAction SilentlyContinue) { throw 'Exit ClipToMd from its tray menu before uninstalling. No process was stopped.' }
foreach ($root in @($installRoot, $settingsRoot)) {
    $ancestor = $root
    while ($ancestor) {
        if ((Test-Path -LiteralPath $ancestor) -and
            ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Uninstall path contains a reparse point' }
        $ancestor = [IO.Path]::GetDirectoryName($ancestor)
    }
    if (Test-Path -LiteralPath $root) {
        foreach ($item in @(Get-ChildItem -LiteralPath $root -Force -Recurse)) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Installation or settings contain a reparse point; no files removed' }
        }
    }
}
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$current = Get-ItemPropertyValue -LiteralPath $runKey -Name ClipToMd -ErrorAction SilentlyContinue
if ($null -ne $current -and $current -ne ('"' + $exe + '"')) { throw 'Autostart points to another location; no files removed' }
foreach ($shortcutName in @('ClipToMd.lnk', 'ClipToMd Settings.lnk')) {
    $shortcut = Get-ClipToMdStartMenuShortcutState -ExecutablePath $exe -Name $shortcutName
    if ($shortcut.Exists) {
        Remove-Item -LiteralPath $shortcut.Path -ErrorAction Stop
        if (Test-Path -LiteralPath $shortcut.Path) { throw 'Start Menu shortcut removal failed' }
    }
}
if ($null -ne $current) {
    Remove-ItemProperty -LiteralPath $runKey -Name ClipToMd
    if ($null -ne (Get-ItemPropertyValue -LiteralPath $runKey -Name ClipToMd -ErrorAction SilentlyContinue)) { throw 'Autostart removal failed' }
}
# Legacy autostart from the pre-rename MdSave install, only when it
# points at the legacy install location.
$legacyExe = Join-Path (Join-Path $env:LOCALAPPDATA 'Programs/MdSave') 'MdSave.exe'
$legacyCurrent = Get-ItemPropertyValue -LiteralPath $runKey -Name MdSave -ErrorAction SilentlyContinue
if ($null -ne $legacyCurrent -and $legacyCurrent -eq ('"' + $legacyExe + '"')) {
    Remove-ItemProperty -LiteralPath $runKey -Name MdSave
}
$installedFiles = @('clip-to-md.exe', 'install-log.txt', 'LICENSE', 'third_party/dotnet/README.md',
    'third_party/dotnet/NETCoreApp-MIT.txt', 'third_party/dotnet/NETCoreApp-THIRD-PARTY-NOTICES.txt',
    'third_party/dotnet/WindowsDesktop-MIT.txt', 'third_party/dotnet/NET-LIBRARY-LICENSE.txt')
foreach ($entry in @(@($installRoot, $installedFiles), @($settingsRoot, @('settings.json','settings.json.tmp')))) {
    foreach ($name in $entry[1]) {
        $path = [IO.Path]::GetFullPath((Join-Path $entry[0] $name))
        if (!$path.StartsWith($entry[0] + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Uninstall target escaped root' }
        if (Test-Path -LiteralPath $path) {
            if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Expected file, found directory: $path" }
            Remove-Item -LiteralPath $path -Force
            if (Test-Path -LiteralPath $path) { throw "Could not remove: $path" }
        }
    }
}
# Never recursively remove a settings/install directory: it may contain saved
# Markdown or other owner files. Only remove directories when they are empty.
foreach ($dir in @((Join-Path $installRoot 'third_party/dotnet'), (Join-Path $installRoot 'third_party'), $installRoot, $settingsRoot)) {
    if ((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Force).Count -eq 0) {
        Remove-Item -LiteralPath $dir -Force
    }
}
Write-Output 'Uninstall complete. Unknown files and saved Markdown were preserved; their folders may remain.'
