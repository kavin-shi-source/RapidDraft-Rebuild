# Run the packaged file removal logic against temporary data only.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ("3ad-uninstall-" + [guid]::NewGuid().ToString("N"))
$maxRoot = Join-Path $root 'max'
$dir = Join-Path $maxRoot 'scripts\RapidDraft'
try {
    New-Item -Type Directory -Path $dir -Force | Out-Null
    $script = Join-Path $root 'Uninstall.ps1'
    Copy-Item (Join-Path $PSScriptRoot '..\deploy\Uninstall.ps1') $script
    $files = @('owned.ms','edited.pat','locked.ms') | ForEach-Object { Join-Path $dir $_ }
    foreach ($extra in 'plugins\RapidDraft.dlu','scripts\startup\RapidDraft.ms') {
        $path = Join-Path $maxRoot $extra
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
        $files += $path
    }
    $hashes = @{}
    foreach ($file in $files) {
        [IO.File]::WriteAllText($file, 'installed')
        $hashes[$file] = (Get-FileHash -LiteralPath $file).Hash
    }
    $user = Join-Path $dir 'work.rdproj'
    [IO.File]::WriteAllText($user, 'user')
    [IO.File]::WriteAllText($files[1], 'edited')
    $manifest = Join-Path $root 'install-manifest.json'
    @{ Product='RapidDraft'; Installations=@(@{
        Year='2026'; MaxRoot=$maxRoot; ScriptFolderName='RapidDraft'; Files=$files; Sha256=$hashes
    }) } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifest -Encoding UTF8
    $handle = [IO.File]::Open($files[2], 'Open', 'ReadWrite', 'None')
    $failed = $false
    try { & $script -FilesOnly } catch { $failed = $true } finally { $handle.Dispose() }
    if (!$failed -or !(Test-Path -LiteralPath $manifest)) { throw 'Locked file did not leave a retryable manifest' }
    & $script -FilesOnly
    if ([IO.File]::Exists($files[0]) -or [IO.File]::Exists($files[2])) { throw 'Owned file not removed' }
    if ([IO.File]::ReadAllText($user) -ne 'user' -or [IO.File]::ReadAllText($files[1]) -ne 'edited') {
        throw 'Unmanaged or modified content was lost'
    }
    if ([IO.File]::Exists($files[3]) -or [IO.File]::Exists($files[4])) { throw 'Plugin or startup file survived' }
    Write-Host 'Isolated PowerShell uninstall and locked-file retry verified'
}
finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
