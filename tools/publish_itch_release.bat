@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0.."

set "VER=%~1"
if "%VER%"=="" set "VER=1.0.10"

set "REL_DIR=%~dp0..\..\DeskPet-Releases"
set "OUT_DIR=%REL_DIR%\DeskPet-v%VER%-win-x64-itch"
set "ZIP_PATH=%REL_DIR%\DeskPet-v%VER%-win-x64-itch.zip"

echo [1/4] Cleaning previous itch.io publish folder...
if exist "%OUT_DIR%" rd /s /q "%OUT_DIR%"
if exist "%ZIP_PATH%" del /f /q "%ZIP_PATH%"

echo [2/4] Publishing DeskPet v%VER% self-contained win-x64 for itch.io...
dotnet publish DeskPet.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishReadyToRun=false -p:DebugType=None -p:DebugSymbols=false -o "%OUT_DIR%"
if errorlevel 1 (
    echo Publish failed!
    exit /b 1
)

echo [3/4] Purging any dev/save artifacts and writing player README...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$out = '%OUT_DIR%';" ^
  "Get-ChildItem $out -Recurse -File | Where-Object { $_.Extension -in @('.pdb','.log') -or $_.Name -like 'snapshot_*.png' -or $_.Name -in @('stats.json','settings.json','room.json','custom_painting.png','closed.flag') } | Remove-Item -Force -ErrorAction SilentlyContinue;" ^
  "$readme = @'" ^
  "`r`nDeskPet 桌宠 v%VER% (Windows 64-bit 绿色免安装版 / Standalone)`r`n============================================================`r`n`r`n【启动方式 / How to Play】`r`n1. 请将整个压缩包完整解压到任意文件夹（不要直接在压缩包内双击）。`r`n2. 双击 DeskPet.exe 即可运行（已内置运行环境，无需额外安装 .NET）。`r`n`r`n【全新独立存档 / Fresh Player Save】`r`n- 本发布包不含任何预设或作者本地存档。`r`n- 首次启动会在当前电脑的 %AppData%\DeskPet\ 下自动创建属于你的全新存档。`r`n- 可在「偏好设置 -> 存档灾备与迁移」随时导出/导入存档备份，或删除 %AppData%\DeskPet 重开新档。`r`n`r`n【基础操作速查】`r`n- 鼠标悬停桌宠约 2 秒：弹出 Galgame 对话框（默认内置离线对话，右上角可选填个人 AI API）。`r`n- 左键轻点 / 摸头 / 拖拽文件到桌宠身上：互动、喂食、清理回收站文件赚金币。`r`n- 右键桌宠：打开状态面板与全部功能菜单（小卖部、像素小窝、番茄钟、打工、探险、设置等）。`r`n- 快捷栏「玩具盒」：像素弹力球、2D 全向激光笔（右键或按 Esc 随时结束）、纸飞机。`r`n- 像素小窝：支持三层扩建、自由装修、室内掌勺下厨（金色区间点按/空格收火）、出门田园种菜、山丘清溪湖垂钓、村口老林叔杂货铺，以及四季昼夜光影与 13 首原创纯音乐 BGM。`r`n'@; Set-Content -Path (Join-Path $out '使用说明-README.txt') -Value $readme.TrimStart() -Encoding UTF8"

echo [4/4] Creating clean itch.io distribution zip...
powershell -NoProfile -Command "Compress-Archive -Path '%OUT_DIR%\*' -DestinationPath '%ZIP_PATH%' -Force"
if errorlevel 1 (
    echo Zip creation failed!
    exit /b 1
)

echo Done! itch.io release zip ready at: %ZIP_PATH%
endlocal
