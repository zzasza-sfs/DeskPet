using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private enum PierFishingPhase { None, Casting, Waiting, Biting, Fighting, Leaping, Result }

    private sealed class WaterRippleFx
    {
        public required Ellipse Visual { get; init; }
        public double Cx, Cy, Age, Life, MaxRadius;
    }

    private bool _fishingEquipOpen;
    private PierFishingPhase _fishingPhase = PierFishingPhase.None;
    private string? _coopFishingVisitorId;
    private double _fishingAnimClock;
    private double _fishingStateTimer;
    private double _fishingWaitTarget;
    private bool _fishingNibbleDone;

    // Casting / bobber / Bezier fishing line coordinates on YardStage (760x340)
    private double _bobStartX, _bobStartY, _bobTargetX, _bobTargetY, _bobX, _bobY;
    private double _rodAngleDeg;
    private double _lineSagPx = 24.0;

    // Interactive Tension & Green-Zone Fighting Mini-Game state
    private RiverFishDef? _hookedFish;
    private double _fishPos = 0.35;      // 0..1 along fight bar
    private double _fishTarget = 0.55;
    private double _fishDecisionTimer;
    private double _barPos = 0.25;       // 0..(1 - _barWidth)
    private double _barVel;
    private double _barWidth = 0.28;     // scaled by loadout!
    private double _catchProgress = 0.28; // 0..1 (reaches 1.0 => caught; 0.0 => escaped!)
    private bool _fishingHoldInput;
    private double _fightSplashClock;

    // Celebratory leaping river fish arc state
    private FishingCatchResult? _lastCatchResult;
    private double _leapStartX, _leapStartY, _leapEndX, _leapEndY;

    // Visual actors on YardFishingCanvas
    private bool _fishingVisualsBuilt;
    private Image? _pierNeighborImg;
    private Image? _pierNeighborRodImg;
    private Image? _pierPetRodImg;
    private RotateTransform _pierRodRot = new(0);
    private Path? _fishingLinePath;
    private PathFigure? _fishingLineFig;
    private QuadraticBezierSegment? _fishingLineSeg;
    private Ellipse? _bobberGlowEllipse;
    private Image? _bobberImg;
    private Image? _leapingFishImg;
    private RotateTransform _leapingFishRot = new(0);
    private Border? _biteCueBadge;
    private readonly List<WaterRippleFx> _waterRipples = new();

    internal bool IsFishingEquipOpenForTest => _fishingEquipOpen;
    internal string FishingPhaseForTest => _fishingPhase.ToString();
    internal void OpenFishingEquipForTest() => OpenFishingEquipOverlay();
    internal void CloseFishingEquipForTest() => CloseFishingEquipOverlay();
    internal void SetCoopPartnerForTest(string? visitorId)
    {
        _coopFishingVisitorId = visitorId;
        if (_fishingEquipOpen) RebuildMcFishingEquipUi();
    }
    internal void StartPierFishingForTest()
    {
        CloseFishingEquipOverlay();
        if (!_inYardMode) SetYardMode(true);
        StartPierFishingSession();
    }
    internal void StopPierFishingForTest() => StopPierFishing();

    // ==================== 1. MC-Style Fishing Equipment Inventory Overlay ====================

    private void OnOpenFishingEquipClick(object sender, RoutedEventArgs e)
    {
        if (_fishingEquipOpen) CloseFishingEquipOverlay();
        else OpenFishingEquipOverlay();
    }

    private void OnCloseFishingEquipClick(object sender, RoutedEventArgs e) => CloseFishingEquipOverlay();

    private void OpenFishingEquipOverlay()
    {
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        _bubbleTimer.Stop();
        RoomBubble.Visibility = Visibility.Collapsed;

        _fishingEquipOpen = true;
        if (FishingEquipOverlay is not null)
        {
            FishingEquipOverlay.Visibility = Visibility.Visible;
            RebuildMcFishingEquipUi();
        }
    }

    private void CloseFishingEquipOverlay()
    {
        _fishingEquipOpen = false;
        if (FishingEquipOverlay is not null)
            FishingEquipOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnStartFishingFromEquipClick(object sender, RoutedEventArgs e)
    {
        CloseFishingEquipOverlay();
        if (!_inYardMode) SetYardMode(true);
        StartPierFishingSession();
    }

    private void OnGoStoreForGearClick(object sender, RoutedEventArgs e)
    {
        CloseFishingEquipOverlay();
        StopPierFishing();
        _storeSellMode = false;
        _storeSubTab = 1; // Fishing gear & baits tab!
        SetStoreMode(true);
    }

    private void OnMcSlotClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement el || el.Tag is not string slotTag) return;
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        if (slotTag == "head")
        {
            // Cycle through owned headwear accessories or unequip
            var hats = _owner.Stats.OwnedAccessories.ToList();
            if (hats.Count == 0) { ShowRoomBubble("还没有头饰，去杂货铺服饰区看看吧～", 2.6); return; }
            var cur = _owner.Stats.ActiveAccessory;
            var idx = string.IsNullOrEmpty(cur) ? -1 : hats.FindIndex(h => string.Equals(h, cur, StringComparison.OrdinalIgnoreCase));
            var next = idx + 1 >= hats.Count ? "none" : hats[idx + 1];
            _owner.Stats.ActiveAccessory = next;
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            _owner.PlayRoomUiSfx("sfx_pet");
        }
        else if (slotTag == "line" && !string.IsNullOrEmpty(farm.EquippedFishingLine))
        {
            farm.EquippedFishingLine = string.Empty;
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_pet");
        }
        else if (slotTag == "aux" && !string.IsNullOrEmpty(farm.EquippedFishingAux))
        {
            farm.EquippedFishingAux = string.Empty;
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_pet");
        }
        else if (slotTag == "rod")
        {
            // Cycle owned rods
            var rods = farm.OwnedFishingGear
                .Select(VillageStoreCatalog.FindGear)
                .Where(g => g is not null && g.Slot == FishingGearSlot.Rod)
                .ToList();
            if (rods.Count > 1)
            {
                var idx = rods.FindIndex(g => string.Equals(g!.Id, farm.EquippedFishingRod, StringComparison.OrdinalIgnoreCase));
                farm.EquippedFishingRod = rods[(idx + 1) % rods.Count]!.Id;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
            }
        }
        else if (slotTag == "bait")
        {
            // Cycle baits that have qty > 0
            var baits = VillageStoreCatalog.Baits
                .Where(b => FarmState.GetCount(farm.BaitInventory, b.Id) > 0)
                .ToList();
            if (baits.Count > 1)
            {
                var idx = baits.FindIndex(b => string.Equals(b.Id, farm.EquippedFishingBait, StringComparison.OrdinalIgnoreCase));
                farm.EquippedFishingBait = baits[(idx + 1) % baits.Count].Id;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
            }
        }
        RebuildMcFishingEquipUi();
    }

    private void RebuildMcFishingEquipUi()
    {
        if (McBagWrap is null) return;
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        // 1. Update live black character preview box!
        if (McPreviewPetImg is not null)
            McPreviewPetImg.Source = _owner.GetCurrentPetImageSource();

        if (McPreviewWearImg is not null)
        {
            var (wImg, _, _, _, _) = _owner.GetRoomWearForPose("idle", false);
            McPreviewWearImg.Source = wImg;
            McPreviewWearImg.Visibility = wImg is not null ? Visibility.Visible : Visibility.Collapsed;
        }

        var eqRod = VillageStoreCatalog.FindGear(farm.EquippedFishingRod) ?? VillageStoreCatalog.FishingGear[0];
        if (McPreviewRodImg is not null)
        {
            var heldRel = eqRod.Id switch
            {
                "rod_master" => "fishing/held_rod_master.png",
                "rod_carbon" => "fishing/held_rod_carbon.png",
                _ => "fishing/held_rod_bamboo.png"
            };
            McPreviewRodImg.Source = LoadCachedAsset(heldRel);
        }

        // 2. Populate the 4 left MC recessed equipment slots + 1 bottom-right offhand bait slot!
        // Slot 1: Headwear
        var hatId = _owner.Stats.ActiveAccessory;
        var hatDef = string.IsNullOrEmpty(hatId) || string.Equals(hatId, "none", StringComparison.OrdinalIgnoreCase)
            ? null
            : Accessories.All.FirstOrDefault(x => string.Equals(x.Id, hatId, StringComparison.OrdinalIgnoreCase));
        if (McSlotHeadImg is not null)
        {
            var hasHat = hatDef is not null;
            McSlotHeadImg.Source = LoadCachedAsset(hasHat ? $"shop/{hatDef!.IconFile}" : "fishing/slot_head.png");
            McSlotHeadImg.Opacity = hasHat ? 1.0 : 0.72;
            McSlotHeadBorder.ToolTip = hasHat ? $"头部穿戴：{hatDef!.Label}（点击切换/卸下）" : "头部穿戴槽（空 · 点下方背包里的头饰穿戴）";
        }

        // Slot 2: Rod
        if (McSlotRodImg is not null)
        {
            McSlotRodImg.Source = LoadCachedAsset(eqRod.IconRelPath);
            McSlotRodImg.Opacity = 1.0;
            McSlotRodBorder.ToolTip = $"主手鱼竿：{eqRod.Name}\n{eqRod.Description}（点击轮换）";
        }

        // Slot 3: Line / Float
        var eqLine = VillageStoreCatalog.FindGear(farm.EquippedFishingLine);
        if (McSlotLineImg is not null)
        {
            McSlotLineImg.Source = LoadCachedAsset(eqLine is not null ? eqLine.IconRelPath : "fishing/slot_line.png");
            McSlotLineImg.Opacity = eqLine is not null ? 1.0 : 0.72;
            McSlotLineBorder.ToolTip = eqLine is not null ? $"线组浮漂：{eqLine.Name}\n{eqLine.Description}（点击卸下）" : "线组浮漂槽（空 · 点下方背包装备或去杂货铺购买）";
        }

        // Slot 4: Creel / Landing Net
        var eqAux = VillageStoreCatalog.FindGear(farm.EquippedFishingAux);
        if (McSlotAuxImg is not null)
        {
            McSlotAuxImg.Source = LoadCachedAsset(eqAux is not null ? eqAux.IconRelPath : "fishing/slot_aux.png");
            McSlotAuxImg.Opacity = eqAux is not null ? 1.0 : 0.72;
            McSlotAuxBorder.ToolTip = eqAux is not null ? $"鱼护/抄网：{eqAux.Name}\n{eqAux.Description}（点击卸下）" : "鱼护/抄网槽（空 · 点下方背包装备或去杂货铺购买）";
        }

        // Slot 5 (Bottom-Right Offhand): Equipped Bait + stack badge
        var eqBait = VillageStoreCatalog.FindBait(farm.EquippedFishingBait);
        var baitQty = FarmState.GetCount(farm.BaitInventory, eqBait.Id);
        if (McSlotBaitImg is not null)
        {
            var hasBait = baitQty > 0;
            McSlotBaitImg.Source = LoadCachedAsset(hasBait ? eqBait.IconRelPath : "fishing/slot_bait.png");
            McSlotBaitImg.Opacity = hasBait ? 1.0 : 0.72;
            McSlotBaitCount.Text = hasBait ? baitQty.ToString() : "";
            McSlotBaitBorder.ToolTip = hasBait
                ? $"副手饵料：{eqBait.Name} ×{baitQty}\n主攻：{eqBait.TargetHint}（点击切换）"
                : "副手饵料槽（空 · 点下方背包装备或去杂货铺免费补面团饵）";
        }

        // 3. Stats & River Fish Encyclopedia counter
        var phase = _owner.GetCurrentDayTimePhase();
        var weather = _owner.GetCurrentWeatherKind();
        var stats = RiverFishCatalog.ComputeLoadoutStats(farm, phase, weather, _coopFishingVisitorId);
        if (McStatsSummaryText is not null)
        {
            var phaseName = phase switch
            {
                DayTimePhase.Morning => "清晨",
                DayTimePhase.Dusk => "黄昏",
                DayTimePhase.Night => "夜晚",
                _ => "白天"
            };
            McStatsSummaryText.Text = $"{stats.SummaryText}\n当前实景时段：{phaseName} · 已解锁河鱼图鉴 {farm.FishMaxWeightRecords.Count}/{RiverFishCatalog.All.Length} 种";
        }

        // 4. Co-op Neighbor Picker (Pure gameplay companion!)
        if (McCoopWrap is not null)
        {
            McCoopWrap.Children.Clear();
            McCoopWrap.Children.Add(BuildMcCoopChip(null, "独自垂钓", "安静独享湖光山色"));
            foreach (var c in RiverFishCatalog.CoopPartners)
                McCoopWrap.Children.Add(BuildMcCoopChip(c.VisitorId, c.Name, $"{c.Name}同钓：{c.PerkTitle}"));
        }

        // 5. MC Recessed 9-Column Bag Grid (all owned fishing gear, baits, and hats!)
        McBagWrap.Children.Clear();
        var slotsAdded = 0;

        // Owned Fishing Gear
        foreach (var gearId in farm.OwnedFishingGear)
        {
            var g = VillageStoreCatalog.FindGear(gearId);
            if (g is null) continue;
            var equipped = string.Equals(farm.EquippedFishingRod, g.Id, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(farm.EquippedFishingLine, g.Id, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(farm.EquippedFishingAux, g.Id, StringComparison.OrdinalIgnoreCase);
            var captured = g;
            McBagWrap.Children.Add(BuildMcBagSlot(g.IconRelPath, "", equipped, $"{g.Name}\n{g.Description}\n（点击立即装备）", () =>
            {
                if (captured.Slot == FishingGearSlot.Rod) farm.EquippedFishingRod = captured.Id;
                else if (captured.Slot == FishingGearSlot.Line) farm.EquippedFishingLine = captured.Id;
                else farm.EquippedFishingAux = captured.Id;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                RebuildMcFishingEquipUi();
            }));
            slotsAdded++;
        }

        // Owned Baits (with MC white stack count!)
        foreach (var b in VillageStoreCatalog.Baits)
        {
            var cnt = FarmState.GetCount(farm.BaitInventory, b.Id);
            if (cnt <= 0) continue;
            var equipped = string.Equals(farm.EquippedFishingBait, b.Id, StringComparison.OrdinalIgnoreCase);
            var capturedId = b.Id;
            McBagWrap.Children.Add(BuildMcBagSlot(b.IconRelPath, cnt.ToString(), equipped, $"{b.Name} ×{cnt}\n主攻：{b.TargetHint}\n（点击装入副手饵料槽）", () =>
            {
                farm.EquippedFishingBait = capturedId;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                RebuildMcFishingEquipUi();
            }));
            slotsAdded++;
        }

        // Owned Pet Headwear Accessories
        foreach (var accId in _owner.Stats.OwnedAccessories)
        {
            var item = Accessories.All.FirstOrDefault(x => string.Equals(x.Id, accId, StringComparison.OrdinalIgnoreCase) && x.Id != "none");
            if (item is null) continue;
            var equipped = string.Equals(_owner.Stats.ActiveAccessory, accId, StringComparison.OrdinalIgnoreCase);
            var capAcc = accId;
            McBagWrap.Children.Add(BuildMcBagSlot($"shop/{item.IconFile}", "", equipped, $"头饰：{item.Label}（点击戴上/摘下）", () =>
            {
                _owner.Stats.ActiveAccessory = equipped ? "none" : capAcc;
                _owner.Stats.Save();
                _owner.RefreshUiFromRoom();
                _owner.PlayRoomUiSfx("sfx_pet");
                RebuildMcFishingEquipUi();
            }));
            slotsAdded++;
        }

        // Pad remaining slots to a clean 2-row x 11-col = 22 MC grid so it looks authentically like a Minecraft chest/inventory!
        var totalGridSlots = Math.Max(22, ((slotsAdded + 10) / 11) * 11);
        for (var i = slotsAdded; i < totalGridSlots; i++)
            McBagWrap.Children.Add(BuildMcBagSlot(null, "", false, "空槽位（可在杂货铺购买更多渔具、饵料与头饰）", null));
    }

    private Border BuildMcCoopChip(string? visitorId, string label, string tip)
    {
        var active = string.Equals(_coopFishingVisitorId ?? "", visitorId ?? "", StringComparison.OrdinalIgnoreCase);
        var b = new Border
        {
            Background = MakeBrush(active ? "#6E9A4E" : "#9E9E9E"),
            BorderBrush = MakeBrush(active ? "#E2F8C8" : "#555555"),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 4, 4),
            Cursor = Cursors.Hand,
            ToolTip = tip
        };
        b.Child = new TextBlock
        {
            Text = label,
            FontSize = 9.2,
            FontWeight = active ? FontWeights.Bold : FontWeights.Normal,
            Foreground = MakeBrush(active ? "#FFFFFF" : "#222222")
        };
        b.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            _coopFishingVisitorId = visitorId;
            _owner.PlayRoomUiSfx("sfx_pet");
            RebuildMcFishingEquipUi();
        };
        return b;
    }

    private Border BuildMcBagSlot(string? iconRel, string countText, bool equipped, string tip, Action? onClick)
    {
        // Authentic Minecraft recessed 3D bevel slot: dark top/left (#373737), white bottom/right (#FFFFFF), #8B8B8B center!
        var outer = new Border
        {
            Width = 38, Height = 38,
            Margin = new Thickness(1),
            Background = MakeBrush(equipped ? "#A99B68" : "#8B8B8B"),
            BorderThickness = new Thickness(2),
            BorderBrush = MakeBrush(equipped ? "#F2D04E" : "#373737"),
            ToolTip = tip,
            Cursor = onClick is not null ? Cursors.Hand : Cursors.Arrow
        };
        var inner = new Border
        {
            BorderThickness = new Thickness(0, 0, 1.5, 1.5),
            BorderBrush = MakeBrush(equipped ? "#FFF3B0" : "#DCDCDC")
        };
        var g = new Grid();
        if (!string.IsNullOrEmpty(iconRel))
        {
            var img = new Image
            {
                Source = LoadCachedAsset(iconRel),
                Width = 26, Height = 26,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            g.Children.Add(img);
        }
        if (!string.IsNullOrEmpty(countText))
        {
            var shadow = new TextBlock
            {
                Text = countText, FontSize = 9.2, FontWeight = FontWeights.Bold,
                Foreground = MakeBrush("#222222"), HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 1, 0)
            };
            var fg = new TextBlock
            {
                Text = countText, FontSize = 9.2, FontWeight = FontWeights.Bold,
                Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 2, 1)
            };
            g.Children.Add(shadow);
            g.Children.Add(fg);
        }
        inner.Child = g;
        outer.Child = inner;
        if (onClick is not null)
            outer.MouseLeftButtonDown += (_, e) => { e.Handled = true; onClick(); };
        return outer;
    }

    // ==================== 2. Smooth 60fps Animated Pier Fishing on Backyard Lake ====================

    private void EnsureFishingVisualsBuilt()
    {
        if (_fishingVisualsBuilt || YardFishingCanvas is null) return;
        _fishingVisualsBuilt = true;
        YardFishingCanvas.Children.Clear();

        // Co-op Neighbor standing beside the pet on the wooden pier!
        _pierNeighborImg = new Image
        {
            Width = 54, Height = 54, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_pierNeighborImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_pierNeighborImg, 452);
        Canvas.SetTop(_pierNeighborImg, 162);
        YardFishingCanvas.Children.Add(_pierNeighborImg);

        _pierNeighborRodImg = new Image
        {
            Width = 44, Height = 34, Stretch = Stretch.Uniform,
            Source = LoadCachedAsset("fishing/neighbor_rod.png"),
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_pierNeighborRodImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_pierNeighborRodImg, 482);
        Canvas.SetTop(_pierNeighborRodImg, 154);
        YardFishingCanvas.Children.Add(_pierNeighborRodImg);

        // Pet's held fishing rod (rotates smoothly during cast, wait, bite & tension fight!)
        _pierPetRodImg = new Image
        {
            Width = 56, Height = 44, Stretch = Stretch.Uniform,
            RenderTransformOrigin = new Point(0.14, 0.82),
            RenderTransform = _pierRodRot,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_pierPetRodImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_pierPetRodImg, 536);
        Canvas.SetTop(_pierPetRodImg, 148);
        YardFishingCanvas.Children.Add(_pierPetRodImg);

        // Smooth Quadratic Bezier Fishing Line!
        _fishingLineSeg = new QuadraticBezierSegment(new Point(600, 180), new Point(640, 230), true);
        _fishingLineFig = new PathFigure(new Point(584, 158), new PathSegment[] { _fishingLineSeg }, false);
        var lineGeo = new PathGeometry(new[] { _fishingLineFig });
        _fishingLinePath = new Path
        {
            Data = lineGeo,
            Stroke = MakeBrush("#E6F4FAFF"),
            StrokeThickness = 1.4,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        YardFishingCanvas.Children.Add(_fishingLinePath);

        // Night / Dusk glowing bobber aura
        _bobberGlowEllipse = new Ellipse
        {
            Width = 28, Height = 28,
            Fill = MakeBrush("#667BFF9E"),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        YardFishingCanvas.Children.Add(_bobberGlowEllipse);

        // Animated Bobber sprite
        _bobberImg = new Image
        {
            Width = 14, Height = 18, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_bobberImg, BitmapScalingMode.NearestNeighbor);
        YardFishingCanvas.Children.Add(_bobberImg);

        // Celebratory leaping river fish sprite!
        _leapingFishImg = new Image
        {
            Width = 60, Height = 36, Stretch = Stretch.Uniform,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = _leapingFishRot,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_leapingFishImg, BitmapScalingMode.NearestNeighbor);
        YardFishingCanvas.Children.Add(_leapingFishImg);

        // Crisp "❗ 咬钩了!" cue right above bobber
        _biteCueBadge = new Border
        {
            Background = MakeBrush("#EED93B2B"),
            BorderBrush = MakeBrush("#FFF6B8"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 2, 6, 2),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = "❗ 咬钩了！点湖面/按空格提竿！",
                FontSize = 9.8, FontWeight = FontWeights.Bold, Foreground = Brushes.White
            }
        };
        YardFishingCanvas.Children.Add(_biteCueBadge);
    }

    private void StartPierFishingSession()
    {
        EnsureYardVisualsBuilt();
        EnsureFishingVisualsBuilt();

        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        // Walk/place pet squarely onto the wooden pier facing right toward the lake!
        _yardPetX = 486;
        _yardPetY = 128;
        _yardPetTargetX = 486;
        _yardPetTargetY = 128;
        _yardPetScale.ScaleX = 1.0;
        _yardPetRot.Angle = 0;
        _yardPetOffset.Y = 0;
        if (_yardPetHost is not null)
        {
            Canvas.SetLeft(_yardPetHost, _yardPetX);
            Canvas.SetTop(_yardPetHost, _yardPetY);
        }

        // Setup held rod sprite matching equipped rod!
        var rodId = farm.EquippedFishingRod;
        var heldRel = rodId switch
        {
            "rod_master" => "fishing/held_rod_master.png",
            "rod_carbon" => "fishing/held_rod_carbon.png",
            _ => "fishing/held_rod_bamboo.png"
        };
        if (_pierPetRodImg is not null)
        {
            _pierPetRodImg.Source = LoadCachedAsset(heldRel);
            _pierPetRodImg.Visibility = Visibility.Visible;
        }

        // Setup co-op neighbor beside pet on pier if selected!
        var coop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        if (_pierNeighborImg is not null && _pierNeighborRodImg is not null)
        {
            if (coop is not null)
            {
                _pierNeighborImg.Source = LoadCachedAsset(coop.SpriteRelPath);
                _pierNeighborImg.Visibility = Visibility.Visible;
                _pierNeighborRodImg.Visibility = Visibility.Visible;
            }
            else
            {
                _pierNeighborImg.Visibility = Visibility.Collapsed;
                _pierNeighborRodImg.Visibility = Visibility.Collapsed;
            }
        }

        // Setup bobber sprite (glow bobber if night glow float equipped or at night/dusk)
        var phase = _owner.GetCurrentDayTimePhase();
        var useGlow = string.Equals(farm.EquippedFishingLine, "line_glow", StringComparison.OrdinalIgnoreCase);
        if (_bobberImg is not null)
            _bobberImg.Source = LoadCachedAsset(useGlow ? "fishing/bobber_glow.png" : "fishing/bobber_red.png");
        if (_bobberGlowEllipse is not null)
            _bobberGlowEllipse.Fill = MakeBrush(useGlow ? "#7768FFA0" : "#55FFE28A");

        // Launch Casting phase!
        HideFishingOverlays();
        _fishingPhase = PierFishingPhase.Casting;
        _fishingStateTimer = 0;
        _fishingNibbleDone = false;
        _fishingHoldInput = false;
        _bobStartX = 582; _bobStartY = 154;
        _bobTargetX = 626 + Random.Shared.NextDouble() * 72.0;
        _bobTargetY = 205 + Random.Shared.NextDouble() * 70.0;
        _bobX = _bobStartX; _bobY = _bobStartY;

        if (_bobberImg is not null)
        {
            Canvas.SetLeft(_bobberImg, _bobX - 7);
            Canvas.SetTop(_bobberImg, _bobY - 11);
            _bobberImg.Visibility = Visibility.Visible;
        }
        if (_fishingLinePath is not null)
        {
            _fishingLinePath.Visibility = Visibility.Visible;
            UpdatePierLineAndBobberVisuals(phase is DayTimePhase.Dusk or DayTimePhase.Night || useGlow);
        }
        if (_leapingFishImg is not null) _leapingFishImg.Visibility = Visibility.Collapsed;
        if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;

        var loadout = RiverFishCatalog.ComputeLoadoutStats(farm, phase, _owner.GetCurrentWeatherKind(), _coopFishingVisitorId);
        _fishingWaitTarget = Math.Clamp((3.2 + Random.Shared.NextDouble() * 3.0) / (1.0 + loadout.BiteSpeedBonus), 1.4, 5.5);

        _owner.PlayRoomUiSfx("sfx_pet");
        var partnerMsg = coop is not null ? $"和{coop.Name}并肩坐在木栈桥抛竿啦！" : "在清澈的山丘湖栈桥稳稳抛出一竿！";
        ShowRoomBubble($"{partnerMsg} 静待浮漂沉水后点击湖面或按空格提竿～", 3.2);
    }

    private void StopPierFishing()
    {
        _fishingPhase = PierFishingPhase.None;
        _fishingHoldInput = false;
        _hookedFish = null;
        HideFishingOverlays();
        if (_pierPetRodImg is not null) _pierPetRodImg.Visibility = Visibility.Collapsed;
        if (_pierNeighborImg is not null) _pierNeighborImg.Visibility = Visibility.Collapsed;
        if (_pierNeighborRodImg is not null) _pierNeighborRodImg.Visibility = Visibility.Collapsed;
        if (_fishingLinePath is not null) _fishingLinePath.Visibility = Visibility.Collapsed;
        if (_bobberImg is not null) _bobberImg.Visibility = Visibility.Collapsed;
        if (_bobberGlowEllipse is not null) _bobberGlowEllipse.Visibility = Visibility.Collapsed;
        if (_leapingFishImg is not null) _leapingFishImg.Visibility = Visibility.Collapsed;
        if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;
    }

    private void HideFishingOverlays()
    {
        if (FishingFightHud is not null) FishingFightHud.Visibility = Visibility.Collapsed;
        if (FishingResultCard is not null) FishingResultCard.Visibility = Visibility.Collapsed;
    }

    private void SpawnWaterRipple(double cx, double cy, double maxR = 26, double life = 0.72)
    {
        if (YardFishingCanvas is null) return;
        var phase = _owner.GetCurrentDayTimePhase();
        var stroke = phase switch
        {
            DayTimePhase.Dusk => "#BBFFD8A8",
            DayTimePhase.Night => "#99B8E6FF",
            _ => "#CCE6FAFF"
        };
        var el = new Ellipse
        {
            Width = 6, Height = 3,
            Stroke = MakeBrush(stroke),
            StrokeThickness = 1.4,
            Fill = Brushes.Transparent,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(el, cx - 3);
        Canvas.SetTop(el, cy - 1.5);
        YardFishingCanvas.Children.Add(el);
        _waterRipples.Add(new WaterRippleFx { Visual = el, Cx = cx, Cy = cy, Life = life, MaxRadius = maxR });
    }

    private void OnYardLakeMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_fishingPhase == PierFishingPhase.None || _fishingPhase == PierFishingPhase.Result)
        {
            OpenFishingEquipOverlay();
            return;
        }
        if (_fishingPhase == PierFishingPhase.Biting)
        {
            BeginFishTensionFight();
            return;
        }
        if (_fishingPhase == PierFishingPhase.Fighting)
        {
            _fishingHoldInput = true;
            return;
        }
        if (_fishingPhase == PierFishingPhase.Waiting)
        {
            ShowRoomBubble("浮漂还没沉下去呢，再耐心等鱼儿上钩哦～（右键可收竿）", 2.0);
        }
    }

    private void OnYardLakeMouseUp(object sender, MouseButtonEventArgs e)
    {
        _fishingHoldInput = false;
    }

    private void OnFishingContinueClick(object sender, RoutedEventArgs e) => StartPierFishingSession();
    private void OnFishingSwapEquipClick(object sender, RoutedEventArgs e)
    {
        HideFishingOverlays();
        OpenFishingEquipOverlay();
    }
    private void OnFishingExitClick(object sender, RoutedEventArgs e)
    {
        StopPierFishing();
        ShowRoomBubble("收竿歇一会儿，顺便去看看菜园的蔬菜长高没有吧～", 2.6);
    }

    private void BeginFishTensionFight()
    {
        var farm = _owner.Stats.Farm;
        var phase = _owner.GetCurrentDayTimePhase();
        var weather = _owner.GetCurrentWeatherKind();
        var loadout = RiverFishCatalog.ComputeLoadoutStats(farm, phase, weather, _coopFishingVisitorId);

        _hookedFish = RiverFishCatalog.RollRiverFishSpecies(farm, phase, weather, _coopFishingVisitorId);
        _fishingPhase = PierFishingPhase.Fighting;
        _fishingStateTimer = 0;
        _barWidth = loadout.GreenZoneRatio;
        _barPos = Math.Clamp(0.45 - _barWidth * 0.5, 0, 1.0 - _barWidth);
        _barVel = 0;
        _fishPos = 0.45;
        _fishTarget = 0.65;
        _fishDecisionTimer = 0.35;
        _catchProgress = 0.30;
        _fishingHoldInput = false;

        if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;
        if (FishingFightHud is not null)
        {
            FishingFightHud.Visibility = Visibility.Visible;
            var tierHint = _hookedFish.Rarity switch
            {
                FishRarity.Legendary => "⚡ 巨型河鱼王爆发拉扯！稳住！",
                FishRarity.Scarce => "✨ 稀缺大鱼中钩！注意控线节奏！",
                FishRarity.Classic => "🐟 有力道的经典河鲜上钩啦！",
                _ => "🎣 鱼儿上钩了！按住鼠标/空格控鱼！"
            };
            FishingFightTitle.Text = tierHint;
            FishingFightFishImg.Source = LoadCachedAsset(_hookedFish.IconRelPath);
        }

        SpawnWaterRipple(_bobX, _bobY, 34, 0.75);
        SpawnYardParticles(_bobX, _bobY, Color.FromRgb(220, 246, 255), 10, gravity: 210, upVy: -95);
        _owner.PlayRoomUiSfx("sfx_pet");

        var coop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        if (coop is not null) ShowRoomBubble($"{coop.Name}：{coop.CheerLine}", 2.6);
    }

    private void CompleteFishCatch()
    {
        if (_hookedFish is null) { StopPierFishing(); return; }
        var phase = _owner.GetCurrentDayTimePhase();
        var weather = _owner.GetCurrentWeatherKind();
        _lastCatchResult = RiverFishCatalog.CommitCatch(_hookedFish, _owner.Stats, phase, weather, _coopFishingVisitorId);
        _owner.Stats.Save();
        _owner.RefreshUiFromRoom();
        UpdateHeaderAndCozyUi();

        if (FishingFightHud is not null) FishingFightHud.Visibility = Visibility.Collapsed;
        if (_bobberImg is not null) _bobberImg.Visibility = Visibility.Collapsed;
        if (_bobberGlowEllipse is not null) _bobberGlowEllipse.Visibility = Visibility.Collapsed;
        if (_fishingLinePath is not null) _fishingLinePath.Visibility = Visibility.Collapsed;

        // Launch celebratory parabolic river fish leap!
        _fishingPhase = PierFishingPhase.Leaping;
        _fishingStateTimer = 0;
        _leapStartX = _bobX;
        _leapStartY = _bobY;
        _leapEndX = 532;
        _leapEndY = 166;
        if (_leapingFishImg is not null)
        {
            _leapingFishImg.Source = LoadCachedAsset(_lastCatchResult.Def.IconRelPath);
            _leapingFishImg.Visibility = Visibility.Visible;
        }
        SpawnWaterRipple(_bobX, _bobY, 42, 0.85);
        SpawnYardParticles(_bobX, _bobY, Color.FromRgb(255, 232, 118), 12, gravity: 150, upVy: -120);
        _owner.PlayRoomUiSfx("sfx_coin");
    }

    private void ShowFishingResultBanner()
    {
        _fishingPhase = PierFishingPhase.Result;
        if (_leapingFishImg is not null) _leapingFishImg.Visibility = Visibility.Collapsed;
        if (_lastCatchResult is null || FishingResultCard is null) return;

        var res = _lastCatchResult;
        FishingResultImg.Source = LoadCachedAsset(res.Def.IconRelPath);
        var crown = res.Entry.IsRecord ? "👑 新纪录! " : "";
        var newTag = res.IsNewSpecies ? " [图鉴+1]" : "";
        FishingResultName.Text = $"{crown}{res.Def.Name}{newTag}";
        FishingResultRarity.Text = RiverFishCatalog.RarityLabel(res.Def.Rarity);
        FishingResultRarityBadge.Background = MakeBrush(RiverFishCatalog.RarityColorHex(res.Def.Rarity));

        var jin = res.Entry.WeightGrams / 500.0;
        var extra = res.BonusSecondEntry is not null
            ? $"\n✨ 大号抄网触发一竿双鱼！额外捞起「{res.BonusSecondEntry.Name}」({res.BonusSecondEntry.WeightGrams / 500.0:F2}斤)！"
            : "";
        FishingResultStats.Text = $"重量：{jin:F2} 斤（{res.Entry.WeightGrams}g）· 体长：{res.Entry.LengthCm:F1} cm\n{res.Def.HabitatNote}（已入统一仓库活鱼鱼护）{extra}";
        FishingResultCard.Visibility = Visibility.Visible;
    }

    private void TickFishingAnimations(double dt)
    {
        _fishingAnimClock += dt;

        // Gentle breathing on MC Equipment Preview pet while overlay is open
        if (_fishingEquipOpen && McPreviewPetScale is not null)
        {
            var breath = 1.0 + Math.Sin(_fishingAnimClock * 3.0) * 0.025;
            McPreviewPetScale.ScaleX = 2.0 - breath;
            McPreviewPetScale.ScaleY = breath;
        }

        // Update expanding water ripples even right after catch!
        for (var i = _waterRipples.Count - 1; i >= 0; i--)
        {
            var rp = _waterRipples[i];
            rp.Age += dt;
            if (rp.Age >= rp.Life)
            {
                YardFishingCanvas?.Children.Remove(rp.Visual);
                _waterRipples.RemoveAt(i);
                continue;
            }
            var t = rp.Age / rp.Life;
            var r = 4.0 + rp.MaxRadius * t;
            rp.Visual.Width = r * 2.0;
            rp.Visual.Height = r * 0.9;
            rp.Visual.Opacity = Math.Max(0, 1.0 - t);
            Canvas.SetLeft(rp.Visual, rp.Cx - r);
            Canvas.SetTop(rp.Visual, rp.Cy - r * 0.45);
        }

        if (!_inYardMode || _fishingPhase == PierFishingPhase.None) return;

        // Gentle co-op neighbor bob on pier
        if (_pierNeighborImg is not null && _pierNeighborImg.Visibility == Visibility.Visible)
        {
            var nb = Math.Sin(_fishingAnimClock * 2.6) * 2.2;
            Canvas.SetTop(_pierNeighborImg, 162 + nb);
            if (_pierNeighborRodImg is not null)
                Canvas.SetTop(_pierNeighborRodImg, 154 + nb);
        }

        _fishingStateTimer += dt;
        var phase = _owner.GetCurrentDayTimePhase();
        var showNightGlow = phase is DayTimePhase.Dusk or DayTimePhase.Night
                            || string.Equals(_owner.Stats.Farm.EquippedFishingLine, "line_glow", StringComparison.OrdinalIgnoreCase);

        if (_fishingPhase == PierFishingPhase.Casting)
        {
            const double castDur = 0.62;
            var t = Math.Clamp(_fishingStateTimer / castDur, 0, 1);
            // Smooth ease-out cast + high parabolic lob!
            var ease = 1.0 - Math.Pow(1.0 - t, 2.2);
            _rodAngleDeg = t < 0.35 ? -28.0 * (t / 0.35) : (-28.0 + 38.0 * ((t - 0.35) / 0.65));
            _bobX = _bobStartX + (_bobTargetX - _bobStartX) * ease;
            _bobY = _bobStartY + (_bobTargetY - _bobStartY) * ease - Math.Sin(t * Math.PI) * 58.0;
            _lineSagPx = 12.0 + Math.Sin(t * Math.PI) * 24.0;

            if (t >= 1.0)
            {
                _fishingPhase = PierFishingPhase.Waiting;
                _fishingStateTimer = 0;
                _rodAngleDeg = 4.0;
                SpawnWaterRipple(_bobX, _bobY, 26, 0.72);
                SpawnYardParticles(_bobX, _bobY, Color.FromRgb(186, 232, 255), 7, gravity: 210, upVy: -68);
            }
        }
        else if (_fishingPhase == PierFishingPhase.Waiting)
        {
            _rodAngleDeg = 4.0 + Math.Sin(_fishingAnimClock * 1.8) * 1.8;
            _bobX = _bobTargetX + Math.Sin(_fishingAnimClock * 1.4) * 1.5;
            _bobY = _bobTargetY + Math.Sin(_fishingAnimClock * 3.1) * 2.2;
            _lineSagPx = 22.0 + Math.Sin(_fishingAnimClock * 2.0) * 3.0;

            // Subtle nibble cue right before bite!
            if (!_fishingNibbleDone && _fishingStateTimer >= _fishingWaitTarget * 0.68)
            {
                _fishingNibbleDone = true;
                SpawnWaterRipple(_bobX, _bobY, 18, 0.58);
                _bobY += 4.5;
            }
            if (_fishingStateTimer >= _fishingWaitTarget)
            {
                _fishingPhase = PierFishingPhase.Biting;
                _fishingStateTimer = 0;
                SpawnWaterRipple(_bobX, _bobY, 32, 0.75);
                SpawnYardParticles(_bobX, _bobY, Color.FromRgb(210, 244, 255), 10, gravity: 220, upVy: -86);
                _owner.PlayRoomUiSfx("sfx_pet");
                if (_biteCueBadge is not null)
                {
                    Canvas.SetLeft(_biteCueBadge, Math.Clamp(_bobX - 96, 468, 560));
                    Canvas.SetTop(_biteCueBadge, Math.Max(14, _bobY - 46));
                    _biteCueBadge.Visibility = Visibility.Visible;
                }
            }
        }
        else if (_fishingPhase == PierFishingPhase.Biting)
        {
            // Bobber plunges & jitters underwater!
            _rodAngleDeg = 14.0 + Math.Sin(_fishingAnimClock * 36.0) * 4.5;
            _bobX = _bobTargetX + Math.Sin(_fishingAnimClock * 42.0) * 3.0;
            _bobY = _bobTargetY + 8.0 + Math.Cos(_fishingAnimClock * 32.0) * 2.5;
            _lineSagPx = 5.0;

            if (_fishingStateTimer >= 1.9)
            {
                // Missed hook window -> calmly reset to waiting
                _fishingPhase = PierFishingPhase.Waiting;
                _fishingStateTimer = 0;
                _fishingNibbleDone = false;
                _fishingWaitTarget = 2.6 + Random.Shared.NextDouble() * 2.0;
                if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;
                ShowRoomBubble("鱼儿轻啄了一口游走啦，浮漂还在水中，继续静候下一口！", 2.4);
            }
        }
        else if (_fishingPhase == PierFishingPhase.Fighting && _hookedFish is not null)
        {
            // Move river fish smoothly according to its authentic fighting style!
            _fishDecisionTimer -= dt;
            if (_fishDecisionTimer <= 0)
            {
                (_fishDecisionTimer, var maxJump) = _hookedFish.FightStyle switch
                {
                    FishFightStyle.FrenziedKing => (0.34 + Random.Shared.NextDouble() * 0.42, 0.72),
                    FishFightStyle.Darter       => (0.45 + Random.Shared.NextDouble() * 0.50, 0.58),
                    FishFightStyle.HeavyPull    => (0.72 + Random.Shared.NextDouble() * 0.65, 0.46),
                    _                           => (0.85 + Random.Shared.NextDouble() * 0.70, 0.34)
                };
                var delta = (Random.Shared.NextDouble() * 2.0 - 1.0) * maxJump;
                _fishTarget = Math.Clamp(_fishPos + delta, 0.06, 0.94);
            }
            var fishSpeed = _hookedFish.FightStyle switch
            {
                FishFightStyle.FrenziedKing => 1.55,
                FishFightStyle.Darter       => 1.25,
                FishFightStyle.HeavyPull    => 0.92,
                _                           => 0.68
            };
            _fishPos += (_fishTarget - _fishPos) * Math.Min(1.0, dt * fishSpeed * 3.4);

            // Controllable green zone physics (hold Mouse/Space to accelerate right, release to glide left!)
            var accel = _fishingHoldInput ? 2.65 : -2.25;
            _barVel = Math.Clamp(_barVel + accel * dt, -1.35, 1.35);
            _barPos += _barVel * dt;
            var maxBar = Math.Max(0.05, 1.0 - _barWidth);
            if (_barPos <= 0) { _barPos = 0; if (_barVel < 0) _barVel = -_barVel * 0.25; }
            else if (_barPos >= maxBar) { _barPos = maxBar; if (_barVel > 0) _barVel = -_barVel * 0.25; }

            var inGreen = _fishPos >= _barPos - 0.02 && _fishPos <= _barPos + _barWidth + 0.02;
            var gainRate = _hookedFish.Rarity switch
            {
                FishRarity.Legendary => 0.22,
                FishRarity.Scarce    => 0.26,
                FishRarity.Classic   => 0.30,
                _                    => 0.35
            };
            var drainRate = _hookedFish.Rarity == FishRarity.Legendary ? 0.16 : 0.12;
            _catchProgress = Math.Clamp(_catchProgress + (inGreen ? gainRate : -drainRate) * dt, 0.0, 1.0);

            // Live rod flex, bobber thrash, taut vibrating fishing line & water spray!
            _rodAngleDeg = -18.0 + (_fishingHoldInput ? -10.0 : 4.0) + Math.Sin(_fishingAnimClock * 26.0) * 3.5;
            _bobX = _bobTargetX + (_fishPos - 0.5) * 62.0;
            _bobY = _bobTargetY + Math.Sin(_fishingAnimClock * 18.0) * 5.0;
            _lineSagPx = inGreen ? -4.0 : 4.0;

            _fightSplashClock += dt;
            if (_fightSplashClock >= 0.22)
            {
                _fightSplashClock = 0;
                SpawnWaterRipple(_bobX, _bobY, 24, 0.55);
                SpawnYardParticles(_bobX, _bobY, Color.FromRgb(226, 248, 255), 5, gravity: 210, upVy: -80);
            }

            // Update Fight HUD visual positions
            const double trackW = 266.0;
            if (FishingGreenZone is not null && FishingFishMarker is not null && FishingProgressFill is not null)
            {
                FishingGreenZone.Width = Math.Max(34, trackW * _barWidth);
                Canvas.SetLeft(FishingGreenZone, _barPos * trackW);
                FishingGreenZone.Background = MakeBrush(inGreen ? "#CC5ED96A" : "#99D99B4E");
                Canvas.SetLeft(FishingFishMarker, Math.Clamp(_fishPos * trackW - 14, 0, trackW - 28));
                FishingProgressFill.Width = trackW * _catchProgress;
            }

            if (_catchProgress >= 1.0)
            {
                CompleteFishCatch();
                return;
            }
            if (_catchProgress <= 0.0)
            {
                if (FishingFightHud is not null) FishingFightHud.Visibility = Visibility.Collapsed;
                _fishingPhase = PierFishingPhase.Waiting;
                _fishingStateTimer = 0;
                _fishingNibbleDone = false;
                _fishingWaitTarget = 2.8;
                ShowRoomBubble($"哎呀，力气好大的「{_hookedFish.Name}」挣脱跑掉啦！升级鱼竿/PE线组能扩大控鱼绿区哦～", 3.4);
                _hookedFish = null;
                return;
            }
        }
        else if (_fishingPhase == PierFishingPhase.Leaping)
        {
            const double leapDur = 0.85;
            var t = Math.Clamp(_fishingStateTimer / leapDur, 0, 1);
            var fx = _leapStartX + (_leapEndX - _leapStartX) * t;
            var fy = _leapStartY + (_leapEndY - _leapStartY) * t - Math.Sin(t * Math.PI) * 96.0;
            if (_leapingFishImg is not null)
            {
                Canvas.SetLeft(_leapingFishImg, fx - 30);
                Canvas.SetTop(_leapingFishImg, fy - 18);
                _leapingFishRot.Angle = -35.0 + t * 70.0;
            }
            _rodAngleDeg = -22.0 * (1.0 - t);
            if (t >= 1.0)
            {
                ShowFishingResultBanner();
                return;
            }
        }

        // Apply updated rod angle, bobber placement, glow aura & quadratic Bezier line!
        UpdatePierLineAndBobberVisuals(showNightGlow);
    }

    internal void AdvanceFishingForRenderTest(double seconds)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(seconds / 0.05));
        var dt = seconds / steps;
        for (var i = 0; i < steps; i++) TickFishingAnimations(dt);
    }

    private void UpdatePierLineAndBobberVisuals(bool showNightGlow)
    {
        _pierRodRot.Angle = _rodAngleDeg;
        if (_bobberImg is not null && _bobberImg.Visibility == Visibility.Visible)
        {
            Canvas.SetLeft(_bobberImg, _bobX - 7);
            Canvas.SetTop(_bobberImg, _bobY - 11);
            if (_bobberGlowEllipse is not null)
            {
                _bobberGlowEllipse.Visibility = showNightGlow ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(_bobberGlowEllipse, _bobX - 14);
                Canvas.SetTop(_bobberGlowEllipse, _bobY - 14);
                _bobberGlowEllipse.Opacity = 0.45 + 0.35 * Math.Abs(Math.Sin(_fishingAnimClock * 3.5));
            }
        }
        if (_fishingLineFig is not null && _fishingLineSeg is not null && _fishingLinePath is not null && _fishingLinePath.Visibility == Visibility.Visible)
        {
            var rad = _rodAngleDeg * Math.PI / 180.0;
            const double pivotX = 544.0, pivotY = 184.0;
            const double tipOffX = 43.0, tipOffY = -32.0;
            var tipX = pivotX + tipOffX * Math.Cos(rad) - tipOffY * Math.Sin(rad);
            var tipY = pivotY + tipOffX * Math.Sin(rad) + tipOffY * Math.Cos(rad);

            _fishingLineFig.StartPoint = new Point(tipX, tipY);
            var midX = (tipX + _bobX) * 0.5;
            var midY = (tipY + _bobY) * 0.5 + _lineSagPx;
            _fishingLineSeg.Point1 = new Point(midX, midY);
            _fishingLineSeg.Point2 = new Point(_bobX, _bobY - 4);
        }
    }
}
