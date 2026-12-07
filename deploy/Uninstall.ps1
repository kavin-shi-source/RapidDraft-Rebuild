# RapidDraft 卸载脚本（由安装器写入 %ProgramData%\RapidDraft\RapidDraft.Uninstall.ps1）
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath($PSScriptRoot)
$manifestFile = Join-Path $taskRoot 'install-manifest.json'

try {
    if (!(Test-Path -LiteralPath $manifestFile)) { throw '没有找到安装清单。' }
    $manifest = Get-Content -LiteralPath $manifestFile -Raw -Encoding UTF8 | ConvertFrom-Json

    foreach ($record in $manifest.Installations) {
        $folder = if ($record.ScriptFolderName) { [string]$record.ScriptFolderName } else { 'RapidDraft' }
        foreach ($file in $record.Files) {
            $full = [IO.Path]::GetFullPath([string]$file)
            if (Test-Path -LiteralPath $full) {
                try { Remove-Item -LiteralPath $full -Force -ErrorAction Stop } catch { }
            }
        }
        $scripts = Join-Path ([IO.Path]::GetFullPath([string]$record.MaxRoot)) "scripts\$folder"
        if (Test-Path -LiteralPath $scripts) {
            try { Remove-Item -LiteralPath $scripts -Recurse -Force -ErrorAction Stop } catch { }
        }
    }

    # 删除卸载注册项
    try { Remove-Item -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\RapidDraft' -Recurse -Force -ErrorAction Stop } catch { }

    # 删除清单自身（延迟到下次重启，若被占用）
    try { Remove-Item -LiteralPath $manifestFile -Force -ErrorAction Stop } catch { }
} catch {
    Write-Error $_
    exit 1
}
