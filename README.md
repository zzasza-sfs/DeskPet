<div align="center">
  <img src="docs/screenshots/logo.png" width="128" height="128" alt="DeskPet Logo" />
  <h1>DeskPet — 像素奶蛙桌宠 & 四季田园像素小窝</h1>
  <p>
    <strong>一只常驻你 Windows 桌角的暖心 16-bit 像素生活伙伴</strong><br />
    桌面互动陪伴 · Galgame 对话 · 三层可扩建像素小窝 · 室内掌勺下厨 · 24 块田园菜园 · 山丘清溪湖垂钓 · 村口杂货铺 · 四季昼夜实时光影 · 13 首原创纯音乐 BGM
  </p>
  <p>
    <img src="https://img.shields.io/badge/Version-v1.0.10-E3B34A?style=flat-square" alt="Version v1.0.10" />
    <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6?style=flat-square&logo=windows" alt="Windows x64" />
    <img src="https://img.shields.io/badge/Framework-.NET%2010%20WPF-512BD4?style=flat-square&logo=dotnet" alt=".NET 10 WPF" />
    <img src="https://img.shields.io/badge/License-MIT-3DA639?style=flat-square" alt="MIT License" />
  </p>
</div>

---

## ✨ 实机宣传截图

### 四季 × 四时段动态户外世界（春樱 · 盛夏 · 金秋 · 暖冬）
> 实时同步系统月份与晨/昼/暮/夜真实光影，支持随时手动切换四季预览，并配备飘落樱瓣、秋枫落叶、冬雪、流动水波光晕与屋檐暖灯。

![DeskPet 四季户外全景展示](docs/screenshots/four_seasons_panorama.png)

### 核心玩法实机画面

| 像素小窝 · 邻里敲门做客 | 室内可视化掌勺下厨 · 金色火候收火 |
| :---: | :---: |
| ![像素小窝与邻里敲门](docs/screenshots/room_knock.png) | ![室内可视化做菜](docs/screenshots/indoor_kitchen.png) |
| **田园菜园 · 24 块阶梯菜地 & 实景路牌** | **山丘清溪湖 · 与邻居并肩抛竿垂钓** |
| ![冬季田园菜园](docs/screenshots/outdoor_yard_winter.png) | ![春季樱花清溪湖垂钓](docs/screenshots/outdoor_lake_spring.png) |
| **村口老林叔杂货铺 · 买卖与今日高价** | **湖畔垂钓行囊 · 渔具装备与同钓伙伴** |
| ![冬季村口杂货铺](docs/screenshots/outdoor_store_winter.png) | ![湖畔垂钓行囊](docs/screenshots/fishing_tackle_box.png) |

| 豪华扩建小窝与自由装修 | Galgame 视觉小说风对话框 & 桌面状态面板 |
| :---: | :---: |
| ![豪华扩建小窝](docs/screenshots/room_deluxe.png) | <img src="docs/screenshots/galgame_chat.png" alt="Galgame 对话框" /><br /><img src="docs/screenshots/desktop_menu.png" width="210" alt="桌面状态面板" /> |

---

## 🎮 完整玩法系统一览

### 1. 桌面智能陪伴与互动
- **自由 2D 漫游与窗口栖息**：桌宠可在桌面上下左右柔和漫游、自动避让前台窗口、跳上其他软件标题栏小憩；支持像素级透明点击穿透、精准同屏全屏检测（支持 OBS / Bandicam / EV 录屏等第三方录屏工具不误隐藏，并可在设置中自由开关）。
- **回收站文件投喂**：直接把不需要的文件拖拽到奶蛙身上，即可安全移入 Windows 回收站并喂饱奶蛙、赚取金币与亲密度，按文件类型触发不同风味台词。
- **桌面玩具盒 2.0**：内置 **像素弹力球**（物理弹跳+头球连击）、**2D 全向激光笔**（上下左右丝滑追逐红点，按 `Esc` 或右键随时结束）、**像素纸飞机** 与 **桌面举牌待办便签**。
- **听歌蹦迪 & 实时打字同步**：通过 WASAPI 音频回路实时感知电脑播放的音乐并同步蹦迪（低健康/低饱食进入伤心状态时自动安静休息）；打字时实时联动小动作节奏。
- **离线状态保底**：退出软件或电脑休眠再打开时，饱食/心情/健康状态条自动维持，不会因离线暴跌。

### 2. Galgame 对话系统与 AI 伴侣
- **悬停 2 秒自动弹出**：鼠标悬停在桌宠上约 2 秒自动在正下方弹出 Galgame 视觉小说风对话框（对话时奶蛙原地停步倾听，睡觉时不会打扰）。
- **双模式无缝切换**：右上角「模型设置」支持 **无模型本地离线对话** 与 **自定义 OpenAI 兼容 API 对话**（内置 DeepSeek / OpenAI / Kimi / Ollama 预设，支持保存多套模型配置一键切换）。
- **长期记忆 & 四象限成长人格**：支持 4 种性格模板（元气 / 傲娇 / 温柔 / 佛系），输入 `叫我XX`、`记住：...`、`便签：...`、`每天 10:30 提醒我喝水` 自动记忆与定时提醒；根据陪伴习惯动态演化成长称号。

### 3. 三层可扩建像素小窝 & 室内生态
- **自由装修与多层扩建**：支持从标准小窝扩建至全景大豪宅、最多建设 **1F / 2F / 3F 三层楼**，配备独立上下楼梯、1F 入户木门、墙纸与地板混搭、3 套布局方案、拖拽吸附、水平翻转（`R`）、同层前后调层（`[` / `]`）与撤销/重做（`Ctrl+Z` / `Ctrl+Y`）。
- **室内可视化掌勺下厨**：在灶台/备菜台旁亲自走位切配、点火翻炒、烤制 20 道河鲜与农家菜谱；在金色火候区间点击火候条/「完美收火！」或按 `Space`/`Enter` 即可锁出 **★金星特级料理**！
- **微气候 × 像素温室 × 黑胶唱机 × 街机扭蛋**：窗外昼夜实时天气 + 壁炉/风扇联动室内温湿度；内置 3 卡带复古街机（星辰接接乐 / 像素打砖块 / 8-bit 节拍敲敲乐）、盲盒扭蛋机、24 项荣耀成就馆、DIY 像素画装裱、宠物名片 PNG 导出与元旦窗外烟花。
- **23:00–07:00 规律作息 & 番茄钟白噪音**：深夜自动回床盖被睡觉恢复健康；番茄钟内置 4 轨程序化白噪音混音台（雨声 / 壁炉 / 咖啡馆 / 夏夜虫鸣）。

### 4. 四季田园户外世界（菜园 · 湖泊 · 杂货铺）
- **田园菜园（24 块嵌入式土地）**：借鉴经典农场节奏（最慢约 24 小时成熟），支持开垦土地、升级红土/黑土、升级洒水壶、施用普通/强效化肥、收获金品质与巨型变异瓜果，并与小窝共享「储物仓库」。
- **山丘清溪湖（24 种纯淡水河鱼图鉴）**：独立湖畔栈桥场景，真实物理弧线鱼竿与水面浮漂，配备 **湖畔垂钓行囊** 自由搭配钓竿、浮漂、鱼护/抄网、饵料与窝料；可邀请 6 位像素邻居（阿橘、咕咕、绒绒、阿九、布丁柴、刺球球）并肩同钓，触发巨物咬钩紧张控线搏鱼！
- **村口老林叔杂货铺**：多姿势手绘店主「老林叔」驻店，支持购买菜种/化肥/渔具/饵料/服饰/家具，以及按自定义数量出售鲜蔬、河鱼、探险宝物与闲置家具（含每日 1.4× 高价收购鲜蔬）。
- **邻里敲门做客**：6 位邻居会先在 1F 门口敲门申请拜访（可选择「开门迎接」或「婉拒」），并配有专属离开道别话术与门口信箱书信。

### 5. 13 首原创双轨平滑淡入淡出 BGM
- 内置双轨交叉淡入淡出 `BgmEngine`，支持小窝日常/深夜雨窗/邻里串门、菜园耕作/丰收欢庆、湖畔静水/巨物咬钩、杂货铺漫步/高价热卖与早中晚夜 4 时段纯音乐自动切换。
- 小窝右上角「**配乐♪**」按钮：**左键**开启/静音，**右键**随机切歌并热刷新曲库，**滚轮**步进调节音量（支持热放入自定义 `.mp3` / `.m4a` / `.wav` 到 `Assets/bgm/` 或 `%AppData%\DeskPet\bgm\`）。

---

## 🚀 下载与游玩（免安装绿色版）

> **无需安装 .NET 运行环境，解压即玩，每位玩家均拥有全新独立本地存档！**

1. 前往本仓库右侧 [**Releases**](../../releases) 下载最新发布的 `DeskPet-v1.0.10-win-x64-itch.zip`。
2. 将压缩包**完整解压**到任意英文或中文文件夹（请勿在压缩包内直接双击）。
3. 双击带有奶蛙图标的 `DeskPet.exe` 即可启动！

### 存档位置与备份迁移
- 本项目发布包**不包含任何开发者本地存档或 API 密钥**。
- 首次启动会自动在当前 Windows 用户的 `%AppData%\DeskPet\` 目录创建全新存档（`stats.json`、`settings.json`、`room.json`），并自动滚动保留最近 3 份灾备备份（`backups/`）。
- 可在 **偏好设置 → 存档灾备与迁移** 一键导出/导入 `.zip` 存档包，换机无忧。

---

## ⌨️ 常用快捷键与交互速查

| 场景 | 操作 / 快捷键 | 说明 |
| :--- | :--- | :--- |
| 桌面桌宠 | 鼠标悬停约 2 秒 | 弹出 Galgame 对话框 |
| 桌面桌宠 | 左键点击 / 摸头 / 拖拽文件 | 互动、抚摸、清理回收站文件赚金币 |
| 桌面桌宠 | 右键点击 | 打开完整状态面板与功能菜单 |
| 桌面激光笔 | `Esc` 或 鼠标右键 | 随时退出激光笔 2D 追逐模式 |
| 室内掌勺下厨 | 点击金色火候条 / `Space` / `Enter` | 锁定火候收火（金色区间出 ★金星特级） |
| 湖畔垂钓 | 点击湖面 / `Space` / `Enter` / 右键 | 抛竿、咬钩提竿控线、右键收竿 |
| 小窝装修模式 | `Ctrl+Z` / `Ctrl+Y` / `R` / `[` `]` / `Del` | 撤销、重做、翻转、调层、收回仓库 |
| 小窝配乐 | 左键 / 右键 / 滚轮（配乐♪按钮） | 开关静音 / 随机切歌并刷新 / 调节音量 |

---

## 🛠️ 从源码构建与二次开发

### 环境要求
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/)（支持 `net10.0-windows` WPF）

### 编译、运行与自动化自检

```powershell
# 1. 克隆仓库
git clone https://github.com/zzasza-sfs/DeskPet.git
cd DeskPet

# 2. 编译 Release 版本
dotnet build DeskPet.csproj -c Release

# 3. 运行隔离全量自动化自检（不污染本机 %AppData%\DeskPet 存档）
Start-Process -FilePath ".\bin\Release\net10.0-windows\DeskPet.exe" -ArgumentList "--selftest" -Wait -PassThru

# 4. 打包 Windows 64 位独立绿色发布包（输出至 ..\DeskPet-Releases\）
.\tools\publish_itch_release.bat 1.0.10
```

### 核心代码结构
- `MainWindow.*.cs` — 桌面主窗口、2D 平滑漫游、物理弹球/激光笔/纸飞机玩具、Galgame 对话、WASAPI 音频听歌联动、番茄钟与昼夜睡眠
- `RoomWindow.*.cs` — 三层像素小窝、A* 室内避障寻路、室内可视化厨房、24 块田园菜园、湖畔垂钓、老林叔杂货铺、邻里社交、街机扭蛋、成就陈列馆与 BGM 联动
- `BgmEngine.cs` / `SoundFx.cs` / `AmbientNoiseEngine.cs` — 双轨淡入淡出 BGM 引擎、8-bit 短音效与程序化 4 轨白噪音混音器
- `WeatherWindowRenderer.cs` / `WeatherService.cs` — 实时昼夜天气、四季映射与窗外动态像素云/雨/雪/烟花渲染器
- `PetStats.cs` / `RoomLayout.cs` / `FarmAndStorage.cs` / `FishingEngine.cs` / `SaveBackupManager.cs` — 数据模型与原子滚动备份持久化
- `Native.cs` — Win32 透明穿透、窗口标题栏栖息、精准同屏全屏检测（兼容第三方录屏工具）与全局键盘节拍感知

---

## 📄 开源协议

本项目基于 [MIT License](LICENSE) 开源，欢迎 Star、Fork、提交 Issue 或参与 PR 一起丰富像素奶蛙的世界！
