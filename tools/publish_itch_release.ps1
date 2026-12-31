param(
    [string]$Version = "1.0.10"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$RelDir = Join-Path (Split-Path -Parent $ProjectRoot) "DeskPet-Releases"
$OutDir = Join-Path $RelDir "DeskPet-v$Version-win-x64-itch"
$ZipPath = Join-Path $RelDir "DeskPet-v$Version-win-x64-itch.zip"

New-Item -ItemType Directory -Path $RelDir -Force | Out-Null

Write-Host "[1/4] Cleaning previous itch.io publish folder..."
if (Test-Path $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
if (Test-Path $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }

Write-Host "[2/4] Publishing DeskPet v$Version self-contained win-x64 for itch.io..."
Push-Location $ProjectRoot
try {
    dotnet publish DeskPet.csproj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=false -p:PublishReadyToRun=false `
        -p:DebugType=None -p:DebugSymbols=false `
        -o $OutDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
}
finally {
    Pop-Location
}

Write-Host "[3/4] Purging any dev/save artifacts and writing player README..."
Get-ChildItem -LiteralPath $OutDir -Recurse -File | Where-Object {
    $_.Extension -in @('.pdb', '.log') `
    -or $_.Name -like 'snapshot_*.png' `
    -or $_.Name -in @('stats.json', 'settings.json', 'room.json', 'custom_painting.png', 'closed.flag')
} | Remove-Item -Force -ErrorAction SilentlyContinue

$readme = @"
DeskPet 桌宠 v$Version (Windows 64-bit 绿色免安装版 / Standalone)
============================================================

【启动方式 / How to Play】
1. 请将整个压缩包完整解压到任意文件夹（不要直接在压缩包内双击）。
2. 双击 DeskPet.exe 即可运行（已内置完整运行环境，无需额外安装 .NET）。

【全新独立存档 / Fresh Player Save】
- 本发布包不含任何预设或作者本地存档、不含任何个人 API 密钥。
- 首次启动会在当前电脑的 %AppData%\DeskPet\ 下自动创建属于你的全新存档。
- 可在「偏好设置 -> 存档灾备与迁移」随时导出/导入存档备份，或删除 %AppData%\DeskPet 重开新档。

【基础操作速查】
- 鼠标悬停桌宠约 2 秒：弹出 Galgame 对话框（默认内置离线对话，右上角可选填个人 AI API）。
- 左键轻点 / 摸头 / 拖拽文件到桌宠身上：互动、喂食、清理回收站文件赚金币。
- 右键桌宠：打开状态面板与全部功能菜单（小卖部、像素小窝、番茄钟、打工、探险、设置等）。
- 快捷栏「玩具盒」：像素弹力球、2D 全向激光笔（右键或按 Esc 随时结束）、纸飞机。
- 像素小窝：支持三层扩建、自由装修、室内掌勺下厨（金色区间点按/空格收火）、出门田园种菜、山丘清溪湖垂钓、村口老林叔杂货铺，以及四季昼夜光影与 13 首原创纯音乐 BGM。
"@
Set-Content -LiteralPath (Join-Path $OutDir "使用说明-README.txt") -Value $readme -Encoding UTF8

Write-Host "[4/4] Creating clean itch.io distribution zip..."
Compress-Archive -Path (Join-Path $OutDir "*") -DestinationPath $ZipPath -Force

$zipInfo = Get-Item -LiteralPath $ZipPath
Write-Host ("Done! itch.io release zip ready: {0} ({1:N2} MB)" -f $zipInfo.FullName, ($zipInfo.Length / 1MB))
