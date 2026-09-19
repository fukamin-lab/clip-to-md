# RC3 package integrity + reference verification (dev harness).
$ErrorActionPreference = 'Stop'
function Get-Sha256Hex([string]$Path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        return ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($Path)))).Replace('-', '')
    }
    finally {
        $sha.Dispose()
    }
}
$tmp = Join-Path $env:TEMP 'MdSaveRc3Verify'
if (Test-Path $tmp) { Remove-Item -Recurse -Force $tmp }
Expand-Archive 'dist\MdSave-RC3-win.zip' $tmp

Write-Host '=== extracted files ==='
Get-ChildItem $tmp -Recurse -File | ForEach-Object {
    Write-Host ('  ' + $_.FullName.Substring($tmp.Length + 1))
}

Write-Host '=== SHA256SUMS verification ==='
$sums = Get-Content (Join-Path $tmp 'SHA256SUMS.txt') -Encoding UTF8 | Where-Object { $_ -match '\S' }
$fail = 0
foreach ($line in $sums) {
    $idx = $line.IndexOf('  ')
    if ($idx -lt 0) { Write-Host "BAD LINE: $line"; $fail++; continue }
    $hash = $line.Substring(0, $idx).Trim()
    $rel = $line.Substring($idx + 2).Trim()
    $f = Join-Path $tmp $rel
    if (-not (Test-Path -LiteralPath $f)) { Write-Host "MISSING: $rel"; $fail++; continue }
    $actual = Get-Sha256Hex $f
    if ($actual -ne $hash) { Write-Host "MISMATCH: $rel"; $fail++ }
}
Write-Host ("verified: {0} entries, mismatches: {1}" -f @($sums).Count, $fail)

Write-Host '=== required files present ==='
$required = @(
    'README.txt', 'README.md', 'WORKLOG.md',
    'docs\ACCEPTANCE_TEST.md', 'docs\ARM64-verification.md',
    'win-x64\MdSave.exe', 'win-arm64\MdSave.exe',
    'install.cmd', 'uninstall.cmd', 'check-arch.cmd', 'check-arch.ps1',
    'SHA256SUMS.txt'
)
$missing = 0
foreach ($r in $required) {
    if (-not (Test-Path (Join-Path $tmp $r))) { Write-Host "MISSING: $r"; $missing++ }
}
Write-Host "missing: $missing / $($required.Count)"

Write-Host '=== README reference check ==='
# README.txt / README.md must not point to files that do not exist in the
# package. Check explicit relative references we document.
$refs = @('install.cmd','uninstall.cmd','check-arch.cmd','check-arch.ps1',
          'README.md','WORKLOG.md','docs\ACCEPTANCE_TEST.md','docs\ARM64-verification.md')
$badRefs = 0
foreach ($doc in @((Join-Path $tmp 'README.txt'), (Join-Path $tmp 'README.md'))) {
    $text = [IO.File]::ReadAllText($doc)
    foreach ($ref in $refs) {
        $name = [IO.Path]::GetFileName($ref)
        if ($text -match [regex]::Escape($name)) {
            if (-not (Test-Path (Join-Path $tmp $ref))) {
                Write-Host "DANGLING REF: '$name' mentioned in $(Split-Path $doc -Leaf)"
                $badRefs++
            }
        }
    }
}
Write-Host "dangling references: $badRefs"

Write-Host '=== acceptance columns still NOT RUN ==='
$at = Get-Content (Join-Path $tmp 'docs\ACCEPTANCE_TEST.md') -Encoding UTF8 -Raw
# Scope: only the A..J Owner tables (before the Ox dev-verification section).
$aIdx = $at.IndexOf('## A.')
$oxIdx = $at.IndexOf('## Ox')
if ($aIdx -lt 0 -or $oxIdx -lt 0 -or $aIdx -ge $oxIdx) { Write-Host 'section markers not found'; exit 1 }
$ownerPart = $at.Substring($aIdx, $oxIdx - $aIdx)
$passMarks = ([regex]::Matches($ownerPart, '\|\s*PASS\s*\|')).Count
$notRun = ([regex]::Matches($ownerPart, 'NOT RUN')).Count
Write-Host "Owner A-J: PASS marks: $passMarks (expect 0), NOT RUN mentions: $notRun"

if ($fail -eq 0 -and $missing -eq 0 -and $badRefs -eq 0 -and $passMarks -eq 0) {
    Write-Host 'RC3 VERIFY: ALL OK'
    exit 0
}
exit 1
