using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeskPet;

public partial class RoomWindow
{
    private bool _inStoreMode;
    private bool _storeSellMode; // false = 购买专柜, true = 售卖回收
    private int _storeSubTab;    // Buy: 0=菜种/化肥, 1=渔具/饵料, 2=服饰穿搭, 3=精选家具 | Sell: 0=卖鲜蔬, 1=卖河鱼, 2=卖宝物, 3=回收家具
    private string _appliedStoreBgKey = string.Empty;

    // Animated Fisherman Uncle Shopkeeper ("老林叔") 6-frame smooth actor
    private double _keeperAnimClock;
    private double _keeperWaveTimer;
    private double _keeperHappyTimer;
    private double _keeperBlinkClock = 2.6;
    private double _keeperBlinkRemain;

    internal bool IsInStoreModeForTest => _inStoreMode;
    internal string AppliedStoreBgKeyForTest => _appliedStoreBgKey;
    internal void SetStoreModeForTest(bool open, bool sellMode = false, int tab = 0)
    {
        _storeSellMode = sellMode;
        _storeSubTab = Math.Clamp(tab, 0, 3);
        SetStoreMode(open);
    }

    private void OnToggleStoreModeClick(object sender, RoutedEventArgs e)
    {
        SetStoreMode(!_inStoreMode);
    }

    private void SetStoreMode(bool open)
    {
        if (_inStoreMode == open)
        {
            if (open) RebuildStoreCatalogUi();
            return;
        }

        if (open && _inYardMode) SetYardMode(false);
        if (open && _inVisualKitchenMode) SetVisualKitchenMode(false);
        _inStoreMode = open;

        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        if (open) StopPierFishing();
        if (open && _decorateMode)
        {
            _decorateMode = false;
            _layout.Save();
            UpdateDecorateModeUi();
        }
        if (open && DrawerPanel.Visibility == Visibility.Visible)
            DrawerPanel.Visibility = Visibility.Collapsed;

        IndoorStageHost.Visibility = (!open && !_inYardMode && !_inVisualKitchenMode) ? Visibility.Visible : Visibility.Collapsed;
        StoreStageHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (StoreTradePanelBorder is not null)
            StoreTradePanelBorder.Visibility = open ? Visibility.Visible : Visibility.Collapsed;

        if (StoreToggleBtn is not null)
        {
            StoreToggleBtn.Content = open ? "离店" : "杂货铺";
            StoreToggleBtn.Background = open ? DecOnBg : DecOffBg;
        }
        if (DecorateToggleBtn is not null) DecorateToggleBtn.IsEnabled = !open && !_inYardMode;
        if (DrawerToggleBtn is not null) DrawerToggleBtn.IsEnabled = !open && !_inYardMode;

        if (open)
        {
            _bubbleTimer.Stop();
            RoomBubble.Visibility = Visibility.Collapsed;
            _keeperWaveTimer = 1.6;
            _keeperHappyTimer = 0;
            SyncStoreBackdropAndKeeper(forceBackdrop: true);
            RebuildStoreCatalogUi();
            var phase = _owner.GetCurrentDayTimePhase();
            var greet = phase switch
            {
                DayTimePhase.Morning => "老林叔：早啊小友！刚进了一批带着露水的新鲜菜种和红虫，来看看？",
                DayTimePhase.Dusk    => "老林叔：傍晚湖边最容易咬大鱼咧！顺路把今天收的菜和鱼卖给老汉吧～",
                DayTimePhase.Night   => "老林叔：夜深啦店里留着暖灯呢！夜钓别忘了带夜光漂和泥鳅活饵哦！",
                _                    => "老林叔：欢迎光临渔村杂货铺！买菜种、渔具、衣服，还是来卖鲜蔬河鱼呀？"
            };
            SetKeeperLine(greet);
        }
        else if (!_inYardMode)
        {
            ApplyTierSizeAndRebuild();
        }

        UpdateHeaderAndCozyUi();
        ClampWindowToWorkArea();
    }

    private void SetKeeperLine(string line)
    {
        if (KeeperSpeechText is not null)
            KeeperSpeechText.Text = line;
    }

    private void TriggerKeeperHappy(string line)
    {
        _keeperHappyTimer = 1.35;
        SetKeeperLine(line);
        _owner.PlayRoomUiSfx("sfx_coin");
    }

    private void SyncStoreBackdropAndKeeper(bool forceBackdrop = false)
    {
        if (!_inStoreMode) return;
        var phaseKey = WeatherService.TimePhaseKey(_owner.GetCurrentDayTimePhase());
        if (forceBackdrop || !string.Equals(_appliedStoreBgKey, phaseKey, StringComparison.Ordinal))
        {
            _appliedStoreBgKey = phaseKey;
            var bg = LoadCachedAsset($"store/store_bg_{phaseKey}.png");
            if (bg is not null && StoreBgImage is not null)
                StoreBgImage.Source = bg;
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
            if (_keeperBlinkRemain <= 0) _keeperBlinkClock = 2.4 + Random.Shared.NextDouble() * 3.0;
        }
        else
        {
            _keeperBlinkClock -= dt;
            if (_keeperBlinkClock <= 0) _keeperBlinkRemain = 0.14;
        }

        SyncStoreBackdropAndKeeper(forceBackdrop: false);
    }

    private void UpdateKeeperSpriteFrame()
    {
        if (StoreKeeperImage is null) return;
        string pose;
        if (_keeperHappyTimer > 0) pose = "happy";
        else if (_keeperWaveTimer > 0) pose = ((int)(_keeperAnimClock * 6.5) % 2 == 0) ? "wave_0" : "wave_1";
        else if (_keeperBlinkRemain > 0) pose = "blink";
        else pose = ((int)(_keeperAnimClock * 1.8) % 2 == 0) ? "idle_0" : "idle_1";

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

        if (_storeSubTab == 0) // Sell Produce
        {
            foreach (var kv in farm.ProduceInventory.Where(x => x.Value > 0).ToList())
            {
                var key = kv.Key;
                var count = kv.Value;
                var parts = key.Split(':');
                var def = FarmCatalog.FindCrop(parts[0]);
                var qTag = parts.Length > 1 ? (parts[1] == "gold" ? "★金星" : "☆银星") : "";
                var unit = VillageStoreCatalog.ComputeProduceUnitPrice(key, now, out var isHot);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    $"yard/crop_{def.Id}_4.png",
                    $"{qTag}{def.Name} ×{count}" + (isHot ? " 🔥" : ""),
                    $"收购单价 {unit} 币" + (isHot ? "（今日高价 1.4×！）" : ""),
                    $"全卖 +{unit * count}币", true,
                    () =>
                    {
                        if (VillageStoreCatalog.TrySellProduce(key, count, _owner.Stats, now, out _, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                    }));
            }
        }
        else if (_storeSubTab == 1) // Sell River Fish
        {
            foreach (var fish in farm.FishInventory.ToList())
            {
                var uid = fish.Uid;
                var fDef = RiverFishCatalog.Find(fish.FishId);
                var price = VillageStoreCatalog.ComputeFishSellPrice(fish, farm);
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    fDef.IconRelPath, $"{(fish.IsRecord ? "👑" : "")}{fish.Name} ({fish.WeightGrams / 500.0:F2}斤)",
                    $"[{fish.Rarity}] 体长 {fish.LengthCm:F1}cm", $"卖 +{price}币", true,
                    () =>
                    {
                        if (VillageStoreCatalog.TrySellFish(uid, _owner.Stats, out _, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); RebuildStoreCatalogUi();
                            TriggerKeeperHappy(msg);
                        }
                    }));
            }
        }
        else if (_storeSubTab == 2) // Sell Treasures
        {
            foreach (var kv in farm.TreasureInventory.Where(x => x.Value > 0).ToList())
            {
                var tid = kv.Key;
                StoreItemsWrap.Children.Add(BuildStoreCard(
                    "particles/coin.png", $"{tid} ×{kv.Value}", "探险/湖底古旧宝物", "卖 +35币", true,
                    () =>
                    {
                        if (VillageStoreCatalog.TrySellTreasure(tid, _owner.Stats, out _, out var msg))
                        {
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
                Text = "老林叔：这一类暂时没有可收购的货品哦，去后院种菜、钓鱼或探险再来找老汉吧！",
                FontSize = 9.8, Foreground = MakeBrush("#8E826A"), Margin = new Thickness(8, 16, 8, 16)
            });
        }
    }

    private Border BuildStoreCard(string iconRel, string title, string desc, string btnText, bool enabled, Action onClick)
    {
        var card = BuildDrawerCard(title, desc, LoadCachedAsset(iconRel), !enabled && btnText == "已拥有", enabled, btnText, onClick);
        card.Width = 236;
        return card;
    }
}
