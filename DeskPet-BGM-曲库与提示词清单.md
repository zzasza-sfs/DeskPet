# DeskPet 小窝世界 · 背景音乐曲库与 Gemini 提示词清单

本文档记录通过 **Gemini 音乐创作功能（纯音乐模式）** 为 DeskPet 小窝世界定制的 **13 首纯器乐背景音乐**（首批 9 首场景/状态曲 + 第二批 4 首早/中/晚/夜时段纯音乐），以及一键导入和切歌规则说明。

---

## 一、已完成生成的 7 首曲目（已保存在你的 Gemini 对话与左侧「库」）

在 Gemini 网页版中点击每张音乐卡片右上角的 **下载音乐作品 → 纯音频 · MP3 音轨**，下载到默认目录（`D:\下载\`）后，在项目根目录运行：

```powershell
python tools\import_gemini_bgm.py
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

---

## 二、待补齐的 6 首曲目提示词（待 Gemini 音乐额度刷新后生成）

> 使用方法：在 Gemini 网页版点「**发起新对话**」→ 底部「**上传和工具 → 音乐**」→ 人声选「**纯音乐**」→ 复制下方对应英文提示词生成，下载 MP3 后重命名为对应目标文件名放入 `Assets\bgm\`（或告诉我帮你自动继续跑完并归档）。

### 8. `bgm_store_browse.mp3` — 杂货铺 · 市集漫步（轻松市集 · 手风琴/木琴 + 复古轻电子）
```text
Create a purely instrumental background music track for browsing a charming pixel-art village general store beside a flowing creek, picking out fishing rods, vegetable seeds, and cozy wooden furniture. Instrumental only, strictly no vocals, no singing, no humming, no lyrics, no speech. Style: cheerful, cozy retro shop-theme video game BGM blending warm acoustic folk instruments with light vintage electronic synth charm. Tempo: bouncy 108 BPM, Key: B flat major. Instrumentation: lively accordion and wooden marimba melody, playful vintage lo-fi synth chords, bouncy plucked acoustic bass, crisp light percussion with delicate wooden clicks, and cheerful pizzicato strings. Mood: welcoming, quirky, bustling little village market, cozy, lighthearted, loop-friendly steady bounce.
```

### 9. `bgm_store_hot_deal.mp3` — 杂货铺 · 高价热卖狂欢（欢乐跃动 · 电子放克 + 切分钢琴 + 欢快铜管弦乐）
```text
Create a purely instrumental celebratory upbeat background music track for striking a huge jackpot deal at a pixel-art village shop, selling rare giant river fish and daily bonus high-price golden crops for piles of shining coins. Instrumental only, strictly no vocals, no singing, no humming, no lyrics, no speech. Style: funky, sparkling celebratory game shop jackpot BGM blending crisp electro-funk synth grooves with joyful piano and bright brass/strings. Tempo: energetic 124 BPM, Key: A major. Instrumentation: snappy syncopated acoustic piano and funky clavinet/synth stabs, groovy slap bassline, bright cheerful brass and string accent hits, shimmering coin-like bell synths, and lively tight funk drums. Mood: ecstatic, victorious, playful, rich jackpot celebration, uplifting, loop-friendly groove.
```

### 10. `bgm_time_morning.mp3` — 时段纯乐 · 晨光初晓（早晨 `06:00–10:59` · 清透钢琴 + 长笛 + 轻盈弦乐）
```text
Create a purely instrumental morning background music track for waking up in a sunlit pixel-art village with dewdrops, chirping breeze, and fresh golden dawn light. Instrumental only, strictly no vocals, no singing, no humming, no lyrics, no speech. Style: airy, refreshing Studio Ghibli and cozy indie game morning instrumental BGM. Tempo: bright gentle 98 BPM, Key: G major. Instrumentation: sparkling clear acoustic grand piano arpeggios, soaring gentle silver flute melody, warm light chamber strings, delicate acoustic guitar harmonics, and soft triangle shimmer. Mood: hopeful, crisp, fresh morning air, gentle optimism, uplifting and loop-friendly.
```

### 11. `bgm_time_noon.mp3` — 时段纯乐 · 暖阳午后（中午 `11:00–16:59` · 慵懒木吉他 + 电钢琴 + 轻快拨弦）
```text
Create a purely instrumental midday afternoon background music track for a bright, lazy sun-drenched afternoon in a cozy pixel-art countryside town with drifting white clouds. Instrumental only, strictly no vocals, no singing, no humming, no lyrics, no speech. Style: warm, breezy acoustic-electronic cozy life-sim daytime instrumental BGM. Tempo: relaxed 102 BPM, Key: F major. Instrumentation: sun-warmed fingerpicked acoustic guitar, mellow electric piano chords, playful plucked cello and violin harmonies, soft subtle synth bells, and gentle brushed percussion. Mood: sunny, carefree, breezy, bright comfort, peaceful midday warmth, loop-friendly.
```

### 12. `bgm_time_dusk.mp3` — 时段纯乐 · 琥珀黄昏（傍晚 `17:00–19:59` · 温暖大提琴 + 柔板钢琴 + 怀旧弦乐）
```text
Create a purely instrumental sunset dusk background music track for watching amber and rose twilight clouds drift over a quiet pixel-art hill lake and warm glowing cabin windows. Instrumental only, strictly no vocals, no singing, no humming, no lyrics, no speech. Style: lyrical, gently nostalgic sunset instrumental RPG and slice-of-life game BGM. Tempo: unhurried 78 BPM, Key: E flat major. Instrumentation: warm expressive solo cello and mellow viola, tender upright piano chords with soft reverb, delicate acoustic guitar swells, and subtle warm analog pad glow. Mood: golden-hour warmth, tender nostalgia, bittersweet serenity, poetic sunset reflection, loop-friendly.
```

### 13. `bgm_time_night.mp3` — 时段纯乐 · 星夜微澜（夜晚 `20:00–05:59` · 弱音钢琴 + 竖琴泛音 + 星光合成器）
```text
Create a purely instrumental late-night starry sky background music track for a peaceful pixel-art village bathed in moonlight, fireflies, and softly glowing bedroom lanterns. Instrumental only, strictly no vocals, no singing, no humming, no lyrics, no speech. Style: dreamy, soothing, gently nostalgic night-time cozy game lullaby instrumental BGM. Tempo: slow 66 BPM, Key: A minor to C major soft nocturnal harmony. Instrumentation: delicate muted felt piano melody, shimmering harp and celesta starlight accents, airy warm muted strings, and ultra-soft ambient electronic synth pad. Mood: tranquil, dreamy, softly wistful, healing calm, sleep-friendly nocturnal beauty, loop-friendly.
```

---

## 三、游戏内 BGM 播放与交互规则

- **操作栏快捷按钮「配乐♪」**（位于小窝窗口第二行功能栏右侧）：
  - **左键点击**：开启 / 静音背景音乐（持久化至 `settings.json`）
  - **右键点击**：立即随机切到下一首，并重新扫描 `Assets\bgm\`（热放入新 MP3 无需重启游戏）
  - **鼠标滚轮**：按 `±5%` 步进微调配乐音量（`5% ~ 100%`）
- **自动切歌优先级**：
  1. **钓鱼咬钩 / 控线搏鱼** → `0.35s` 极速平滑切入 `bgm_fishing_fight_urgent`；起鱼或脱钩后柔和淡回湖畔日常随机池。
  2. **菜园丰收 / 巨型变异**（一键收菜 ≥ 2 块或收获金品质/巨型瓜果）、**商店高价热卖**（卖出今日 1.4× 高价鲜蔬或大单 ≥ 40/45 币或稀有/传说河鱼）→ 立即切入对应欢庆曲持续约 28 秒后平滑淡回。
  3. **邻居串门**（小窝室内有访客互动）→ 平滑切入 `bgm_room_neighbor_party`。
  4. **深夜雨雪 / 桌宠睡觉 / 低落状态**（室内）→ 平滑切入 `bgm_room_nostalgic_night`。
  5. **日常状态** → 在当前场景曲与当前昼夜时段纯音乐候选池中**纯随机播放**，无缺失报错（未补齐的曲目会自动优雅回退到已有曲库）。
