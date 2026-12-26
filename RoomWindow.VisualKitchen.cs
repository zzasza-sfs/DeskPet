using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private enum VisualCookPhase { Idle, WalkToPrep, Chopping, WalkToStation, Cooking, Plating, Result }

    private sealed class KitchenFxParticle
    {
        public required UIElement Visual { get; init; }
        public double X, Y, Vx, Vy, Gravity, Age, Life, StartScale, EndScale;
        public ScaleTransform? Scale;
    }

    private bool _inVisualKitchenMode;
    private int _vkCategoryTab; // 0=全部(20), 1=菜园鲜蔬(8), 2=纯河鱼鲜(10), 3=鱼王盛宴(2), 4=成品菜篮
    private string _appliedVkBgKey = string.Empty;

    private VisualCookPhase _vkPhase = VisualCookPhase.Idle;
    private VisualRecipeDef? _vkActiveRecipe;
    private double _vkClock;
    private double _vkPhaseTimer;
    private double _vkFrameClock;
    private int _vkFrameIdx;
    private double _vkSteamClock;

    // Interactive Heat Sweet-Spot Bar during Act 2 (Cooking)
    private double _vkHeatCursor = 0.15;
    private double _vkHeatDir = 1.0;
    private bool _vkHeatLocked;
    private bool _vkPerfectGoldHeat;

    // Result dish tracking
    private string _vkLastCookedKey = string.Empty;
    private int _vkLastStarQuality;
    private string _vkLastResultMsg = string.Empty;

    // Live animated chef pet on VisualKitchenStage (760x210)
    private bool _vkVisualsBuilt;
    private Canvas? _vkPetHost;
    private Image? _vkPetImg;
    private ScaleTransform _vkPetScale = new(1, 1);
    private RotateTransform _vkPetRot = new(0);
    private TranslateTransform _vkPetOffset = new(0, 0);
    private double _vkPetX = 270, _vkPetY = 86, _vkPetTargetX = 270;

    // Multi-frame cooking station overlay sprites
    private Image? _vkChopAnimImg;
    private Image? _vkFlameAnimImg;
    private Image? _vkWokAnimImg;
    private Image? _vkEmberAnimImg;
    private Image? _vkPlatedDishImg;
    private readonly List<KitchenFxParticle> _vkParticles = new();

    internal bool IsInVisualKitchenModeForTest => _inVisualKitchenMode;
    internal string AppliedVisualKitchenBgKeyForTest => _appliedVkBgKey;
    internal string VisualCookPhaseForTest => _vkPhase.ToString();
    internal void SetVisualKitchenModeForTest(bool open, int tab = 0)
    {
        _vkCategoryTab = Math.Clamp(tab, 0, 4);
        SetVisualKitchenMode(open);
    }
    internal void StartVisualCookForRenderTest(string recipeId)
    {
        var rec = VisualRecipeCatalog.Find(recipeId);
        _vkActiveRecipe = rec;
        _vkPhase = VisualCookPhase.Cooking;
        _vkPhaseTimer = 0.8;
        _vkHeatCursor = 0.52;
        _vkHeatLocked = false;
        _vkPetX = rec.Station == KitchenStationKind.CharcoalGrill ? 506 : 318;
        _vkPetTargetX = _vkPetX;
        if (_vkPetHost is not null) Canvas.SetLeft(_vkPetHost, _vkPetX);
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Visible;
        ShowVkStatus($"【第二幕 · 猛火爆炒】正在双灶颠勺烹制「{rec.Name}」！金色区间收火可得 ★金星特级！");
        TickVisualKitchenAnimations(0.24);
        TickVisualKitchenAnimations(0.24);
    }

    private void OnToggleVisualKitchenClick(object sender, RoutedEventArgs e)
    {
        SetVisualKitchenMode(!_inVisualKitchenMode);
    }

    private void SetVisualKitchenMode(bool open)
    {
        if (_inVisualKitchenMode == open)
        {
            if (open) RebuildVisualKitchenPanelUi();
            return;
        }

        if (open && _inYardMode) SetYardMode(false);
        if (open && _inStoreMode) SetStoreMode(false);
        _inVisualKitchenMode = open;

        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        StopPierFishing();
        if (open && _decorateMode)
        {
            _decorateMode = false;
            _layout.Save();
            UpdateDecorateModeUi();
        }
        if (open && DrawerPanel.Visibility == Visibility.Visible)
            DrawerPanel.Visibility = Visibility.Collapsed;

        IndoorStageHost.Visibility = (!open && !_inYardMode && !_inStoreMode) ? Visibility.Visible : Visibility.Collapsed;
        VisualKitchenStageHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (VisualKitchenPanelBorder is not null)
            VisualKitchenPanelBorder.Visibility = open ? Visibility.Visible : Visibility.Collapsed;

        if (KitchenBtn is not null)
        {
            KitchenBtn.Content = open ? "离厨" : "厨房";
            KitchenBtn.Background = open ? DecOnBg : DecOffBg;
        }
        if (DecorateToggleBtn is not null) DecorateToggleBtn.IsEnabled = !open && !_inYardMode && !_inStoreMode;
        if (DrawerToggleBtn is not null) DrawerToggleBtn.IsEnabled = !open && !_inYardMode && !_inStoreMode;

        if (open)
        {
            _bubbleTimer.Stop();
            RoomBubble.Visibility = Visibility.Collapsed;
            EnsureVisualKitchenBuilt();
            ResetVisualCookToIdle();
            SyncVisualKitchenBackdrop(force: true);
            RebuildVisualKitchenPanelUi();
        }
        else if (!_inYardMode && !_inStoreMode)
        {
            ResetVisualCookToIdle();
            ApplyTierSizeAndRebuild();
        }

        UpdateHeaderAndCozyUi();
        ClampWindowToWorkArea();
    }

    private void EnsureVisualKitchenBuilt()
    {
        if (_vkVisualsBuilt || VisualKitchenFxCanvas is null) return;
        _vkVisualsBuilt = true;
        VisualKitchenFxCanvas.Children.Clear();

        // 1. Chopping Board 4-frame animation overlay (sits right on Prep Island at x=122, y=72)
        _vkChopAnimImg = new Image
        {
            Width = 88, Height = 66, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_vkChopAnimImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_vkChopAnimImg, 130);
        Canvas.SetTop(_vkChopAnimImg, 64);
        VisualKitchenFxCanvas.Children.Add(_vkChopAnimImg);

        // 2. Dual-Burner Wok Stove 4-frame gas flames (seated directly on burner grate!)
        _vkFlameAnimImg = new Image
        {
            Width = 72, Height = 46, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_vkFlameAnimImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_vkFlameAnimImg, 338);
        Canvas.SetTop(_vkFlameAnimImg, 68);
        VisualKitchenFxCanvas.Children.Add(_vkFlameAnimImg);

        // 3. Cast-iron Wok 4-frame tossing animation
        _vkWokAnimImg = new Image
        {
            Width = 80, Height = 52, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_vkWokAnimImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_vkWokAnimImg, 334);
        Canvas.SetTop(_vkWokAnimImg, 54);
        VisualKitchenFxCanvas.Children.Add(_vkWokAnimImg);

        // 4. Charcoal River Fish Grill 4-frame glowing embers (x=532, y=68)
        _vkEmberAnimImg = new Image
        {
            Width = 96, Height = 58, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_vkEmberAnimImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_vkEmberAnimImg, 534);
        Canvas.SetTop(_vkEmberAnimImg, 62);
        VisualKitchenFxCanvas.Children.Add(_vkEmberAnimImg);

        // 5. Live Animated Chef Pet!
        var tg = new TransformGroup();
        tg.Children.Add(_vkPetScale);
        tg.Children.Add(_vkPetRot);
        tg.Children.Add(_vkPetOffset);
        _vkPetHost = new Canvas
        {
            Width = 88, Height = 98, IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.92), RenderTransform = tg
        };
        _vkPetImg = new Image { Width = 88, Height = 98, Stretch = Stretch.Uniform, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_vkPetImg, BitmapScalingMode.NearestNeighbor);
        _vkPetHost.Children.Add(_vkPetImg);
        Canvas.SetLeft(_vkPetHost, _vkPetX);
        Canvas.SetTop(_vkPetHost, _vkPetY);
        Panel.SetZIndex(_vkPetHost, 30);
        VisualKitchenFxCanvas.Children.Add(_vkPetHost);

        // 6. Celebratory steaming plated dish sprite lifting above counter!
        _vkPlatedDishImg = new Image
        {
            Width = 56, Height = 56, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_vkPlatedDishImg, BitmapScalingMode.NearestNeighbor);
        Panel.SetZIndex(_vkPlatedDishImg, 50);
        VisualKitchenFxCanvas.Children.Add(_vkPlatedDishImg);
    }

    private void SyncVisualKitchenBackdrop(bool force = false)
    {
        if (!_inVisualKitchenMode) return;
        var phase = _owner.GetCurrentDayTimePhase();
        var key = WeatherService.TimePhaseKey(phase);
        if (force || !string.Equals(_appliedVkBgKey, key, StringComparison.Ordinal))
        {
            _appliedVkBgKey = key;
            var bg = LoadCachedAsset($"kitchen_v2/kitchen_bg_{key}.png");
            if (bg is not null && VisualKitchenBgImage is not null) VisualKitchenBgImage.Source = bg;
        }
        if (_vkPetImg is not null)
            _vkPetImg.Source = _owner.GetCurrentPetImageSource();
    }

    private void ResetVisualCookToIdle()
    {
        _vkPhase = VisualCookPhase.Idle;
        _vkActiveRecipe = null;
        _vkPhaseTimer = 0;
        _vkHeatLocked = false;
        _vkPerfectGoldHeat = false;
        if (_vkChopAnimImg is not null) _vkChopAnimImg.Visibility = Visibility.Collapsed;
        if (_vkFlameAnimImg is not null) _vkFlameAnimImg.Visibility = Visibility.Collapsed;
        if (_vkWokAnimImg is not null) _vkWokAnimImg.Visibility = Visibility.Collapsed;
        if (_vkEmberAnimImg is not null) _vkEmberAnimImg.Visibility = Visibility.Collapsed;
        if (_vkPlatedDishImg is not null) _vkPlatedDishImg.Visibility = Visibility.Collapsed;
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Collapsed;
        if (VkResultBanner is not null) VkResultBanner.Visibility = Visibility.Collapsed;
        if (VkStageStatusText is not null)
        {
            var phaseName = _owner.GetCurrentDayTimePhase() switch
            {
                DayTimePhase.Morning => "晨光厨房",
                DayTimePhase.Dusk => "暮色暖灯厨房",
                DayTimePhase.Night => "深夜食堂暖灯",
                _ => "阳光实景厨房"
            };
            VkStageStatusText.Text = $"{phaseName} · 选一道鲜蔬或纯河鱼料理，看奶娃亲自切菜、起火颠勺出锅！";
        }
    }

    private void StartVisualCookingSequence(VisualRecipeDef recipe)
    {
        if (_vkPhase != VisualCookPhase.Idle && _vkPhase != VisualCookPhase.Result) return;
        if (!VisualRecipeCatalog.CanCook(recipe, _owner.Stats.Farm))
        {
            ShowVkStatus($"食材不足！需要：{recipe.IngredientHint}（去后院摘菜、湖畔钓河鱼或点冰箱查看库存～）");
            return;
        }

        EnsureVisualKitchenBuilt();
        ResetVisualCookToIdle();
        _vkActiveRecipe = recipe;
        _vkPhase = VisualCookPhase.WalkToPrep;
        _vkPhaseTimer = 0;
        _vkPetTargetX = 116; // Walk left to wooden Prep & Chopping Island!
        _owner.PlayRoomUiSfx("sfx_pet");
        ShowVkStatus($"【备菜阶段】奶娃正小跑去实木备菜岛台切配「{recipe.Name}」的鲜活食材...");
    }

    private void OnVkPerfectHeatClick(object sender, RoutedEventArgs e) => LockVisualKitchenHeat();

    private void LockVisualKitchenHeat()
    {
        if (_vkPhase != VisualCookPhase.Cooking || _vkHeatLocked) return;
        _vkHeatLocked = true;
        _vkPerfectGoldHeat = _vkHeatCursor is >= 0.36 and <= 0.64;
        _owner.PlayRoomUiSfx(_vkPerfectGoldHeat ? "sfx_coin" : "sfx_pet");

        var burstX = _vkActiveRecipe?.Station == KitchenStationKind.CharcoalGrill ? 576 : 374;
        SpawnKitchenParticles(burstX, 82, _vkPerfectGoldHeat ? Color.FromRgb(255, 224, 86) : Color.FromRgb(255, 168, 96), 12, gravity: 110);
        FinishVisualCookingAndPlate();
    }

    private void FinishVisualCookingAndPlate()
    {
        if (_vkActiveRecipe is null) { ResetVisualCookToIdle(); return; }
        if (!VisualRecipeCatalog.TryCookVisualRecipe(_vkActiveRecipe, _vkPerfectGoldHeat, _owner.Stats, out _vkLastStarQuality, out _vkLastCookedKey, out _vkLastResultMsg))
        {
            ShowVkStatus(_vkLastResultMsg);
            ResetVisualCookToIdle();
            return;
        }

        _owner.Stats.Save();
        _owner.RefreshUiFromRoom();
        UpdateHeaderAndCozyUi();

        if (_vkFlameAnimImg is not null) _vkFlameAnimImg.Visibility = Visibility.Collapsed;
        if (_vkWokAnimImg is not null) _vkWokAnimImg.Visibility = Visibility.Collapsed;
        if (_vkEmberAnimImg is not null) _vkEmberAnimImg.Visibility = Visibility.Collapsed;
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Collapsed;

        _vkPhase = VisualCookPhase.Plating;
        _vkPhaseTimer = 0;
        if (_vkPlatedDishImg is not null)
        {
            _vkPlatedDishImg.Source = LoadCachedAsset(_vkActiveRecipe.IconRelPath);
            Canvas.SetLeft(_vkPlatedDishImg, _vkPetX + 16);
            Canvas.SetTop(_vkPlatedDishImg, 62);
            _vkPlatedDishImg.Visibility = Visibility.Visible;
        }
        SpawnKitchenSteam(_vkPetX + 44, 68, count: 4);
        ShowVkStatus(_vkPerfectGoldHeat ? $"✨ 完美火候收火！「★金星特级 · {_vkActiveRecipe.Name}」热气腾腾装盘中！" : $"🍲 「{_vkActiveRecipe.Name}」香气扑鼻，正在装盘出锅！");
        RebuildVisualKitchenPanelUi();
    }

    private void ShowVkStatus(string text)
    {
        if (VkStageStatusText is not null) VkStageStatusText.Text = text;
    }

    private void SpawnKitchenParticles(double cx, double cy, Color col, int count, double gravity = 200)
    {
        if (VisualKitchenFxCanvas is null) return;
        for (var i = 0; i < count; i++)
        {
            var rect = new Rectangle
            {
                Width = 5, Height = 5,
                Fill = new SolidColorBrush(col),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(rect, cx);
            Canvas.SetTop(rect, cy);
            VisualKitchenFxCanvas.Children.Add(rect);
            _vkParticles.Add(new KitchenFxParticle
            {
                Visual = rect, X = cx, Y = cy,
                Vx = (Random.Shared.NextDouble() * 2 - 1) * 72,
                Vy = -55 - Random.Shared.NextDouble() * 68,
                Gravity = gravity, Life = 0.55 + Random.Shared.NextDouble() * 0.35
            });
        }
    }

    private void SpawnKitchenSteam(double cx, double cy, int count = 1)
    {
        if (VisualKitchenFxCanvas is null) return;
        var bmp = LoadCachedAsset("kitchen_v2/steam_puff.png");
        if (bmp is null) return;
        for (var i = 0; i < count; i++)
        {
            var sc = new ScaleTransform(0.65, 0.65);
            var img = new Image
            {
                Source = bmp, Width = 26, Height = 26,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = sc, IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            var sx = cx + (Random.Shared.NextDouble() * 2 - 1) * 18;
            Canvas.SetLeft(img, sx);
            Canvas.SetTop(img, cy);
            VisualKitchenFxCanvas.Children.Add(img);
            _vkParticles.Add(new KitchenFxParticle
            {
                Visual = img, X = sx, Y = cy,
                Vx = (Random.Shared.NextDouble() * 2 - 1) * 12,
                Vy = -34 - Random.Shared.NextDouble() * 18,
                Gravity = -6, Life = 1.05 + Random.Shared.NextDouble() * 0.35,
                StartScale = 0.6, EndScale = 1.45, Scale = sc
            });
        }
    }

    private void TickVisualKitchenAnimations(double dt)
    {
        if (!_inVisualKitchenMode) return;
        _vkClock += dt;
        _vkPhaseTimer += dt;
        _vkFrameClock += dt;
        if (_vkFrameClock >= 0.11)
        {
            _vkFrameClock = 0;
            _vkFrameIdx = (_vkFrameIdx + 1) % 4;
        }
        SyncVisualKitchenBackdrop(force: false);

        // Update kitchen particles & rising layered steam clouds
        for (var i = _vkParticles.Count - 1; i >= 0; i--)
        {
            var pt = _vkParticles[i];
            pt.Age += dt;
            if (pt.Age >= pt.Life)
            {
                VisualKitchenFxCanvas?.Children.Remove(pt.Visual);
                _vkParticles.RemoveAt(i);
                continue;
            }
            pt.Vy += pt.Gravity * dt;
            pt.X += pt.Vx * dt;
            pt.Y += pt.Vy * dt;
            var t = pt.Age / pt.Life;
            pt.Visual.Opacity = Math.Max(0, 1.0 - t);
            if (pt.Scale is not null)
            {
                var s = pt.StartScale + (pt.EndScale - pt.StartScale) * t;
                pt.Scale.ScaleX = s;
                pt.Scale.ScaleY = s;
            }
            Canvas.SetLeft(pt.Visual, pt.X);
            Canvas.SetTop(pt.Visual, pt.Y);
        }

        // State machine for smooth 3-Act Visual Cooking Performance!
        if (_vkPhase == VisualCookPhase.WalkToPrep)
        {
            if (AdvanceVkPetWalk(dt, 230))
            {
                _vkPhase = VisualCookPhase.Chopping;
                _vkPhaseTimer = 0;
                if (_vkChopAnimImg is not null) _vkChopAnimImg.Visibility = Visibility.Visible;
                ShowVkStatus($"【第一幕 · 备菜切配】哒哒哒～正在砧板上利落地切配「{_vkActiveRecipe?.Name}」鲜活食材！");
            }
        }
        else if (_vkPhase == VisualCookPhase.Chopping)
        {
            if (_vkChopAnimImg is not null)
                _vkChopAnimImg.Source = LoadCachedAsset($"kitchen_v2/chop_{_vkFrameIdx}.png");
            _vkPetRot.Angle = Math.Sin(_vkClock * 18.0) * 6.5;
            _vkPetOffset.Y = -Math.Abs(Math.Sin(_vkClock * 18.0)) * 5.0;
            _vkSteamClock += dt;
            if (_vkSteamClock >= 0.24)
            {
                _vkSteamClock = 0;
                var chopCol = _vkActiveRecipe?.Category == VisualRecipeCategory.Veggie
                    ? Color.FromRgb(118, 206, 98) : Color.FromRgb(242, 186, 126);
                SpawnKitchenParticles(174, 92, chopCol, 4, gravity: 210);
            }
            if (_vkPhaseTimer >= 1.75)
            {
                if (_vkChopAnimImg is not null) _vkChopAnimImg.Visibility = Visibility.Collapsed;
                _vkPhase = VisualCookPhase.WalkToStation;
                _vkPhaseTimer = 0;
                _vkPetTargetX = _vkActiveRecipe?.Station == KitchenStationKind.CharcoalGrill ? 506 : 318;
                var stName = _vkActiveRecipe?.Station == KitchenStationKind.CharcoalGrill ? "炭火鲜鱼烤炉与砂锅台" : "中式双灶爆炒灶台";
                ShowVkStatus($"【转场起灶】端着切好的食材前往「{stName}」准备点火烹饪！");
            }
        }
        else if (_vkPhase == VisualCookPhase.WalkToStation)
        {
            if (AdvanceVkPetWalk(dt, 240))
            {
                _vkPhase = VisualCookPhase.Cooking;
                _vkPhaseTimer = 0;
                _vkHeatCursor = 0.12;
                _vkHeatDir = 1.0;
                _vkHeatLocked = false;
                _vkPerfectGoldHeat = false;
                if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Visible;
                var isGrill = _vkActiveRecipe?.Station == KitchenStationKind.CharcoalGrill;
                ShowVkStatus(isGrill
                    ? $"【第二幕 · 炭火炙烤/砂锅慢炖】炉火正旺！在金色火候区点击「完美收火」可出 ★金星特级！"
                    : $"【第二幕 · 猛火爆炒/鲜香滚锅】大火颠勺中！在金色火候区点击「完美收火」可出 ★金星特级！");
            }
        }
        else if (_vkPhase == VisualCookPhase.Cooking)
        {
            var isGrill = _vkActiveRecipe?.Station == KitchenStationKind.CharcoalGrill;
            if (isGrill)
            {
                if (_vkEmberAnimImg is not null)
                {
                    _vkEmberAnimImg.Visibility = Visibility.Visible;
                    _vkEmberAnimImg.Source = LoadCachedAsset($"kitchen_v2/ember_{_vkFrameIdx}.png");
                }
            }
            else
            {
                if (_vkFlameAnimImg is not null)
                {
                    _vkFlameAnimImg.Visibility = Visibility.Visible;
                    _vkFlameAnimImg.Source = LoadCachedAsset($"kitchen_v2/flame_{_vkFrameIdx}.png");
                }
                if (_vkWokAnimImg is not null)
                {
                    _vkWokAnimImg.Visibility = Visibility.Visible;
                    _vkWokAnimImg.Source = LoadCachedAsset($"kitchen_v2/wok_{_vkFrameIdx}.png");
                }
            }

            // Energetic cooking sway & continuous rising steam clouds!
            _vkPetRot.Angle = Math.Sin(_vkClock * 11.0) * 5.0;
            _vkPetOffset.Y = -Math.Abs(Math.Sin(_vkClock * 11.0)) * 4.0;
            _vkSteamClock += dt;
            if (_vkSteamClock >= 0.22)
            {
                _vkSteamClock = 0;
                var sx = isGrill ? 574 : 374;
                SpawnKitchenSteam(sx, 54, count: 1);
                SpawnKitchenParticles(sx, 86, isGrill ? Color.FromRgb(255, 198, 76) : Color.FromRgb(255, 146, 62), 3, gravity: 75);
            }

            // Smooth sweeping Heat Sweet-Spot indicator (0..1)
            _vkHeatCursor += _vkHeatDir * dt * 0.92;
            if (_vkHeatCursor >= 0.96) { _vkHeatCursor = 0.96; _vkHeatDir = -1.0; }
            else if (_vkHeatCursor <= 0.04) { _vkHeatCursor = 0.04; _vkHeatDir = 1.0; }
            if (VkHeatPointer is not null)
                Canvas.SetLeft(VkHeatPointer, _vkHeatCursor * 282.0 - 4);

            // Auto-finish smoothly if player watches the whole show without clicking
            if (_vkPhaseTimer >= 3.8)
            {
                _vkPerfectGoldHeat = false;
                FinishVisualCookingAndPlate();
            }
        }
        else if (_vkPhase == VisualCookPhase.Plating)
        {
            var t = Math.Clamp(_vkPhaseTimer / 0.95, 0, 1);
            if (_vkPlatedDishImg is not null)
                Canvas.SetTop(_vkPlatedDishImg, 62.0 - Math.Sin(t * Math.PI * 0.5) * 28.0);
            _vkPetRot.Angle = Math.Sin(_vkClock * 14.0) * 4.0;
            _vkPetOffset.Y = -Math.Sin(t * Math.PI) * 8.0;
            if (t >= 1.0)
            {
                _vkPhase = VisualCookPhase.Result;
                if (VkResultBanner is not null && _vkActiveRecipe is not null)
                {
                    VkResultDishImg.Source = LoadCachedAsset(_vkActiveRecipe.IconRelPath);
                    var qTag = _vkLastStarQuality == 2 ? "★金星特级" : (_vkLastStarQuality == 1 ? "☆银星精选" : "家常美味");
                    VkResultTitle.Text = $"{qTag} · {_vkActiveRecipe.Name}";
                    VkResultDesc.Text = _vkLastResultMsg;
                    VkResultBanner.Visibility = Visibility.Visible;
                }
            }
        }
        else
        {
            // Gentle idle kitchen chef breathing
            var breath = 1.0 + Math.Sin(_vkClock * 2.5) * 0.02;
            _vkPetScale.ScaleY = breath;
            _vkPetRot.Angle = 0;
            _vkPetOffset.Y = 0;
        }
    }

    private bool AdvanceVkPetWalk(double dt, double speed)
    {
        var dx = _vkPetTargetX - _vkPetX;
        if (Math.Abs(dx) <= 3.5)
        {
            _vkPetX = _vkPetTargetX;
            if (_vkPetHost is not null) Canvas.SetLeft(_vkPetHost, _vkPetX);
            _vkPetRot.Angle = 0;
            _vkPetOffset.Y = 0;
            return true;
        }
        var step = Math.Sign(dx) * Math.Min(Math.Abs(dx), speed * dt);
        _vkPetX += step;
        _vkPetScale.ScaleX = dx >= 0 ? 1.0 : -1.0;
        _vkPetRot.Angle = Math.Sin(_vkClock * 15.0) * 5.0;
        _vkPetOffset.Y = -Math.Abs(Math.Sin(_vkClock * 15.0)) * 5.0;
        if (_vkPetHost is not null) Canvas.SetLeft(_vkPetHost, _vkPetX);
        return false;
    }

    // ==================== Visual Kitchen Panel Controls & Recipe Grid ====================

    private void OnSwitchVkTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _vkCategoryTab = Math.Clamp(idx, 0, 4);
            RebuildVisualKitchenPanelUi();
        }
    }

    private void OnOpenClassicCareerKitchenClick(object sender, RoutedEventArgs e)
    {
        SetVisualKitchenMode(false);
        _kitchenTab = 1; // Career skills & orders!
        OpenKitchenOverlay();
    }

    private void OnVkEatResultDishClick(object sender, RoutedEventArgs e)
    {
        if (VisualRecipeCatalog.TryEatVisualDish(_vkLastCookedKey, _owner.Stats, out var msg))
        {
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            UpdateHeaderAndCozyUi();
            _owner.PlayRoomUiSfx("sfx_eat");
            ShowVkStatus(msg);
            ResetVisualCookToIdle();
            RebuildVisualKitchenPanelUi();
        }
    }

    private void OnVkContinueCookClick(object sender, RoutedEventArgs e)
    {
        ResetVisualCookToIdle();
        RebuildVisualKitchenPanelUi();
    }

    private void RebuildVisualKitchenPanelUi()
    {
        if (VisualKitchenItemsWrap is null) return;
        VkTabAllBtn.Background = _vkCategoryTab == 0 ? DecOnBg : DecOffBg;
        VkTabVegBtn.Background = _vkCategoryTab == 1 ? DecOnBg : DecOffBg;
        VkTabFishBtn.Background = _vkCategoryTab == 2 ? DecOnBg : DecOffBg;
        VkTabKingBtn.Background = _vkCategoryTab == 3 ? DecOnBg : DecOffBg;
        VkTabBasketBtn.Background = _vkCategoryTab == 4 ? DecOnBg : DecOffBg;

        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        _owner.Stats.DishInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var basketCount = _owner.Stats.DishInventory.Where(kv => kv.Key.StartsWith("vk:", StringComparison.OrdinalIgnoreCase)).Sum(kv => kv.Value);
        VkTabBasketBtn.Content = $"成品菜篮({basketCount})";
        VkStockSummaryText.Text = $"统一仓库可用食材：鲜蔬 {farm.ProduceInventory.Values.Sum()} 份 · 活河鱼 {farm.FishInventory.Count} 条 · 厨艺 Lv.{_owner.Stats.GetCareerLevel(CareerKind.Barista)}";

        VisualKitchenItemsWrap.Children.Clear();
        if (_vkCategoryTab == 4)
        {
            foreach (var kv in _owner.Stats.DishInventory.Where(x => x.Value > 0 && x.Key.StartsWith("vk:", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (!VisualRecipeCatalog.TryParseVisualDishKey(kv.Key, out var rec, out var star)) continue;
                var capKey = kv.Key;
                var qTag = star == 2 ? "★金星" : (star == 1 ? "☆银星" : "");
                var sellPrice = (int)Math.Round(rec.BaseSellPrice * (star == 2 ? 1.6 : (star == 1 ? 1.25 : 1.0)));
                VisualKitchenItemsWrap.Children.Add(BuildVisualKitchenBasketCard(
                    rec.IconRelPath, $"{qTag}{rec.Name} ×{kv.Value}",
                    $"饱食+{rec.HungerGain} · 心情+{rec.MoodGain} · 可卖{sellPrice}币",
                    () =>
                    {
                        if (VisualRecipeCatalog.TryEatVisualDish(capKey, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); _owner.PlayRoomUiSfx("sfx_eat");
                            ShowVkStatus(msg); RebuildVisualKitchenPanelUi();
                        }
                    },
                    () =>
                    {
                        if (VisualRecipeCatalog.TrySellVisualDish(capKey, _owner.Stats, out _, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); _owner.PlayRoomUiSfx("sfx_coin");
                            ShowVkStatus(msg); RebuildVisualKitchenPanelUi();
                        }
                    }));
            }
            if (VisualKitchenItemsWrap.Children.Count == 0)
            {
                VisualKitchenItemsWrap.Children.Add(new TextBlock
                {
                    Text = "成品菜篮空空如也～挑选一道鲜蔬或河鱼食谱，看奶娃亲自切菜爆炒出锅吧！",
                    FontSize = 9.8, Foreground = MakeBrush("#8E7E64"), Margin = new Thickness(6, 14, 6, 14)
                });
            }
            return;
        }

        IEnumerable<VisualRecipeDef> list = VisualRecipeCatalog.All;
        if (_vkCategoryTab == 1) list = list.Where(r => r.Category == VisualRecipeCategory.Veggie);
        else if (_vkCategoryTab == 2) list = list.Where(r => r.Category == VisualRecipeCategory.RiverFish);
        else if (_vkCategoryTab == 3) list = list.Where(r => r.Category == VisualRecipeCategory.KingFeast);

        foreach (var r in list)
        {
            var rec = r;
            var canCook = VisualRecipeCatalog.CanCook(rec, farm);
            var stTag = rec.Station == KitchenStationKind.CharcoalGrill ? "炭烤/砂锅" : "双灶爆炒";
            VisualKitchenItemsWrap.Children.Add(BuildStoreCard(
                rec.IconRelPath, rec.Name,
                $"[{stTag}] 需：{rec.IngredientHint} · 饱食+{rec.HungerGain}",
                canCook ? "亲手掌勺" : "缺食材", canCook,
                () => StartVisualCookingSequence(rec)));
        }
    }

    private Border BuildVisualKitchenBasketCard(string iconRel, string title, string sub, Action onEat, Action onSell)
    {
        var card = new Border
        {
            Width = 236, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(7, 5, 7, 5),
            Background = MakeBrush("#FFFDF7"), BorderBrush = MakeBrush("#E6D5AE"),
            BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(8)
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var img = new Image { Source = LoadCachedAsset(iconRel), Width = 32, Height = 32, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        Grid.SetColumn(img, 0);
        g.Children.Add(img);

        var info = new StackPanel { Margin = new Thickness(6, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock { Text = title, FontSize = 9.6, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#3A3428"), TextTrimming = TextTrimming.CharacterEllipsis });
        info.Children.Add(new TextBlock { Text = sub, FontSize = 8.1, Foreground = MakeBrush("#7D6E55"), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(info, 1);
        g.Children.Add(info);

        var btns = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var eatBtn = MakeCompactCardBtn("品尝", onEat);
        eatBtn.Background = MakeBrush("#E6F4DC");
        eatBtn.Margin = new Thickness(0, 0, 0, 2);
        var sellBtn = MakeCompactCardBtn("出售", onSell);
        btns.Children.Add(eatBtn);
        btns.Children.Add(sellBtn);
        Grid.SetColumn(btns, 2);
        g.Children.Add(btns);

        card.Child = g;
        return card;
    }
}
