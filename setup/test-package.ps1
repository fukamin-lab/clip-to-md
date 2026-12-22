# Offline regression harness: synthetic packages and real shortcuts in a private
# temp directory only; no application, clipboard, real registry writes, or installed
# ClipToMd data are touched.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$repo = Split-Path $PSScriptRoot -Parent
$root = Join-Path ([IO.Path]::GetTempPath()) ('ClipToMdPackageTests-' + [Guid]::NewGuid().ToString('N'))
$package = Join-Path $root 'package'
New-Item -ItemType Directory -Path $package -Force | Out-Null
$originalLocal = $env:LOCALAPPDATA
$originalRoaming = $env:APPDATA
$failures = 0
$cases = 0
function Assert([bool]$Condition, [string]$Message) { if (!$Condition) { throw $Message } }
function Test-Case([string]$Name, [scriptblock]$Body) {
    $script:cases++
    try { & $Body; Write-Output "PASS $Name" }
    catch { $script:failures++; Write-Output "FAIL ${Name}: $_" }
}
function Expect-Failure([scriptblock]$Body) {
    $failed = $false
    try { & $Body | Out-Null } catch { $failed = $true }
    Assert $failed 'Expected rejection'
}
function Write-Zip {
    $zip = Join-Path $root ([Guid]::NewGuid().ToString('N') + '.zip')
    Get-ChildItem -LiteralPath $package -File -Recurse | Where-Object Name -ne SHA256SUMS.txt | ForEach-Object {
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName).Hash, $_.FullName.Substring($package.Length+1).Replace('\','/')
    } | Set-Content -LiteralPath (Join-Path $package 'SHA256SUMS.txt') -Encoding UTF8
    [IO.Compression.ZipFile]::CreateFromDirectory($package, $zip)
    '{0}  {1}' -f (Get-FileHash -LiteralPath $zip).Hash, [IO.Path]::GetFileName($zip) | Set-Content -LiteralPath "$zip.sha256"
    return $zip
}
try {
    foreach ($name in @('README.txt','README.md','WORKLOG.md','LICENSE','docs/ACCEPTANCE_TEST.md','docs/ARM64-verification.md',
        'install.cmd','uninstall.cmd','check-arch.cmd','check-arch.ps1','third_party/dotnet/README.md',
        'third_party/dotnet/NETCoreApp-MIT.txt','third_party/dotnet/NETCoreApp-THIRD-PARTY-NOTICES.txt',
        'third_party/dotnet/WindowsDesktop-MIT.txt','third_party/dotnet/NET-LIBRARY-LICENSE.txt')) {
        $file = Join-Path $package $name
        New-Item -ItemType Directory -Path (Split-Path $file -Parent) -Force | Out-Null
        'synthetic fixture' | Set-Content -LiteralPath $file
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'install.ps1') -Destination $package
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'uninstall.ps1') -Destination $package
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'start-menu-shortcut.ps1') -Destination $package
    # Shell shortcut serialization requires a complete PE image, not a 128-byte
    # header. Use a local system binary copy as inert fixture bytes; never execute
    # it. Patch only the machine field to exercise both installer architecture paths.
    $fixtureBytes = [IO.File]::ReadAllBytes((Join-Path $env:SystemRoot 'System32/notepad.exe'))
    $fixturePeOffset = [BitConverter]::ToInt32($fixtureBytes, 0x3C)
    foreach ($arch in @(@('win-x64',0x8664),@('win-arm64',0xAA64))) {
        New-Item -ItemType Directory -Path (Join-Path $package $arch[0]) | Out-Null
        $bytes = $fixtureBytes.Clone()
        [BitConverter]::GetBytes([uint16]$arch[1]).CopyTo($bytes,$fixturePeOffset + 4)
        [IO.File]::WriteAllBytes((Join-Path $package "$($arch[0])/clip-to-md.exe"),$bytes)
    }
    $verify = Join-Path $PSScriptRoot 'verify-package.ps1'
    Test-Case 'valid dual-architecture package' { & $verify -PackagePath (Write-Zip) }
    Test-Case 'missing notice rejected' {
        $file = Join-Path $package 'third_party/dotnet/WindowsDesktop-MIT.txt'
        $text = [IO.File]::ReadAllText($file)
        Remove-Item -LiteralPath $file
        try { Expect-Failure { & $verify -PackagePath (Write-Zip) } }
        finally { [IO.File]::WriteAllText($file,$text) }
    }
    Test-Case 'wrong architecture rejected' {
        $file = Join-Path $package 'win-arm64/clip-to-md.exe'
        $bytes = [IO.File]::ReadAllBytes($file)
        Copy-Item -LiteralPath (Join-Path $package 'win-x64/clip-to-md.exe') -Destination $file -Force
        try { Expect-Failure { & $verify -PackagePath (Write-Zip) } }
        finally { [IO.File]::WriteAllBytes($file,$bytes) }
    }
    Test-Case 'broken README link rejected' {
        $file = Join-Path $package 'README.md'
        '[missing](absent.md)' | Set-Content -LiteralPath $file
        try { Expect-Failure { & $verify -PackagePath (Write-Zip) } }
        finally { 'synthetic fixture' | Set-Content -LiteralPath $file }
    }
    foreach ($badEntry in @('unlisted.txt', '../escape.txt', 'README.md')) {
        Test-Case "unexpected ZIP entry rejected: $badEntry" {
            $zip = Write-Zip
            $archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Update)
            try { $archive.CreateEntry($badEntry) | Out-Null } finally { $archive.Dispose() }
            '{0}  {1}' -f (Get-FileHash -LiteralPath $zip).Hash, [IO.Path]::GetFileName($zip) | Set-Content -LiteralPath "$zip.sha256"
            Expect-Failure { & $verify -PackagePath $zip }
        }
    }
    Test-Case 'ZIP sidecar tampering rejected' {
        $zip = Write-Zip
        ('0'*64 + '  ' + [IO.Path]::GetFileName($zip)) | Set-Content -LiteralPath "$zip.sha256"
        Expect-Failure { & $verify -PackagePath $zip }
    }
    # Stub only OS effects; installer file copying, atomic replacement, hashing,
    # PE parsing and notice retention execute against this test-owned directory.
    $env:LOCALAPPDATA = Join-Path $root 'local'
    $env:APPDATA = Join-Path $root 'roaming'
    $testState = @{ RunValue = ''; Running = $false; Launches = 0 }
    function Get-ItemProperty { param($LiteralPath) @{ PROCESSOR_ARCHITECTURE = 'AMD64' } }
    function Get-Process { param($Name, $ErrorAction) if ($testState.Running) { @{ Id=1 } } }
    function New-Item {
        param($Path,$ItemType,[switch]$Force)
        if ($Path -like 'HKCU:*') { return }
        Microsoft.PowerShell.Management\New-Item -Path $Path -ItemType $ItemType -Force:$Force
    }
    function New-ItemProperty { param($LiteralPath,$Name,$Value,$PropertyType,[switch]$Force) $testState.RunValue=$Value }
    function Get-ItemPropertyValue { param($LiteralPath,$Name,$ErrorAction) $testState.RunValue }
    function Remove-ItemProperty { param($LiteralPath,$Name) $testState.RunValue = $null }
    function Start-Process { param($FilePath,$WindowStyle) $testState.Launches++ }
    $install = Join-Path $package 'install.ps1'
    $installed = Join-Path $env:LOCALAPPDATA 'Programs/ClipToMd/clip-to-md.exe'
    $shortcut = Join-Path $env:APPDATA 'Microsoft/Windows/Start Menu/Programs/ClipToMd.lnk'
    function Read-TestShortcut {
        $shell = New-Object -ComObject WScript.Shell
        return $shell.CreateShortcut($shortcut)
    }
    Test-Case 'check-only has no installation effects' {
        & $install -CheckOnly
        Assert (!(Test-Path -LiteralPath $installed)) 'CheckOnly wrote an executable'
        Assert (!(Test-Path -LiteralPath $shortcut)) 'CheckOnly created a Start Menu shortcut'
        Assert (!(Test-Path -LiteralPath $env:APPDATA)) 'CheckOnly created a roaming directory'
        Assert ($testState.Launches -eq 0 -and $testState.RunValue -eq '') 'CheckOnly performed OS effects'
    }
    Test-Case 'install retains notices and stable executable path' {
        & $install
        Assert ((Get-FileHash -LiteralPath $installed).Hash -eq (Get-FileHash -LiteralPath (Join-Path $package 'win-x64/clip-to-md.exe')).Hash) 'Installed hash mismatch'
        Assert (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'Programs/ClipToMd/third_party/dotnet/WindowsDesktop-MIT.txt')) 'Missing installed notice'
        Assert ($testState.RunValue -eq '') 'On-demand install registered autostart'
        Assert ($testState.Launches -eq 0) 'On-demand install launched the app'
        Assert (Test-Path -LiteralPath $shortcut -PathType Leaf) 'Start Menu shortcut missing'
        $link = Read-TestShortcut
        Assert ($link.TargetPath -eq [IO.Path]::GetFullPath($installed)) 'Start Menu target mismatch'
        Assert ($link.Arguments -eq '--capture') 'On-demand shortcut must launch a single capture'
        Assert ($link.Hotkey -eq 'Ctrl+M') 'On-demand shortcut key mismatch'
        Assert ($link.WorkingDirectory -eq [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($installed))) 'Start Menu working directory mismatch'
        Assert ($link.IconLocation -eq ([IO.Path]::GetFullPath($installed) + ',0')) 'Start Menu icon mismatch'
    }
    Test-Case 'resident mode in settings registers autostart and launches' {
        $settingsDir = Join-Path $env:APPDATA 'ClipToMd'
        New-Item -ItemType Directory -Path $settingsDir -Force | Out-Null
        '{"ResidentMode":true,"HotkeyModifiers":2,"HotkeyKey":77}' | Set-Content -LiteralPath (Join-Path $settingsDir 'settings.json')
        try {
            & $install
            Assert ($testState.RunValue -eq ('"'+$installed.Replace('/','\')+'"')) 'Resident autostart target mismatch'
            Assert ($testState.Launches -ge 1) 'Resident mode did not launch'
            $link = Read-TestShortcut
            Assert ($link.Arguments -eq '') 'Resident shortcut has arguments'
            Assert ($link.Hotkey -eq '') 'Resident shortcut has a shortcut key'
        } finally {
            Remove-Item -LiteralPath (Join-Path $settingsDir 'settings.json')
            # Restore the default on-demand state for the following cases.
            & $install | Out-Null
        }
    }
    Test-Case 'update preserves an existing matching shortcut' {
        $link = Read-TestShortcut
        $link.Description = 'owner description'
        $link.Save()
        $before = (Get-FileHash -LiteralPath $shortcut).Hash
        & $install
        Assert ((Get-FileHash -LiteralPath $shortcut).Hash -eq $before) 'Matching shortcut was rewritten'
    }
    Test-Case 'update repairs a missing shortcut' {
        Remove-Item -LiteralPath $shortcut
        & $install
        Assert (Test-Path -LiteralPath $shortcut -PathType Leaf) 'Missing shortcut was not repaired'
    }
    Test-Case 'foreign shortcut blocks install and check-only before changes' {
        $link = Read-TestShortcut
        $link.TargetPath = Join-Path $root 'owner.exe'
        $link.Save()
        $before = (Get-FileHash -LiteralPath $shortcut).Hash
        $exeBefore = (Get-FileHash -LiteralPath $installed).Hash
        $runBefore = $testState.RunValue
        $launchesBefore = $testState.Launches
        try {
            Expect-Failure { & $install }
            Expect-Failure { & $install -CheckOnly }
            Assert ((Get-FileHash -LiteralPath $shortcut).Hash -eq $before) 'Foreign shortcut changed'
            Assert ((Get-FileHash -LiteralPath $installed).Hash -eq $exeBefore) 'Foreign shortcut caused executable update'
            Assert ($testState.RunValue -eq $runBefore -and $testState.Launches -eq $launchesBefore) 'Foreign shortcut caused OS effects'
        } finally { $link.TargetPath = [IO.Path]::GetFullPath($installed); $link.Save() }
    }
    Test-Case 'shortcut directory collision preserves owner contents' {
        $linkBytes = [IO.File]::ReadAllBytes($shortcut)
        Remove-Item -LiteralPath $shortcut
        New-Item -ItemType Directory -Path $shortcut | Out-Null
        $ownerFile = Join-Path $shortcut 'notes.md'
        'owner notes' | Set-Content -LiteralPath $ownerFile
        try {
            Expect-Failure { & $install }
            Assert ((Get-Content -LiteralPath $ownerFile) -eq 'owner notes') 'Shortcut collision lost owner contents'
        } finally {
            Remove-Item -LiteralPath $ownerFile
            Remove-Item -LiteralPath $shortcut
            [IO.File]::WriteAllBytes($shortcut, $linkBytes)
        }
    }
    Test-Case 'license directory collision cannot overwrite nested owner file' {
        $licensePath = Join-Path (Split-Path $installed -Parent) 'LICENSE'
        Remove-Item -LiteralPath $licensePath
        New-Item -ItemType Directory -Path $licensePath | Out-Null
        $ownerFile = Join-Path $licensePath 'LICENSE'
        'owner data' | Set-Content -LiteralPath $ownerFile
        try {
            $rejected = $false
            try { & $install | Out-Null } catch { $rejected = $true }
            Assert ((Get-Content -LiteralPath $ownerFile) -eq 'owner data') 'Nested owner file was overwritten'
            Assert $rejected 'File/directory collision was accepted'
        } finally {
            Remove-Item -LiteralPath $ownerFile
            Remove-Item -LiteralPath $licensePath
        }
    }
    Test-Case 'running application prevents update' {
        $before = (Get-FileHash -LiteralPath $installed).Hash
        $testState.Running = $true
        try { Expect-Failure { & $install } }
        finally { $testState.Running = $false }
        Assert ((Get-FileHash -LiteralPath $installed).Hash -eq $before) 'Running application was overwritten'
    }
    Test-Case 'atomic update preserves unrelated settings' {
        $settings = Join-Path (Split-Path $installed -Parent) 'keep.txt'
        'keep' | Set-Content -LiteralPath $settings
        & $install arm64
        Assert ((Get-FileHash -LiteralPath $installed).Hash -eq (Get-FileHash -LiteralPath (Join-Path $package 'win-arm64/clip-to-md.exe')).Hash) 'Update hash mismatch'
        Assert ((Get-Content -LiteralPath $settings) -eq 'keep') 'Unrelated file changed'
        Assert ((Read-TestShortcut).TargetPath -eq [IO.Path]::GetFullPath($installed)) 'Update moved shortcut target'
    }
    $uninstall = Join-Path $package 'uninstall.ps1'
    Test-Case 'uninstall refuses a different autostart target' {
        $saved = $testState.RunValue
        $testState.RunValue = 'another-application.exe'
        try { Expect-Failure { & $uninstall } }
        finally { $testState.RunValue = $saved }
        Assert (Test-Path -LiteralPath $installed) 'Different target caused deletion'
    }
    foreach ($foreignTarget in @($true, $false)) {
        Test-Case "uninstall preserves changed shortcut (foreign target: $foreignTarget)" {
            $link = Read-TestShortcut
            if ($foreignTarget) { $link.TargetPath = Join-Path $root 'owner.exe' }
            else { $link.Arguments = '--owner-option' }
            $link.Save()
            $before = (Get-FileHash -LiteralPath $shortcut).Hash
            $runBefore = $testState.RunValue
            try {
                Expect-Failure { & $uninstall }
                Assert ((Get-FileHash -LiteralPath $shortcut).Hash -eq $before) 'Changed shortcut was deleted or rewritten'
                Assert (Test-Path -LiteralPath $installed) 'Changed shortcut caused executable deletion'
                Assert ($testState.RunValue -eq $runBefore) 'Changed shortcut caused autostart removal'
            } finally {
                $link.TargetPath = [IO.Path]::GetFullPath($installed)
                $link.Arguments = '--capture'
                $link.Save()
            }
        }
    }
    Test-Case 'read-only shortcut is not forcibly deleted' {
        $attributes = [IO.File]::GetAttributes($shortcut)
        [IO.File]::SetAttributes($shortcut, ($attributes -bor [IO.FileAttributes]::ReadOnly))
        $runBefore = $testState.RunValue
        try {
            Expect-Failure { & $uninstall }
            Assert (Test-Path -LiteralPath $shortcut) 'Read-only shortcut was forcibly deleted'
            Assert (Test-Path -LiteralPath $installed) 'Read-only shortcut caused executable deletion'
            Assert ($testState.RunValue -eq $runBefore) 'Read-only shortcut caused autostart removal'
        } finally { [IO.File]::SetAttributes($shortcut, $attributes) }
    }
    Test-Case 'uninstall preserves Markdown inside settings and installation' {
        $settingsDir = Join-Path $env:APPDATA 'ClipToMd'
        New-Item -ItemType Directory -Path $settingsDir -Force | Out-Null
        '{}' | Set-Content -LiteralPath (Join-Path $settingsDir 'settings.json')
        'owner notes' | Set-Content -LiteralPath (Join-Path $settingsDir 'notes.md')
        & $uninstall
        Assert (!(Test-Path -LiteralPath $installed)) 'Executable remains'
        Assert (!(Test-Path -LiteralPath $shortcut)) 'Start Menu shortcut remains'
        Assert (!(Test-Path -LiteralPath (Join-Path $settingsDir 'settings.json'))) 'Settings remain'
        Assert ((Get-Content -LiteralPath (Join-Path $settingsDir 'notes.md')) -eq 'owner notes') 'Markdown was lost'
        Assert ((Get-Content -LiteralPath (Join-Path (Split-Path $installed -Parent) 'keep.txt')) -eq 'keep') 'Unknown file was lost'
        Assert ($null -eq $testState.RunValue) 'Autostart remains'
    }
    Test-Case 'uninstall also accepts an already missing shortcut' {
        & $install
        Remove-Item -LiteralPath $shortcut
        & $uninstall
        Assert (!(Test-Path -LiteralPath $installed)) 'Executable remains without shortcut'
        Assert ($null -eq $testState.RunValue) 'Autostart remains without shortcut'
    }
} finally {
    $env:LOCALAPPDATA = $originalLocal
    $env:APPDATA = $originalRoaming
    $resolved = (Resolve-Path -LiteralPath $root).Path
    if (!$resolved.StartsWith([IO.Path]::GetTempPath(),[StringComparison]::OrdinalIgnoreCase)) { throw 'Cleanup escaped temp directory' }
    if (@(Get-ChildItem -LiteralPath $root -Force -Recurse | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Cleanup contains reparse points' }
    Remove-Item -LiteralPath $resolved -Recurse -ErrorAction Stop
    if (Test-Path -LiteralPath $resolved) { throw 'Test cleanup failed' }
}
Write-Output "Package/install harness: $($cases-$failures)/$cases PASS (registry/process effects stubbed; temp shortcuts real)"
if ($failures) { exit 1 }
