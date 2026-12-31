using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private sealed class LivingParticle
    {
        public required UIElement Visual { get; init; }
        public double X, Y, Vx, Vy, Phase, Amp, RotSpeed;
        public RotateTransform? Rot;
    }

    private bool _storeSellMode; // false = 购买专柜, true = 售卖回收
    private int _storeSubTab;    // Buy: 0=菜种/化肥, 1=渔具/饵料, 2=服饰穿搭, 3=精选家具 | Sell: 0=卖鲜蔬, 1=卖河鱼, 2=卖宝物, 3=回收家具
    private string _appliedStoreBgKey = string.Empty;

    // Multi-pose Uncle Lin ("老林叔") — clean discrete pose switching (NO single-sprite squash/tilt!)
    private double _keeperAnimClock;
    private double _keeperWaveTimer;
    private double _keeperHappyTimer;
    private double _keeperBlinkClock = 2.8;
    private double _keeperBlinkRemain;

    // Living Store multi-layer ambience (flowing creek shimmer, drifting clouds, swaying lantern halos, seasonal particles!)
    private bool _storeLivingBuilt;
    private Image? _storeCreekImg;
    private int _storeShimmerFrame;
    private double _storeShimmerClock;
    private readonly List<(Image Img, double X, double Y, double Speed)> _storeClouds = new();
    private readonly List<Ellipse> _storeLanternHalos = new();
    private readonly List<LivingParticle> _storeSeasonParticles = new();
    private SeasonKind _storeBuiltParticleSeason = (SeasonKind)(-1);
    private SeasonKind _lastStoreGreetingSeason = (SeasonKind)(-1);

    internal string KeeperSpeechTextForTest => KeeperSpeechText?.Text ?? string.Empty;

    internal bool IsInStoreModeForTest => _inStoreMode;
    internal string AppliedStoreBgKeyForTest => _appliedStoreBgKey;
    internal void SetStoreModeForTest(bool open, bool sellMode = false, int tab = 0)
    {
        _storeSellMode = sellMode;
        _storeSubTab = Math.Clamp(tab, 0, 3);
        SetOutdoorScene(open ? OutdoorScene.Store : OutdoorScene.None);
    }

    private void SetStoreMode(bool open) => SetOutdoorScene(open ? OutdoorScene.Store : OutdoorScene.None);

    private void EnsureStoreLivingBuilt()
    {
        if (_storeLivingBuilt || StoreAmbientCanvas is null) return;
        _storeLivingBuilt = true;
        StoreAmbientCanvas.Children.Clear();
        _storeClouds.Clear();
        _storeLanternHalos.Clear();

        // 2 soft drifting sky clouds gliding across top sky
        for (var i = 0; i < 2; i++)
        {
            var cl = new Image
            {
                Width = 96 + i * 24, Height = 30, Stretch = Stretch.Uniform,
                Source = LoadCachedAsset("lake/cloud_puff.png"), Opacity = 0.52,
                IsHitTestVisible = false
            };
            var cx = 36.0 + i * 420.0;
            var cy = 6.0 + i * 10.0;
            Canvas.SetLeft(cl, cx);
            Canvas.SetTop(cl, cy);
            StoreAmbientCanvas.Children.Add(cl);
            _storeClouds.Add((cl, cx, cy, 4.5 + i * 2.2));
        }

        // Flowing animated left creek water highlight strip
        _storeCreekImg = new Image
        {
            Width = 148, Height = 90, Stretch = Stretch.Fill, Opacity = 0.78,
            Source = LoadCachedAsset("store/creek_shimmer_0.png"), IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_storeCreekImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_storeCreekImg, 0);
        Canvas.SetTop(_storeCreekImg, 156);
        StoreAmbientCanvas.Children.Add(_storeCreekImg);

        // Breathing warm porch lantern glow halos (left & right eaves + cozy overhead counter bulb illuminating Uncle Lin!)
        foreach (var (lx, ly, sz) in new[] { (104.0, 94.0, 54.0), (652.0, 94.0, 54.0), (378.0, 128.0, 120.0) })
        {
            var halo = new Ellipse
            {
                Width = sz, Height = sz, IsHitTestVisible = false, Opacity = 0.45,
                Fill = new RadialGradientBrush(Color.FromArgb(145, 255, 220, 120), Color.FromArgb(0, 255, 190, 80))
            };
            Canvas.SetLeft(halo, lx - sz * 0.5);
            Canvas.SetTop(halo, ly - sz * 0.5);
            StoreAmbientCanvas.Children.Add(halo);
            _storeLanternHalos.Add(halo);
        }
    }

    private void RebuildStoreSeasonParticles(SeasonKind season)
    {
        if (StoreFxCanvas is null || _storeBuiltParticleSeason == season) return;
        _storeBuiltParticleSeason = season;
        StoreFxCanvas.Children.Clear();
        _storeSeasonParticles.Clear();

        var count = season == SeasonKind.Winter ? 18 : 11;
        var spriteRel = season switch
        {
            SeasonKind.Spring => "yard/petal_pink.png",
            SeasonKind.Autumn => "yard/leaf_autumn.png",
            SeasonKind.Winter => "yard/snowflake.png",
            _ => null
        };

        for (var i = 0; i < count; i++)
        {
            UIElement vis;
            RotateTransform? rot = null;
            if (spriteRel is not null)
            {
                rot = new RotateTransform(i * 32);
                var img = new Image
                {
                    Width = season == SeasonKind.Autumn ? 11 : 9,
                    Height = season == SeasonKind.Autumn ? 11 : 9,
                    Stretch = Stretch.Uniform,
                    Source = LoadCachedAsset(spriteRel),
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = rot,
                    Opacity = 0.88,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                vis = img;
            }
            else
            {
                // Summer warm drifting pollen/firefly motes
                vis = new Ellipse
                {
                    Width = 4, Height = 4, Fill = MakeBrush("#FFF6B2"),
                    Opacity = 0.65, IsHitTestVisible = false
                };
            }
            var px = (i * 71.0) % 750.0;
            var py = (i * 39.0) % 245.0;
            Canvas.SetLeft(vis, px);
            Canvas.SetTop(vis, py);
            StoreFxCanvas.Children.Add(vis);
            _storeSeasonParticles.Add(new LivingParticle
            {
                Visual = vis, X = px, Y = py,
                Vx = season == SeasonKind.Summer ? (i % 2 == 0 ? 7 : -7) : (-12 - (i % 4) * 4),
                Vy = season == SeasonKind.Summer ? -4 : (14 + (i % 5) * 4),
                Phase = i * 0.9, Amp = 8 + (i % 3) * 4,
                RotSpeed = season == SeasonKind.Winter ? 28 : 55, Rot = rot
            });
        }
    }

    private static string BuildStoreSeasonGreeting(SeasonKind season, DayTimePhase phase) => (season, phase) switch
    {
        (SeasonKind.Winter, _)    => "老林叔：大冷天飘着雪呢，快进屋檐下暖和暖和！冬日鲜蔬和冬钓饵料全备齐啦～",
        (SeasonKind.Spring, _)    => "老林叔：春风一吹樱花满河岸咯！刚进了一批鲜嫩春菜种和轻便钓具，挑挑看？",
        (SeasonKind.Autumn, _)    => "老林叔：金秋大丰收咧！快把菜园收的秋蔬和肥美大河鱼拿来换金币吧～",
        (_, DayTimePhase.Morning) => "老林叔：早啊小友！刚进了一批带着露水的新鲜菜种和红虫，来看看？",
        (_, DayTimePhase.Dusk)    => "老林叔：傍晚清溪湖最容易咬大鱼咧！顺路把今天收的菜和鱼卖给老汉吧～",
        (_, DayTimePhase.Night)   => "老林叔：夜深啦村口铺子留着暖灯呢！夜钓别忘了带夜光漂和泥鳅活饵哦！",
        _                         => "老林叔：欢迎光临村口杂货铺！买菜种、渔具、衣服，还是来卖鲜蔬河鱼呀？"
    };

    private void OnEnterVillageStoreScene()
    {
        EnsureStoreLivingBuilt();
        _keeperWaveTimer = 1.5;
        _keeperHappyTimer = 0;
        var phase = _owner.GetCurrentDayTimePhase();
        var season = GetActiveOutdoorSeason();
        _lastStoreGreetingSeason = season;
        SyncStoreBackdropAndKeeper(forceBackdrop: true);
        RebuildStoreCatalogUi();
        SetKeeperLine(BuildStoreSeasonGreeting(season, phase));
    }

    private void SetKeeperLine(string line)
    {
        if (KeeperSpeechText is not null)
            KeeperSpeechText.Text = line;
    }

    private void TriggerKeeperHappy(string line)
    {
        _keeperHappyTimer = 1.55;
        SetKeeperLine(line);
        _owner.PlayRoomUiSfx("sfx_coin");
    }

    private void SyncStoreBackdropAndKeeper(bool forceBackdrop = false)
    {
        if (!_inStoreMode) return;
        EnsureStoreLivingBuilt();
        var season = GetActiveOutdoorSeason();
        var phase = _owner.GetCurrentDayTimePhase();
        var seasonKey = WeatherService.SeasonKey(season);
        var phaseKey = WeatherService.TimePhaseKey(phase);
        var compositeKey = $"{seasonKey}_{phaseKey}";
        if (forceBackdrop || !string.Equals(_appliedStoreBgKey, compositeKey, StringComparison.Ordinal))
        {
            _appliedStoreBgKey = compositeKey;
            var bg = LoadCachedAsset($"store/store_bg_{compositeKey}.png")
                     ?? LoadCachedAsset($"store/store_bg_{phaseKey}.png");
            if (bg is not null && StoreBgImage is not null)
                StoreBgImage.Source = bg;
            RebuildStoreSeasonParticles(season);
            UpdateOutdoorNavHighlights();
            if (_lastStoreGreetingSeason != season)
            {
                _lastStoreGreetingSeason = season;
                if (forceBackdrop || _keeperHappyTimer <= 0)
                    SetKeeperLine(BuildStoreSeasonGreeting(season, phase));
            }
        }
        UpdateKeeperSpriteFrame();
    }

    private void TickStoreAnimations(double dt)
    {
        if (!_inStoreMode) return;
        _keeperAnimClock += dt;
        if (_keeperWaveTimer > 0) _keeperWaveTimer = Math.Max(0, _keeperWaveTimer - dt);
        if (_keeperHappyTimer > 0) _keeperHappyTimer = Math.Max(0, _keeperHappyTimer - dt);

        if (_keeperBlinkRemain > 0)
        {
            _keeperBlinkRemain -= dt;
            if (_keeperBlinkRemain <= 0) _keeperBlinkClock = 2.6 + Random.Shared.NextDouble() * 3.2;
        }
        else
        {
            _keeperBlinkClock -= dt;
            if (_keeperBlinkClock <= 0) _keeperBlinkRemain = 0.16;
        }

        // 1. Animate flowing creek water shimmer (4-frame loop)
        _storeShimmerClock += dt;
        if (_storeShimmerClock >= 0.22)
        {
            _storeShimmerClock = 0;
            _storeShimmerFrame = (_storeShimmerFrame + 1) % 4;
            if (_storeCreekImg is not null)
                _storeCreekImg.Source = LoadCachedAsset($"store/creek_shimmer_{_storeShimmerFrame}.png");
        }

        // 2. Drift sky clouds slowly
        for (var i = 0; i < _storeClouds.Count; i++)
        {
            var (img, x, y, spd) = _storeClouds[i];
            x += spd * dt;
            if (x > 780) x = -110;
            _storeClouds[i] = (img, x, y, spd);
            Canvas.SetLeft(img, x);
        }

        // 3. Soft porch lantern breathing light (stronger at dusk/night or winter!)
        var phase = _owner.GetCurrentDayTimePhase();
        var lanternBase = phase is DayTimePhase.Night ? 0.85 : (phase == DayTimePhase.Dusk ? 0.65 : (GetActiveOutdoorSeason() == SeasonKind.Winter ? 0.42 : 0.16));
        for (var i = 0; i < _storeLanternHalos.Count; i++)
            _storeLanternHalos[i].Opacity = Math.Clamp(lanternBase + Math.Sin(_keeperAnimClock * 2.6 + i * 1.4) * 0.12, 0.05, 0.95);

        // 4. Animate seasonal falling petals / autumn leaves / winter snow / summer motes
        foreach (var pt in _storeSeasonParticles)
        {
            pt.X += (pt.Vx + Math.Sin(_keeperAnimClock * 1.8 + pt.Phase) * pt.Amp) * dt;
            pt.Y += pt.Vy * dt;
            if (pt.Y > 266) { pt.Y = -10; pt.X = (pt.X + 190) % 760; }
            if (pt.Y < -14) { pt.Y = 250; }
            if (pt.X < -16) pt.X = 766;
            if (pt.X > 770) pt.X = -12;
            Canvas.SetLeft(pt.Visual, pt.X);
            Canvas.SetTop(pt.Visual, pt.Y);
            if (pt.Rot is not null) pt.Rot.Angle = (pt.Rot.Angle + pt.RotSpeed * dt) % 360.0;
        }

        SyncStoreBackdropAndKeeper(forceBackdrop: false);
    }

    private void UpdateKeeperSpriteFrame()
    {
        if (StoreKeeperImage is null) return;
        // Clean discrete pose switching between 4 genuine hand-drawn poses (ZERO single-sprite tilt/squash!)
        string pose;
        if (_keeperHappyTimer > 0) pose = "happy";
        else if (_keeperWaveTimer > 0) pose = "wave_1";
        else if (_keeperBlinkRemain > 0) pose = "blink";
        else pose = "idle_0";

        var bmp = LoadCachedAsset($"store/keeper_{pose}.png");
        if (bmp is not null && !ReferenceEquals(StoreKeeperImage.Source, bmp))
            StoreKeeperImage.Source = bmp;
    }

    private void OnSwitchStoreBuySell(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        _storeSellMode = tag == "sell";
        _storeSubTab = 0;
        RebuildStoreCatalogUi();
    }

    private void OnSwitchStoreSubTab(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag || !int.TryParse(tag, out var idx)) return;
        _storeSubTab = Math.Clamp(idx, 0, 3);
        RebuildStoreCatalogUi();
    }

    private void OnStoreSellAllClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("在杂货铺卖东西")) return;
        var now = DateTime.Now;
        if (_storeSubTab == 0)
        {
            var earned = VillageStoreCatalog.SellAllProduce(_owner.Stats, now, out var count);
            if (count > 0)
            {
                _owner.Stats.Save();
                _owner.RefreshUiFromRoom();
                UpdateHeaderAndCozyUi();
                RebuildStoreCatalogUi();
                TriggerKeeperHappy($"老林叔：太丰盛啦！全部 {count} 份新鲜蔬果统统收下，共计 +{earned} 金币！");
            }
            else SetKeeperLine("老林叔：仓库里暂时没有鲜蔬可卖哦，快去后院菜园收一茬吧！");
        }
        else if (_storeSubTab == 1)
        {
            var farm = _owner.Stats.Farm;
            if (farm.FishInventory.Count == 0) { SetKeeperLine("老林叔：鱼护空空如也，去小山丘湖边钓几条河鱼再来卖吧！"); return; }
            var total = 0;
            var cnt = farm.FishInventory.Count;
            foreach (var f in farm.FishInventory) total += VillageStoreCatalog.ComputeFishSellPrice(f, farm);
            farm.FishInventory.Clear();
            _owner.Stats.EarnCoins(total);
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            UpdateHeaderAndCozyUi();
            RebuildStoreCatalogUi();
            TriggerKeeperHappy($"老林叔：满满一篓 {cnt} 条鲜活河鱼全收下啦！结算 +{total} 金币！");
        }
    }

    private void RebuildStoreCatalogUi()
    {
        if (StoreItemsWrap is null) return;
        StoreBuyModeBtn.Background = !_storeSellMode ? DecOnBg : DecOffBg;
        StoreSellModeBtn.Background = _storeSellMode ? DecOnBg : DecOffBg;

        string[] labels = _storeSellMode
            ? new[] { "卖鲜蔬", "卖河鱼", "卖宝物", "回收家具" }
            : new[] { "菜种/化肥", "渔具/饵料", "服饰穿搭", "厨房与家具" };

        Button[] tabBtns = { StoreSubTab0, StoreSubTab1, StoreSubTab2, StoreSubTab3 };
        for (var i = 0; i < 4; i++)
        {
            tabBtns[i].Content = labels[i];
            tabBtns[i].Background = _storeSubTab == i ? DecOnBg : DecOffBg;
        }

        if (StoreSellAllBtn is not null)
            StoreSellAllBtn.Visibility = _storeSellMode && (_storeSubTab is 0 or 1) ? Visibility.Visible : Visibility.Collapsed;

        var now = DateTime.Now;
        var hotIds = VillageStoreCatalog.GetDailyHotCropIds(now);
        var hotNames = string.Join("、", hotIds.Select(id => FarmCatalog.FindCrop(id).Name));
        if (StoreHotHintText is not null)
            StoreHotHintText.Text = $"🔥 今日高价收购(1.4×)：{hotNames} · 余额 {_owner.Stats.Coins} 币";

        StoreItemsWrap.Children.Clear();
        if (!_storeSellMode) BuildStoreBuyTab();
        else BuildStoreSellTab(now);
    }

    private void BuildStoreBuyTab()
    {
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        if (_storeSubTab == 0) // Seeds & Fertilizers
        {
            foreach (var c in FarmCatalog.Crops)
            {
                var cid = c.Id;
                var locked = farm.FarmLevel < c.UnlockFarmLevel;
                var owned = FarmState.GetCount(farm.SeedInventory, c.Id);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    $"yard/crop_{c.Id}_4.png",
                    $"{c.Name}种子" + (owned > 0 ? $" (有{owned})" : ""),
                    $"{c.FirstSeasonHours:0.#}h成熟 · {c.Description}",
                    locked ? $"Lv.{c.UnlockFarmLevel}" : $"{c.SeedPrice * 3}币/3袋",
                    !locked,
                    () =>
                    {
                        if (farm.TryBuySeedDirect(cid, 3, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy("老林叔：" + msg);
                        }
                        else SetKeeperLine("老林叔：" + msg);
                    }));
            }
            foreach (var f in FarmCatalog.Fertilizers)
            {
                var fid = f.Id;
                var owned = FarmState.GetCount(farm.FertilizerInventory, f.Id);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    f.IconRelPath, $"{f.Name}" + (owned > 0 ? $" (有{owned})" : ""), f.Description, $"{f.Price}币", true,
                    () =>
                    {
                        if (farm.TryBuyFertilizerDirect(fid, 1, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy("老林叔：" + msg);
                        }
                        else SetKeeperLine("老林叔：" + msg);
                    }));
            }
        }
        else if (_storeSubTab == 1) // Fishing Gear & Baits
        {
            foreach (var g in VillageStoreCatalog.FishingGear)
            {
                var gid = g.Id;
                var owned = farm.OwnedFishingGear.Contains(g.Id, StringComparer.OrdinalIgnoreCase);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    g.IconRelPath, g.Name, g.Description, owned ? "已拥有" : $"{g.Price}币", !owned,
                    () =>
                    {
                        if (VillageStoreCatalog.TryBuyFishingGear(gid, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                        else SetKeeperLine(msg);
                    }));
            }
            foreach (var b in VillageStoreCatalog.Baits)
            {
                var bid = b.Id;
                var owned = FarmState.GetCount(farm.BaitInventory, b.Id);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    b.IconRelPath, $"{b.Name} (有{owned})", $"主攻：{b.TargetHint} · {b.Description}",
                    b.PackPrice == 0 ? "免费补" : $"{b.PackPrice}币/{b.PackQty}个", true,
                    () =>
                    {
                        if (VillageStoreCatalog.TryBuyBait(bid, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                        else SetKeeperLine(msg);
                    }));
            }
        }
        else if (_storeSubTab == 2) // Clothes / Accessories
        {
            foreach (var acc in Accessories.All.Where(a => a.Id != "none"))
            {
                var aid = acc.Id;
                var unlocked = _owner.Stats.IsAccessoryUnlocked(aid);
                var active = string.Equals(_owner.Stats.ActiveAccessory, aid, StringComparison.OrdinalIgnoreCase);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    $"shop/{acc.IconFile}", acc.Label, acc.Description,
                    active ? "穿戴中" : (unlocked ? "换上" : $"{acc.Price}币"), true,
                    () =>
                    {
                        if (_owner.Stats.BuyOrEquipAccessory(aid, out var msg, out _))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy("老林叔：" + msg);
                        }
                        else SetKeeperLine("老林叔：" + msg);
                    }));
            }
        }
        else // Featured Room & Kitchen Furniture
        {
            foreach (var f in RoomCatalog.Furniture.Where(x => x.Price > 0))
            {
                var def = f;
                var owned = _layout.IsFurnitureUnlocked(def.Id, _owner.Stats);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    def.AssetRelPath, def.Name, $"{def.Description}（温馨+{def.CozyPoints}）",
                    owned ? "已拥有" : $"{def.Price}币", !owned,
                    () =>
                    {
                        if (_layout.TryBuyFurniture(def.Id, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _layout.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy("老林叔：" + msg);
                        }
                        else SetKeeperLine("老林叔：" + msg);
                    }));
            }
        }
    }

    private void BuildStoreSellTab(DateTime now)
    {
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        if (_storeSubTab == 0) // Sell Produce (with custom sell quantity!)
        {
            foreach (var kv in farm.ProduceInventory.Where(x => x.Value > 0).ToList())
            {
                var key = kv.Key;
                var count = kv.Value;
                var parts = key.Split(':');
                var def = FarmCatalog.FindCrop(parts[0]);
                var qTag = parts.Length > 1 ? (parts[1] == "gold" ? "★金星" : "☆银星") : "";
                var unit = VillageStoreCatalog.ComputeProduceUnitPrice(key, now, out var isHot);
                StoreItemsWrap.Children.Add(BuildCustomQtySellCard(
                    $"yard/crop_{def.Id}_4.png",
                    $"{qTag}{def.Name} ×{count}" + (isHot ? " 🔥" : ""),
                    $"收购单价 {unit} 币" + (isHot ? " · 今日高价 1.4×" : ""),
                    count,
                    q => unit * q,
                    q =>
                    {
                        if (VillageStoreCatalog.TrySellProduce(key, q, _owner.Stats, now, out var earned, out var msg))
                        {
                            if (isHot || earned >= 40)
                                TriggerBgmCelebration(BgmTracks.StoreHotDeal, 28.0);
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                    }));
            }
        }
        else if (_storeSubTab == 1) // Sell River Fish (grouped by species with custom sell quantity!)
        {
            foreach (var grp in farm.FishInventory.GroupBy(f => f.FishId, StringComparer.OrdinalIgnoreCase).ToList())
            {
                var fishId = grp.Key;
                var list = grp.ToList();
                var fDef = RiverFishCatalog.Find(fishId);
                var maxW = list.Max(f => f.WeightGrams) / 500.0;
                var hasRec = list.Any(f => f.IsRecord);
                var title = list.Count > 1
                    ? $"{(hasRec ? "👑" : "")}{fDef.Name} ×{list.Count}"
                    : $"{(hasRec ? "👑" : "")}{fDef.Name} · {maxW:F2}斤";
                var desc = list.Count > 1
                    ? $"[{RiverFishCatalog.RarityLabel(fDef.Rarity)}] 最重 {maxW:F2}斤 · 优先卖出普通体型"
                    : $"[{RiverFishCatalog.RarityLabel(fDef.Rarity)}] 体长 {list[0].LengthCm:F1}cm";
                StoreItemsWrap.Children.Add(BuildCustomQtySellCard(
                    fDef.IconRelPath,
                    title,
                    desc,
                    list.Count,
                    q => VillageStoreCatalog.ComputeFishBatchSellPrice(fishId, q, farm),
                    q =>
                    {
                        if (VillageStoreCatalog.TrySellFishBatch(fishId, q, _owner.Stats, out var earned, out var msg))
                        {
                            if (earned >= 45 || fDef.Rarity is FishRarity.Scarce or FishRarity.Legendary)
                                TriggerBgmCelebration(BgmTracks.StoreHotDeal, 28.0);
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                    }));
            }
        }
        else if (_storeSubTab == 2) // Sell Treasures (with custom sell quantity!)
        {
            foreach (var kv in farm.TreasureInventory.Where(x => x.Value > 0).ToList())
            {
                var tid = kv.Key;
                var count = kv.Value;
                StoreItemsWrap.Children.Add(BuildCustomQtySellCard(
                    "particles/coin.png",
                    $"{tid} ×{count}",
                    "探险与湖底宝物 · 单价 35 币",
                    count,
                    q => 35 * q,
                    q =>
                    {
                        if (VillageStoreCatalog.TrySellTreasure(tid, q, _owner.Stats, out var earned, out var msg))
                        {
                            if (earned >= 45)
                                TriggerBgmCelebration(BgmTracks.StoreHotDeal, 28.0);
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                    }));
            }
        }
        else // Recycle Unwanted Furniture (60% refund!)
        {
            foreach (var fid in _layout.OwnedFurniture.ToList())
            {
                var def = RoomCatalog.FindItem(fid);
                if (def is null || def.Price <= 0 || VillageStoreCatalog.IsProtectedFurniture(def.Id)) continue;
                var refund = Math.Max(5, (int)Math.Round(def.Price * 0.60));
                var capId = def.Id;
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    def.AssetRelPath, def.Name, $"原价 {def.Price} 币 · 闲置回收按 6 折返还金币", $"回收 +{refund}币", true,
                    () =>
                    {
                        if (VillageStoreCatalog.TryRecycleFurniture(capId, _layout, _owner.Stats, out _, out var msg))
                        {
                            _owner.Stats.Save(); _layout.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                        else SetKeeperLine(msg);
                    }));
            }
        }

        if (StoreItemsWrap.Children.Count == 0)
        {
            StoreItemsWrap.Children.Add(new TextBlock
            {
                Text = "老林叔：这一类暂时没有可收购的货品哦，去菜园种菜、钓鱼或探险再来找老汉吧！",
                FontSize = 9.8, Foreground = MakeBrush("#8E826A"), Margin = new Thickness(8, 16, 8, 16)
            });
        }
    }

    private Border BuildCustomQtySellCard(
        string iconRel, string title, string desc, int maxQty,
        Func<int, int> computePrice, Action<int> onSell, double cardWidth = 356)
    {
        var qty = Math.Max(1, maxQty == 1 ? 1 : Math.Min(maxQty, 1));
        var card = new Border
        {
            Width = cardWidth,
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(7, 6, 7, 6),
            Margin = new Thickness(0, 0, 6, 6)
        };

        var root = new StackPanel();
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconBox = new Border
        {
            Width = 34, Height = 34, Background = MakeBrush("#F7EFE0"),
            BorderBrush = MakeBrush("#E6DAC0"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(2), Margin = new Thickness(0, 0, 7, 0)
        };
        var iconBmp = LoadCachedAsset(iconRel);
        if (iconBmp is not null)
        {
            var img = new Image { Source = iconBmp, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            iconBox.Child = img;
        }
        Grid.SetColumn(iconBox, 0);
        top.Children.Add(iconBox);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock
        {
            Text = title, FontSize = 10.4, FontWeight = FontWeights.SemiBold,
            Foreground = MakeBrush("#3A3428"), TextTrimming = TextTrimming.CharacterEllipsis
        });
        info.Children.Add(new TextBlock
        {
            Text = desc, FontSize = 8.6, Foreground = MakeBrush("#8E826A"),
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0)
        });
        Grid.SetColumn(info, 1);
        top.Children.Add(info);
        root.Children.Add(top);

        // Bottom Row: Custom Quantity Stepper (- [TextBox] + [最大]) + Dynamic Sell Confirm Button
        var bottom = new Grid { Margin = new Thickness(0, 5, 0, 0) };
        var stepper = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };

        var qtyInput = new TextBox
        {
            Text = qty.ToString(),
            Width = 34, Height = 20,
            FontSize = 9.8, FontWeight = FontWeights.Bold,
            Foreground = MakeBrush("#4A3416"),
            Background = MakeBrush("#FFFDF7"),
            BorderBrush = MakeBrush("#D6C29B"),
            BorderThickness = new Thickness(1),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 0),
            IsEnabled = maxQty > 1
        };

        var sellBtn = new Button
        {
            Content = $"卖 {qty} 个 · +{computePrice(qty)}币",
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(8, 2, 8, 2),
            FontSize = 9.3, FontWeight = FontWeights.Bold,
            Background = MakeBrush("#F3D79A"),
            Foreground = MakeBrush("#54360A"),
            BorderBrush = MakeBrush("#CFA554"),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };

        void ApplyQty(int next, bool syncBox = true)
        {
            qty = Math.Clamp(next, 1, Math.Max(1, maxQty));
            if (syncBox && qtyInput.Text != qty.ToString()) qtyInput.Text = qty.ToString();
            sellBtn.Content = maxQty > 1
                ? $"卖 {qty} 个 · +{computePrice(qty)}币"
                : $"卖出 +{computePrice(1)}币";
        }

        var minusBtn = MakeQtyStepBtn("−", maxQty > 1, () => ApplyQty(qty - 1));
        var plusBtn = MakeQtyStepBtn("+", maxQty > 1, () => ApplyQty(qty + 1));
        var maxBtn = MakeQtyStepBtn("最大", maxQty > 1, () => ApplyQty(maxQty), width: 34);

        qtyInput.TextChanged += (_, _) =>
        {
            if (int.TryParse(qtyInput.Text.Trim(), out var parsed))
                ApplyQty(parsed, syncBox: false);
        };
        qtyInput.LostFocus += (_, _) => ApplyQty(qty, syncBox: true);

        sellBtn.Click += (_, _) =>
        {
            if (IsBlockedBySleep("售卖物品")) return;
            if (int.TryParse(qtyInput.Text.Trim(), out var parsed))
                qty = Math.Clamp(parsed, 1, Math.Max(1, maxQty));
            onSell(qty);
        };

        stepper.Children.Add(new TextBlock
        {
            Text = "数量", FontSize = 8.8, Foreground = MakeBrush("#8A7552"),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0)
        });
        stepper.Children.Add(minusBtn);
        stepper.Children.Add(qtyInput);
        stepper.Children.Add(plusBtn);
        stepper.Children.Add(maxBtn);

        ApplyQty(1, syncBox: true);
        bottom.Children.Add(stepper);
        bottom.Children.Add(sellBtn);
        root.Children.Add(bottom);

        card.Child = root;
        return card;
    }

    private static Button MakeQtyStepBtn(string text, bool enabled, Action onClick, double width = 21)
    {
        var btn = new Button
        {
            Content = text,
            Width = width, Height = 20, Padding = new Thickness(0),
            Margin = new Thickness(1, 0, 1, 0),
            FontSize = 9.2, FontWeight = FontWeights.SemiBold,
            Background = MakeBrush(enabled ? "#EFE4CE" : "#F3EEE2"),
            Foreground = MakeBrush(enabled ? "#5A421E" : "#B5AA94"),
            BorderBrush = MakeBrush("#D4C09A"),
            BorderThickness = new Thickness(1),
            Cursor = enabled ? Cursors.Hand : Cursors.Arrow,
            IsEnabled = enabled
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Border BuildStoreCard(string iconRel, string title, string desc, string btnText, bool enabled, Action onClick, double cardWidth = 236)
    {
        var card = BuildDrawerCard(title, desc, LoadCachedAsset(iconRel), !enabled && btnText == "已拥有", enabled, btnText, () =>
        {
            if (IsBlockedBySleep("执行此操作")) return;
            onClick();
        });
        card.Width = cardWidth;
        return card;
    }
}
