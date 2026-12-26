using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private enum YardToolMode { Smart, Plant, Water, Fertilize, UpgradeSoil }

    private sealed class YardFxParticle
    {
        public required UIElement Visual { get; init; }
        public double X, Y, Vx, Vy, Gravity, Age, Life;
        public bool FadeOut = true;
    }

    private sealed class LakeFishShadow
    {
        public required Ellipse Visual { get; init; }
        public double X, Y, Vx, Phase;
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

    private bool _inYardMode;
    private bool _storageOpen;
    private int _storageTab; // 0=种子/化肥, 1=鲜蔬农产, 2=渔具/饵料, 3=活鱼鱼护, 4=宝物杂物
    private YardToolMode _yardTool = YardToolMode.Smart;
    private string _selectedSeedId = "bokchoy";
    private string _selectedFertId = "fert_normal";
    private string _appliedYardBgKey = string.Empty;

    private readonly List<YardPlotVisual> _yardPlotVisuals = new();
    private readonly List<YardFxParticle> _yardFxParticles = new();
    private readonly List<LakeFishShadow> _lakeShadows = new();
    private readonly List<(Ellipse Dot, double BaseX, double BaseY, double Phase)> _yardFireflies = new();

    // Smooth animated pet actor inside the Backyard!
    private Canvas? _yardPetHost;
    private Image? _yardPetImg;
    private ScaleTransform _yardPetScale = new(1, 1);
    private RotateTransform _yardPetRot = new(0);
    private TranslateTransform _yardPetOffset = new(0, 0);
    private double _yardPetX = 390, _yardPetY = 148;
    private double _yardPetTargetX = 390, _yardPetTargetY = 148;
    private double _yardPetActionTimer;
    private double _yardAnimClock;
    private double _yardSyncClock;

    internal bool IsInYardModeForTest => _inYardMode;
    internal bool IsStorageOpenForTest => _storageOpen;
    internal string AppliedYardBgKeyForTest => _appliedYardBgKey;
    internal void SetYardModeForTest(bool inYard) => SetYardMode(inYard);
    internal void OpenStorageForTest(int tab = 0) { _storageTab = Math.Clamp(tab, 0, 4); OpenStorageOverlay(); }
    internal void CloseStorageForTest() => CloseStorageOverlay();

    private void OnToggleYardModeClick(object sender, RoutedEventArgs e)
    {
        SetYardMode(!_inYardMode);
    }

    private void SetYardMode(bool inYard)
    {
        if (_inYardMode == inYard) return;
        if (inYard && _inStoreMode) SetStoreMode(false);
        if (inYard && _inVisualKitchenMode) SetVisualKitchenMode(false);
        _inYardMode = inYard;

        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        if (!inYard) StopPierFishing();
        if (inYard && _decorateMode)
        {
            _decorateMode = false;
            _layout.Save();
            UpdateDecorateModeUi();
        }
        if (inYard && DrawerPanel.Visibility == Visibility.Visible)
            DrawerPanel.Visibility = Visibility.Collapsed;

        IndoorStageHost.Visibility = (!inYard && !_inStoreMode && !_inVisualKitchenMode) ? Visibility.Visible : Visibility.Collapsed;
        YardStageHost.Visibility = inYard ? Visibility.Visible : Visibility.Collapsed;
        if (YardToolBarBorder is not null)
            YardToolBarBorder.Visibility = inYard ? Visibility.Visible : Visibility.Collapsed;

        if (YardToggleBtn is not null)
        {
            YardToggleBtn.Content = inYard ? "回室内" : "后院";
            YardToggleBtn.Background = inYard ? DecOnBg : DecOffBg;
        }
        if (DecorateToggleBtn is not null) DecorateToggleBtn.IsEnabled = !inYard;
        if (DrawerToggleBtn is not null) DrawerToggleBtn.IsEnabled = !inYard;

        if (inYard)
        {
            _owner.Stats.Farm.AdvanceTime(DateTime.Now, _owner.GetCurrentWeatherKind());
            EnsureYardVisualsBuilt();
            SyncYardVisuals(forceBackdrop: true);
            RebuildYardToolbarUi();
            ShowRoomBubble("来到后院像素菜园与小山丘湖畔啦！点空地播种、浇水或开垦，离线也会按真实时间慢慢成长哦～", 3.6);
        }
        else
        {
            ApplyTierSizeAndRebuild();
        }

        UpdateHeaderAndCozyUi();
        ClampWindowToWorkArea();
    }

    private void EnsureYardVisualsBuilt()
    {
        if (_yardPlotVisuals.Count == FarmCatalog.TotalPlots) return;
        YardPlotsCanvas.Children.Clear();
        _yardPlotVisuals.Clear();

        // Build 6x4 = 24 crisp interactive farm plots inside the left courtyard (x: 26..406, y: 146..312)
        const double startX = 28.0, startY = 148.0, cellW = 62.0, cellH = 41.0;
        for (var idx = 0; idx < FarmCatalog.TotalPlots; idx++)
        {
            var r = idx / FarmCatalog.GridCols;
            var c = idx % FarmCatalog.GridCols;
            var px = startX + c * cellW;
            var py = startY + r * cellH;

            var container = new Canvas { Width = 58, Height = 39, Background = Brushes.Transparent };
            var soilImg = new Image { Width = 56, Height = 38, Stretch = Stretch.Fill, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(soilImg, BitmapScalingMode.NearestNeighbor);
            Canvas.SetLeft(soilImg, 1);
            Canvas.SetTop(soilImg, 1);
            container.Children.Add(soilImg);

            var cropScale = new ScaleTransform(1, 1);
            var cropRot = new RotateTransform(0);
            var cropTg = new TransformGroup();
            cropTg.Children.Add(cropScale);
            cropTg.Children.Add(cropRot);

            var cropImg = new Image
            {
                Width = 36, Height = 36, Stretch = Stretch.Uniform, IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.92), RenderTransform = cropTg
            };
            RenderOptions.SetBitmapScalingMode(cropImg, BitmapScalingMode.NearestNeighbor);
            Canvas.SetLeft(cropImg, 11);
            Canvas.SetTop(cropImg, -9);
            container.Children.Add(cropImg);

            var statusImg = new Image { Width = 18, Height = 18, Stretch = Stretch.Uniform, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            RenderOptions.SetBitmapScalingMode(statusImg, BitmapScalingMode.NearestNeighbor);
            Canvas.SetLeft(statusImg, 38);
            Canvas.SetTop(statusImg, -4);
            container.Children.Add(statusImg);

            var badgeText = new TextBlock
            {
                FontSize = 8.2, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#FFFDF2"),
                Background = MakeBrush("#AA3A2B1C"), Padding = new Thickness(2.5, 0, 2.5, 0),
                IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(badgeText, 4);
            Canvas.SetTop(badgeText, 24);
            container.Children.Add(badgeText);

            var capturedIdx = idx;
            var hit = new Border
            {
                Width = 58, Height = 39, Background = Brushes.Transparent, Cursor = Cursors.Hand,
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

        // Build ambient lake fish shadows cruising serenely in the hill lake (x: 520..718, y: 184..294)
        _lakeShadows.Clear();
        YardAmbientCanvas.Children.Clear();
        for (var i = 0; i < 5; i++)
        {
            var isLarge = i == 4;
            var sh = new Ellipse
            {
                Width = isLarge ? 22 : (11 + i * 2),
                Height = isLarge ? 9 : (5 + (i % 2)),
                Fill = MakeBrush(isLarge ? "#55183248" : "#441A3650"),
                IsHitTestVisible = false
            };
            var sx = 536 + i * 32.0;
            var sy = 196 + (i % 3) * 28.0;
            Canvas.SetLeft(sh, sx);
            Canvas.SetTop(sh, sy);
            YardAmbientCanvas.Children.Add(sh);
            _lakeShadows.Add(new LakeFishShadow
            {
                Visual = sh, X = sx, Y = sy, Vx = (i % 2 == 0 ? 1 : -1) * (10 + i * 2.5), Phase = i * 1.4
            });
        }

        // Dusk/Night fireflies drifting gently around the hill and lakeside!
        _yardFireflies.Clear();
        for (var i = 0; i < 8; i++)
        {
            var dot = new Ellipse
            {
                Width = 5, Height = 5, Fill = MakeBrush("#FFF28C"),
                IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            var bx = 446 + (i * 38.0) % 290.0;
            var by = 112 + (i * 27.0) % 150.0;
            Canvas.SetLeft(dot, bx);
            Canvas.SetTop(dot, by);
            YardAmbientCanvas.Children.Add(dot);
            _yardFireflies.Add((dot, bx, by, i * 0.9));
        }

        // Build live animated pet actor inside the Backyard!
        if (_yardPetHost is null)
        {
            var tg = new TransformGroup();
            tg.Children.Add(_yardPetScale);
            tg.Children.Add(_yardPetRot);
            tg.Children.Add(_yardPetOffset);
            _yardPetHost = new Canvas
            {
                Width = 84, Height = 94, IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.92), RenderTransform = tg
            };
            _yardPetImg = new Image { Width = 84, Height = 94, Stretch = Stretch.Uniform, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(_yardPetImg, BitmapScalingMode.NearestNeighbor);
            _yardPetHost.Children.Add(_yardPetImg);
            Canvas.SetLeft(_yardPetHost, _yardPetX);
            Canvas.SetTop(_yardPetHost, _yardPetY);
            Panel.SetZIndex(_yardPetHost, 300);
            YardPlotsCanvas.Children.Add(_yardPetHost);
        }
    }

    private void SyncYardVisuals(bool forceBackdrop = false)
    {
        if (!_inYardMode || _yardPlotVisuals.Count == 0) return;

        var now = DateTime.Now;
        var phase = _owner.GetCurrentDayTimePhase();
        var phaseKey = WeatherService.TimePhaseKey(phase);
        var weather = _owner.GetCurrentWeatherKind();
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        // Sync real-time 4-phase sky/hill/lake backdrop!
        if (forceBackdrop || !string.Equals(_appliedYardBgKey, phaseKey, StringComparison.Ordinal))
        {
            _appliedYardBgKey = phaseKey;
            var bg = LoadCachedAsset($"yard/yard_bg_{phaseKey}.png");
            if (bg is not null) YardBgImage.Source = bg;
            var showFireflies = phase is DayTimePhase.Dusk or DayTimePhase.Night;
            foreach (var (dot, _, _, _) in _yardFireflies)
                dot.Visibility = showFireflies ? Visibility.Visible : Visibility.Collapsed;
        }

        // Sync all 24 farm plots
        for (var i = 0; i < FarmCatalog.TotalPlots; i++)
        {
            var p = farm.Plots[i];
            var v = _yardPlotVisuals[i];
            var wet = p.IsWet(now, weather);

            var soilPath = !p.Unlocked
                ? "yard/soil_locked.png"
                : p.SoilGrade switch
                {
                    2 => wet ? "yard/soil_black_wet.png" : "yard/soil_black_dry.png",
                    1 => wet ? "yard/soil_red_wet.png" : "yard/soil_red_dry.png",
                    _ => wet ? "yard/soil_normal_wet.png" : "yard/soil_normal_dry.png"
                };
            v.SoilImg.Source = LoadCachedAsset(soilPath);

            if (!p.Unlocked)
            {
                v.CropImg.Visibility = Visibility.Collapsed;
                v.StatusImg.Visibility = Visibility.Collapsed;
                v.BadgeText.Visibility = Visibility.Visible;
                var price = FarmCatalog.GetPlotUnlockPrice(i);
                var reqLv = FarmCatalog.GetPlotUnlockRequiredLevel(i);
                v.BadgeText.Text = farm.FarmLevel >= reqLv ? $"开垦{price}币" : $"Lv.{reqLv}";
                v.HitBorder.ToolTip = $"未开垦菜地 #{i + 1} · 需农场 Lv.{reqLv} 与 {price} 币（点击挥锄开垦）";
                continue;
            }

            if (!p.HasCrop)
            {
                v.CropImg.Visibility = Visibility.Collapsed;
                v.StatusImg.Visibility = Visibility.Collapsed;
                v.BadgeText.Visibility = Visibility.Collapsed;
                v.HitBorder.ToolTip = $"空菜地 #{i + 1}（{FarmCatalog.SoilGradeNames[p.SoilGrade]} · {(wet ? "湿润" : "干燥")}）· 点击播种或升级红/黑土";
                continue;
            }

            var cDef = FarmCatalog.FindCrop(p.CropId);
            var st = p.GetVisualStage();
            v.CropImg.Visibility = Visibility.Visible;
            if (p.IsGiant && (cDef.Id is "pumpkin" or "watermelon"))
            {
                v.CropImg.Width = 52; v.CropImg.Height = 46;
                Canvas.SetLeft(v.CropImg, 3); Canvas.SetTop(v.CropImg, -16);
                v.CropImg.Source = LoadCachedAsset($"yard/crop_giant_{cDef.Id}.png");
            }
            else
            {
                v.CropImg.Width = 36; v.CropImg.Height = 36;
                Canvas.SetLeft(v.CropImg, 11); Canvas.SetTop(v.CropImg, -9);
                v.CropImg.Source = LoadCachedAsset($"yard/crop_{cDef.Id}_{st}.png");
            }

            if (p.HasBug)
            {
                v.StatusImg.Source = LoadCachedAsset("yard/yard_bug.png");
                v.StatusImg.Visibility = Visibility.Visible;
            }
            else if (p.HasWeed)
            {
                v.StatusImg.Source = LoadCachedAsset("yard/yard_weed.png");
                v.StatusImg.Visibility = Visibility.Visible;
            }
            else
            {
                v.StatusImg.Visibility = Visibility.Collapsed;
            }

            v.BadgeText.Visibility = Visibility.Visible;
            v.BadgeText.Text = p.IsMature ? "★可收!" : FarmCatalog.FormatDurationShort(p.GetRemainingTime());
            v.BadgeText.Background = p.IsMature ? MakeBrush("#DDCC7A18") : MakeBrush("#993A2B1C");

            var seasonNote = cDef.TotalSeasons > 1 ? $" · 第{p.SeasonIndex}/{cDef.TotalSeasons}季" : "";
            var maintNote = (p.HasBug ? " · 有虫!" : "") + (p.HasWeed ? " · 有草!" : "") + (wet ? " · 湿润" : " · 偏干(浇水加速)");
            v.HitBorder.ToolTip = $"{cDef.Name}{seasonNote}（{FarmCatalog.SoilGradeNames[p.SoilGrade]}）\n状态：{(p.IsMature ? "已成熟！点击收获入库" : $"剩余 {FarmCatalog.FormatDurationShort(p.GetRemainingTime())}")}{maintNote}";
        }

        if (_yardPetImg is not null)
            _yardPetImg.Source = _owner.GetCurrentPetImageSource();

        if (YardStatusText is not null)
        {
            var unlocked = farm.Plots.Count(x => x.Unlocked);
            var planted = farm.Plots.Count(x => x.HasCrop);
            var mature = farm.Plots.Count(x => x.IsMature);
            YardStatusText.Text = $"农场 Lv.{farm.FarmLevel} ({farm.FarmExp}/{FarmCatalog.ExpForNextLevel(farm.FarmLevel)}) · 菜地 {unlocked}/24（种植 {planted} / 成熟 {mature}）· {FarmCatalog.WaterCanNames[farm.WaterCanTier - 1]}";
        }
    }

    private void TickYardAnimations(double dt)
    {
        if (!_inYardMode) return;
        _yardAnimClock += dt;
        _yardSyncClock += dt;
        if (_yardSyncClock >= 1.0)
        {
            _yardSyncClock = 0;
            _owner.Stats.Farm.AdvanceTime(DateTime.Now, _owner.GetCurrentWeatherKind());
            SyncYardVisuals();
        }

        // 1. Gentle continuous wind sway & mature bounce pulse on planted crops!
        var farm = _owner.Stats.Farm;
        for (var i = 0; i < _yardPlotVisuals.Count && i < farm.Plots.Count; i++)
        {
            var p = farm.Plots[i];
            var v = _yardPlotVisuals[i];
            if (!p.HasCrop) continue;
            var sway = Math.Sin(_yardAnimClock * 2.4 + i * 0.55) * (p.IsMature ? 4.2 : 2.2);
            v.CropRot.Angle = sway;
            if (p.IsMature)
            {
                var pulse = 1.0 + Math.Abs(Math.Sin(_yardAnimClock * 3.6 + i * 0.4)) * 0.08;
                v.CropScale.ScaleX = pulse;
                v.CropScale.ScaleY = 2.0 - pulse * 0.96;
            }
            else
            {
                v.CropScale.ScaleX = 1.0;
                v.CropScale.ScaleY = 1.0;
            }
        }

        // 2. Serene cruising lake fish shadows!
        foreach (var sh in _lakeShadows)
        {
            sh.X += sh.Vx * dt;
            if (sh.X < 514) { sh.X = 514; sh.Vx = Math.Abs(sh.Vx); }
            else if (sh.X > 706) { sh.X = 706; sh.Vx = -Math.Abs(sh.Vx); }
            var bobY = sh.Y + Math.Sin(_yardAnimClock * 1.8 + sh.Phase) * 3.0;
            Canvas.SetLeft(sh.Visual, sh.X);
            Canvas.SetTop(sh.Visual, bobY);
        }

        // 3. Golden dusk/night fireflies drifting gently
        foreach (var (dot, bx, by, phase) in _yardFireflies)
        {
            if (dot.Visibility != Visibility.Visible) continue;
            Canvas.SetLeft(dot, bx + Math.Sin(_yardAnimClock * 1.1 + phase) * 14.0);
            Canvas.SetTop(dot, by + Math.Cos(_yardAnimClock * 1.5 + phase) * 8.0);
            dot.Opacity = 0.35 + 0.65 * Math.Abs(Math.Sin(_yardAnimClock * 2.4 + phase));
        }

        // 4. Smooth pet actor running to clicked plot + expressive multi-frame work bounce!
        if (_yardPetHost is not null)
        {
            var dx = _yardPetTargetX - _yardPetX;
            var dy = _yardPetTargetY - _yardPetY;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > 3.5)
            {
                var speed = 220.0;
                var step = Math.Min(dist, speed * dt);
                _yardPetX += dx / dist * step;
                _yardPetY += dy / dist * step;
                _yardPetScale.ScaleX = dx >= 0 ? 1.0 : -1.0;
                _yardPetRot.Angle = Math.Sin(_yardAnimClock * 14.0) * 5.0;
                _yardPetOffset.Y = -Math.Abs(Math.Sin(_yardAnimClock * 14.0)) * 5.0;
            }
            else if (_yardPetActionTimer > 0)
            {
                _yardPetActionTimer = Math.Max(0, _yardPetActionTimer - dt);
                var wave = Math.Sin(_yardPetActionTimer * 22.0);
                _yardPetRot.Angle = wave * 9.0;
                _yardPetOffset.Y = -Math.Abs(wave) * 6.0;
                _yardPetScale.ScaleY = 1.0 + wave * 0.05;
            }
            else
            {
                _yardPetRot.Angle = 0;
                _yardPetOffset.Y = Math.Sin(_yardAnimClock * 2.5) * 1.2;
                _yardPetScale.ScaleY = 1.0;
            }
            Canvas.SetLeft(_yardPetHost, _yardPetX);
            Canvas.SetTop(_yardPetHost, _yardPetY);
        }

        // 5. Update fine physics particles (water arcs, dirt clods, harvest stars!)
        for (var i = _yardFxParticles.Count - 1; i >= 0; i--)
        {
            var fx = _yardFxParticles[i];
            fx.Age += dt;
            if (fx.Age >= fx.Life)
            {
                YardFxCanvas.Children.Remove(fx.Visual);
                _yardFxParticles.RemoveAt(i);
                continue;
            }
            fx.Vy += fx.Gravity * dt;
            fx.X += fx.Vx * dt;
            fx.Y += fx.Vy * dt;
            Canvas.SetLeft(fx.Visual, fx.X);
            Canvas.SetTop(fx.Visual, fx.Y);
            if (fx.FadeOut)
                fx.Visual.Opacity = Math.Clamp(1.0 - (fx.Age / fx.Life), 0.0, 1.0);
        }
    }

    private void SpawnYardParticles(double cx, double cy, Color col, int count, double gravity = 180.0, double spreadX = 56.0, double upVy = -85.0)
    {
        for (var i = 0; i < count; i++)
        {
            while (_yardFxParticles.Count >= 64)
            {
                YardFxCanvas.Children.Remove(_yardFxParticles[0].Visual);
                _yardFxParticles.RemoveAt(0);
            }
            var dot = new Rectangle
            {
                Width = 4.5, Height = 4.5, RadiusX = 1.5, RadiusY = 1.5,
                Fill = new SolidColorBrush(col), IsHitTestVisible = false
            };
            Canvas.SetLeft(dot, cx);
            Canvas.SetTop(dot, cy);
            YardFxCanvas.Children.Add(dot);
            _yardFxParticles.Add(new YardFxParticle
            {
                Visual = dot, X = cx, Y = cy,
                Vx = (Random.Shared.NextDouble() - 0.5) * spreadX,
                Vy = upVy * (0.65 + Random.Shared.NextDouble() * 0.55),
                Gravity = gravity, Age = 0, Life = 0.55 + Random.Shared.NextDouble() * 0.35
            });
        }
    }

    private void SpawnYardFloatingCrop(double cx, double cy, string cropId)
    {
        var bmp = LoadCachedAsset($"yard/crop_{cropId}_4.png");
        if (bmp is null) return;
        var img = new Image { Source = bmp, Width = 28, Height = 28, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(img, cx - 14);
        Canvas.SetTop(img, cy - 14);
        YardFxCanvas.Children.Add(img);
        _yardFxParticles.Add(new YardFxParticle
        {
            Visual = img, X = cx - 14, Y = cy - 14,
            Vx = 36.0, Vy = -105.0, Gravity = 90.0, Age = 0, Life = 0.95
        });
    }

    private void MoveYardPetToPlot(int plotIndex)
    {
        if (plotIndex < 0 || plotIndex >= _yardPlotVisuals.Count) return;
        var v = _yardPlotVisuals[plotIndex];
        _yardPetTargetX = Math.Clamp(v.BaseLeft + 20, 4, 670);
        _yardPetTargetY = Math.Clamp(v.BaseTop - 52, 42, 240);
        _yardPetActionTimer = 0.52;
    }

    private void OnYardPlotClicked(int idx)
    {
        if (_fishingPhase != PierFishingPhase.None) StopPierFishing();
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        var now = DateTime.Now;
        farm.AdvanceTime(now, _owner.GetCurrentWeatherKind());
        var p = farm.Plots[idx];
        var v = _yardPlotVisuals[idx];
        var cx = v.BaseLeft + 28;
        var cy = v.BaseTop + 14;
        MoveYardPetToPlot(idx);

        // 1. Locked plot -> unlock via hoe!
        if (!p.Unlocked)
        {
            if (farm.TryUnlockPlot(idx, _owner.Stats, out var msg))
            {
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_buy");
                SpawnYardParticles(cx, cy, Color.FromRgb(148, 102, 58), 9, gravity: 240);
                _owner.RefreshUiFromRoom();
                SyncYardVisuals();
                RebuildYardToolbarUi();
                ShowRoomBubble(msg, 3.6);
            }
            else ShowRoomBubble(msg, 3.4);
            return;
        }

        // 2. Explicit Soil Upgrade mode
        if (_yardTool == YardToolMode.UpgradeSoil)
        {
            if (farm.TryUpgradeSoil(idx, _owner.Stats, out var msg))
            {
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_coin");
                SpawnYardParticles(cx, cy, Color.FromRgb(248, 206, 86), 10, gravity: 120);
                _owner.RefreshUiFromRoom();
                SyncYardVisuals();
                ShowRoomBubble(msg, 3.6);
            }
            else ShowRoomBubble(msg, 3.2);
            return;
        }

        // 3. Explicit Fertilize mode
        if (_yardTool == YardToolMode.Fertilize)
        {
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
            var watered = farm.WaterPlots(idx, now, out var msg);
            foreach (var wi in watered)
            {
                var wv = _yardPlotVisuals[wi];
                SpawnYardParticles(wv.BaseLeft + 28, wv.BaseTop + 10, Color.FromRgb(106, 204, 255), 8, gravity: 220, upVy: -75);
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
            if (farm.TryHarvestPlot(idx, _owner.Stats, out var cid, out _, out _, out var msg))
            {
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
            if (farm.TryPlantSeed(idx, _selectedSeedId, now, out var msg))
            {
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

        // Already planted & growing -> smart click waters it!
        var wList = farm.WaterPlots(idx, now, out var wMsg);
        foreach (var wi in wList)
        {
            var wv = _yardPlotVisuals[wi];
            SpawnYardParticles(wv.BaseLeft + 28, wv.BaseTop + 10, Color.FromRgb(106, 204, 255), 8, gravity: 220, upVy: -75);
        }
        _owner.Stats.Save();
        _owner.PlayRoomUiSfx("sfx_pet");
        SyncYardVisuals();
        ShowRoomBubble(wMsg, 3.0);
    }

    private void OnYardLakeClick(object sender, MouseButtonEventArgs e)
    {
        OnYardLakeMouseDown(sender, e);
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
        var farm = _owner.Stats.Farm;
        farm.AdvanceTime(DateTime.Now, _owner.GetCurrentWeatherKind());
        var count = 0;
        for (var i = 0; i < farm.Plots.Count; i++)
        {
            if (farm.Plots[i].IsMature && farm.TryHarvestPlot(i, _owner.Stats, out var cid, out _, out _, out _))
            {
                count++;
                var v = _yardPlotVisuals[i];
                SpawnYardFloatingCrop(v.BaseLeft + 28, v.BaseTop + 14, cid);
            }
        }
        if (count > 0)
        {
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_coin");
            _owner.RefreshUiFromRoom();
            SyncYardVisuals();
            RebuildYardToolbarUi();
            ShowRoomBubble($"一键丰收 {count} 块菜地！全部新鲜蔬菜已存入统一仓库～", 3.6);
        }
        else ShowRoomBubble("目前还没有成熟的蔬菜，可以浇水或施化肥加速生长哦～", 3.0);
    }

    private void OnYardUpgradeCanClick(object sender, RoutedEventArgs e)
    {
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
                var cnt = FarmState.GetCount(farm.FertilizerInventory, f.Id);
                var active = string.Equals(_selectedFertId, f.Id, StringComparison.OrdinalIgnoreCase);
                var btn = MakeCompactCardBtn(cnt > 0 ? $"{f.Name}×{cnt}" : $"{f.Name}({f.Price}币买)", () =>
                {
                    if (FarmState.GetCount(farm.FertilizerInventory, captured) <= 0)
                    {
                        if (farm.TryBuyFertilizerDirect(captured, 1, _owner.Stats, out var bMsg))
                        {
                            _owner.Stats.Save();
                            _owner.PlayRoomUiSfx("sfx_buy");
                            _owner.RefreshUiFromRoom();
                            ShowRoomBubble(bMsg, 2.8);
                        }
                        else ShowRoomBubble(bMsg, 2.8);
                    }
                    _selectedFertId = captured;
                    RebuildYardToolbarUi();
                });
                btn.Background = active ? DecOnBg : DecOffBg;
                YardSeedSelectorWrap.Children.Add(btn);
            }
            return;
        }

        foreach (var c in FarmCatalog.Crops)
        {
            var captured = c.Id;
            var cnt = FarmState.GetCount(farm.SeedInventory, c.Id);
            var active = string.Equals(_selectedSeedId, c.Id, StringComparison.OrdinalIgnoreCase);
            var locked = farm.FarmLevel < c.UnlockFarmLevel;
            var label = locked ? $"{c.Name}(Lv.{c.UnlockFarmLevel})" : (cnt > 0 ? $"{c.Name}×{cnt}" : $"{c.Name}({c.SeedPrice}币)");
            var btn = MakeCompactCardBtn(label, () =>
            {
                if (FarmState.GetCount(farm.SeedInventory, captured) <= 0)
                {
                    if (farm.TryBuySeedDirect(captured, 2, _owner.Stats, out var bMsg))
                    {
                        _owner.Stats.Save();
                        _owner.PlayRoomUiSfx("sfx_buy");
                        _owner.RefreshUiFromRoom();
                        ShowRoomBubble(bMsg, 2.8);
                    }
                    else ShowRoomBubble(bMsg, 3.0);
                }
                _selectedSeedId = captured;
                if (_yardTool != YardToolMode.Plant && _yardTool != YardToolMode.Smart)
                    _yardTool = YardToolMode.Smart;
                RebuildYardToolbarUi();
            }, enabled: !locked);
            btn.Background = active ? DecOnBg : DecOffBg;
            btn.ToolTip = $"{c.Name} · {c.Description}（点无库存种子可直接购 2 袋）";
            YardSeedSelectorWrap.Children.Add(btn);
        }
    }

    // ==================== v0.92.0 Unified Linked Storage Overlay (小窝 & 后院菜园通用仓库) ====================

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
                    $"{c.Description}（点击选中并前往菜园播种）",
                    () => { _selectedSeedId = cid; _yardTool = YardToolMode.Plant; CloseStorageOverlay(); SetYardMode(true); RebuildYardToolbarUi(); }));
            }
            foreach (var f in FarmCatalog.Fertilizers)
            {
                var cnt = FarmState.GetCount(farm.FertilizerInventory, f.Id);
                if (cnt <= 0) continue;
                var fid = f.Id;
                StorageItemsWrap.Children.Add(MakeStorageSlotCard(
                    f.IconRelPath, f.Name, $"×{cnt}", f.Description,
                    () => { _selectedFertId = fid; _yardTool = YardToolMode.Fertilize; CloseStorageOverlay(); SetYardMode(true); RebuildYardToolbarUi(); }));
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
                    $"菜园鲜蔬 · 可用于厨房烹饪或在实体杂货铺出售！", null));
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
                    $"{b.Description}（适钓：{b.TargetHint}）", null));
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
                    $"体长 {fish.LengthCm:F1}cm · [{fish.Rarity}] · 可在杂货铺出售或厨房烹制鲜鱼料理", null));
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
                StorageItemsWrap.Children.Add(MakeStorageSlotCard("particles/coin.png", kv.Key, $"×{kv.Value}", "探险/湖底打捞宝物，可去实体杂货铺出售", null));
        }

        if (StorageItemsWrap.Children.Count == 0)
        {
            StorageItemsWrap.Children.Add(new TextBlock
            {
                Text = "该分类仓库暂空～去后院种菜、湖畔钓鱼或探险收集物资吧！",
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
