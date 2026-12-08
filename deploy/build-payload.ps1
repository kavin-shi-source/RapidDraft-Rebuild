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

# Legacy icon strips are supported by macroScript icon: and usericons in 3ds Max.
Add-Type -AssemblyName System.Drawing
$iconDir = Join-Path $payload 'UserIcons'
New-Item -ItemType Directory -Force -Path $iconDir | Out-Null
$sourceIcon = [System.Drawing.Image]::FromFile((Join-Path $root 'deploy\max\3AD-icon.png'))
try {
    foreach ($size in @(16,24)) {
        $height = if ($size -eq 16) { 15 } else { 24 }
        $color = [System.Drawing.Bitmap]::new($size,$height,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
        $scaled = [System.Drawing.Bitmap]::new($sourceIcon,$size,$height)
        try {
            # Unpremultiplied RGB plus an actual 8-bit indexed alpha BMP.
            $alphaPath = Join-Path $iconDir "Kavin3AD_${size}a.bmp"
            $stride = [int]([Math]::Ceiling($size / 4.0) * 4)
            $offset = 14 + 40 + 256 * 4
            $bytes = $stride * $height
            $writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create($alphaPath))
            try {
                $writer.Write([UInt16]0x4d42)
                $writer.Write([UInt32]($offset + $bytes))
                $writer.Write([UInt32]0)
                $writer.Write([UInt32]$offset)
                $writer.Write([UInt32]40)
                $writer.Write([Int32]$size)
                $writer.Write([Int32]$height)
                $writer.Write([UInt16]1)
                $writer.Write([UInt16]8)
                $writer.Write([UInt32]0)
                $writer.Write([UInt32]$bytes)
                $writer.Write([Int32]0)
                $writer.Write([Int32]0)
                $writer.Write([UInt32]256)
                $writer.Write([UInt32]0)
                for ($i=0;$i -lt 256;$i++) {
                    $writer.Write([byte]$i);$writer.Write([byte]$i);$writer.Write([byte]$i);$writer.Write([byte]0)
                }
                for ($y=$height-1;$y -ge 0;$y--) {
                    for ($x=0;$x -lt $size;$x++) {
                        $pixel=$scaled.GetPixel($x,$y)
                        $color.SetPixel($x,$y,[System.Drawing.Color]::FromArgb($pixel.R,$pixel.G,$pixel.B))
                        $writer.Write([byte]$pixel.A)
                    }
                    for($x=$size;$x -lt $stride;$x++){$writer.Write([byte]0)}
                }
            } finally { $writer.Dispose() }
            $color.Save((Join-Path $iconDir "Kavin3AD_${size}i.bmp"),[System.Drawing.Imaging.ImageFormat]::Bmp)
        } finally { $color.Dispose(); $scaled.Dispose() }
    }
} finally { $sourceIcon.Dispose() }

Write-Host "payload 已生成：$payload"
Write-Host '注意：把 payload\ 放到 RapidDraft.Installer.exe 同目录后运行安装器。'
