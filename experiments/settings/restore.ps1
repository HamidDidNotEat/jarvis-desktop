# Puts every Windows setting back WITHOUT the app. Works with the PowerShell that is part of every Windows (5.1).
# It only needs the file "my-windows.json", in which the app saved the original values before its first change.
#   .\restore.ps1 -Folder <folder with my-windows.json>            shows what it would put back, changes nothing
#   .\restore.ps1 -Folder <folder with my-windows.json> -Do        puts everything back
param([Parameter(Mandatory)][string]$Folder, [switch]$Do,
      $User = [Microsoft.Win32.Registry]::CurrentUser, $Machine = [Microsoft.Win32.Registry]::LocalMachine)   # tests hand in a private file here
$ErrorActionPreference = 'Stop'
$file = Join-Path $Folder 'my-windows.json'
if (-not (Test-Path -LiteralPath $file)) { "Nothing to put back: $file does not exist."; return }
$saved = @(Get-Content -Raw -Encoding UTF8 -LiteralPath $file | ConvertFrom-Json | ForEach-Object { $_ })
[array]::Reverse($saved)

function Split-Place([string]$path) {
    $cut = $path.IndexOf('\'); $hive = $path.Substring(0, $cut)
    if ($hive -eq 'HKCU') { $root = $User } elseif ($hive -eq 'HKLM') { $root = $Machine } else { throw "This script never touches $hive" }
    [pscustomobject]@{ Root = $root; Sub = $path.Substring($cut + 1) }
}
function Read-Now($v) {
    $p = Split-Place $v.Path; $key = $p.Root.OpenSubKey($p.Sub)
    if ($null -eq $key) { return '(not set)' }
    try {
        if (@($key.GetValueNames()) -notcontains $v.Name) { return '(not set)' }
        $raw = $key.GetValue($v.Name, $null, 'DoNotExpandEnvironmentNames')
        switch ($key.GetValueKind($v.Name)) {
            'DWord'  { 'DWord ' + [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$raw), 0) }
            'QWord'  { 'QWord ' + [BitConverter]::ToUInt64([BitConverter]::GetBytes([long]$raw), 0) }
            'Binary' { 'Binary ' + ([BitConverter]::ToString($raw) -replace '-') }
            default  { "$_ " + ($raw -join "`0") }
        }
    } finally { $key.Dispose() }
}
function Set-Back($v) {
    $p = Split-Place $v.Path
    if ($v.Exists) {
        $data = @($v.Data)
        $raw = switch ($v.Kind) {
            'DWord'       { [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$data[0]), 0) }
            'QWord'       { [BitConverter]::ToInt64([BitConverter]::GetBytes([uint64]$data[0]), 0) }
            'Binary'      { $b = New-Object byte[] ($data[0].Length / 2); for ($i = 0; $i -lt $b.Length; $i++) { $b[$i] = [Convert]::ToByte($data[0].Substring($i * 2, 2), 16) }; , $b }
            'MultiString' { , [string[]]$data }
            default       { [string]$data[0] }
        }
        $key = $p.Root.CreateSubKey($p.Sub)
        try { $key.SetValue($v.Name, $raw, [Microsoft.Win32.RegistryValueKind]$v.Kind) } finally { $key.Dispose() }
        return
    }
    $key = $p.Root.OpenSubKey($p.Sub, $true)
    if ($null -ne $key) { try { $key.DeleteValue($v.Name, $false) } finally { $key.Dispose() } }
    # Also remove the keys the app had to create, as long as they are completely empty
    $at = $v.Path
    while ($at.Length -gt $v.KeyBase.Length -and $at -ne $v.KeyBase) {
        $q = Split-Place $at; $key = $q.Root.OpenSubKey($q.Sub)
        if ($null -ne $key) { $full = $key.ValueCount -gt 0 -or $key.SubKeyCount -gt 0; $key.Dispose(); if ($full) { break } }
        $q.Root.DeleteSubKey($q.Sub, $false)
        $at = $at.Substring(0, $at.LastIndexOf('\'))
    }
}

$back = 0; $refused = @()
foreach ($v in $saved) {
    $want = if ($v.Exists) { $v.Kind + ' ' + (@($v.Data) -join "`0") } else { '(not set)' }
    $now = Read-Now $v
    if ($now -ceq $want) { continue }
    if (-not $Do) { "  would put back {0}: {1} -> {2}" -f $v.Id, $now, $want; $back++; continue }
    try { Set-Back $v } catch { if ($_.Exception.GetBaseException() -isnot [UnauthorizedAccessException]) { throw }; $refused += $v.Id; continue }
    if ((Read-Now $v) -cne $want) { throw "$($v.Id) did not go back" }
    $back++
}
if ($Do) { "$back settings put back." } else { "$back settings differ from the saved state. Nothing was changed. Add -Do to put them back." }
if ($refused) { "Windows guards these and refused: $($refused -join ', ')" }
if ($Do -and $back) { 'Sign out and in once, so that every part of Windows reads the old values again.' }
