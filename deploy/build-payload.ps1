# 构建 payload 目录（供 RapidDraft.Installer 使用）
# 用法：pwsh -File deploy/build-payload.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$payload = Join-Path $root 'payload'
$scripts = Join-Path $payload 'Scripts\RapidDraft'

New-Item -ItemType Directory -Force -Path $scripts, (Join-Path $payload 'UserMacros'), (Join-Path $payload 'Startup') | Out-Null

Write-Host '发布 RapidDraft.App（自包含单文件）...'
dotnet publish (Join-Path $root 'src\RapidDraft.App\RapidDraft.App.csproj') `
    -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o $scripts
if ($LASTEXITCODE -ne 0) { throw 'App 发布失败。' }

Write-Host '发布 RapidDraft.Bridge.dll...'
dotnet publish (Join-Path $root 'src\RapidDraft.Bridge\RapidDraft.Bridge.csproj') `
    -c Release -o $scripts
if ($LASTEXITCODE -ne 0) { throw 'Bridge 发布失败。' }

Write-Host '复制 Max 脚本...'
Copy-Item (Join-Path $root 'deploy\max\RapidDraft.Main.ms') $scripts -Force
Copy-Item (Join-Path $root 'deploy\max\RapidDraft-RapidDraft.mcr') (Join-Path $payload 'UserMacros') -Force
Copy-Item (Join-Path $root 'deploy\Uninstall.ps1') $scripts -Force

Write-Host "payload 已生成：$payload"
Write-Host '注意：把 payload\ 放到 RapidDraft.Installer.exe 同目录后运行安装器。'
