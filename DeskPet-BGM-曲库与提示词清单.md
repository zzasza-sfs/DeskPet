# DeskPet 小窝世界 · 13 首全状态背景音乐曲库与导入指南

本文档记录通过 **Gemini 音乐创作功能（纯音乐模式）** 为 DeskPet 小窝世界定制生成的 **全部 13 首纯器乐背景音乐**（首批 9 首场景/状态曲 + 第二批 4 首早/中/晚/夜昼夜时段纯音乐），以及一键导入和游戏内自动切歌规则。

---

## 一、全部 13 首曲目对照表（已全部在 Gemini 生成完毕）

在 Gemini 网页版中点击每张音乐卡片右上角的 **下载音乐作品 → 纯音频 · MP3 音轨** 保存到默认下载目录（`D:\下载\`）后，运行一键导入脚本：

```powershell
python C:\Users\xjx20\.gemini\antigravity\scratch\DeskPet\tools\import_gemini_bgm.py
```

脚本会自动按曲名匹配、重命名并同步复制到 `Assets\bgm\` 与已编译的 `bin\Debug` / `bin\Release` 目录。

| # | 游戏目标文件名 | 对应场景与状态 | Gemini 生成曲名（下载文件名） | 时长 | 所在 Gemini 对话 |
| :---: | :--- | :--- | :--- | :---: | :--- |
| 1 | `bgm_room_cozy_day.mp3` | 小窝 · 晴日暖居（日常温馨） | `SUNLIGHT ON THE RUG` (`Sunlight_On_The_Rug.mp3`) | 2:46 | [Cozy Pet Home BGM](https://gemini.google.com/app/7defffd6c91dec68) |
| 2 | `bgm_room_nostalgic_night.mp3` | 小窝 · 深夜灯火/雨雪/低落（怀念微伤） | `Tracing The Pane` (`Tracing_The_Pane.mp3`) | 2:57 | [Cozy Pet Home BGM](https://gemini.google.com/app/7defffd6c91dec68) |
| 3 | `bgm_room_neighbor_party.mp3` | 小窝 · 邻居串门时光（欢乐俏皮） | `PUDDING ON THE PORCH` (`Pudding_On_The_Porch.mp3`) | 2:41 | [Cozy Pet Home BGM](https://gemini.google.com/app/7defffd6c91dec68) |
| 4 | `bgm_farm_sunny_work.mp3` | 菜园 · 晨风耕作（清新明快） | `Morning In The Garden` (`Morning_In_The_Garden.mp3`) | 2:52 | [Pixel Garden BGM](https://gemini.google.com/app/3ce40af30b7c97ab) |
| 5 | `bgm_farm_harvest_joy.mp3` | 菜园 · 大丰收与巨型变异（欢庆雀跃） | `Golden Harvest Jubilee` (`Golden_Harvest_Jubilee.mp3`) | 2:53 | [Pixel Garden BGM](https://gemini.google.com/app/3ce40af30b7c97ab) |
| 6 | `bgm_fishing_idle.mp3` | 湖畔 · 静水候鱼（宁静悠远 · 微怀旧） | `LAST RIPPLE AT THE PIER` (`Last_Ripple_At_The_Pier.mp3`) | 2:57 | [Pixel Garden BGM](https://gemini.google.com/app/3ce40af30b7c97ab) |
| 7 | `bgm_fishing_fight_urgent.mp3` | 湖畔 · 巨物咬钩紧张搏鱼（紧急热血） | `TUG OF THE RIVER GIANT` (`Tug_Of_The_River_Giant.mp3`) | 3:01 | [Boss-Fish Battle Track](https://gemini.google.com/app/4dbacebdbe2391e3) |
| 8 | `bgm_store_browse.mp3` | 杂货铺 · 市集漫步（轻松市集） | `MARKET DAY WALTZ` (`Market_Day_Waltz.mp3`) | 2:39 | [Pixel Village Store BGM](https://gemini.google.com/app/d08008706ca8d512) |
| 9 | `bgm_store_hot_deal.mp3` | 杂货铺 · 高价热卖狂欢（欢乐跃动） | `Victory Lap At The Bazaar` (`Victory_Lap_At_The_Bazaar.mp3`) | 2:25 | [Pixel Village Store BGM](https://gemini.google.com/app/d08008706ca8d512) |
| 10 | `bgm_time_morning.mp3` | 时段纯乐 · 晨光初晓（早晨 `06:00–10:59`） | `Where The Dew Meets Dawn` (`Where_The_Dew_Meets_Dawn.mp3`) | 2:55 | [Pixel Village Store BGM](https://gemini.google.com/app/d08008706ca8d512) |
| 11 | `bgm_time_noon.mp3` | 时段纯乐 · 暖阳午后（中午 `11:00–16:59`） | `AFTERNOON IN THE ORCHARD` (`Afternoon_In_The_Orchard.mp3`) | 2:54 | [Sunny Pixel Countryside BGM](https://gemini.google.com/app/65770fe6cbeade9d) |
| 12 | `bgm_time_dusk.mp3` | 时段纯乐 · 琥珀黄昏（傍晚 `17:00–19:59`） | `AMBER WATERS AT DUSK` (`Amber_Waters_At_Dusk.mp3`) | 2:41 | [Sunny Pixel Countryside BGM](https://gemini.google.com/app/65770fe6cbeade9d) |
| 13 | `bgm_time_night.mp3` | 时段纯乐 · 星夜微澜（夜晚 `20:00–05:59`） | `LANTERNS AT MIDNIGHT` (`Lanterns_At_Midnight.mp3`) | 2:52 | [Sunny Pixel Countryside BGM](https://gemini.google.com/app/65770fe6cbeade9d) |

---

## 二、游戏内 BGM 播放与交互规则

- **操作栏快捷按钮「配乐♪」**（位于小窝窗口第二行功能栏右侧）：
  - **左键点击**：开启 / 静音背景音乐（持久化至 `settings.json`）
  - **右键点击**：立即随机切到下一首，并重新扫描 `Assets\bgm\`（新放入 MP3 无需重启游戏）
  - **鼠标滚轮**：按 `±5%` 步进微调配乐音量（`5% ~ 100%`）
- **自动切歌优先级**：
  1. **钓鱼咬钩 / 控线搏鱼** → `0.35s` 极速平滑切入 `bgm_fishing_fight_urgent`；起鱼或脱钩后柔和淡回湖畔日常随机池。
  2. **菜园丰收 / 巨型变异**（一键收菜 ≥ 2 块或收获金品质/巨型瓜果）、**商店高价热卖**（卖出今日 1.4× 高价鲜蔬或大单 ≥ 40/45 币或稀有/传说河鱼）→ 立即切入对应欢庆曲持续约 28 秒后平滑淡回。
  3. **邻居串门**（小窝室内有访客互动）→ 平滑切入 `bgm_room_neighbor_party`。
  4. **深夜雨雪 / 桌宠睡觉 / 低落状态**（室内）→ 平滑切入 `bgm_room_nostalgic_night`。
  5. **日常状态** → 在当前场景曲与当前昼夜时段纯音乐候选池中**纯随机播放**。
