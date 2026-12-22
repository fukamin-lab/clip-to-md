# Reads the PE header machine field of an executable.
# 0x8664 = x64 (AMD64), 0xAA64 = ARM64
param(
    [string]$Path = (Join-Path $env:LOCALAPPDATA 'Programs\ClipToMd\clip-to-md.exe')
)

if (-not (Test-Path -LiteralPath $Path)) {
    Write-Host "[ERROR] File not found: $Path"
    exit 1
}

try {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 0x40) { throw "file too small" }
    $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($peOffset -le 0 -or ($peOffset + 6) -gt $bytes.Length) { throw "invalid PE offset" }
    if ([Text.Encoding]::ASCII.GetString($bytes, $peOffset, 4) -ne "PE`0`0") { throw "PE signature not found" }
    $machine = [BitConverter]::ToUInt16($bytes, $peOffset + 4)

    Write-Host "File   : $Path"
    Write-Host ("Machine: 0x{0:X4}" -f $machine)
    switch ($machine) {
        0x8664 { Write-Host "Result : x64 (AMD64) native binary" }
        0xAA64 { Write-Host "Result : ARM64 native binary" }
        0x014C { Write-Host "Result : x86 (32-bit) binary" }
        default { Write-Host "Result : unknown architecture"; exit 2 }
    }
}
catch {
    Write-Host "[ERROR] Could not parse PE header: $($_.Exception.Message)"
    exit 1
}
