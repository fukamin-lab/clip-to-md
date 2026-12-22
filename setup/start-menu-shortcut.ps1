# Shared by install/uninstall and by shortcut-only repairs of an existing install.
function Get-ClipToMdStartMenuShortcutState {
    param([Parameter(Mandatory = $true)][string]$ExecutablePath)
    if ([string]::IsNullOrWhiteSpace($env:APPDATA)) { throw 'APPDATA is unavailable' }
    $target = [IO.Path]::GetFullPath($ExecutablePath)
    $shortcutPath = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'Microsoft/Windows/Start Menu/Programs/ClipToMd.lnk'))
    $ancestor = $shortcutPath
    while ($ancestor) {
        if ((Test-Path -LiteralPath $ancestor) -and
            ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Start Menu shortcut path contains a reparse point'
        }
        $ancestor = [IO.Path]::GetDirectoryName($ancestor)
    }
    $exists = Test-Path -LiteralPath $shortcutPath
    if ($exists) {
        if (!(Test-Path -LiteralPath $shortcutPath -PathType Leaf)) { throw 'A directory occupies the Start Menu shortcut path' }
        $shell = New-Object -ComObject WScript.Shell
        $link = $shell.CreateShortcut($shortcutPath)
        if ([string]::IsNullOrWhiteSpace($link.TargetPath) -or
            ![IO.Path]::GetFullPath($link.TargetPath).Equals($target, [StringComparison]::OrdinalIgnoreCase) -or
            $link.Arguments -ne '') {
            throw 'Start Menu shortcut points to another target or has arguments; it was preserved'
        }
    }
    return [pscustomobject]@{ Path = $shortcutPath; Target = $target; Exists = $exists }
}

function Install-ClipToMdStartMenuShortcut {
    param([Parameter(Mandatory = $true)][string]$ExecutablePath)
    $state = Get-ClipToMdStartMenuShortcutState -ExecutablePath $ExecutablePath
    if (!$state.Exists) {
        # Stage outside the Start Menu, then move without replacing an existing link.
        $temporaryDirectory = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) ('ClipToMdShortcut-' + [Guid]::NewGuid().ToString('N'))))
        if (Test-Path -LiteralPath $temporaryDirectory) { throw 'Shortcut staging directory already exists' }
        New-Item -ItemType Directory -Path $temporaryDirectory -ErrorAction Stop | Out-Null
        try {
            $temporaryLink = Join-Path $temporaryDirectory 'ClipToMd.lnk'
            $shell = New-Object -ComObject WScript.Shell
            $link = $shell.CreateShortcut($temporaryLink)
            $link.TargetPath = $state.Target
            $link.WorkingDirectory = [IO.Path]::GetDirectoryName($state.Target)
            $link.IconLocation = $state.Target + ',0'
            $link.Description = 'ClipToMd'
            $link.Save()
            $saved = $shell.CreateShortcut($temporaryLink)
            if (!$saved.TargetPath.Equals($state.Target, [StringComparison]::OrdinalIgnoreCase) -or $saved.Arguments -ne '') {
                throw 'Staged Start Menu shortcut readback mismatch'
            }
            $directory = [IO.Path]::GetDirectoryName($state.Path)
            if (!(Test-Path -LiteralPath $directory)) { New-Item -ItemType Directory -Path $directory -Force | Out-Null }
            [IO.File]::Move($temporaryLink, $state.Path)
        } finally {
            $temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
            $resolvedDirectory = (Resolve-Path -LiteralPath $temporaryDirectory).Path
            if (!$resolvedDirectory.StartsWith($temporaryRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Shortcut staging cleanup escaped temp directory' }
            $items = @(Get-ChildItem -LiteralPath $temporaryDirectory -Force)
            if ((Get-Item -LiteralPath $temporaryDirectory -Force).Attributes -band [IO.FileAttributes]::ReparsePoint -or
                @($items | Where-Object { $_.Name -ne 'ClipToMd.lnk' -or $_.PSIsContainer -or
                    ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) }).Count) {
                throw "Unexpected shortcut staging contents; preserved: $temporaryDirectory"
            }
            Remove-Item -LiteralPath $temporaryDirectory -Recurse -ErrorAction Stop
            if (Test-Path -LiteralPath $temporaryDirectory) { throw 'Shortcut staging cleanup failed' }
        }
    }
    $state = Get-ClipToMdStartMenuShortcutState -ExecutablePath $ExecutablePath
    if (!$state.Exists) { throw 'Start Menu shortcut was not created' }
    Write-Output "Start Menu shortcut ready: $($state.Path)"
}
