using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private enum OutdoorScene { None, Garden, Lake, Store }
    private enum YardToolMode { Smart, Plant, Water, Fertilize, UpgradeSoil }
    private enum YardPetActionKind { Idle, Walk, Dig, Water, Harvest }

    private sealed class YardFxParticle
    {
        public required UIElement Visual { get; init; }
        public double X, Y, Vx, Vy, Gravity, Age, Life;
        public bool FadeOut = true;
    }

    private sealed class YardPlotVisual
    {
        public int Index;
        public required Border HitBorder;
        public required Image SoilImg;
        public required Image CropImg;
        public required Image StatusImg;
        public required TextBlock BadgeText;
        public required ScaleTransform CropScale;
        public required RotateTransform CropRot;
        public double BaseLeft, BaseTop;
    }

    private OutdoorScene _outdoorScene = OutdoorScene.None;
    private bool _inYardMode => _outdoorScene == OutdoorScene.Garden;
    private bool _inLakeMode => _outdoorScene == OutdoorScene.Lake;
    private bool _inStoreMode => _outdoorScene == OutdoorScene.Store;

    private bool _storageOpen;
    private int _storageTab; // 0=种子/化肥, 1=鲜蔬农产, 2=渔具/饵料, 3=活鱼鱼护, 4=宝物杂物
    private YardToolMode _yardTool = YardToolMode.Smart;
    private string _selectedSeedId = "bokchoy";
    private string _selectedFertId = "fert_normal";
    private string _appliedYardBgKey = string.Empty;

    private readonly List<YardPlotVisual> _yardPlotVisuals = new();
    private readonly List<YardFxParticle> _yardFxParticles = new();
    private readonly List<(Ellipse Dot, double BaseX, double BaseY, double Phase)> _yardFireflies = new();

    // v0.97.5 4-Season System (auto-follows DateTime.Now.Month by default; clickable preview cycle!)
    private SeasonKind? _seasonOverride;
    private readonly List<(Image Img, double X, double Y, double Speed)> _yardClouds = new();
    private readonly List<LivingParticle> _yardSmokePuffs = new();
    private readonly List<LivingParticle> _yardSeasonParticles = new();
    private SeasonKind _yardBuiltParticleSeason = (SeasonKind)(-1);
    private Ellipse? _yardLanternHalo;
    private Ellipse? _yardWindowHalo;

    // Smooth dedicated multi-frame animated pet actor inside the 2.5D Garden (with exact 179x200 aligned headwear & 4-phase lighting!)
    private Canvas? _yardPetHost;
    private Image? _yardPetImg;
    private Image? _yardPetWearImg;
    private Ellipse? _yardPetLightHalo;
    private ScaleTransform _yardPetScale = new(1, 1);
    private RotateTransform _yardPetRot = new(0);
    private TranslateTransform _yardPetOffset = new(0, 0);
    private double _yardPetX = 274, _yardPetY = 74;
    private double _yardPetTargetX = 274, _yardPetTargetY = 74;
    private double _yardPetActionTimer;
    private YardPetActionKind _yardPetAction = YardPetActionKind.Idle;
    private double _yardAnimClock;
    private double _yardFrameClock;
    private int _yardFrameIdx;
    private double _yardSyncClock;

    internal bool IsInYardModeForTest => _inYardMode;
    internal bool IsInLakeModeForTest => _inLakeMode;
    internal bool IsStorageOpenForTest => _storageOpen;
    internal string AppliedYardBgKeyForTest => _appliedYardBgKey;
    internal string OutdoorSceneForTest => _outdoorScene.ToString();
    internal string ActiveOutdoorSeasonKeyForTest => WeatherService.SeasonKey(GetActiveOutdoorSeason());
    internal void SetYardModeForTest(bool inYard) => SetOutdoorScene(inYard ? OutdoorScene.Garden : OutdoorScene.None);
    internal void SetLakeModeForTest(bool inLake) => SetOutdoorScene(inLake ? OutdoorScene.Lake : OutdoorScene.None);
    internal void SetOutdoorSeasonOverrideForTest(SeasonKind? season)
    {
        _seasonOverride = season;
        RefreshActiveOutdoorSeasonVisuals();
    }
    internal void OpenStorageForTest(int tab = 0) { _storageTab = Math.Clamp(tab, 0, 4); OpenStorageOverlay(); }
    internal void CloseStorageForTest() => CloseStorageOverlay();

    private SeasonKind GetActiveOutdoorSeason() => _seasonOverride ?? _owner.GetCurrentSeason();

    private void OnCycleOutdoorSeasonClick(object sender, RoutedEventArgs e)
    {
        _seasonOverride = _seasonOverride switch
        {
            null              => SeasonKind.Spring,
            SeasonKind.Spring => SeasonKind.Summer,
            SeasonKind.Summer => SeasonKind.Autumn,
            SeasonKind.Autumn => SeasonKind.Winter,
            _                 => null
        };
        _owner.PlayRoomUiSfx("sfx_pet");
        RefreshActiveOutdoorSeasonVisuals();
    }

    private void RefreshActiveOutdoorSeasonVisuals()
    {
        UpdateOutdoorNavHighlights();
        if (_inYardMode) SyncYardVisuals(forceBackdrop: true);
        if (_inLakeMode) SyncLakeVisuals(forceBackdrop: true);
        if (_inStoreMode) SyncStoreBackdropAndKeeper(forceBackdrop: true);
        if (_fishingEquipOpen) RebuildMcFishingEquipUi();
    }

    /// <summary>Strict sleep-state blocker: pet CANNOT garden, fish, shop or cook while sleeping in bed!</summary>
    private bool IsBlockedBySleep(string actionDesc)
    {
        if (!_owner.IsSleepingForTest) return false;
        ShowRoomBubble($"奶娃正在床上香甜睡觉恢复健康呢～请先点击「起床」再去{actionDesc}哦！", 3.4);
        return true;
    }

    /// <summary>If sleep starts (user click or 23:00 curfew) while outdoors or cooking, safely pull pet back indoors!</summary>
    private void ForceReturnIndoorsIfSleeping()
    {
        if (!_owner.IsSleepingForTest) return;
        if (_fishingPhase != PierFishingPhase.None) StopPierFishing();
        if (_fishingEquipOpen) CloseFishingEquipOverlay();
        if (_vkPhase != VisualCookPhase.Idle) ResetIndoorCookToIdle();
        if (_indoorKitchenOpen) CloseIndoorKitchenDrawer();
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None, bypassSleepCheck: true);
    }

    private void OnToggleYardModeClick(object sender, RoutedEventArgs e)
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        else SetOutdoorScene(OutdoorScene.Garden);
    }

    private void OnSwitchOutdoorNavClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        var target = tag switch
        {
            "garden" => OutdoorScene.Garden,
            "lake"   => OutdoorScene.Lake,
            "store"  => OutdoorScene.Store,
            _        => OutdoorScene.None
        };
        SetOutdoorScene(target);
    }

    private void OnSignpostIndoorClick(object sender, MouseButtonEventArgs e) { e.Handled = true; SetOutdoorScene(OutdoorScene.None); }
    private void OnSignpostGardenClick(object sender, MouseButtonEventArgs e) { e.Handled = true; SetOutdoorScene(OutdoorScene.Garden); }
    private void OnSignpostLakeClick(object sender, MouseButtonEventArgs e)   { e.Handled = true; SetOutdoorScene(OutdoorScene.Lake); }
    private void OnSignpostStoreClick(object sender, MouseButtonEventArgs e)  { e.Handled = true; SetOutdoorScene(OutdoorScene.Store); }

    // Backward-compatible entry point kept for internal callers
    private void SetYardMode(bool inYard) => SetOutdoorScene(inYard ? OutdoorScene.Garden : OutdoorScene.None);

    private void SetOutdoorScene(OutdoorScene target, bool bypassSleepCheck = false)
    {
        if (target != OutdoorScene.None && !bypassSleepCheck && IsBlockedBySleep("出门游玩与劳作"))
            return;

        if (_outdoorScene == target)
        {
            if (target == OutdoorScene.Store) RebuildStoreCatalogUi();
            else if (target == OutdoorScene.Lake) SyncLakeVisuals(forceBackdrop: false);
            return;
        }

        // Cleanly stop fishing if leaving Lake
        if (_outdoorScene == OutdoorScene.Lake && target != OutdoorScene.Lake)
            StopPierFishing();
        // Close indoor cooking drawer if stepping outdoors
        if (target != OutdoorScene.None)
        {
            if (_vkPhase != VisualCookPhase.Idle) ResetIndoorCookToIdle();
            CloseIndoorKitchenDrawer();
        }

        _outdoorScene = target;

        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        if (target != OutdoorScene.None && _decorateMode)
        {
            _decorateMode = false;
            _layout.Save();
            UpdateDecorateModeUi();
        }
        if (target != OutdoorScene.None && DrawerPanel.Visibility == Visibility.Visible)
            DrawerPanel.Visibility = Visibility.Collapsed;

        // Toggle exactly ONE active scene stage & its contextual bottom panel!
        var isOut = target != OutdoorScene.None;
        IndoorStageHost.Visibility = target == OutdoorScene.None ? Visibility.Visible : Visibility.Collapsed;
        YardStageHost.Visibility = target == OutdoorScene.Garden ? Visibility.Visible : Visibility.Collapsed;
        LakeStageHost.Visibility = target == OutdoorScene.Lake ? Visibility.Visible : Visibility.Collapsed;
        StoreStageHost.Visibility = target == OutdoorScene.Store ? Visibility.Visible : Visibility.Collapsed;

        if (OutdoorNavBar is not null) OutdoorNavBar.Visibility = isOut ? Visibility.Visible : Visibility.Collapsed;
        if (YardToolBarBorder is not null) YardToolBarBorder.Visibility = target == OutdoorScene.Garden ? Visibility.Visible : Visibility.Collapsed;
        if (LakeActionBarBorder is not null) LakeActionBarBorder.Visibility = target == OutdoorScene.Lake ? Visibility.Visible : Visibility.Collapsed;
        if (StoreTradePanelBorder is not null) StoreTradePanelBorder.Visibility = target == OutdoorScene.Store ? Visibility.Visible : Visibility.Collapsed;

        if (YardToggleBtn is not null)
        {
            YardToggleBtn.Content = isOut ? "回小窝" : "出门";
            YardToggleBtn.Background = isOut ? DecOnBg : DecOffBg;
        }
        if (DecorateToggleBtn is not null) DecorateToggleBtn.IsEnabled = !isOut;
        if (DrawerToggleBtn is not null) DrawerToggleBtn.IsEnabled = !isOut;
        if (KitchenBtn is not null) KitchenBtn.IsEnabled = !isOut && !_owner.IsSleepingForTest;

        UpdateOutdoorNavHighlights();

        if (target == OutdoorScene.Garden)
        {
            _owner.Stats.Farm.AdvanceTime(DateTime.Now, _owner.GetCurrentWeatherKind());
            EnsureYardVisualsBuilt();
            SyncYardVisuals(forceBackdrop: true);
            RebuildYardToolbarUi();
            ShowRoomBubble("来到田园菜园啦！点路牌可前往「山丘清溪湖」垂钓或「村口杂货铺」找老林叔～", 3.6);
        }
        else if (target == OutdoorScene.Lake)
        {
            _bubbleTimer.Stop();
            RoomBubble.Visibility = Visibility.Collapsed;
            EnsureLakeVisualsBuilt();
            SyncLakeVisuals(forceBackdrop: true);
            UpdateLakeActionBarUi();
            ShowRoomBubble("来到风景优美的山丘清溪湖！点湖面或「抛竿垂钓」开始垂钓，点「垂钓行囊」搭配渔具与邻里同钓～", 3.6);
        }
        else if (target == OutdoorScene.Store)
        {
            _bubbleTimer.Stop();
            RoomBubble.Visibility = Visibility.Collapsed;
            OnEnterVillageStoreScene();
        }
        else
        {
            ApplyTierSizeAndRebuild();
            if (_layout.CurrentFloor == 1) PulseRoomDoorOpen(0.9, playSfx: false);
        }

        SyncDoorKnockBadgePosition();

        UpdateHeaderAndCozyUi();
        ClampWindowToWorkArea();
    }

    private void UpdateOutdoorNavHighlights()
    {
        if (OutNavGardenBtn is not null) OutNavGardenBtn.Background = _outdoorScene == OutdoorScene.Garden ? DecOnBg : DecOffBg;
        if (OutNavLakeBtn is not null) OutNavLakeBtn.Background = _outdoorScene == OutdoorScene.Lake ? DecOnBg : DecOffBg;
        if (OutNavStoreBtn is not null) OutNavStoreBtn.Background = _outdoorScene == OutdoorScene.Store ? DecOnBg : DecOffBg;
        var season = GetActiveOutdoorSeason();
        var sLabel = WeatherService.SeasonLabel(season);
        if (OutdoorSeasonBtn is not null)
        {
            OutdoorSeasonBtn.Content = $"四季 · {sLabel}";
            OutdoorSeasonBtn.Background = _seasonOverride.HasValue ? DecOnBg : DecOffBg;
        }
        if (OutdoorTimeBadge is not null)
        {
            var phaseName = _owner.GetCurrentDayTimePhase() switch
            {
                DayTimePhase.Morning => "清晨微光",
                DayTimePhase.Dusk    => "暮色晚霞",
                DayTimePhase.Night   => "星夜暖灯",
                _                    => "晴朗白天"
            };
            OutdoorTimeBadge.Text = $"{sLabel}季 · {phaseName}";
        }
    }

    /// <summary>Build a Viewbox-wrapped native 179x200 Pet+Wear composite so every headwear sits with 0.0px error!</summary>
    private static (Canvas Host, Image PetImg, Image WearImg, Ellipse LightHalo) BuildAlignedOutdoorPet(
        double displayW, double displayH, TransformGroup tg)
    {
        var host = new Canvas
        {
            Width = displayW, Height = displayH, IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.92), RenderTransform = tg
        };
        var halo = new Ellipse
        {
            Width = displayW * 1.15, Height = displayH * 0.92,
            Fill = new RadialGradientBrush(Color.FromArgb(115, 255, 224, 132), Color.FromArgb(0, 255, 224, 132)),
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        Canvas.SetLeft(halo, -displayW * 0.08);
        Canvas.SetTop(halo, displayH * 0.05);
        host.Children.Add(halo);

        var inner = new Canvas { Width = 179, Height = 200 };
        var petImg = new Image { Width = 179, Height = 200, Stretch = Stretch.Fill, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(petImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(petImg, 0);
        Canvas.SetTop(petImg, 0);
        inner.Children.Add(petImg);

        var wearImg = new Image { Width = 179, Height = 220, Stretch = Stretch.Fill, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        RenderOptions.SetBitmapScalingMode(wearImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(wearImg, 0);
        Canvas.SetTop(wearImg, -20);
        inner.Children.Add(wearImg);

        var vb = new Viewbox { Width = displayW, Height = displayH, Stretch = Stretch.Uniform, Child = inner, IsHitTestVisible = false };
        host.Children.Add(vb);
        return (host, petImg, wearImg, halo);
    }

    private void SyncAlignedPetWear(Image? wearImg, string poseBucket = "idle")
    {
        if (wearImg is null) return;
        var (sprite, _, _, _, _) = _owner.GetRoomWearForPose(poseBucket, false);
        wearImg.Source = sprite;
        wearImg.Visibility = sprite is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void EnsureYardVisualsBuilt()
    {
        if (_yardPlotVisuals.Count == FarmCatalog.TotalPlots) return;
        YardPlotsCanvas.Children.Clear();
        _yardPlotVisuals.Clear();

        // v0.97.5 Physically Embedded Recessed Garden Beds + True 3/4 Column Perspective Shear!
        // Far rows sit narrower & shallower inside top beam; left columns slant '/' matching left timber border,
        // right columns slant '\' matching right timber border, while crops stay strictly upright (0 deg)!
        (double TopY, double RowH, double LeftX, double RightX)[] perspRows =
        {
            (178.0, 29.0, 186.0, 484.0),
            (208.0, 31.0, 158.0, 496.0),
            (240.0, 33.0, 124.0, 510.0),
            (274.0, 36.0,  90.0, 524.0)
        };
        double[] colSkewDeg = { -22.0, -14.0, -6.0, 0.0, 5.5, 11.0 };

        for (var idx = 0; idx < FarmCatalog.TotalPlots; idx++)
        {
            var r = idx / FarmCatalog.GridCols;
            var c = idx % FarmCatalog.GridCols;
            var (ry, rh, lx, rx) = perspRows[r];
            var pitch = (rx - lx) / FarmCatalog.GridCols;
            var cellW = Math.Floor(pitch - 2.0);
            var cellH = rh - 1.0;
            var px = lx + c * pitch + 1.0;
            var py = ry;

            var container = new Canvas { Width = cellW, Height = cellH, Background = Brushes.Transparent };
            var soilImg = new Image
            {
                Width = cellW, Height = cellH, Stretch = Stretch.Fill, IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new SkewTransform(colSkewDeg[c], 0)
            };
            RenderOptions.SetBitmapScalingMode(soilImg, BitmapScalingMode.NearestNeighbor);
            Canvas.SetLeft(soilImg, 0);
            Canvas.SetTop(soilImg, 0);
            container.Children.Add(soilImg);

            var cropScale = new ScaleTransform(1, 1);
            var cropRot = new RotateTransform(0);
            var cropTg = new TransformGroup();
            cropTg.Children.Add(cropScale);
            cropTg.Children.Add(cropRot);

            var cropSz = 26.0 + r * 2.5; // Foreshortened crop size matching row depth!
            var cropImg = new Image
            {
                Width = cropSz, Height = cropSz, Stretch = Stretch.Uniform, IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.92), RenderTransform = cropTg
            };
            RenderOptions.SetBitmapScalingMode(cropImg, BitmapScalingMode.NearestNeighbor);
            Canvas.SetLeft(cropImg, (cellW - cropSz) * 0.5);
            Canvas.SetTop(cropImg, -cropSz * 0.34);
            container.Children.Add(cropImg);

            var statusImg = new Image { Width = 14, Height = 14, Stretch = Stretch.Uniform, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            RenderOptions.SetBitmapScalingMode(statusImg, BitmapScalingMode.NearestNeighbor);
            Canvas.SetLeft(statusImg, cellW - 15);
            Canvas.SetTop(statusImg, -4);
            container.Children.Add(statusImg);

            var badgeText = new TextBlock
            {
                FontSize = 7.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#FFF7E4"),
                Background = MakeBrush("#993A2816"), Padding = new Thickness(2.5, 0, 2.5, 0),
                IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(badgeText, 5);
            Canvas.SetTop(badgeText, Math.Max(4, cellH - 13));
            container.Children.Add(badgeText);

            var capturedIdx = idx;
            var hit = new Border
            {
                Width = cellW, Height = cellH, Background = Brushes.Transparent, Cursor = Cursors.Hand,
                Child = container
            };
            hit.MouseLeftButtonDown += (_, args) =>
            {
                args.Handled = true;
                OnYardPlotClicked(capturedIdx);
            };
            Canvas.SetLeft(hit, px);
            Canvas.SetTop(hit, py);
            YardPlotsCanvas.Children.Add(hit);

            _yardPlotVisuals.Add(new YardPlotVisual
            {
                Index = idx, HitBorder = hit, SoilImg = soilImg, CropImg = cropImg,
                StatusImg = statusImg, BadgeText = badgeText,
                CropScale = cropScale, CropRot = cropRot, BaseLeft = px, BaseTop = py
            });
        }

        // Living Farmyard Ambient Layers: Drifting clouds, rising cottage chimney smoke, warm lantern/window glow & fireflies!
        YardAmbientCanvas.Children.Clear();
        _yardFireflies.Clear();
        _yardClouds.Clear();
        _yardSmokePuffs.Clear();

        for (var i = 0; i < 2; i++)
        {
            var cl = new Image
            {
                Width = 96 + i * 26, Height = 28, Stretch = Stretch.Uniform,
                Source = LoadCachedAsset("lake/cloud_puff.png"), Opacity = 0.48,
                IsHitTestVisible = false
            };
            var cx = 240.0 + i * 310.0;
            var cy = 10.0 + i * 16.0;
            Canvas.SetLeft(cl, cx);
            Canvas.SetTop(cl, cy);
            YardAmbientCanvas.Children.Add(cl);
            _yardClouds.Add((cl, cx, cy, 4.0 + i * 1.8));
        }

        // 5 cozy rising cottage chimney smoke puffs drifting up-right from behind cottage roof ridge (94, 14)!
        for (var i = 0; i < 5; i++)
        {
            var smImg = new Image
            {
                Width = 18, Height = 18, Stretch = Stretch.Uniform,
                Source = LoadCachedAsset("yard/chimney_smoke.png"), Opacity = 0.55,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(smImg, BitmapScalingMode.NearestNeighbor);
            YardAmbientCanvas.Children.Add(smImg);
            _yardSmokePuffs.Add(new LivingParticle
            {
                Visual = smImg, X = 96 + i * 8, Y = 18 - i * 9,
                Vx = 9.0, Vy = -11.0, Phase = i * 0.20, Amp = 5.0
            });
        }

        // Breathing garden post lantern glow (690, 108) & cozy cottage window glow (112, 132)
        _yardLanternHalo = new Ellipse
        {
            Width = 58, Height = 58, IsHitTestVisible = false, Opacity = 0.35,
            Fill = new RadialGradientBrush(Color.FromArgb(145, 255, 222, 118), Color.FromArgb(0, 255, 190, 76))
        };
        Canvas.SetLeft(_yardLanternHalo, 690 - 29);
        Canvas.SetTop(_yardLanternHalo, 108 - 29);
        YardAmbientCanvas.Children.Add(_yardLanternHalo);

        _yardWindowHalo = new Ellipse
        {
            Width = 52, Height = 46, IsHitTestVisible = false, Opacity = 0.30,
            Fill = new RadialGradientBrush(Color.FromArgb(135, 255, 212, 104), Color.FromArgb(0, 255, 184, 72))
        };
        Canvas.SetLeft(_yardWindowHalo, 112 - 26);
        Canvas.SetTop(_yardWindowHalo, 132 - 23);
        YardAmbientCanvas.Children.Add(_yardWindowHalo);

        for (var i = 0; i < 9; i++)
        {
            var dot = new Ellipse
            {
                Width = 5, Height = 5, Fill = MakeBrush("#FFF28C"),
                IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            var bx = 76 + (i * 78.0) % 640.0;
            var by = 88 + (i * 33.0) % 190.0;
            Canvas.SetLeft(dot, bx);
            Canvas.SetTop(dot, by);
            YardAmbientCanvas.Children.Add(dot);
            _yardFireflies.Add((dot, bx, by, i * 0.85));
        }

        // Build dedicated multi-frame animated Pet Actor with aligned headwear & lighting!
        if (_yardPetHost is null)
        {
            var tg = new TransformGroup();
            tg.Children.Add(_yardPetScale);
            tg.Children.Add(_yardPetRot);
            tg.Children.Add(_yardPetOffset);
            (_yardPetHost, _yardPetImg, _yardPetWearImg, _yardPetLightHalo) = BuildAlignedOutdoorPet(86, 96, tg);
            Canvas.SetLeft(_yardPetHost, _yardPetX);
            Canvas.SetTop(_yardPetHost, _yardPetY);
            Panel.SetZIndex(_yardPetHost, 320);
            YardPlotsCanvas.Children.Add(_yardPetHost);
        }
    }

    private void RebuildYardSeasonParticles(SeasonKind season)
    {
        if (YardAmbientCanvas is null || _yardBuiltParticleSeason == season) return;
        _yardBuiltParticleSeason = season;
        foreach (var old in _yardSeasonParticles) YardAmbientCanvas.Children.Remove(old.Visual);
        _yardSeasonParticles.Clear();

        var spriteRel = season switch
        {
            SeasonKind.Spring => "yard/petal_pink.png",
            SeasonKind.Autumn => "yard/leaf_autumn.png",
            SeasonKind.Winter => "yard/snowflake.png",
            _ => null
        };
        var count = season == SeasonKind.Winter ? 22 : (season == SeasonKind.Summer ? 6 : 12);
        for (var i = 0; i < count; i++)
        {
            UIElement vis;
            RotateTransform? rot = null;
            if (spriteRel is not null)
            {
                rot = new RotateTransform(i * 31);
                var img = new Image
                {
                    Width = season == SeasonKind.Autumn ? 11 : 9,
                    Height = season == SeasonKind.Autumn ? 11 : 9,
                    Stretch = Stretch.Uniform,
                    Source = LoadCachedAsset(spriteRel),
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = rot,
                    Opacity = 0.86,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                vis = img;
            }
            else
            {
                // Summer gentle pastel butterflies / sun pollen gliding across garden
                vis = new Ellipse
                {
                    Width = 5, Height = 4, Fill = MakeBrush(i % 2 == 0 ? "#FFE888" : "#FFF8DC"),
                    Opacity = 0.78, IsHitTestVisible = false
                };
            }
            var px = (i * 73.0) % 750.0;
            var py = (i * 43.0) % 310.0;
            Canvas.SetLeft(vis, px);
            Canvas.SetTop(vis, py);
            YardAmbientCanvas.Children.Add(vis);
            _yardSeasonParticles.Add(new LivingParticle
            {
                Visual = vis, X = px, Y = py,
                Vx = season == SeasonKind.Summer ? (i % 2 == 0 ? 15 : -13) : (-11 - (i % 4) * 3.5),
                Vy = season == SeasonKind.Summer ? -3 : (13 + (i % 5) * 3.8),
                Phase = i * 0.92, Amp = 9 + (i % 3) * 4,
                RotSpeed = season == SeasonKind.Winter ? 26 : 54, Rot = rot
            });
        }
    }

    private void SyncYardVisuals(bool forceBackdrop = false)
    {
        if (!_inYardMode || _yardPlotVisuals.Count == 0) return;

        var now = DateTime.Now;
        var season = GetActiveOutdoorSeason();
        var phase = _owner.GetCurrentDayTimePhase();
        var seasonKey = WeatherService.SeasonKey(season);
        var phaseKey = WeatherService.TimePhaseKey(phase);
        var compositeKey = $"{seasonKey}_{phaseKey}";
        var weather = _owner.GetCurrentWeatherKind();
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        if (forceBackdrop || !string.Equals(_appliedYardBgKey, compositeKey, StringComparison.Ordinal))
        {
            _appliedYardBgKey = compositeKey;
            var bg = LoadCachedAsset($"yard/yard_bg_{compositeKey}.png")
                     ?? LoadCachedAsset($"yard/yard_bg_{phaseKey}.png");
            if (bg is not null) YardBgImage.Source = bg;
            if (YardSignLakeBg is not null) YardSignLakeBg.Source = LoadCachedAsset($"yard/woodsign_lake_{phaseKey}.png") ?? LoadCachedAsset("yard/woodsign_lake.png");
            if (YardSignStoreBg is not null) YardSignStoreBg.Source = LoadCachedAsset($"yard/woodsign_store_{phaseKey}.png") ?? LoadCachedAsset("yard/woodsign_store.png");
            if (YardSignHomeBg is not null) YardSignHomeBg.Source = LoadCachedAsset($"yard/woodsign_home_{phaseKey}.png") ?? LoadCachedAsset("yard/woodsign_home.png");
            var showFireflies = phase is DayTimePhase.Dusk or DayTimePhase.Night && season != SeasonKind.Winter;
            foreach (var (dot, _, _, _) in _yardFireflies)
                dot.Visibility = showFireflies ? Visibility.Visible : Visibility.Collapsed;
            if (_yardPetLightHalo is not null)
                _yardPetLightHalo.Visibility = phase is DayTimePhase.Dusk or DayTimePhase.Night ? Visibility.Visible : Visibility.Collapsed;
            RebuildYardSeasonParticles(season);
            UpdateOutdoorNavHighlights();
        }

        for (var i = 0; i < FarmCatalog.TotalPlots; i++)
        {
            var p = farm.Plots[i];
            var v = _yardPlotVisuals[i];
            var wet = p.IsWet(now, weather);

            var soilStem = !p.Unlocked
                ? "soil_locked"
                : p.SoilGrade switch
                {
                    2 => wet ? "soil_black_wet" : "soil_black_dry",
                    1 => wet ? "soil_red_wet" : "soil_red_dry",
                    _ => wet ? "soil_normal_wet" : "soil_normal_dry"
                };
            // Load exact time-of-day graded sunken soil trench so beds match morning/day/dusk/night ground plane seamlessly!
            v.SoilImg.Source = LoadCachedAsset($"yard/{soilStem}_{phaseKey}.png")
                               ?? LoadCachedAsset($"yard/{soilStem}.png");
            v.SoilImg.Opacity = 1.0;

            if (!p.Unlocked)
            {
                v.CropImg.Visibility = Visibility.Collapsed;
                v.StatusImg.Visibility = Visibility.Collapsed;
                v.BadgeText.Visibility = Visibility.Visible;
                var price = FarmCatalog.GetPlotUnlockPrice(i);
                var reqLv = FarmCatalog.GetPlotUnlockRequiredLevel(i);
                v.BadgeText.Text = farm.FarmLevel >= reqLv ? $"开垦{price}币" : $"Lv.{reqLv}";
                v.HitBorder.ToolTip = $"未开垦菜地 #{i + 1} · 需农场 Lv.{reqLv} 与 {price} 币";
                continue;
            }

            if (!p.HasCrop)
            {
                v.CropImg.Visibility = Visibility.Collapsed;
                v.StatusImg.Visibility = Visibility.Collapsed;
                v.BadgeText.Visibility = Visibility.Collapsed;
                v.HitBorder.ToolTip = $"菜地 #{i + 1} · {FarmCatalog.SoilGradeNames[p.SoilGrade]} · {(wet ? "湿润" : "干燥")}";
                continue;
            }

            var cDef = FarmCatalog.FindCrop(p.CropId);
            var st = p.GetVisualStage();
            v.CropImg.Visibility = Visibility.Visible;
            if (p.IsGiant && (cDef.Id is "pumpkin" or "watermelon"))
            {
                v.CropImg.Width = 46; v.CropImg.Height = 42;
                Canvas.SetLeft(v.CropImg, 9); Canvas.SetTop(v.CropImg, -14);
                v.CropImg.Source = LoadCachedAsset($"yard/crop_giant_{cDef.Id}.png");
            }
            else
            {
                v.CropImg.Width = 32; v.CropImg.Height = 32;
                Canvas.SetLeft(v.CropImg, 16); Canvas.SetTop(v.CropImg, -8);
                v.CropImg.Source = LoadCachedAsset($"yard/crop_{cDef.Id}_{st}.png");
            }

            if (p.HasBug) { v.StatusImg.Source = LoadCachedAsset("yard/yard_bug.png"); v.StatusImg.Visibility = Visibility.Visible; }
            else if (p.HasWeed) { v.StatusImg.Source = LoadCachedAsset("yard/yard_weed.png"); v.StatusImg.Visibility = Visibility.Visible; }
            else v.StatusImg.Visibility = Visibility.Collapsed;

            v.BadgeText.Visibility = Visibility.Visible;
            v.BadgeText.Text = p.IsMature ? "★可收!" : FarmCatalog.FormatDurationShort(p.GetRemainingTime());
            v.BadgeText.Background = p.IsMature ? MakeBrush("#DDCC7A18") : MakeBrush("#B03A2B1C");

            var seasonNote = cDef.TotalSeasons > 1 ? $" · 第{p.SeasonIndex}/{cDef.TotalSeasons}季" : "";
            var maintNote = (p.HasBug ? " · 有虫!" : "") + (p.HasWeed ? " · 有草!" : "") + (wet ? " · 湿润" : " · 偏干");
            v.HitBorder.ToolTip = $"{cDef.Name}{seasonNote} · {FarmCatalog.SoilGradeNames[p.SoilGrade]}\n状态：{(p.IsMature ? "已成熟，点击收获入库" : $"剩余 {FarmCatalog.FormatDurationShort(p.GetRemainingTime())}")}{maintNote}";
        }

        SyncAlignedPetWear(_yardPetWearImg, "idle");
        UpdateYardPetActionSprite();

        if (YardStatusText is not null)
        {
            var unlocked = farm.Plots.Count(x => x.Unlocked);
            var planted = farm.Plots.Count(x => x.HasCrop);
            var mature = farm.Plots.Count(x => x.IsMature);
            YardStatusText.Text = $"农场 Lv.{farm.FarmLevel} · 菜地 {unlocked}/24 · 种植 {planted} / 成熟 {mature} · {FarmCatalog.WaterCanNames[farm.WaterCanTier - 1]}";
        }
    }

    private void UpdateYardPetActionSprite()
    {
        if (_yardPetImg is null) return;
        if (_yardPetAction == YardPetActionKind.Idle)
        {
            _yardPetImg.Source = _owner.GetCurrentPetImageSource();
            SyncAlignedPetWear(_yardPetWearImg, "idle");
            return;
        }
        if (_yardPetAction == YardPetActionKind.Walk)
        {
            _yardPetImg.Source = LoadCachedAsset($"pet_actions/farm_walk_{_yardFrameIdx}.png") ?? _owner.GetCurrentPetImageSource();
            SyncAlignedPetWear(_yardPetWearImg, "idle");
            return;
        }
        // v0.97.5 On-Model Farming Poses (built directly on character.png 179x200 head -> headwear stays 0.0px aligned!)
        var rel = _yardPetAction switch
        {
            YardPetActionKind.Dig     => $"pet_actions/farm_dig_{_yardFrameIdx}.png",
            YardPetActionKind.Water   => $"pet_actions/farm_water_{_yardFrameIdx}.png",
            _                         => $"pet_actions/farm_harvest_{_yardFrameIdx}.png"
        };
        _yardPetImg.Source = LoadCachedAsset(rel) ?? _owner.GetCurrentPetImageSource();
        SyncAlignedPetWear(_yardPetWearImg, "idle");
        if (_yardPetWearImg is not null && _yardPetWearImg.Visibility == Visibility.Visible)
        {
            var wy = _yardPetAction switch
            {
                YardPetActionKind.Dig     => (new[] { 0.0, -2.0, 2.0, 0.0 })[_yardFrameIdx],
                YardPetActionKind.Water   => (new[] { 0.0, 2.0, 2.0, 0.0 })[_yardFrameIdx],
                YardPetActionKind.Harvest => (new[] { 0.0, -4.0, -8.0, -2.0 })[_yardFrameIdx],
                _ => 0.0
            };
            Canvas.SetTop(_yardPetWearImg, -20.0 + wy);
        }
    }

    private void TickYardAnimations(double dt)
    {
        if (!_inYardMode) return;
        _yardAnimClock += dt;
        _yardFrameClock += dt;
        if (_yardFrameClock >= 0.14)
        {
            _yardFrameClock = 0;
            _yardFrameIdx = (_yardFrameIdx + 1) % 4;
            UpdateYardPetActionSprite();
        }
        _yardSyncClock += dt;
        if (_yardSyncClock >= 1.0)
        {
            _yardSyncClock = 0;
            _owner.Stats.Farm.AdvanceTime(DateTime.Now, _owner.GetCurrentWeatherKind());
            SyncYardVisuals();
        }

        var farm = _owner.Stats.Farm;
        for (var i = 0; i < _yardPlotVisuals.Count && i < farm.Plots.Count; i++)
        {
            var p = farm.Plots[i];
            var v = _yardPlotVisuals[i];
            if (!p.HasCrop) continue;
            v.CropRot.Angle = Math.Sin(_yardAnimClock * 2.4 + i * 0.55) * (p.IsMature ? 4.2 : 2.2);
            if (p.IsMature)
            {
                var pulse = 1.0 + Math.Abs(Math.Sin(_yardAnimClock * 3.6 + i * 0.4)) * 0.08;
                v.CropScale.ScaleX = pulse;
                v.CropScale.ScaleY = 2.0 - pulse * 0.96;
            }
            else { v.CropScale.ScaleX = 1.0; v.CropScale.ScaleY = 1.0; }
        }

        // Living Farmyard: Drifting sky clouds, curling cottage chimney smoke, breathing lantern/window glows & seasonal particles!
        for (var i = 0; i < _yardClouds.Count; i++)
        {
            var (img, x, y, spd) = _yardClouds[i];
            x += spd * dt;
            if (x > 780) x = -120;
            _yardClouds[i] = (img, x, y, spd);
            Canvas.SetLeft(img, x);
        }
        foreach (var sm in _yardSmokePuffs)
        {
            var cycle = ((_yardAnimClock * 0.28 + sm.Phase) % 1.0);
            var sx = 92.0 + cycle * 42.0 + Math.Sin(cycle * 6.0 + sm.Phase * 5.0) * 5.0;
            var sy = 20.0 - cycle * 26.0;
            Canvas.SetLeft(sm.Visual, sx);
            Canvas.SetTop(sm.Visual, sy);
            sm.Visual.Opacity = Math.Sin(cycle * Math.PI) * (GetActiveOutdoorSeason() == SeasonKind.Winter ? 0.72 : 0.45);
        }
        var yp = _owner.GetCurrentDayTimePhase();
        var glowBase = yp == DayTimePhase.Night ? 0.86 : (yp == DayTimePhase.Dusk ? 0.62 : (GetActiveOutdoorSeason() == SeasonKind.Winter ? 0.34 : 0.12));
        if (_yardLanternHalo is not null) _yardLanternHalo.Opacity = Math.Clamp(glowBase + Math.Sin(_yardAnimClock * 2.4) * 0.10, 0.04, 0.94);
        if (_yardWindowHalo is not null) _yardWindowHalo.Opacity = Math.Clamp(glowBase * 0.9 + Math.Cos(_yardAnimClock * 1.9) * 0.08, 0.04, 0.90);

        foreach (var pt in _yardSeasonParticles)
        {
            pt.X += (pt.Vx + Math.Sin(_yardAnimClock * 1.8 + pt.Phase) * pt.Amp) * dt;
            pt.Y += (pt.Vy + (GetActiveOutdoorSeason() == SeasonKind.Summer ? Math.Cos(_yardAnimClock * 2.5 + pt.Phase) * 8.0 : 0.0)) * dt;
            if (pt.Y > 334) { pt.Y = -10; pt.X = (pt.X + 200) % 760; }
            if (pt.Y < -14) pt.Y = 310;
            if (pt.X < -14) pt.X = 768;
            if (pt.X > 772) pt.X = -10;
            Canvas.SetLeft(pt.Visual, pt.X);
            Canvas.SetTop(pt.Visual, pt.Y);
            if (pt.Rot is not null) pt.Rot.Angle = (pt.Rot.Angle + pt.RotSpeed * dt) % 360.0;
        }

        foreach (var (dot, bx, by, phase) in _yardFireflies)
        {
            if (dot.Visibility != Visibility.Visible) continue;
            Canvas.SetLeft(dot, bx + Math.Sin(_yardAnimClock * 1.1 + phase) * 14.0);
            Canvas.SetTop(dot, by + Math.Cos(_yardAnimClock * 1.5 + phase) * 8.0);
            dot.Opacity = 0.35 + 0.65 * Math.Abs(Math.Sin(_yardAnimClock * 2.4 + phase));
        }

        // Smooth walking & dedicated farming action state machine!
        if (_yardPetHost is not null)
        {
            var dx = _yardPetTargetX - _yardPetX;
            var dy = _yardPetTargetY - _yardPetY;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > 4.0)
            {
                var step = Math.Min(dist, 235.0 * dt);
                _yardPetX += dx / dist * step;
                _yardPetY += dy / dist * step;
                _yardPetScale.ScaleX = dx >= 0 ? 1.0 : -1.0;
                _yardPetRot.Angle = 0;
                _yardPetOffset.Y = -Math.Abs(Math.Sin(_yardAnimClock * 12.0)) * 3.0;
                if (_yardPetAction != YardPetActionKind.Walk)
                {
                    _yardPetAction = YardPetActionKind.Walk;
                    UpdateYardPetActionSprite();
                }
            }
            else if (_yardPetActionTimer > 0)
            {
                _yardPetActionTimer = Math.Max(0, _yardPetActionTimer - dt);
                _yardPetRot.Angle = 0;
                _yardPetOffset.Y = 0;
            }
            else
            {
                if (_yardPetAction != YardPetActionKind.Idle)
                {
                    _yardPetAction = YardPetActionKind.Idle;
                    UpdateYardPetActionSprite();
                }
                _yardPetRot.Angle = 0;
                _yardPetOffset.Y = 0;
            }
            Canvas.SetLeft(_yardPetHost, _yardPetX);
            Canvas.SetTop(_yardPetHost, _yardPetY);
        }

        for (var i = _yardFxParticles.Count - 1; i >= 0; i--)
        {
            var pt = _yardFxParticles[i];
            pt.Age += dt;
            if (pt.Age >= pt.Life)
            {
                YardFxCanvas.Children.Remove(pt.Visual);
                _yardFxParticles.RemoveAt(i);
                continue;
            }
            pt.Vy += pt.Gravity * dt;
            pt.X += pt.Vx * dt;
            pt.Y += pt.Vy * dt;
            Canvas.SetLeft(pt.Visual, pt.X);
            Canvas.SetTop(pt.Visual, pt.Y);
            if (pt.FadeOut) pt.Visual.Opacity = Math.Max(0, 1.0 - pt.Age / pt.Life);
        }
    }

    private void SpawnYardParticles(double cx, double cy, Color col, int count = 8, double gravity = 180, double upVy = -95)
    {
        for (var i = 0; i < count; i++)
        {
            var rect = new Rectangle { Width = 5, Height = 5, Fill = new SolidColorBrush(col), IsHitTestVisible = false };
            Canvas.SetLeft(rect, cx);
            Canvas.SetTop(rect, cy);
            YardFxCanvas.Children.Add(rect);
            _yardFxParticles.Add(new YardFxParticle
            {
                Visual = rect, X = cx, Y = cy,
                Vx = (Random.Shared.NextDouble() * 2 - 1) * 70,
                Vy = upVy - Random.Shared.NextDouble() * 45,
                Gravity = gravity, Age = 0, Life = 0.55 + Random.Shared.NextDouble() * 0.35
            });
        }
    }

    private void SpawnYardFloatingCrop(double cx, double cy, string cropId)
    {
        var bmp = LoadCachedAsset($"yard/crop_{cropId}_4.png");
        if (bmp is null) return;
        var img = new Image { Source = bmp, Width = 30, Height = 30, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(img, cx - 15);
        Canvas.SetTop(img, cy - 15);
        YardFxCanvas.Children.Add(img);
        _yardFxParticles.Add(new YardFxParticle
        {
            Visual = img, X = cx - 15, Y = cy - 15,
            Vx = 32.0, Vy = -110.0, Gravity = 95.0, Age = 0, Life = 0.95
        });
    }

    private void MoveYardPetToPlot(int plotIndex, YardPetActionKind actionKind)
    {
        if (plotIndex < 0 || plotIndex >= _yardPlotVisuals.Count) return;
        var v = _yardPlotVisuals[plotIndex];
        _yardPetTargetX = Math.Clamp(v.BaseLeft - 14, 10, 620);
        _yardPetTargetY = Math.Clamp(v.BaseTop - 54, 48, 240);
        _yardPetAction = actionKind;
        _yardPetActionTimer = 0.95;
        UpdateYardPetActionSprite();
    }

    private void OnYardPlotClicked(int idx)
    {
        if (IsBlockedBySleep("菜园种菜")) return;
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        var now = DateTime.Now;
        farm.AdvanceTime(now, _owner.GetCurrentWeatherKind());
        var p = farm.Plots[idx];
        var v = _yardPlotVisuals[idx];
        var cx = v.BaseLeft + 38;
        var cy = v.BaseTop + 14;

        // 1. Locked plot -> swing garden hoe to unlock!
        if (!p.Unlocked)
        {
            MoveYardPetToPlot(idx, YardPetActionKind.Dig);
            if (farm.TryUnlockPlot(idx, _owner.Stats, out var msg))
            {
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_buy");
                SpawnYardParticles(cx, cy, Color.FromRgb(186, 138, 78), 10);
                _owner.RefreshUiFromRoom();
                UpdateHeaderAndCozyUi();
                SyncYardVisuals();
                ShowRoomBubble(msg, 3.6);
            }
            else ShowRoomBubble(msg, 3.2);
            return;
        }

        // 2. Upgrade soil mode
        if (_yardTool == YardToolMode.UpgradeSoil)
        {
            MoveYardPetToPlot(idx, YardPetActionKind.Dig);
            if (farm.TryUpgradeSoil(idx, _owner.Stats, out var msg))
            {
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_buy");
                SpawnYardParticles(cx, cy, Color.FromRgb(232, 136, 86), 12);
                _owner.RefreshUiFromRoom();
                UpdateHeaderAndCozyUi();
                SyncYardVisuals();
                ShowRoomBubble(msg, 3.6);
            }
            else ShowRoomBubble(msg, 3.2);
            return;
        }

        // 3. Explicit Fertilize mode
        if (_yardTool == YardToolMode.Fertilize)
        {
            MoveYardPetToPlot(idx, YardPetActionKind.Dig);
            if (farm.TryApplyFertilizer(idx, _selectedFertId, out var msg))
            {
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                SpawnYardParticles(cx, cy, Color.FromRgb(154, 232, 118), 10, gravity: 90, upVy: -65);
                SyncYardVisuals();
                RebuildYardToolbarUi();
                ShowRoomBubble(msg, 3.6);
            }
            else ShowRoomBubble(msg, 3.2);
            return;
        }

        // 4. Explicit Water mode
        if (_yardTool == YardToolMode.Water)
        {
            MoveYardPetToPlot(idx, YardPetActionKind.Water);
            var watered = farm.WaterPlots(idx, now, out var msg);
            foreach (var wi in watered)
            {
                var wv = _yardPlotVisuals[wi];
                SpawnYardParticles(wv.BaseLeft + 38, wv.BaseTop + 10, Color.FromRgb(106, 204, 255), 8, gravity: 220, upVy: -75);
            }
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_pet");
            SyncYardVisuals();
            ShowRoomBubble(msg, 3.2);
            return;
        }

        // 5. Smart / Plant mode
        if (p.HasCrop && p.IsMature)
        {
            var wasGiant = p.IsGiant;
            MoveYardPetToPlot(idx, YardPetActionKind.Harvest);
            if (farm.TryHarvestPlot(idx, _owner.Stats, out var cid, out _, out _, out var msg))
            {
                if (wasGiant || msg.Contains("金") || msg.Contains("巨"))
                    TriggerBgmCelebration(BgmTracks.FarmHarvestJoy, 28.0);
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_coin");
                SpawnYardFloatingCrop(cx, cy, cid);
                SpawnYardParticles(cx, cy, Color.FromRgb(255, 224, 96), 9, gravity: 110);
                _owner.RefreshUiFromRoom();
                SyncYardVisuals();
                RebuildYardToolbarUi();
                ShowRoomBubble(msg, 4.0);
            }
            return;
        }

        if (p.HasCrop && (p.HasWeed || p.HasBug))
        {
            MoveYardPetToPlot(idx, YardPetActionKind.Dig);
            if (farm.TryCleanPlot(idx, _owner.Stats, out var msg))
            {
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                SpawnYardParticles(cx, cy, Color.FromRgb(138, 224, 112), 8, gravity: 160);
                _owner.RefreshUiFromRoom();
                SyncYardVisuals();
                ShowRoomBubble(msg, 3.2);
            }
            return;
        }

        if (!p.HasCrop)
        {
            MoveYardPetToPlot(idx, YardPetActionKind.Dig);
            if (farm.TryPlantSeed(idx, _selectedSeedId, now, out var msg))
            {
                // If the last bag of the selected seed was just planted, smoothly switch to the next available seed in stock
                if (FarmState.GetCount(farm.SeedInventory, _selectedSeedId) <= 0)
                {
                    var nextStock = FarmCatalog.Crops.FirstOrDefault(c =>
                        farm.FarmLevel >= c.UnlockFarmLevel && FarmState.GetCount(farm.SeedInventory, c.Id) > 0);
                    if (nextStock is not null) _selectedSeedId = nextStock.Id;
                }
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                SpawnYardParticles(cx, cy, Color.FromRgb(166, 118, 70), 7, gravity: 200);
                SyncYardVisuals();
                RebuildYardToolbarUi();
                ShowRoomBubble(msg, 3.2);
            }
            else ShowRoomBubble(msg, 3.2);
            return;
        }

        // Growing -> water with watering can animation!
        MoveYardPetToPlot(idx, YardPetActionKind.Water);
        var wList = farm.WaterPlots(idx, now, out var wMsg);
        foreach (var wi in wList)
        {
            var wv = _yardPlotVisuals[wi];
            SpawnYardParticles(wv.BaseLeft + 38, wv.BaseTop + 10, Color.FromRgb(106, 204, 255), 8, gravity: 220, upVy: -75);
        }
        _owner.Stats.Save();
        _owner.PlayRoomUiSfx("sfx_pet");
        SyncYardVisuals();
        ShowRoomBubble(wMsg, 3.0);
    }

    private void OnYardSelectTool(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        _yardTool = tag switch
        {
            "plant" => YardToolMode.Plant,
            "water" => YardToolMode.Water,
            "fert" => YardToolMode.Fertilize,
            "soil" => YardToolMode.UpgradeSoil,
            _ => YardToolMode.Smart
        };
        RebuildYardToolbarUi();
    }

    private void OnYardHarvestAllClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("菜园收菜")) return;
        var farm = _owner.Stats.Farm;
        farm.AdvanceTime(DateTime.Now, _owner.GetCurrentWeatherKind());
        var count = 0;
        var hadGiant = false;
        for (var i = 0; i < farm.Plots.Count; i++)
        {
            var isGiantPlot = farm.Plots[i].IsGiant;
            if (farm.Plots[i].IsMature && farm.TryHarvestPlot(i, _owner.Stats, out var cid, out _, out _, out _))
            {
                count++;
                if (isGiantPlot) hadGiant = true;
                var v = _yardPlotVisuals[i];
                SpawnYardFloatingCrop(v.BaseLeft + 38, v.BaseTop + 14, cid);
            }
        }
        if (count > 0)
        {
            if (count >= 2 || hadGiant)
                TriggerBgmCelebration(BgmTracks.FarmHarvestJoy, 28.0);
            _yardPetAction = YardPetActionKind.Harvest;
            _yardPetActionTimer = 1.1;
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_coin");
            _owner.RefreshUiFromRoom();
            SyncYardVisuals();
            RebuildYardToolbarUi();
            ShowRoomBubble($"一键丰收 {count} 块菜地！新鲜蔬菜已存入仓库～", 3.6);
        }
        else ShowRoomBubble("目前还没有成熟的蔬菜，可以浇水或施化肥加速生长哦～", 3.0);
    }

    private void OnYardUpgradeCanClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("升级水壶")) return;
        if (_owner.Stats.Farm.TryUpgradeWaterCan(_owner.Stats, out var msg))
        {
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_buy");
            _owner.RefreshUiFromRoom();
            SyncYardVisuals();
            RebuildYardToolbarUi();
            ShowRoomBubble(msg, 3.8);
        }
        else ShowRoomBubble(msg, 3.2);
    }

    private void RebuildYardToolbarUi()
    {
        if (YardSeedSelectorWrap is null) return;
        if (YardToolSmartBtn is not null) YardToolSmartBtn.Background = _yardTool == YardToolMode.Smart ? DecOnBg : DecOffBg;
        if (YardToolPlantBtn is not null) YardToolPlantBtn.Background = _yardTool == YardToolMode.Plant ? DecOnBg : DecOffBg;
        if (YardToolWaterBtn is not null) YardToolWaterBtn.Background = _yardTool == YardToolMode.Water ? DecOnBg : DecOffBg;
        if (YardToolFertBtn is not null) YardToolFertBtn.Background = _yardTool == YardToolMode.Fertilize ? DecOnBg : DecOffBg;
        if (YardToolSoilBtn is not null) YardToolSoilBtn.Background = _yardTool == YardToolMode.UpgradeSoil ? DecOnBg : DecOffBg;

        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        if (YardCanUpgradeBtn is not null)
        {
            YardCanUpgradeBtn.Content = farm.WaterCanTier >= 3
                ? "金壶满级"
                : $"升水壶({FarmCatalog.WaterCanUpgradePrices[farm.WaterCanTier]}币)";
            YardCanUpgradeBtn.IsEnabled = farm.WaterCanTier < 3;
        }

        YardSeedSelectorWrap.Children.Clear();
        if (_yardTool == YardToolMode.Fertilize)
        {
            foreach (var f in FarmCatalog.Fertilizers)
            {
                var captured = f.Id;
                var fName = f.Name;
                var cnt = FarmState.GetCount(farm.FertilizerInventory, f.Id);
                var active = cnt > 0 && string.Equals(_selectedFertId, f.Id, StringComparison.OrdinalIgnoreCase);
                var btn = MakeCompactCardBtn($"{f.Name}×{cnt}", () =>
                {
                    if (IsBlockedBySleep("选化肥")) return;
                    if (FarmState.GetCount(farm.FertilizerInventory, captured) <= 0)
                    {
                        ShowRoomBubble($"「{fName}」已用完，请前往村口杂货铺找老林叔进货～", 3.0);
                        return;
                    }
                    _selectedFertId = captured;
                    RebuildYardToolbarUi();
                });
                btn.Background = active ? DecOnBg : DecOffBg;
                if (cnt <= 0) btn.Opacity = 0.56;
                YardSeedSelectorWrap.Children.Add(btn);
            }
            return;
        }

        foreach (var c in FarmCatalog.Crops)
        {
            var captured = c.Id;
            var cName = c.Name;
            var cnt = FarmState.GetCount(farm.SeedInventory, c.Id);
            var active = cnt > 0 && string.Equals(_selectedSeedId, c.Id, StringComparison.OrdinalIgnoreCase);
            var locked = farm.FarmLevel < c.UnlockFarmLevel;
            var label = locked ? $"{c.Name}(Lv.{c.UnlockFarmLevel})" : $"{c.Name}×{cnt}";
            var btn = MakeCompactCardBtn(label, () =>
            {
                if (IsBlockedBySleep("选种子")) return;
                if (FarmState.GetCount(farm.SeedInventory, captured) <= 0)
                {
                    ShowRoomBubble($"「{cName}」种子已用完，请前往村口杂货铺找老林叔购买～", 3.0);
                    return;
                }
                _selectedSeedId = captured;
                if (_yardTool != YardToolMode.Plant && _yardTool != YardToolMode.Smart)
                    _yardTool = YardToolMode.Smart;
                RebuildYardToolbarUi();
            }, enabled: !locked);
            btn.Background = active ? DecOnBg : DecOffBg;
            if (!locked && cnt <= 0) btn.Opacity = 0.56;
            btn.ToolTip = locked
                ? $"{c.Name} · 需要农场 Lv.{c.UnlockFarmLevel} 解锁"
                : (cnt > 0 ? $"{c.Name} · {c.Description}" : $"{c.Name} · 库存已空，请前往村口杂货铺购买");
            YardSeedSelectorWrap.Children.Add(btn);
        }
    }

    // ==================== Unified Linked Storage Overlay (小窝 · 菜园 · 湖畔 · 杂货铺互通) ====================

    private void OnOpenStorageClick(object sender, RoutedEventArgs e)
    {
        if (_storageOpen) CloseStorageOverlay();
        else OpenStorageOverlay();
    }

    private void OnCloseStorageClick(object sender, RoutedEventArgs e) => CloseStorageOverlay();

    private void OnSwitchStorageTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _storageTab = Math.Clamp(idx, 0, 4);
            RebuildStorageUi();
        }
    }

    private void OpenStorageOverlay()
    {
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseFishingEquipOverlay();
        _storageOpen = true;
        StorageOverlay.Visibility = Visibility.Visible;
        RebuildStorageUi();
    }

    private void CloseStorageOverlay()
    {
        _storageOpen = false;
        if (StorageOverlay is not null)
            StorageOverlay.Visibility = Visibility.Collapsed;
    }

    private void RebuildStorageUi()
    {
        if (StorageItemsWrap is null) return;
        StoTabSeedBtn.Background = _storageTab == 0 ? DecOnBg : DecOffBg;
        StoTabVegBtn.Background = _storageTab == 1 ? DecOnBg : DecOffBg;
        StoTabGearBtn.Background = _storageTab == 2 ? DecOnBg : DecOffBg;
        StoTabFishBtn.Background = _storageTab == 3 ? DecOnBg : DecOffBg;
        StoTabTreasBtn.Background = _storageTab == 4 ? DecOnBg : DecOffBg;

        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        StorageSummaryText.Text = $"· 菜种 {farm.SeedInventory.Values.Sum()} · 鲜蔬 {farm.ProduceInventory.Values.Sum()} · 活鱼 {farm.FishInventory.Count}";
        StorageItemsWrap.Children.Clear();

        if (_storageTab == 0)
        {
            foreach (var c in FarmCatalog.Crops)
            {
                var cnt = FarmState.GetCount(farm.SeedInventory, c.Id);
                if (cnt <= 0) continue;
                var cid = c.Id;
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    $"yard/crop_{c.Id}_4.png", $"{c.Name}种子", $"×{cnt}",
                    c.Description,
                    () => { if (IsBlockedBySleep("去菜园播种")) return; _selectedSeedId = cid; _yardTool = YardToolMode.Plant; CloseStorageOverlay(); SetOutdoorScene(OutdoorScene.Garden); RebuildYardToolbarUi(); }));
            }
            foreach (var f in FarmCatalog.Fertilizers)
            {
                var cnt = FarmState.GetCount(farm.FertilizerInventory, f.Id);
                if (cnt <= 0) continue;
                var fid = f.Id;
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    f.IconRelPath, f.Name, $"×{cnt}", f.Description,
                    () => { if (IsBlockedBySleep("去菜园施肥")) return; _selectedFertId = fid; _yardTool = YardToolMode.Fertilize; CloseStorageOverlay(); SetOutdoorScene(OutdoorScene.Garden); RebuildYardToolbarUi(); }));
            }
        }
        else if (_storageTab == 1)
        {
            foreach (var kv in farm.ProduceInventory.Where(x => x.Value > 0))
            {
                var parts = kv.Key.Split(':');
                var def = FarmCatalog.FindCrop(parts[0]);
                var qTag = parts.Length > 1 ? (parts[1] == "gold" ? "★金星" : "☆银星") : "";
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    $"yard/crop_{def.Id}_4.png", $"{qTag}{def.Name}", $"×{kv.Value}",
                    "菜园鲜蔬 · 可在小窝厨房烹饪或在村口杂货铺高价出售！", null));
            }
            foreach (var g in GreenhouseCatalog.All)
            {
                var cnt = _owner.Stats.GetCropCount(g.Id);
                if (cnt <= 0) continue;
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(g.IconRelPath, g.Name, $"×{cnt}", "温室香草/原料", null));
            }
        }
        else if (_storageTab == 2)
        {
            foreach (var gearId in farm.OwnedFishingGear)
            {
                var g = VillageStoreCatalog.FindGear(gearId);
                var icon = g?.IconRelPath ?? "store/gear_rod_bamboo.png";
                var name = g?.Name ?? gearId;
                var isEq = string.Equals(farm.EquippedFishingRod, gearId, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(farm.EquippedFishingLine, gearId, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(farm.EquippedFishingAux, gearId, StringComparison.OrdinalIgnoreCase);
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    icon, name, isEq ? "已装备" : "已拥有",
                    g?.Description ?? "渔具装备", null));
            }
            foreach (var kv in farm.BaitInventory.Where(x => x.Value > 0))
            {
                var b = VillageStoreCatalog.FindBait(kv.Key);
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    b.IconRelPath, b.Name, $"×{kv.Value}",
                    $"{b.Description} · 适钓：{b.TargetHint}", null));
            }
        }
        else if (_storageTab == 3)
        {
            foreach (var fish in farm.FishInventory.Take(32))
            {
                var def = RiverFishCatalog.Find(fish.FishId);
                var rec = fish.IsRecord ? "👑" : "";
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    def.IconRelPath, $"{rec}{fish.Name}", $"{fish.WeightGrams / 500.0:F2}斤",
                    $"体长 {fish.LengthCm:F1}cm · [{fish.Rarity}] · 可在村口杂货铺出售或小窝厨房烹制鲜鱼料理", null));
            }
        }
        else
        {
            foreach (var souvId in _owner.Stats.CollectedSouvenirs)
            {
                var s = SouvenirCatalog.Find(souvId);
                StorageItemsWrap.Children.Add(MakeStorageSlotCard($"souvenirs/{s.IconFile}", s.Name, "珍藏", $"探险宝物（{s.Place}）", null));
            }
            foreach (var kv in farm.TreasureInventory.Where(x => x.Value > 0))
                StorageItemsWrap.Children.Add(MakeStorageSlotCard("particles/coin.png", kv.Key, $"×{kv.Value}", "探险/湖底宝物，可去村口杂货铺出售", null));
        }

        if (StorageItemsWrap.Children.Count == 0)
        {
            StorageItemsWrap.Children.Add(new TextBlock
            {
                Text = "该分类仓库暂空～出门去菜园种菜、山丘清溪湖钓鱼或探险收集物资吧！",
                FontSize = 9.5, Foreground = MakeBrush("#8E826A"), Margin = new Thickness(6, 14, 6, 14)
            });
        }
    }

    private Border MakeStorageSlotCard(string iconRel, string title, string badge, string tip, Action? onClick)
    {
        var cell = new Border
        {
            Width = 92, Background = MakeBrush("#EFE9DC"), BorderBrush = MakeBrush("#C8BC9E"),
            BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4, 4, 4, 3), Margin = new Thickness(0, 0, 5, 5),
            ToolTip = tip, Cursor = onClick is not null ? Cursors.Hand : Cursors.Arrow
        };
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var img = new Image { Source = LoadCachedAsset(iconRel), Width = 26, Height = 26, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        sp.Children.Add(img);
        sp.Children.Add(new TextBlock { Text = title, FontSize = 8.6, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428"), HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 82 });
        sp.Children.Add(new TextBlock { Text = badge, FontSize = 8.2, Foreground = MakeBrush("#8A5C14"), HorizontalAlignment = HorizontalAlignment.Center });
        cell.Child = sp;
        if (onClick is not null)
            cell.MouseLeftButtonDown += (_, e) => { e.Handled = true; onClick(); };
        return cell;
    }
}
