# Shared by install/uninstall and by shortcut-only repairs of an existing install.
function Get-RunValueOrNull {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Name
    )
    # Get-ItemPropertyValue throws a terminating error for a missing
    # value on some PowerShell builds; treat that as "absent".
    try { return Get-ItemPropertyValue -LiteralPath $Path -Name $Name -ErrorAction Stop }
    catch { return $null }
}

function Get-ClipToMdStartMenuShortcutState {
    param(
        [Parameter(Mandatory = $true)][string]$ExecutablePath,
        [string]$Name = 'ClipToMd.lnk'
    )
    if ([string]::IsNullOrWhiteSpace($env:APPDATA)) { throw 'APPDATA is unavailable' }
    $target = [IO.Path]::GetFullPath($ExecutablePath)
    $shortcutPath = [IO.Path]::GetFullPath((Join-Path $env:APPDATA "Microsoft/Windows/Start Menu/Programs/$Name"))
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
        # Ours: the target matches and the arguments are one of the forms
        # this product writes itself ('' for resident/settings, '--capture'
        # for on-demand). Anything else is preserved.
        if ([string]::IsNullOrWhiteSpace($link.TargetPath) -or
            ![IO.Path]::GetFullPath($link.TargetPath).Equals($target, [StringComparison]::OrdinalIgnoreCase) -or
            ($link.Arguments -ne '' -and $link.Arguments -ne '--capture')) {
            throw 'Start Menu shortcut points to another target or has foreign arguments; it was preserved'
        }
    }
    return [pscustomobject]@{ Path = $shortcutPath; Target = $target; Exists = $exists }
}

function Install-ClipToMdStartMenuShortcut {
    param(
        [Parameter(Mandatory = $true)][string]$ExecutablePath,
        [string]$Name = 'ClipToMd.lnk',
        [string]$Arguments = '',
        [string]$Hotkey = '',
        [string]$Description = 'ClipToMd'
    )
    $state = Get-ClipToMdStartMenuShortcutState -ExecutablePath $ExecutablePath -Name $Name
    if ($state.Exists) {
        # When the shortcut key changes, delete the file and let the
        # create path below write a fresh link. Editing a .lnk in place
        # does not release Explorer's shell hotkey registration for the
        # old key; the registration only goes away with the file.
        $normalizeHk = { param($s) if ($null -eq $s) { '' } else { (($s -split '\+') | ForEach-Object { $_.Trim().ToLower() } | Sort-Object) -join '+' } }
        $shellPeek = New-Object -ComObject WScript.Shell
        $existingLink = $shellPeek.CreateShortcut($state.Path)
        if ((& $normalizeHk $existingLink.Hotkey) -ne (& $normalizeHk $Hotkey)) {
            Remove-Item -LiteralPath $state.Path -Force -ErrorAction Stop
            $state = Get-ClipToMdStartMenuShortcutState -ExecutablePath $ExecutablePath -Name $Name
        }
    }
    if (!$state.Exists) {
        # Stage outside the Start Menu, then move without replacing an existing link.
        $temporaryDirectory = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) ('ClipToMdShortcut-' + [Guid]::NewGuid().ToString('N'))))
        if (Test-Path -LiteralPath $temporaryDirectory) { throw 'Shortcut staging directory already exists' }
        New-Item -ItemType Directory -Path $temporaryDirectory -ErrorAction Stop | Out-Null
        try {
            $temporaryLink = Join-Path $temporaryDirectory $Name
            $shell = New-Object -ComObject WScript.Shell
            $link = $shell.CreateShortcut($temporaryLink)
            $link.TargetPath = $state.Target
            $link.Arguments = $Arguments
            $link.WorkingDirectory = [IO.Path]::GetDirectoryName($state.Target)
            $link.IconLocation = $state.Target + ',0'
            $link.Description = $Description
            if ($Hotkey -ne '') { $link.Hotkey = $Hotkey }
            $link.Save()
            $saved = $shell.CreateShortcut($temporaryLink)
            if (!$saved.TargetPath.Equals($state.Target, [StringComparison]::OrdinalIgnoreCase) -or $saved.Arguments -ne $Arguments) {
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
                @($items | Where-Object { $_.Name -ne $Name -or $_.PSIsContainer -or
                    ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) }).Count) {
                throw "Unexpected shortcut staging contents; preserved: $temporaryDirectory"
            }
            Remove-Item -LiteralPath $temporaryDirectory -Recurse -ErrorAction Stop
            if (Test-Path -LiteralPath $temporaryDirectory) { throw 'Shortcut staging cleanup failed' }
        }
    } else {
        # Ours already: adjust only the launch contract (arguments and
        # shortcut key), and only when they actually differ, so an
        # up-to-date shortcut is never rewritten.
        $shell = New-Object -ComObject WScript.Shell
        $link = $shell.CreateShortcut($state.Path)
        $normalize = { param($s) if ($null -eq $s) { '' } else { (($s -split '\+') | ForEach-Object { $_.Trim().ToLower() } | Sort-Object) -join '+' } }
        $changed = $false
        if ($link.Arguments -ne $Arguments) { $link.Arguments = $Arguments; $changed = $true }
        if ((& $normalize $link.Hotkey) -ne (& $normalize $Hotkey)) { $link.Hotkey = $Hotkey; $changed = $true }
        if ($changed) { $link.Save() }
    }
    $state = Get-ClipToMdStartMenuShortcutState -ExecutablePath $ExecutablePath -Name $Name
    if (!$state.Exists) { throw 'Start Menu shortcut was not created' }
    $shell = New-Object -ComObject WScript.Shell
    $saved = $shell.CreateShortcut($state.Path)
    if ($saved.Arguments -ne $Arguments) { throw 'Start Menu shortcut arguments readback mismatch' }
    if ($Hotkey -ne '') {
        $normalize = { param($s) if ($null -eq $s) { '' } else { (($s -split '\+') | ForEach-Object { $_.Trim().ToLower() } | Sort-Object) -join '+' } }
        if ((& $normalize $saved.Hotkey) -ne (& $normalize $Hotkey)) { throw 'Start Menu shortcut hotkey readback mismatch' }
    }
    Write-Output "Start Menu shortcut ready: $($state.Path)"
}
