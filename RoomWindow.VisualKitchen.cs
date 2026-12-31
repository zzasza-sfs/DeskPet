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

    private bool _indoorKitchenOpen;
    private int _vkCategoryTab; // 0=全部(20), 1=菜园鲜蔬(8), 2=纯河鱼鲜(10), 3=鱼王盛宴(2), 4=成品菜篮
    private VisualCookPhase _vkPhase = VisualCookPhase.Idle;
    private VisualRecipeDef? _vkActiveRecipe;
    private double _vkClock;
    private double _vkPhaseTimer;
    private double _vkFrameClock;
    private int _vkFrameIdx;
    private double _vkSteamClock;

    // Live coordinates of the actual placed kitchen furniture inside YOUR RoomStage!
    private Point _vkPrepAnchor = new(160, 178);
    private Point _vkCookAnchor = new(240, 178);
    private bool _vkHasDistinctPrep;

    // Interactive Heat Sweet-Spot Bar during Act 2 (Cooking)
    private double _vkHeatCursor = 0.15;
    private double _vkHeatDir = 1.0;
    private bool _vkHeatLocked;
    private bool _vkPerfectGoldHeat;

    private string _vkLastCookedKey = string.Empty;
    private int _vkLastStarQuality;
    private string _vkLastResultMsg = string.Empty;

    // Multi-frame cooking station overlay sprites placed directly on IndoorKitchenFxCanvas over RoomStage!
    private bool _vkVisualsBuilt;
    private Image? _vkChopAnimImg;
    private Image? _vkFlameAnimImg;
    private Image? _vkWokAnimImg;
    private Image? _vkEmberAnimImg;
    private Ellipse? _vkFireGlowEllipse;
    private Image? _vkPlatedDishImg;
    private readonly List<KitchenFxParticle> _vkParticles = new();

    internal bool IsInVisualKitchenModeForTest => _indoorKitchenOpen;
    internal bool IsIndoorCookingActive => _vkPhase != VisualCookPhase.Idle;
    internal string AppliedVisualKitchenBgKeyForTest => WeatherService.TimePhaseKey(_owner.GetCurrentDayTimePhase());
    internal string VisualCookPhaseForTest => _vkPhase.ToString();
    internal int LastCookStarQualityForTest => _vkLastStarQuality;
    internal void TriggerHeatHudClickForTest() => LockVisualKitchenHeat();
    internal void StartVisualCookSequenceForTest(string recipeId)
    {
        var rec = VisualRecipeCatalog.Find(recipeId);
        if (rec is not null) StartVisualCookingSequence(rec);
    }
    internal void SetCookHeatCursorForTest(double cursor)
    {
        _vkPhase = VisualCookPhase.Cooking;
        _vkHeatLocked = false;
        _vkHeatCursor = Math.Clamp(cursor, 0.04, 0.96);
    }

    internal void SetVisualKitchenModeForTest(bool open, int tab = 0)
    {
        _vkCategoryTab = Math.Clamp(tab, 0, 4);
        if (open) OpenIndoorKitchenDrawer();
        else CloseIndoorKitchenDrawer();
    }

    internal void StartVisualCookForRenderTest(string recipeId)
    {
        EnsureStarterStovePlacedForIndoorKitchen();
        OpenIndoorKitchenDrawer();
        var rec = VisualRecipeCatalog.Find(recipeId);
        ResolveIndoorKitchenAnchors(rec);
        _vkActiveRecipe = rec;
        _vkPhase = VisualCookPhase.Cooking;
        _vkPhaseTimer = 0.6;
        _vkHeatCursor = 0.50;
        _vkHeatLocked = false;
        // Position real indoor room pet neatly beside the unified 2x-pixel stove (feet clear of cabinet, wok directly over left burner!)
        var goalX = Math.Clamp(_vkCookAnchor.X - 158, -20, Math.Max(0, RoomStage.Width - 150));
        var goalY = Math.Clamp((_vkCookAnchor.Y + 46) - 196, -18, Math.Max(-8, RoomStage.Height - 204));
        _petRoomX = goalX;
        _petRoomY = goalY;
        Canvas.SetLeft(_petHost, goalX);
        Canvas.SetTop(_petHost, goalY);
        Panel.SetZIndex(_petHost, 120 + (int)Math.Round(goalY + 198));
        _petScale.ScaleX = Math.Abs(_petScale.ScaleX);
        SyncPetWearOverlay("idle", walking: false, hopping: false, dancing: false);
        PositionIndoorKitchenHuds();
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Visible;
        TickIndoorKitchenAnimations(0.18);
        TickIndoorKitchenAnimations(0.18);
    }

    private void OnToggleVisualKitchenClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("在室内下厨")) return;
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        if (_indoorKitchenOpen) CloseIndoorKitchenDrawer();
        else OpenIndoorKitchenDrawer();
    }

    private void OpenIndoorKitchenDrawer()
    {
        if (IsBlockedBySleep("在室内下厨")) return;
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        if (_decorateMode)
        {
            _decorateMode = false;
            _layout.Save();
            UpdateDecorateModeUi();
        }
        if (DrawerPanel.Visibility == Visibility.Visible)
            DrawerPanel.Visibility = Visibility.Collapsed;

        _indoorKitchenOpen = true;
        EnsureIndoorKitchenFxBuilt();
        PositionIndoorKitchenHuds();
        if (VisualKitchenPanelBorder is not null)
        {
            var tier = RoomCatalog.GetTier(_layout.Tier);
            VisualKitchenPanelBorder.Width = tier.Width;
            VisualKitchenItemsWrap.Width = Math.Max(390, tier.Width - 36);
            VisualKitchenPanelBorder.Visibility = Visibility.Visible;
        }
        if (KitchenBtn is not null)
        {
            KitchenBtn.Content = "收厨";
            KitchenBtn.Background = DecOnBg;
        }
        RebuildVisualKitchenPanelUi();
        ClampWindowToWorkArea();
    }

    private void CloseIndoorKitchenDrawer()
    {
        var wasActive = _indoorKitchenOpen || _vkPhase != VisualCookPhase.Idle;
        _indoorKitchenOpen = false;
        if (wasActive) ResetIndoorCookToIdle();
        if (VisualKitchenPanelBorder is not null)
            VisualKitchenPanelBorder.Visibility = Visibility.Collapsed;
        if (KitchenBtn is not null)
        {
            KitchenBtn.Content = "下厨";
            KitchenBtn.Background = DecOffBg;
        }
        ClampWindowToWorkArea();
    }

    private void EnsureIndoorKitchenFxBuilt()
    {
        if (_vkVisualsBuilt || IndoorKitchenFxCanvas is null) return;
        _vkVisualsBuilt = true;
        IndoorKitchenFxCanvas.Children.Clear();

        _vkFireGlowEllipse = new Ellipse
        {
            Width = 108, Height = 84,
            Fill = new RadialGradientBrush(Color.FromArgb(120, 255, 168, 68), Color.FromArgb(0, 255, 140, 48)),
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        IndoorKitchenFxCanvas.Children.Add(_vkFireGlowEllipse);

        _vkChopAnimImg = new Image { Width = 54, Height = 40, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_vkChopAnimImg, BitmapScalingMode.NearestNeighbor);
        IndoorKitchenFxCanvas.Children.Add(_vkChopAnimImg);

        _vkFlameAnimImg = new Image { Width = 40, Height = 24, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_vkFlameAnimImg, BitmapScalingMode.NearestNeighbor);
        IndoorKitchenFxCanvas.Children.Add(_vkFlameAnimImg);

        _vkWokAnimImg = new Image { Width = 62, Height = 42, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_vkWokAnimImg, BitmapScalingMode.NearestNeighbor);
        IndoorKitchenFxCanvas.Children.Add(_vkWokAnimImg);

        _vkEmberAnimImg = new Image { Width = 64, Height = 40, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_vkEmberAnimImg, BitmapScalingMode.NearestNeighbor);
        IndoorKitchenFxCanvas.Children.Add(_vkEmberAnimImg);

        _vkPlatedDishImg = new Image { Width = 46, Height = 46, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(_vkPlatedDishImg, BitmapScalingMode.NearestNeighbor);
        IndoorKitchenFxCanvas.Children.Add(_vkPlatedDishImg);
    }

    private void PositionIndoorKitchenHuds()
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        if (IndoorKitchenFxCanvas is not null)
        {
            IndoorKitchenFxCanvas.Width = tier.Width;
            IndoorKitchenFxCanvas.Height = tier.Height;
        }
        if (VkHeatHud is not null)
            Canvas.SetLeft(VkHeatHud, Math.Max(8, (tier.Width - VkHeatHud.Width) / 2.0));
        if (VkResultBanner is not null)
            Canvas.SetLeft(VkResultBanner, Math.Max(8, (tier.Width - VkResultBanner.Width) / 2.0));
    }

    private PlacedRoomItem? FindPlacedKitchenPiece(params string[] ids)
    {
        var items = _layout.GetItemsOnFloor(_layout.CurrentFloor);
        foreach (var id in ids)
        {
            var found = items.FirstOrDefault(p => string.Equals(p.ItemId, id, StringComparison.OrdinalIgnoreCase));
            if (found is not null) return found;
        }
        return null;
    }

    private bool HasAnyKitchenFurnitureOnCurrentFloor() =>
        FindPlacedKitchenPiece("kitchen_wok_stove", "kitchen_prep_island", "kitchen_fish_grill", "kitchen_counter") is not null;

    private void EnsureStarterStovePlacedForIndoorKitchen()
    {
        if (HasAnyKitchenFurnitureOnCurrentFloor()) return;
        if (!_layout.OwnedFurniture.Contains("kitchen_wok_stove", StringComparer.OrdinalIgnoreCase))
            _layout.OwnedFurniture.Add("kitchen_wok_stove");
        var tier = RoomCatalog.GetTier(_layout.Tier);
        // Seat the unified 2x-pixel stove (96x78) flush against the back wainscoting wall!
        var stoveX = Math.Clamp(tier.Width * 0.50, 96, tier.Width - 120);
        var stoveY = Math.Clamp(tier.FloorTopY - 26, 114, tier.Height - 86);
        _layout.PlacedItems.Add(new PlacedRoomItem
        {
            ItemId = "kitchen_wok_stove",
            Floor = _layout.CurrentFloor,
            X = stoveX,
            Y = stoveY
        });
        _layout.Save();
        ApplyTierSizeAndRebuild();
    }

    private void OnVkPlaceStarterStoveClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("摆放厨具")) return;
        EnsureStarterStovePlacedForIndoorKitchen();
        _owner.PlayRoomUiSfx("sfx_buy");
        RebuildVisualKitchenPanelUi();
        ShowRoomBubble("已在当前小窝楼层摆好「中式双灶爆炒灶台」！现在选一道菜，奶娃就会走到灶台前亲自点火掌勺啦～", 3.8);
    }

    private void ResolveIndoorKitchenAnchors(VisualRecipeDef recipe)
    {
        var prep = FindPlacedKitchenPiece("kitchen_prep_island", "kitchen_counter");
        var stove = recipe.Station == KitchenStationKind.CharcoalGrill
            ? FindPlacedKitchenPiece("kitchen_fish_grill", "kitchen_wok_stove", "kitchen_counter")
            : FindPlacedKitchenPiece("kitchen_wok_stove", "kitchen_fish_grill", "kitchen_counter");

        var primary = stove ?? prep;
        if (primary is not null)
        {
            var def = RoomCatalog.FindItem(primary.ItemId);
            _vkCookAnchor = new Point(primary.X + (def?.Width ?? 64) * 0.5, primary.Y + (def?.Height ?? 50) * 0.35);
        }
        else
        {
            _vkCookAnchor = new Point(RoomStage.Width * 0.52, RoomStage.Height - 76);
        }

        if (prep is not null && primary is not null && !string.Equals(prep.Uid, primary.Uid, StringComparison.Ordinal))
        {
            var pDef = RoomCatalog.FindItem(prep.ItemId);
            _vkPrepAnchor = new Point(prep.X + (pDef?.Width ?? 64) * 0.5, prep.Y + (pDef?.Height ?? 46) * 0.35);
            _vkHasDistinctPrep = true;
        }
        else
        {
            _vkPrepAnchor = _vkCookAnchor;
            _vkHasDistinctPrep = false;
        }
    }

    private void ResetIndoorCookToIdle()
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
        if (_vkFireGlowEllipse is not null) _vkFireGlowEllipse.Visibility = Visibility.Collapsed;
        if (_vkPlatedDishImg is not null) _vkPlatedDishImg.Visibility = Visibility.Collapsed;
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Collapsed;
        if (VkResultBanner is not null) VkResultBanner.Visibility = Visibility.Collapsed;
        // Restore authoritative pet visual (respects sleeping in bed, working at desk, or upright idle with zero flash!)
        SyncPetHostVisual();
    }

    private void StartVisualCookingSequence(VisualRecipeDef recipe)
    {
        if (IsBlockedBySleep("在室内下厨")) return;
        if (_vkPhase != VisualCookPhase.Idle && _vkPhase != VisualCookPhase.Result) return;

        if (!HasAnyKitchenFurnitureOnCurrentFloor())
        {
            EnsureStarterStovePlacedForIndoorKitchen();
            ShowRoomBubble("自动为你摆好了免费「中式双灶爆炒灶台」进小窝！现在开始室内掌勺啦～", 3.2);
        }

        if (!VisualRecipeCatalog.CanCook(recipe, _owner.Stats.Farm))
        {
            ShowRoomBubble($"仓库食材不足！需要：{recipe.IngredientHint}", 3.4);
            return;
        }

        // If Nailong is currently seated working at the desk, cleanly pause work first so Nailong physically walks to the stove (never remote-cooks at the desk!)
        var stoppedWork = _owner.StopWorkingForRoomActivity();
        _movePhase = RoomPetMovePhase.None;
        CancelActiveActivity(closeArcade: true);

        EnsureIndoorKitchenFxBuilt();
        PositionIndoorKitchenHuds();
        ResetIndoorCookToIdle();
        ResolveIndoorKitchenAnchors(recipe);

        // If Nailong was hidden (e.g., working on a different floor), spawn cleanly on this floor near the kitchen doorway
        if (_petHost.Visibility != Visibility.Visible)
        {
            _petHost.Visibility = Visibility.Visible;
            var startX = Math.Clamp(_vkPrepAnchor.X - 210, 4, Math.Max(4, RoomStage.Width - 160));
            var startY = Math.Clamp((_vkPrepAnchor.Y + 46) - 196, 0, Math.Max(0, RoomStage.Height - 204));
            _petRoomX = startX;
            _petRoomY = startY;
            Canvas.SetLeft(_petHost, startX);
            Canvas.SetTop(_petHost, startY);
        }

        _vkActiveRecipe = recipe;
        _vkPhase = VisualCookPhase.WalkToPrep;
        _vkPhaseTimer = 0;
        _petRoomWalking = false;
        _petPath.Clear();
        _owner.PlayRoomUiSfx("sfx_pet");
        ShowRoomBubble(stoppedWork
            ? $"先暂离书桌放下工作，小跑去灶台切配「{recipe.Name}」的鲜活食材！"
            : $"【室内掌勺 · 备菜】奶娃小跑去小窝厨具旁切配「{recipe.Name}」的鲜活食材！", 2.6);
    }

    private void OnVkPerfectHeatClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        LockVisualKitchenHeat();
    }

    private void OnVkHeatHudMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        LockVisualKitchenHeat();
    }

    private void EnterVisualCookingHeatPhase()
    {
        _vkPhase = VisualCookPhase.Cooking;
        _vkPhaseTimer = 0;
        _vkHeatCursor = 0.12;
        _vkHeatDir = 1.0;
        _vkHeatLocked = false;
        // Hide RoomBubble so it NEVER overlaps or visually obscures VkHeatHud!
        _bubbleTimer.Stop();
        RoomBubble.Visibility = Visibility.Collapsed;
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Visible;
    }

    private void LockVisualKitchenHeat()
    {
        if (_vkPhase != VisualCookPhase.Cooking || _vkHeatLocked) return;
        _vkHeatLocked = true;
        _vkPerfectGoldHeat = _vkHeatCursor is >= 0.36 and <= 0.64;
        _owner.PlayRoomUiSfx(_vkPerfectGoldHeat ? "sfx_coin" : "sfx_pet");
        SpawnIndoorKitchenParticles(_vkCookAnchor.X, _vkCookAnchor.Y - 12,
            _vkPerfectGoldHeat ? Color.FromRgb(255, 224, 86) : Color.FromRgb(255, 168, 96), 12, gravity: 110);
        FinishVisualCookingAndPlate();
    }

    private void FinishVisualCookingAndPlate()
    {
        if (_vkActiveRecipe is null) { ResetIndoorCookToIdle(); return; }
        if (!VisualRecipeCatalog.TryCookVisualRecipe(_vkActiveRecipe, _vkPerfectGoldHeat, _owner.Stats, out _vkLastStarQuality, out _vkLastCookedKey, out _vkLastResultMsg))
        {
            ShowRoomBubble(_vkLastResultMsg, 3.2);
            ResetIndoorCookToIdle();
            return;
        }

        _owner.Stats.Save();
        _owner.RefreshUiFromRoom();
        UpdateHeaderAndCozyUi();

        if (_vkFlameAnimImg is not null) _vkFlameAnimImg.Visibility = Visibility.Collapsed;
        if (_vkWokAnimImg is not null) _vkWokAnimImg.Visibility = Visibility.Collapsed;
        if (_vkEmberAnimImg is not null) _vkEmberAnimImg.Visibility = Visibility.Collapsed;
        if (_vkFireGlowEllipse is not null) _vkFireGlowEllipse.Visibility = Visibility.Collapsed;
        if (VkHeatHud is not null) VkHeatHud.Visibility = Visibility.Collapsed;

        _vkPhase = VisualCookPhase.Plating;
        _vkPhaseTimer = 0;
        if (_vkPlatedDishImg is not null)
        {
            _vkPlatedDishImg.Source = LoadCachedAsset(_vkActiveRecipe.IconRelPath);
            Canvas.SetLeft(_vkPlatedDishImg, _vkCookAnchor.X - 23);
            Canvas.SetTop(_vkPlatedDishImg, _vkCookAnchor.Y - 34);
            _vkPlatedDishImg.Visibility = Visibility.Visible;
        }
        SpawnIndoorKitchenSteam(_vkCookAnchor.X, _vkCookAnchor.Y - 26, count: 4);
        ShowRoomBubble(_vkPerfectGoldHeat ? $"完美收火！「★金星特级 · {_vkActiveRecipe.Name}」香喷喷装盘啦！" : $"「{_vkActiveRecipe.Name}」在小窝灶台上热腾腾出锅啦！", 3.6);
        RebuildVisualKitchenPanelUi();
    }

    private void SpawnIndoorKitchenParticles(double cx, double cy, Color col, int count, double gravity = 200)
    {
        if (IndoorKitchenFxCanvas is null) return;
        for (var i = 0; i < count; i++)
        {
            var rect = new Rectangle { Width = 5, Height = 5, Fill = new SolidColorBrush(col), IsHitTestVisible = false };
            Canvas.SetLeft(rect, cx);
            Canvas.SetTop(rect, cy);
            IndoorKitchenFxCanvas.Children.Add(rect);
            _vkParticles.Add(new KitchenFxParticle
            {
                Visual = rect, X = cx, Y = cy,
                Vx = (Random.Shared.NextDouble() * 2 - 1) * 68,
                Vy = -52 - Random.Shared.NextDouble() * 62,
                Gravity = gravity, Life = 0.55 + Random.Shared.NextDouble() * 0.35
            });
        }
    }

    private void SpawnIndoorKitchenSteam(double cx, double cy, int count = 1)
    {
        if (IndoorKitchenFxCanvas is null) return;
        var bmp = LoadCachedAsset("kitchen_v2/steam_puff.png");
        if (bmp is null) return;
        for (var i = 0; i < count; i++)
        {
            var sc = new ScaleTransform(0.55, 0.55);
            var img = new Image
            {
                Source = bmp, Width = 24, Height = 24,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = sc, IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            var sx = cx + (Random.Shared.NextDouble() * 2 - 1) * 16;
            Canvas.SetLeft(img, sx - 12);
            Canvas.SetTop(img, cy - 12);
            IndoorKitchenFxCanvas.Children.Add(img);
            _vkParticles.Add(new KitchenFxParticle
            {
                Visual = img, X = sx - 12, Y = cy - 12,
                Vx = (Random.Shared.NextDouble() * 2 - 1) * 11,
                Vy = -32 - Random.Shared.NextDouble() * 16,
                Gravity = -6, Life = 1.0 + Random.Shared.NextDouble() * 0.35,
                StartScale = 0.55, EndScale = 1.35, Scale = sc
            });
        }
    }

    private bool MoveRoomPetSmoothlyToward(Point targetAnchor, double dt, double speed = 185)
    {
        // _petHost is 179x200 with feet at (X+90, Y+196) — stand cleanly beside the 2x-pixel stove (feet clear, wok over burner!)
        var goalX = Math.Clamp(targetAnchor.X - 158, -20, Math.Max(0, RoomStage.Width - 150));
        var goalY = Math.Clamp((targetAnchor.Y + 46) - 196, -18, Math.Max(-8, RoomStage.Height - 204));
        var curX = Canvas.GetLeft(_petHost); if (double.IsNaN(curX)) curX = _petRoomX;
        var curY = Canvas.GetTop(_petHost); if (double.IsNaN(curY)) curY = _petRoomY;

        var dx = goalX - curX;
        var dy = goalY - curY;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist <= 4.0)
        {
            _petRoomX = goalX;
            _petRoomY = goalY;
            Canvas.SetLeft(_petHost, goalX);
            Canvas.SetTop(_petHost, goalY);
            Panel.SetZIndex(_petHost, 120 + (int)Math.Round(goalY + 198));
            _petScale.ScaleX = Math.Abs(_petScale.ScaleX); // face stove!
            return true;
        }
        var step = Math.Min(dist, speed * dt);
        _petRoomX = curX + dx / dist * step;
        _petRoomY = curY + dy / dist * step;
        Canvas.SetLeft(_petHost, _petRoomX);
        Canvas.SetTop(_petHost, _petRoomY);
        Panel.SetZIndex(_petHost, 120 + (int)Math.Round(_petRoomY + 198));
        var absSx = Math.Abs(_petScale.ScaleX);
        _petScale.ScaleX = dx >= 0 ? absSx : -absSx;
        _petImg.Source = LoadCachedAsset($"pet_actions/farm_walk_{_vkFrameIdx}.png") ?? _owner.GetCurrentPetImageSource();
        SyncPetWearOverlay("idle", walking: true, hopping: false, dancing: false);
        return false;
    }

    /// <summary>Ticks live 60fps Indoor Room Cooking right on top of the player's actual RoomStage furniture!</summary>
    private void TickIndoorKitchenAnimations(double dt)
    {
        // Always drain residual kitchen steam/sparks cleanly
        for (var i = _vkParticles.Count - 1; i >= 0; i--)
        {
            var pt = _vkParticles[i];
            pt.Age += dt;
            if (pt.Age >= pt.Life)
            {
                IndoorKitchenFxCanvas?.Children.Remove(pt.Visual);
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

        if (_vkPhase == VisualCookPhase.Idle || _vkPhase == VisualCookPhase.Result) return;

        _vkClock += dt;
        _vkPhaseTimer += dt;
        _vkFrameClock += dt;
        if (_vkFrameClock >= 0.12)
        {
            _vkFrameClock = 0;
            _vkFrameIdx = (_vkFrameIdx + 1) % 4;
        }

        if (_vkPhase == VisualCookPhase.WalkToPrep)
        {
            if (MoveRoomPetSmoothlyToward(_vkPrepAnchor, dt))
            {
                _vkPhase = VisualCookPhase.Chopping;
                _vkPhaseTimer = 0;
                if (_vkChopAnimImg is not null)
                {
                    Canvas.SetLeft(_vkChopAnimImg, _vkPrepAnchor.X - 27);
                    Canvas.SetTop(_vkChopAnimImg, _vkPrepAnchor.Y - 30);
                    _vkChopAnimImg.Visibility = Visibility.Visible;
                }
                ShowRoomBubble($"【第一幕 · 室内切配】哒哒哒～正在小窝案板上利落切配「{_vkActiveRecipe?.Name}」！", 2.4);
            }
        }
        else if (_vkPhase == VisualCookPhase.Chopping)
        {
            // v0.97.5 On-model 179x200 chef chopping pose built directly on character.png -> headwear stays 0.0px aligned!
            _petImg.Source = LoadCachedAsset($"pet_actions/cook_chop_{_vkFrameIdx}.png") ?? _owner.GetCurrentPetImageSource();
            SyncPetWearOverlay("idle", walking: false, hopping: false, dancing: false);
            var chopBob = (new[] { 0.0, -2.0, 0.0, 2.0 })[_vkFrameIdx];
            if (_petWearImg.Visibility == Visibility.Visible) Canvas.SetTop(_petWearImg, -20.0 + chopBob);
            if (_vkChopAnimImg is not null)
                _vkChopAnimImg.Source = LoadCachedAsset($"kitchen_v2/chop_{_vkFrameIdx}.png");
            _vkSteamClock += dt;
            if (_vkSteamClock >= 0.24)
            {
                _vkSteamClock = 0;
                var chopCol = _vkActiveRecipe?.Category == VisualRecipeCategory.Veggie
                    ? Color.FromRgb(118, 206, 98) : Color.FromRgb(242, 186, 126);
                SpawnIndoorKitchenParticles(_vkPrepAnchor.X, _vkPrepAnchor.Y - 14, chopCol, 4, gravity: 210);
            }
            if (_vkPhaseTimer >= 1.65)
            {
                if (_vkChopAnimImg is not null) _vkChopAnimImg.Visibility = Visibility.Collapsed;
                if (_vkHasDistinctPrep)
                {
                    _vkPhase = VisualCookPhase.WalkToStation;
                    _vkPhaseTimer = 0;
                    ShowRoomBubble("切配完毕！小跑去灶台点火开炒～", 2.0);
                }
                else
                {
                    EnterVisualCookingHeatPhase();
                }
            }
        }
        else if (_vkPhase == VisualCookPhase.WalkToStation)
        {
            if (MoveRoomPetSmoothlyToward(_vkCookAnchor, dt))
                EnterVisualCookingHeatPhase();
        }
        else if (_vkPhase == VisualCookPhase.Cooking)
        {
            // v0.97.5 On-model 179x200 chef wok-tossing pose built directly on character.png -> headwear stays 0.0px aligned & bounces with Nailong!
            _petImg.Source = LoadCachedAsset($"pet_actions/cook_wok_{_vkFrameIdx}.png") ?? _owner.GetCurrentPetImageSource();
            SyncPetWearOverlay("idle", walking: false, hopping: false, dancing: false);
            var wokBob = (new[] { 0.0, -2.0, -4.0, -2.0 })[_vkFrameIdx];
            if (_petWearImg.Visibility == Visibility.Visible) Canvas.SetTop(_petWearImg, -20.0 + wokBob);
            var isGrill = _vkActiveRecipe?.Station == KitchenStationKind.CharcoalGrill;

            if (_vkFireGlowEllipse is not null)
            {
                Canvas.SetLeft(_vkFireGlowEllipse, _vkCookAnchor.X - 54);
                Canvas.SetTop(_vkFireGlowEllipse, _vkCookAnchor.Y - 46);
                _vkFireGlowEllipse.Opacity = 0.65 + 0.25 * Math.Sin(_vkClock * 16.0);
                _vkFireGlowEllipse.Visibility = Visibility.Visible;
            }
            if (isGrill)
            {
                if (_vkEmberAnimImg is not null)
                {
                    Canvas.SetLeft(_vkEmberAnimImg, _vkCookAnchor.X - 36);
                    Canvas.SetTop(_vkEmberAnimImg, _vkCookAnchor.Y - 22);
                    _vkEmberAnimImg.Source = LoadCachedAsset($"kitchen_v2/ember_{_vkFrameIdx}.png");
                    _vkEmberAnimImg.Visibility = Visibility.Visible;
                }
            }
            else
            {
                if (_vkFlameAnimImg is not null)
                {
                    Canvas.SetLeft(_vkFlameAnimImg, _vkCookAnchor.X - 42);
                    Canvas.SetTop(_vkFlameAnimImg, _vkCookAnchor.Y - 22);
                    _vkFlameAnimImg.Source = LoadCachedAsset($"kitchen_v2/flame_{_vkFrameIdx}.png");
                    _vkFlameAnimImg.Visibility = Visibility.Visible;
                }
                if (_vkWokAnimImg is not null) _vkWokAnimImg.Visibility = Visibility.Collapsed;
            }

            _vkSteamClock += dt;
            if (_vkSteamClock >= 0.22)
            {
                _vkSteamClock = 0;
                SpawnIndoorKitchenSteam(_vkCookAnchor.X, _vkCookAnchor.Y - 38, count: 1);
                SpawnIndoorKitchenParticles(_vkCookAnchor.X, _vkCookAnchor.Y - 16,
                    isGrill ? Color.FromRgb(255, 198, 76) : Color.FromRgb(255, 146, 62), 3, gravity: 75);
            }

            _vkHeatCursor += _vkHeatDir * dt * 0.82;
            if (_vkHeatCursor >= 0.96) { _vkHeatCursor = 0.96; _vkHeatDir = -1.0; }
            else if (_vkHeatCursor <= 0.04) { _vkHeatCursor = 0.04; _vkHeatDir = 1.0; }
            if (VkHeatPointer is not null)
                Canvas.SetLeft(VkHeatPointer, _vkHeatCursor * 270.0 - 4);
            var inSweetSpot = _vkHeatCursor is >= 0.36 and <= 0.64;
            if (VkHeatSweetSpot is not null)
                VkHeatSweetSpot.Background = MakeBrush(inSweetSpot ? "#FFF8DC5C" : "#CCF2C94C");
            if (VkHeatLockBtn is not null)
                VkHeatLockBtn.Background = MakeBrush(inSweetSpot ? "#FFFFE268" : "#F2C94C");

            if (_vkPhaseTimer >= 6.5)
            {
                _vkPerfectGoldHeat = false;
                FinishVisualCookingAndPlate();
            }
        }
        else if (_vkPhase == VisualCookPhase.Plating)
        {
            var t = Math.Clamp(_vkPhaseTimer / 0.90, 0, 1);
            if (_vkPlatedDishImg is not null)
                Canvas.SetTop(_vkPlatedDishImg, (_vkCookAnchor.Y - 34) - Math.Sin(t * Math.PI * 0.5) * 26.0);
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
    }

    // ==================== Indoor Kitchen Drawer Recipe & Dish Basket Controls ====================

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
        CloseIndoorKitchenDrawer();
        _kitchenTab = 1;
        OpenKitchenOverlay();
    }

    private void OnVkEatResultDishClick(object sender, RoutedEventArgs e)
    {
        if (VisualRecipeCatalog.TryEatVisualDish(_vkLastCookedKey, _owner.Stats, out var msg))
        {
            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); _owner.PlayRoomUiSfx("sfx_eat");
            ShowRoomBubble(msg, 3.6);
            ResetIndoorCookToIdle();
            RebuildVisualKitchenPanelUi();
        }
    }

    private void OnVkContinueCookClick(object sender, RoutedEventArgs e)
    {
        ResetIndoorCookToIdle();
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

        var hasKitchen = HasAnyKitchenFurnitureOnCurrentFloor();
        if (VkPlaceStoveBtn is not null)
            VkPlaceStoveBtn.Visibility = hasKitchen ? Visibility.Collapsed : Visibility.Visible;

        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        _owner.Stats.DishInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var basketCount = _owner.Stats.DishInventory.Where(kv => kv.Key.StartsWith("vk:", StringComparison.OrdinalIgnoreCase)).Sum(kv => kv.Value);
        VkTabBasketBtn.Content = $"菜篮({basketCount})";

        var tier = RoomCatalog.GetTier(_layout.Tier);
        var wrapW = Math.Max(390, tier.Width - 36);
        VisualKitchenItemsWrap.Width = wrapW;
        var cols = wrapW >= 690 ? 3 : 2;
        var cardW = Math.Floor((wrapW - 18.0 - cols * 6.0) / cols);

        VkStockSummaryText.Text = hasKitchen
            ? $"小窝厨房就绪 · 鲜蔬 {farm.ProduceInventory.Values.Sum()} 份 · 活河鱼 {farm.FishInventory.Count} 条 · 厨艺 Lv.{_owner.Stats.GetCareerLevel(CareerKind.Barista)}"
            : "当前楼层未摆厨具，可点右上方「一键摆上灶台」安放双灶灶台";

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
                    $"饱食+{rec.HungerGain} · 心情+{rec.MoodGain} · 可卖{sellPrice}币", cardW,
                    () =>
                    {
                        if (VisualRecipeCatalog.TryEatVisualDish(capKey, _owner.Stats, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); _owner.PlayRoomUiSfx("sfx_eat");
                            ShowRoomBubble(msg, 3.6); RebuildVisualKitchenPanelUi();
                        }
                    },
                    () =>
                    {
                        if (VisualRecipeCatalog.TrySellVisualDish(capKey, _owner.Stats, out _, out var msg))
                        {
                            _owner.Stats.Save(); _owner.RefreshUiFromRoom(); UpdateHeaderAndCozyUi(); _owner.PlayRoomUiSfx("sfx_coin");
                            ShowRoomBubble(msg, 3.4); RebuildVisualKitchenPanelUi();
                        }
                    }));
            }
            if (VisualKitchenItemsWrap.Children.Count == 0)
            {
                VisualKitchenItemsWrap.Children.Add(new TextBlock
                {
                    Text = "成品菜篮空空如也～挑一道鲜蔬或河鱼食谱，看奶娃直接在小窝灶台前切菜爆炒出锅吧！",
                    FontSize = 9.4, Foreground = MakeBrush("#8E7E64"), Margin = new Thickness(6, 12, 6, 12)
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
                () => StartVisualCookingSequence(rec), cardWidth: cardW));
        }
    }

    private Border BuildVisualKitchenBasketCard(string iconRel, string title, string sub, double cardW, Action onEat, Action onSell)
    {
        var card = new Border
        {
            Width = cardW, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(7, 5, 7, 5),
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
        info.Children.Add(new TextBlock { Text = title, FontSize = 9.4, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#3A3428"), TextTrimming = TextTrimming.CharacterEllipsis });
        info.Children.Add(new TextBlock { Text = sub, FontSize = 8.0, Foreground = MakeBrush("#7D6E55"), TextWrapping = TextWrapping.Wrap });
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
