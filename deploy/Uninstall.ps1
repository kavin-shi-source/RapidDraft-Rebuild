# Only remove unchanged, recorded files. Failures leave the manifest for retry.
param([switch]$FilesOnly)
$ErrorActionPreference = 'Stop'
$manifestFile = Join-Path $PSScriptRoot 'install-manifest.json'
$manifest = Get-Content -LiteralPath $manifestFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ($manifest.Product -ne 'RapidDraft' -or !$manifest.Installations) { throw 'Invalid install manifest' }

$files = @()
$folders = @()
foreach ($record in $manifest.Installations) {
    if ($record.Year -notmatch '^[0-9]{4}$' -or $record.MaxRoot -notmatch '^[A-Za-z]:[\\/]' -or
        $record.ScriptFolderName -ne 'RapidDraft') { throw 'Invalid installation root' }
    $scripts = [IO.Path]::GetFullPath((Join-Path $record.MaxRoot 'scripts\RapidDraft'))
    $folders += $scripts
    $roots = @($scripts)
    foreach ($lang in 'CHS','ENU') {
        $profileRoot = Join-Path $env:LOCALAPPDATA "Autodesk\3dsMax\$($record.Year) - 64bit\$lang"
        $roots += Join-Path $profileRoot 'usermacros'
        $roots += Join-Path $profileRoot 'usericons'
    }
    foreach ($file in $record.Files) {
        if (!$record.Sha256) { continue }
        $hash = $record.Sha256.PSObject.Properties[[string]$file]
        if (!$hash) { continue }
        $full = [IO.Path]::GetFullPath($file)
        if ($full -ne $file -or !($roots | Where-Object { $full.StartsWith($_ + '\', [StringComparison]::OrdinalIgnoreCase) })) {
            throw "Unexpected uninstall path: $file"
        }
        if (!(Test-Path -LiteralPath $full)) { continue }
        for ($part = $full; $part; $part = [IO.Path]::GetDirectoryName($part)) {
            if ([IO.File]::GetAttributes($part) -band [IO.FileAttributes]::ReparsePoint) { throw "Link in path: $part" }
        }
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $full).Hash -eq $hash.Value) { $files += $full }
    }
}
foreach ($file in ($files | Select-Object -Unique)) { [IO.File]::Delete($file) }
foreach ($dir in $folders) {
    if ([IO.Directory]::Exists($dir) -and !([IO.File]::GetAttributes($dir) -band [IO.FileAttributes]::ReparsePoint) -and
        ![IO.Directory]::GetFileSystemEntries($dir).Length) { [IO.Directory]::Delete($dir, $false) }
}
if ($FilesOnly) { return }
$key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\RapidDraft'
if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Force }
Remove-Item -LiteralPath $manifestFile -Force
