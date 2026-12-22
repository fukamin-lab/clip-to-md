param([string]$PackagePath = (Join-Path $PSScriptRoot '../dist/clip-to-md-win.zip'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Get-StreamHash($Stream) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { ([BitConverter]::ToString($sha.ComputeHash($Stream))).Replace('-', '') }
    finally { $sha.Dispose() }
}
function Read-Entry($Entry) {
    $reader = [IO.StreamReader]::new($Entry.Open(), [Text.Encoding]::UTF8)
    try { $reader.ReadToEnd() } finally { $reader.Dispose() }
}
function Normalize-EntryName([string]$Name) {
    $name = $Name.Replace('\', '/')
    if ($name -match '^/|:|(^|/)\.\.?(/|$)' -or $name -match '//') { throw "Unsafe package path: $Name" }
    return $name
}
$package = (Resolve-Path -LiteralPath $PackagePath).Path
$sidecar = (Get-Content -LiteralPath "$package.sha256" -Raw).Trim()
if ($sidecar -notmatch '^([A-Fa-f0-9]{64})  (.+)$') { throw 'Invalid ZIP checksum sidecar' }
$expected = $Matches[1]
if ($Matches[2] -ne [IO.Path]::GetFileName($package)) { throw 'Wrong filename in ZIP checksum sidecar' }
$stream = [IO.File]::OpenRead($package)
try { if ((Get-StreamHash $stream) -ne $expected) { throw 'ZIP checksum mismatch' } }
finally { $stream.Dispose() }
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $files = @{}
    foreach ($entry in $zip.Entries) {
        $name = Normalize-EntryName $entry.FullName
        if ($name.EndsWith('/')) { continue }
        if ($files.ContainsKey($name)) { throw "Duplicate package entry: $name" }
        $files[$name] = $entry
    }
    $required = @('README.txt', 'README.md', 'WORKLOG.md', 'LICENSE',
        'docs/ACCEPTANCE_TEST.md', 'docs/ARM64-verification.md',
        'win-x64/clip-to-md.exe', 'win-arm64/clip-to-md.exe', 'install.cmd', 'install.ps1',
        'uninstall.cmd', 'uninstall.ps1', 'start-menu-shortcut.ps1', 'check-arch.cmd', 'check-arch.ps1', 'SHA256SUMS.txt',
        'third_party/dotnet/README.md', 'third_party/dotnet/NETCoreApp-MIT.txt',
        'third_party/dotnet/NETCoreApp-THIRD-PARTY-NOTICES.txt',
        'third_party/dotnet/WindowsDesktop-MIT.txt', 'third_party/dotnet/NET-LIBRARY-LICENSE.txt')
    foreach ($name in $required) {
        if (!$files.ContainsKey($name) -or $files[$name].Length -eq 0) { throw "Required file missing or empty: $name" }
    }
    $listed = @{}
    foreach ($line in (Read-Entry $files['SHA256SUMS.txt']) -split '\r?\n') {
        if (!$line.Trim()) { continue }
        if ($line -notmatch '^([a-fA-F0-9]{64})  (.+)$') { throw 'Malformed hash manifest line' }
        $hash = $Matches[1]
        $name = Normalize-EntryName $Matches[2]
        if ($name -eq 'SHA256SUMS.txt' -or $listed.ContainsKey($name)) { throw "Duplicate/self manifest entry: $name" }
        if (!$files.ContainsKey($name)) { throw "Manifest file missing: $name" }
        $listed[$name] = $true
        $stream = $files[$name].Open()
        try { if ((Get-StreamHash $stream) -ne $hash) { throw "File checksum mismatch: $name" } }
        finally { $stream.Dispose() }
    }
    if ($listed.Count -ne $files.Count - 1) { throw 'Package contains files not covered by SHA256SUMS.txt' }
    foreach ($arch in @(@('win-x64', 0x8664), @('win-arm64', 0xAA64))) {
        $stream = $files["$($arch[0])/clip-to-md.exe"].Open()
        $buffer = [IO.MemoryStream]::new()
        try {
            $stream.CopyTo($buffer)
            $bytes = $buffer.ToArray()
            if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) { throw 'Invalid executable header' }
            $offset = [BitConverter]::ToInt32($bytes, 0x3C)
            if ($offset -lt 64 -or $offset -gt $bytes.Length - 6) { throw 'Invalid PE offset' }
            if ([BitConverter]::ToUInt32($bytes, $offset) -ne 0x4550 -or
                [BitConverter]::ToUInt16($bytes, $offset + 4) -ne $arch[1]) { throw "Wrong PE architecture: $($arch[0])" }
        } finally { $stream.Dispose(); $buffer.Dispose() }
    }
    # Validate relative Markdown file links without extracting or executing the package.
    foreach ($name in @($files.Keys | Where-Object { $_.EndsWith('.md') })) {
        $body = Read-Entry $files[$name]
        foreach ($match in [regex]::Matches($body, '\]\(([^)]+)\)')) {
            $target = $match.Groups[1].Value
            if ($target -match '^(https?://|#)') { continue }
            $base = [Uri]::new("https://package.invalid/$name")
            $uri = [Uri]::new($base, $target)
            $relative = [Uri]::UnescapeDataString($uri.AbsolutePath.TrimStart('/'))
            if (!$files.ContainsKey($relative)) { throw "Broken package link in ${name}: $target" }
        }
    }
    Write-Output "PACKAGE PASS: $($files.Count) files; $($listed.Count) hashes; x64/ARM64 PE; notices; relative links; ZIP sidecar"
} finally { $zip.Dispose() }
