using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPet;

public partial class RoomWindow : Window
{
    private static readonly SolidColorBrush TabActiveBg = MakeBrush("#FFFDF7");
    private static readonly SolidColorBrush TabActiveFg = MakeBrush("#4A3A1E");
    private static readonly SolidColorBrush TabInactiveFg = MakeBrush("#8A7B5E");
    private static readonly SolidColorBrush CardBg = MakeBrush("#FFFDF7");
    private static readonly SolidColorBrush CardBorder = MakeBrush("#E5D8BA");
    private static readonly SolidColorBrush CardActiveBorder = MakeBrush("#E3B34A");
    private static readonly SolidColorBrush DecOnBg = MakeBrush("#F3D78B");
    private static readonly SolidColorBrush DecOffBg = MakeBrush("#FAF4E6");
    private static readonly SolidColorBrush SectionHeaderFg = MakeBrush("#6F5B39");

    private static SolidColorBrush MakeBrush(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private enum RoomPetMovePhase
    {
        None,
        WalkToBed,
        HopOntoBed,
        HopOffBed,
        WalkToDesk,
        HopIntoDesk,
        HopOutOfDesk,
        WalkToActivity,
        HopOntoSeat
    }

    internal enum RoomPetActivity
    {
        None,
        LoungeSofa,
        LoungeBeanbag,
        PlayArcade,
        DanceGramophone,
        WaterPlant,
        ReadBookshelf,
        AdmireSouvenir,
        Sunbathe,
        WarmByFire
    }

    private sealed class RoomParticle
    {
        public required Image Visual { get; init; }
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Age;
        public double Life;
    }

    private sealed class ArcadeDrop
    {
        public required Image Visual { get; init; }
        public double X;
        public double Y;
        public double Speed;
        public int Points;
    }

    private readonly MainWindow _owner;
    private readonly RoomLayout _layout;
    private readonly Dictionary<string, BitmapImage> _imgCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BitmapSource> _croppedBgCache = new(StringComparer.OrdinalIgnoreCase);
    private BitmapImage? _customPaintingCache;

    // Placed item visual elements (uid -> list of visual FrameworkElements on RoomItemsCanvas)
    private readonly Dictionary<string, List<FrameworkElement>> _itemVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _windowVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _plantVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _bedBlanketVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (Image ChairBack, Image ChairArm, Image Desk)> _deskVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _gramophoneVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _fanVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _fireplaceVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Image> _roomDoorVisuals = new(StringComparer.OrdinalIgnoreCase);
    private double _doorOpenTimer;
    private double _fanAnimClock;
    private int _fanAnimIdx;
    private double _fireplaceParticleClock;
    private bool _greenhouseOpen;
    private bool _kitchenOpen;
    private int _kitchenTab;
    private readonly List<string> _potIngredients = new();

    // Live Pet Host inside the room
    private readonly Canvas _petHost;
    private readonly Image _petImg;
    private readonly Image _petWearImg;
    private readonly ScaleTransform _petScale = new(1, 1);
    private readonly RotateTransform _petBodyRot = new(0, 90, 194);
    private readonly TranslateTransform _petBodyOffset = new(0, 0);
    private readonly RotateTransform _petWearRot = new(0, 76, 66);
    private readonly TranslateTransform _petWearOffset = new(0, 0);

    private RoomPetMovePhase _movePhase = RoomPetMovePhase.None;
    private bool _pendingSleepCurfew;
    private double _hopStartX, _hopStartY, _hopEndX, _hopEndY;
    private double _hopElapsed, _hopDuration = 0.34;
    private double _petRoomSwayPhase;

    // 2D Grid A* Pathfinding waypoints (in _petHost coordinates)
    private readonly Queue<Point> _petPath = new();

    // High-tier furniture interactive activity state
    private RoomPetActivity _activity = RoomPetActivity.None;
    private string? _activityItemUid;
    private double _activityRemaining;
    private double _activityPhase;
    private double _activityParticleClock;
    private int _activityFacing = 1;
    private RoomPetActivity _pendingActivity = RoomPetActivity.None;
    private string? _pendingActivityUid;
    private int _pendingActivityFacing = 1;
    private bool _pendingOpenArcade;

    // Gramophone music linkage state
    private double _manualGramophoneTimer;
    private double _gramophoneNoteClock;
    private double _gramophonePulsePhase;
    private bool _gramophonePlayingVisual;

    // In-room floating pixel particles
    private readonly List<RoomParticle> _roomParticles = new();

    // Decorate mode + Undo/Redo history stack
    private bool _decorateMode;
    private int _drawerTab;
    private string? _selectedUid;
    private readonly List<RoomLayoutSnapshot> _undoStack = new();
    private readonly List<RoomLayoutSnapshot> _redoStack = new();
    private const int MaxUndoDepth = 30;

    // Drag state (either dragging an item in Decorate Mode OR dragging window in Normal Mode)
    private bool _draggingItem;
    private PlacedRoomItem? _dragItem;
    private RoomItemDef? _dragDef;
    private Point _dragItemOffset;
    private double _dragOriginX, _dragOriginY;
    private RoomLayoutSnapshot? _dragBeforeSnapshot;
    private Point _stagePressPos;
    private bool _windowDragPending;
    private PlacedRoomItem? _pendingClickItem;
    private RoomItemDef? _pendingClickDef;

    private readonly record struct RoomWalkProfile(
        double Speed,
        double FrameInterval,
        double SwayRate,
        double BounceAmp,
        double TiltAmp,
        double SquashAmp,
        string? ParticleFile,
        double ParticleInterval);

    private static RoomWalkProfile GetWalkProfile(RoomWalkMood mood) => mood switch
    {
        RoomWalkMood.Happy  => new(66.0, 0.105, 6.8, 5.5, 4.6, 0.045, "star.png",  1.8),
        RoomWalkMood.Music  => new(60.0, 0.115, 7.6, 5.0, 6.0, 0.045, "note.png",  1.1),
        RoomWalkMood.Hungry => new(34.0, 0.200, 3.4, 1.0, 3.6, 0.030, "sweat.png", 1.9),
        RoomWalkMood.Sad    => new(28.0, 0.240, 2.8, 0.6, 4.5, 0.025, "sweat.png", 2.1),
        RoomWalkMood.Sleepy => new(25.0, 0.360, 2.4, 0.8, 6.2, 0.020, "zzz.png",   1.7),
        _                   => new(50.0, 0.140, 4.8, 2.0, 2.2, 0.020, null,        99.0)
    };

    // Autonomous in-room pet wandering (when idle in room)
    private double _petRoomX = 116;
    private double _petRoomY = 66;
    private int _petRoomFacing = 1;
    private bool _petRoomWalking;
    private double _petRoomIdleTimer = 3.2;
    private double _petRoomWalkClock;
    private int _petRoomWalkIdx;
    private double _walkParticleClock;
    private RoomWalkMood _lastWalkMood = RoomWalkMood.Normal;
    private double _lastWalkSpeed = 50.0;
    private string _lastAppliedRoomPose = "idle";
    private bool _lastRoomWearVisible;

    // Embedded retro pixel arcade mini-game state
    private bool _arcadeOpen;
    private bool _arcadeRunning;
    private double _arcadeTimeLeft;
    private int _arcadeScore;
    private double _arcadePlayerX = 104;
    private double _arcadeSpawnClock;
    private Image? _arcadePlayerImg;
    private readonly List<ArcadeDrop> _arcadeDrops = new();
    private DateTime _lastArcadeRewardAt = DateTime.MinValue;

    private DateTime _lastFunInteractAt = DateTime.MinValue;
    private readonly DispatcherTimer _bubbleTimer;
    private readonly DispatcherTimer _roomTickTimer;
    private int _appliedTier = -1;
    private string _appliedBgKey = string.Empty;

    internal bool IsDecorateModeForTest => _decorateMode;
    internal bool IsDrawerOpenForTest => DrawerPanel.Visibility == Visibility.Visible;
    internal int RenderedItemCountForTest => _itemVisuals.Count;
    internal bool IsTransitioningInRoomForTest => _movePhase != RoomPetMovePhase.None;
    internal string CurrentActivityNameForTest => _activity.ToString();
    internal bool IsRoomMusicDancingForTest => _activity == RoomPetActivity.DanceGramophone || _gramophonePlayingVisual;
    internal int UndoCountForTest => _undoStack.Count;
    internal int RedoCountForTest => _redoStack.Count;
    internal bool IsArcadeGameOpenForTest => _arcadeOpen;
    internal bool IsGreenhouseOpenForTest => _greenhouseOpen;
    internal void OpenGreenhouseForTest() => OpenGreenhouseOverlay();
    internal void CloseGreenhouseForTest() => CloseGreenhouseOverlay();
    internal bool IsKitchenOpenForTest => _kitchenOpen;
    internal void OpenKitchenForTest(int tab = 0) { _kitchenTab = Math.Clamp(tab, 0, 2); OpenKitchenOverlay(); }
    internal void CloseKitchenForTest() => CloseKitchenOverlay();
    internal string AppliedBgKeyForTest => _appliedBgKey;
    internal string LastRoomWalkMoodForTest => _lastWalkMood.ToString();
    internal double LastRoomWalkSpeedForTest => _lastWalkSpeed;
    internal string LastAppliedRoomPoseForTest => _lastAppliedRoomPose;
    internal bool LastRoomWearVisibleForTest => _lastRoomWearVisible;
    internal ImageSource? LastRoomWearSourceForTest => _petWearImg.Visibility == Visibility.Visible ? _petWearImg.Source : null;

    internal RoomWindow(MainWindow owner, RoomLayout layout)
    {
        _owner = owner;
        _layout = layout;
        InitializeComponent();

        // Build live pet container inside RoomItemsCanvas with composite body transforms
        var petTg = new TransformGroup();
        petTg.Children.Add(_petScale);
        petTg.Children.Add(_petBodyRot);
        petTg.Children.Add(_petBodyOffset);

        _petHost = new Canvas
        {
            Width = 179, Height = 200,
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 1.0),
            RenderTransform = petTg
        };
        _petImg = new Image { Width = 179, Height = 200, Stretch = Stretch.Fill, IsHitTestVisible = false };
        _petWearImg = new Image { Width = 179, Height = 220, Stretch = Stretch.Fill, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        Canvas.SetTop(_petWearImg, -20);
        var wearTg = new TransformGroup();
        wearTg.Children.Add(_petWearRot);
        wearTg.Children.Add(_petWearOffset);
        _petWearImg.RenderTransform = wearTg;
        RenderOptions.SetBitmapScalingMode(_petWearImg, BitmapScalingMode.NearestNeighbor);
        _petHost.Children.Add(_petImg);
        _petHost.Children.Add(_petWearImg);
        InitVisitorVisual();

        _bubbleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.8) };
        _bubbleTimer.Tick += (_, _) => { _bubbleTimer.Stop(); RoomBubble.Visibility = Visibility.Collapsed; };

        _roomTickTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(45) };
        _roomTickTimer.Tick += (_, _) => OnRoomTick(0.045);

        ApplyTierSizeAndRebuild();
        SyncVisualsFromOwner();
        InitRoomBgm();

        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) SuspendBgmForExit();
        };
        Closing += (_, _) => SuspendBgmForExit();
    }

    private IntPtr _roomHwnd;
    internal IntPtr RoomHandle => _roomHwnd;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource src)
        {
            _roomHwnd = src.Handle;
            var exStyle = Native.GetWindowLongPtr(_roomHwnd, Native.GWL_EXSTYLE).ToInt64();
            Native.SetWindowLongPtr(_roomHwnd, Native.GWL_EXSTYLE, new IntPtr(exStyle | Native.WS_EX_TOOLWINDOW));
            Native.TrySetRoundedCorners(_roomHwnd);
        }
        _roomTickTimer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _roomTickTimer.Stop();
        _bubbleTimer.Stop();
        DisposeRoomBgm();
        CloseArcadeOverlay();
        SaveWindowPos();
        base.OnClosed(e);
    }

    internal void PlayOpenPopAnimation()
    {
        ResumeBgmOnEnter();
        if (App.IsAutomatedTest || !_owner.TransitionFxState)
        {
            RoomPopScale.ScaleX = 1; RoomPopScale.ScaleY = 1;
            RoomOuterBorder.Opacity = 1;
            return;
        }
        var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
        RoomPopScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.55, 1.0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        RoomPopScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.55, 1.0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        RoomOuterBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(220)));
    }

    internal async Task PlayCloseShrinkAnimationAsync()
    {
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        StopPierFishing();
        CloseIndoorKitchenDrawer();
        SuspendBgmForExit();
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None, bypassSleepCheck: true);
        if (_decorateMode)
        {
            _decorateMode = false;
            _layout.Save();
            UpdateDecorateModeUi();
        }
        if (App.IsAutomatedTest || !_owner.TransitionFxState || !IsVisible)
        {
            SuspendBgmForExit();
            return;
        }
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        RoomPopScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, 0.58, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        RoomPopScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, 0.58, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        RoomOuterBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(190)));
        await Task.Delay(210);
        SuspendBgmForExit();
    }

    internal void ShowRoomBubble(string text, double seconds = 3.8)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        RoomBubbleText.Text = text;
        RoomBubble.Visibility = Visibility.Visible;
        _bubbleTimer.Stop();
        _bubbleTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(seconds, 1.8, 7.0));
        _bubbleTimer.Start();
    }

    internal void SetDecorateModeForTest(bool enabled)
    {
        _decorateMode = enabled;
        if (enabled) CancelActiveActivity();
        UpdateDecorateModeUi();
    }

    internal void SetDrawerOpenForTest(bool open, int tab = 0)
    {
        _drawerTab = Math.Clamp(tab, 0, 3);
        DrawerPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) RebuildDrawerUi();
    }

    internal void TriggerFurnitureInteractionForTest(string itemId, bool openArcade = false)
    {
        var item = _layout.FindPlaced(itemId);
        var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;
        if (item is null || def is null) return;

        var act = ResolveActivityForItem(def.Id);
        if (act != RoomPetActivity.None)
            BeginWalkToActivity(item, def, act, openArcadeOnArrival: openArcade);
    }

    internal void UndoDecorateForTest() => PerformUndo();
    internal void RedoDecorateForTest() => PerformRedo();
    internal void CloseArcadeGameForTest() => CloseArcadeOverlay();
    internal bool AdjustLayerWithUndoForTest(string uid, int delta)
    {
        var snap = _layout.CaptureSnapshot();
        if (!_layout.AdjustItemZOrder(uid, delta)) return false;
        PushUndoSnapshot(snap);
        var item = _layout.PlacedItems.FirstOrDefault(p => p.Uid == uid);
        var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;
        if (item is not null && def is not null) PositionItemVisuals(item, def);
        return true;
    }

    private BitmapImage? LoadCachedAsset(string relPath)
    {
        if (_imgCache.TryGetValue(relPath, out var cached)) return cached;
        var full = Path.Combine(AppContext.BaseDirectory, "Assets", relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(full, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
            bmp.EndInit();
            bmp.Freeze();
            _imgCache[relPath] = bmp;
            return bmp;
        }
        catch { return null; }
    }

    private BitmapSource? LoadCroppedRoomSlice(string themeId, string phaseKey, int tierNum, bool isWall, RoomTierDef tier)
    {
        var cacheKey = $"{(isWall ? "wall" : "floor")}:{themeId}:{phaseKey}:t{tierNum}";
        if (_croppedBgCache.TryGetValue(cacheKey, out var cached)) return cached;

        var relBg = tierNum >= 4
            ? $"room/extra/room_bg_{themeId}_{phaseKey}_t4.png"
            : $"room/room_bg_{themeId}_{phaseKey}_t{tierNum}.png";
        var full = LoadCachedAsset(relBg)
                   ?? LoadCachedAsset($"room/room_bg_{themeId}_{phaseKey}_t3.png")
                   ?? LoadCachedAsset($"room/room_bg_wood_{phaseKey}_t1.png");
        if (full is null) return null;

        var splitPx = Math.Clamp(
            (int)Math.Round(full.PixelHeight * (tier.FloorTopY / (double)tier.Height)),
            1,
            Math.Max(1, full.PixelHeight - 1));

        var rect = isWall
            ? new Int32Rect(0, 0, full.PixelWidth, splitPx)
            : new Int32Rect(0, splitPx, full.PixelWidth, full.PixelHeight - splitPx);

        var crop = new CroppedBitmap(full, rect);
        crop.Freeze();
        _croppedBgCache[cacheKey] = crop;
        return crop;
    }

    internal void ApplyTierSizeAndRebuild()
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        _appliedTier = tier.Tier;
        _layout.ClampAllToTier();

        RoomStage.Width = tier.Width;
        RoomStage.Height = tier.Height;

        RoomWallBgImage.Width = tier.Width;
        RoomWallBgImage.Height = tier.FloorTopY;
        Canvas.SetLeft(RoomWallBgImage, 0);
        Canvas.SetTop(RoomWallBgImage, 0);

        RoomFloorBgImage.Width = tier.Width;
        RoomFloorBgImage.Height = Math.Max(1, tier.Height - tier.FloorTopY);
        Canvas.SetLeft(RoomFloorBgImage, 0);
        Canvas.SetTop(RoomFloorBgImage, tier.FloorTopY);

        RoomItemsCanvas.Width = tier.Width;
        RoomItemsCanvas.Height = tier.Height;
        RoomParticlesCanvas.Width = tier.Width;
        RoomParticlesCanvas.Height = tier.Height;
        DecorateHintBar.MaxWidth = Math.Max(428, tier.Width - 12);
        DrawerPanel.Width = tier.Width;
        DrawerItemsWrap.Width = Math.Max(390, tier.Width - 36);
        PositionIndoorKitchenHuds();
        if (_indoorKitchenOpen && VisualKitchenPanelBorder is not null)
        {
            VisualKitchenPanelBorder.Width = tier.Width;
            RebuildVisualKitchenPanelUi();
        }
        RoomTitleText.Text = tier.Name;

        // Keep arcade & greenhouse overlays centered in any room tier
        Canvas.SetLeft(ArcadeOverlay, Math.Max(8, (tier.Width - ArcadeOverlay.Width) / 2.0));
        Canvas.SetTop(ArcadeOverlay, Math.Max(8, (tier.Height - ArcadeOverlay.Height) / 2.0));
        Canvas.SetLeft(GreenhouseOverlay, Math.Max(8, (tier.Width - GreenhouseOverlay.Width) / 2.0));
        Canvas.SetTop(GreenhouseOverlay, Math.Max(8, (tier.Height - 246) / 2.0));
        Canvas.SetLeft(KitchenOverlay, Math.Max(8, (tier.Width - KitchenOverlay.Width) / 2.0));
        Canvas.SetTop(KitchenOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        Canvas.SetLeft(SocialOverlay, Math.Max(8, (tier.Width - SocialOverlay.Width) / 2.0));
        Canvas.SetTop(SocialOverlay, Math.Max(8, (tier.Height - 252) / 2.0));

        // Keep pet position cleanly within room floor
        _petRoomX = Math.Clamp(_petRoomX, -40, Math.Max(-40, tier.Width - 140));
        _petRoomY = Math.Clamp(_petRoomY, Math.Max(-6, tier.FloorTopY - 178), Math.Max(10, tier.Height - 202));
        _petPath.Clear();

        RebuildPlacedItemsCanvas();
        UpdateBackdropAndGlow();
        UpdateHeaderAndCozyUi();
        if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();
        ClampWindowToWorkArea();
    }

    private void RebuildPlacedItemsCanvas()
    {
        RoomItemsCanvas.Children.Clear();
        _itemVisuals.Clear();
        _windowVisuals.Clear();
        _plantVisuals.Clear();
        _bedBlanketVisuals.Clear();
        _deskVisuals.Clear();
        _gramophoneVisuals.Clear();
        _fanVisuals.Clear();
        _fireplaceVisuals.Clear();
        _roomDoorVisuals.Clear();

        foreach (var item in ActiveFloorItems)
            CreateVisualForItem(item);

        RoomItemsCanvas.Children.Add(_petHost);
        RoomItemsCanvas.Children.Add(_visitorImg);
        if (_doorKnockBadge is not null) RoomItemsCanvas.Children.Add(_doorKnockBadge);
        if (_visitorImg is not null)
            _visitorImg.Visibility = (_activeVisitor is not null && _layout.CurrentFloor == 1 && _outdoorScene == OutdoorScene.None)
                ? Visibility.Visible
                : Visibility.Collapsed;
        SyncVisualsFromOwner();
        SyncDoorKnockBadgePosition();
        UpdateSelectionVisual();
    }

    private void CreateVisualForItem(PlacedRoomItem item)
    {
        var def = RoomCatalog.FindItem(item.ItemId);
        if (def is null) return;

        var visuals = new List<FrameworkElement>();

        if (string.Equals(def.Id, "bed", StringComparison.OrdinalIgnoreCase))
        {
            var back = MakePixelImg(LoadCachedAsset("props/sleep_bed_back.png"), def.Width, def.Height);
            var blanket = MakePixelImg(LoadCachedAsset("props/sleep_bed_blanket.png"), def.Width, def.Height);
            back.ToolTip = def.Name;
            blanket.ToolTip = back.ToolTip;
            blanket.IsHitTestVisible = false;
            back.Tag = item.Uid;
            visuals.Add(back);
            visuals.Add(blanket);
            _bedBlanketVisuals[item.Uid] = blanket;
            RoomItemsCanvas.Children.Add(back);
            RoomItemsCanvas.Children.Add(blanket);
        }
        else if (string.Equals(def.Id, "work_desk", StringComparison.OrdinalIgnoreCase))
        {
            var chBack = MakePixelImg(null, 114, 144);
            var chArm = MakePixelImg(null, 114, 144);
            var desk = MakePixelImg(null, 174, 108);
            chBack.IsHitTestVisible = false;
            chArm.IsHitTestVisible = false;
            desk.Tag = item.Uid;
            desk.ToolTip = def.Name;
            visuals.Add(chBack);
            visuals.Add(chArm);
            visuals.Add(desk);
            _deskVisuals[item.Uid] = (chBack, chArm, desk);
            RoomItemsCanvas.Children.Add(chBack);
            RoomItemsCanvas.Children.Add(chArm);
            RoomItemsCanvas.Children.Add(desk);
        }
        else
        {
            BitmapSource? src = null;
            if (RoomCatalog.IsSouvenirItemId(def.Id, out var souvId))
                src = _owner.GetGroundedSouvenirSprite(souvId);
            else if (string.Equals(def.Id, "diy_frame", StringComparison.OrdinalIgnoreCase))
                src = LoadCustomPaintingOrDefault();
            src ??= LoadCachedAsset(def.AssetRelPath);

            var img = MakePixelImg(src, def.Width, def.Height);
            img.Tag = item.Uid;
            img.ToolTip = $"{def.Name} · {def.Description}";
            if (string.Equals(def.Id, "weather_window", StringComparison.OrdinalIgnoreCase))
                _windowVisuals[item.Uid] = img;
            else if (string.Equals(def.Id, "focus_plant", StringComparison.OrdinalIgnoreCase))
                _plantVisuals[item.Uid] = img;
            else if (string.Equals(def.Id, "gramophone", StringComparison.OrdinalIgnoreCase))
                _gramophoneVisuals[item.Uid] = img;
            else if (string.Equals(def.Id, "retro_fan", StringComparison.OrdinalIgnoreCase))
                _fanVisuals[item.Uid] = img;
            else if (string.Equals(def.Id, "fireplace", StringComparison.OrdinalIgnoreCase))
                _fireplaceVisuals[item.Uid] = img;
            else if (string.Equals(def.Id, "room_door", StringComparison.OrdinalIgnoreCase))
                _roomDoorVisuals[item.Uid] = img;

            visuals.Add(img);
            RoomItemsCanvas.Children.Add(img);
        }

        _itemVisuals[item.Uid] = visuals;
        PositionItemVisuals(item, def);
    }

    private static Image MakePixelImg(BitmapSource? src, double w, double h)
    {
        var img = new Image
        {
            Source = src,
            Width = w,
            Height = h,
            Stretch = Stretch.Fill,
            Cursor = Cursors.Hand,
            RenderTransformOrigin = new Point(0.5, 0.5)
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        return img;
    }

    private int ComputeItemZIndex(PlacedRoomItem item, RoomItemDef def)
    {
        var bottomY = (int)Math.Round(item.Y + def.Height);
        var zOff = Math.Clamp(item.ZOrderOffset, -12, 12);
        return def.Layer switch
        {
            RoomLayer.Wall => string.Equals(def.Id, "room_door", StringComparison.OrdinalIgnoreCase)
                ? 54
                : Math.Clamp(20 + Math.Min(25, (int)(item.Y / 8)) + zOff, 8, 52),
            RoomLayer.Rug => Math.Clamp(65 + zOff, 58, 78),
            RoomLayer.Surface => Math.Clamp(460 + Math.Min(300, bottomY) + zOff * 4, 420, 820),
            _ => Math.Clamp(100 + bottomY + zOff * 6, 82, 418)
        };
    }

    private void PositionItemVisuals(PlacedRoomItem item, RoomItemDef def)
    {
        if (!_itemVisuals.TryGetValue(item.Uid, out var list) || list.Count == 0) return;

        var baseZ = ComputeItemZIndex(item, def);

        if (string.Equals(def.Id, "bed", StringComparison.OrdinalIgnoreCase) && list.Count >= 2)
        {
            Canvas.SetLeft(list[0], item.X); Canvas.SetTop(list[0], item.Y); Panel.SetZIndex(list[0], baseZ - 2);
            Canvas.SetLeft(list[1], item.X); Canvas.SetTop(list[1], item.Y); Panel.SetZIndex(list[1], baseZ);
        }
        else if (string.Equals(def.Id, "work_desk", StringComparison.OrdinalIgnoreCase) && list.Count >= 3)
        {
            Canvas.SetLeft(list[0], item.X + 6); Canvas.SetTop(list[0], item.Y); Panel.SetZIndex(list[0], baseZ - 3);
            Canvas.SetLeft(list[1], item.X + 6); Canvas.SetTop(list[1], item.Y); Panel.SetZIndex(list[1], baseZ - 1);
            Canvas.SetLeft(list[2], item.X);     Canvas.SetTop(list[2], item.Y + 36); Panel.SetZIndex(list[2], baseZ);
        }
        else
        {
            var el = list[0];
            Canvas.SetLeft(el, item.X);
            Canvas.SetTop(el, item.Y);
            if (!string.Equals(def.Id, "gramophone", StringComparison.OrdinalIgnoreCase))
                el.RenderTransform = def.CanFlip && item.Flipped ? new ScaleTransform(-1, 1) : Transform.Identity;
            else
                ApplyGramophoneTransform(el, item, pulse: 0);

            Panel.SetZIndex(el, baseZ);

            if (el is Image lightImg && def.Id is "focus_lamp" or "fairy_lights" or "neon_sign" or "fireplace" or "retro_fan")
            {
                var lit = def.Id == "focus_lamp" ? (item.LightOn || _owner.IsFocusActiveForTest) : item.LightOn;
                var rel = def.Id switch
                {
                    "focus_lamp" => lit ? "props/focus_lamp.png" : "props/focus_lamp_off.png",
                    "fairy_lights" => lit ? "room/furn_fairy_lights.png" : "room/furn_fairy_lights_off.png",
                    "fireplace" => lit ? "room/extra/furn_fireplace_on.png" : "room/extra/furn_fireplace_off.png",
                    "retro_fan" => lit ? $"room/extra/furn_fan_on_{_fanAnimIdx % 2}.png" : "room/extra/furn_fan_off.png",
                    _ => lit ? "room/furn_neon_sign.png" : "room/furn_neon_sign_off.png"
                };
                var sprite = LoadCachedAsset(rel);
                if (sprite is not null) lightImg.Source = sprite;
                lightImg.Opacity = 1.0;
            }
        }
    }

    private static void ApplyGramophoneTransform(FrameworkElement el, PlacedRoomItem item, double pulse)
    {
        var flip = item.Flipped ? -1.0 : 1.0;
        var sx = flip * (1.0 + pulse * 0.055);
        var sy = 1.0 - pulse * 0.045;
        el.RenderTransform = new ScaleTransform(sx, sy);
    }

    internal void SyncVisualsFromOwner()
    {
        if (_appliedTier != _layout.Tier)
        {
            ApplyTierSizeAndRebuild();
            return;
        }

        UpdateBackdropAndGlow();
        UpdateHeaderAndCozyUi();

        // Sync live weather window sprites
        var winBmp = _owner.GetCurrentWindowBitmap();
        foreach (var kv in _windowVisuals)
        {
            if (winBmp is not null) kv.Value.Source = winBmp;
            kv.Value.ToolTip = $"昼夜天气小窗 · {_owner.GetCurrentWeatherSummary()}";
        }

        // Sync live 4-stage focus plant sprites
        var plantBmp = _owner.GetCurrentFocusPlantBitmap();
        var showPlantInRoom = _owner.SettingsFocusPlantVisible || _decorateMode;
        foreach (var kv in _plantVisuals)
        {
            kv.Value.Visibility = showPlantInRoom ? Visibility.Visible : Visibility.Collapsed;
            if (plantBmp is not null) kv.Value.Source = plantBmp;
            var st = Math.Clamp(_owner.Stats.FocusPlantStage, 0, 3);
            kv.Value.ToolTip = st >= 3 ? "神秘像素果实已成熟！点击采摘喂给奶娃～" : $"番茄钟像素小盆栽 · {st}/3 阶";
        }

        // Sync live bed breathing blanket sprite
        var blkBmp = _owner.GetCurrentBedBlanketBitmap();
        foreach (var kv in _bedBlanketVisuals)
        {
            if (blkBmp is not null) kv.Value.Source = blkBmp;
        }

        // Sync live desk theme sprites (including nomug desk during coffee sip!)
        var (chBack, chArm, deskBmp) = _owner.GetCurrentDeskThemeBitmaps();
        foreach (var kv in _deskVisuals)
        {
            if (chBack is not null) kv.Value.ChairBack.Source = chBack;
            if (chArm is not null) kv.Value.ChairArm.Source = chArm;
            if (deskBmp is not null) kv.Value.Desk.Source = deskBmp;
        }

        // Sync true-off/on lamp & appliance sprites
        foreach (var item in ActiveFloorItems)
        {
            var def = RoomCatalog.FindItem(item.ItemId);
            if (def is not null && def.Id is "focus_lamp" or "fairy_lights" or "neon_sign" or "fireplace" or "retro_fan")
                PositionItemVisuals(item, def);
        }

        SyncPetHostVisual();
    }

    private void UpdateBackdropAndGlow()
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var phaseKey = WeatherService.TimePhaseKey(WeatherService.ResolveTimePhase(DateTime.Now));
        var curFloor = _layout.CurrentFloor;
        var wallTheme = _layout.GetEffectiveWallTheme(curFloor);
        var floorTheme = _layout.GetEffectiveFloorTheme(curFloor);
        var key = $"f{curFloor}|{wallTheme}|{floorTheme}|{phaseKey}|t{_layout.Tier}";

        if (!string.Equals(_appliedBgKey, key, StringComparison.Ordinal))
        {
            _appliedBgKey = key;
            var wallSlice = LoadCroppedRoomSlice(wallTheme, phaseKey, _layout.Tier, isWall: true, tier);
            var floorSlice = LoadCroppedRoomSlice(floorTheme, phaseKey, _layout.Tier, isWall: false, tier);
            if (wallSlice is not null) RoomWallBgImage.Source = wallSlice;
            if (floorSlice is not null) RoomFloorBgImage.Source = floorSlice;
        }

        var climate = _owner.GetCurrentRoomClimate();
        var floorItems = ActiveFloorItems;
        // Position ambient window light glow & sunny floor sunbeam dynamically wherever the weather window is placed on this floor!
        var winPlaced = floorItems.FirstOrDefault(p => string.Equals(p.ItemId, "weather_window", StringComparison.OrdinalIgnoreCase));
        if (winPlaced is not null)
        {
            WindowGlowEllipse.Visibility = Visibility.Visible;
            Canvas.SetLeft(WindowGlowEllipse, winPlaced.X + 37 - WindowGlowEllipse.Width / 2.0);
            Canvas.SetTop(WindowGlowEllipse, winPlaced.Y + 34 - WindowGlowEllipse.Height / 2.0);
            var glowColor = phaseKey switch
            {
                "night" => Color.FromRgb(136, 178, 255),
                "dusk"  => Color.FromRgb(255, 176, 118),
                _       => Color.FromRgb(255, 244, 190)
            };
            WindowGlowEllipse.Fill = new RadialGradientBrush(
                Color.FromArgb(140, glowColor.R, glowColor.G, glowColor.B),
                Color.FromArgb(0, glowColor.R, glowColor.G, glowColor.B));

            if (climate.HasSunbeam)
            {
                SunbeamPolygon.Visibility = Visibility.Visible;
                Canvas.SetLeft(SunbeamPolygon, winPlaced.X - 4);
                Canvas.SetTop(SunbeamPolygon, winPlaced.Y + 50);
            }
            else
            {
                SunbeamPolygon.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            WindowGlowEllipse.Visibility = Visibility.Collapsed;
            SunbeamPolygon.Visibility = Visibility.Collapsed;
        }

        var firePlaced = floorItems.FirstOrDefault(p => string.Equals(p.ItemId, "fireplace", StringComparison.OrdinalIgnoreCase));
        if (firePlaced is not null && firePlaced.LightOn)
        {
            FireplaceGlowEllipse.Visibility = Visibility.Visible;
            Canvas.SetLeft(FireplaceGlowEllipse, firePlaced.X + 31 - FireplaceGlowEllipse.Width / 2.0);
            Canvas.SetTop(FireplaceGlowEllipse, firePlaced.Y + 42 - FireplaceGlowEllipse.Height / 2.0);
        }
        else
        {
            FireplaceGlowEllipse.Visibility = Visibility.Collapsed;
        }
    }

    // ==================== 2D Grid Obstacle-Avoiding Transitions & Activities ====================

    private void SetPetPathTo(Point goalHostPos, string? ignoreUid = null)
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var waypoints = RoomPathfinder.FindPath(
            tier,
            ActiveFloorItems,
            new Point(_petRoomX, _petRoomY),
            goalHostPos,
            ignoreUid);

        _petPath.Clear();
        foreach (var wp in waypoints)
            _petPath.Enqueue(wp);
    }

    private bool AdvanceAlongPath(double dt, double speedScale = 1.0)
    {
        if (_petPath.Count == 0)
        {
            _petRoomWalking = false;
            return true;
        }

        var walkMood = _owner.GetCurrentRoomWalkMood();
        var prof = GetWalkProfile(walkMood);
        _lastWalkMood = walkMood;
        _lastWalkSpeed = prof.Speed * speedScale;

        var remainingMove = _lastWalkSpeed * dt;
        while (remainingMove > 0 && _petPath.Count > 0)
        {
            var next = _petPath.Peek();
            var dx = next.X - _petRoomX;
            var dy = next.Y - _petRoomY;
            var dist = Math.Sqrt(dx * dx + dy * dy);

            if (dist <= remainingMove + 1.5)
            {
                _petRoomX = next.X;
                _petRoomY = next.Y;
                _petPath.Dequeue();
                remainingMove = Math.Max(0, remainingMove - dist);
            }
            else
            {
                _petRoomX += (dx / dist) * remainingMove;
                _petRoomY += (dy / dist) * remainingMove;
                if (Math.Abs(dx) > 0.8) _petRoomFacing = dx >= 0 ? 1 : -1;
                remainingMove = 0;
            }
        }

        _petRoomWalking = _petPath.Count > 0;
        if (_petRoomWalking)
        {
            var rateScale = Math.Clamp(speedScale, 1.0, 1.55);
            _petRoomSwayPhase += dt * prof.SwayRate * rateScale;
            _petRoomWalkClock += dt;
            var stepInterval = Math.Max(0.08, prof.FrameInterval / rateScale);
            if (_petRoomWalkClock >= stepInterval)
            {
                _petRoomWalkClock = 0;
                _petRoomWalkIdx = (_petRoomWalkIdx + 1) % 4;
            }

            if (!string.IsNullOrEmpty(prof.ParticleFile))
            {
                _walkParticleClock += dt;
                if (_walkParticleClock >= prof.ParticleInterval)
                {
                    _walkParticleClock = 0;
                    SpawnRoomParticle(prof.ParticleFile, _petRoomX + 86, _petRoomY + 54, count: 1);
                }
            }
        }

        return _petPath.Count == 0;
    }

    private void ApplyWalkingPoseVisual(bool isHopping)
    {
        if (isHopping)
        {
            ResetPetBodyTransform();
            _petScale.ScaleX = _petRoomFacing;
            _petScale.ScaleY = 1.05;
            _petImg.Source = _owner.GetCurrentPetImageSource();
            var staticPose = _owner.GetCurrentStaticPoseBucket();
            SyncPetWearOverlay(staticPose, walking: false, hopping: true, dancing: false);
            return;
        }

        if (!_petRoomWalking)
        {
            ResetPetBodyTransform();
            _petScale.ScaleX = _petRoomFacing;
            _petScale.ScaleY = 1.0;
            _petImg.Source = _owner.GetCurrentPetImageSource();
            var staticPose = _owner.GetCurrentStaticPoseBucket();
            SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false);
            return;
        }

        var walkMood = _owner.GetCurrentRoomWalkMood();
        var prof = GetWalkProfile(walkMood);
        _lastWalkMood = walkMood;

        var wave = Math.Sin(_petRoomSwayPhase);
        var hop = Math.Abs(Math.Sin(_petRoomSwayPhase));

        double rot = wave * prof.TiltAmp;
        double oy = -hop * prof.BounceAmp;
        double ox = 0;
        double sy = 1.0 + (hop - 0.35) * prof.SquashAmp;
        double sxAbs = 1.0 - (hop - 0.35) * prof.SquashAmp * 0.7;

        switch (walkMood)
        {
            case RoomWalkMood.Sad:
                rot = _petRoomFacing * 3.8 + wave * prof.TiltAmp * 0.65;
                sy = 0.965 - Math.Abs(wave) * 0.018;
                sxAbs = 1.02 + Math.Abs(wave) * 0.012;
                oy = 2.0 + Math.Abs(wave) * 1.4;
                break;
            case RoomWalkMood.Hungry:
                rot = _petRoomFacing * 2.2 + wave * prof.TiltAmp;
                sy = 0.975 - hop * 0.025;
                sxAbs = 1.025 + hop * 0.02;
                oy = 1.2 - hop * prof.BounceAmp;
                break;
            case RoomWalkMood.Sleepy:
                rot = wave * prof.TiltAmp;
                sy = 0.97 + Math.Sin(_petRoomSwayPhase * 0.5) * 0.015;
                sxAbs = 1.015;
                ox = wave * 1.6;
                oy = 1.0 - hop * prof.BounceAmp;
                break;
            case RoomWalkMood.Music:
                ox = wave * 2.2;
                break;
        }

        _petScale.ScaleX = _petRoomFacing * sxAbs;
        _petScale.ScaleY = sy;
        _petBodyRot.Angle = rot;
        _petBodyOffset.X = ox;
        _petBodyOffset.Y = oy;

        var (walkSprite, poseBucket) = _owner.GetRoomWalkSpriteAndPose(walkMood, _petRoomWalkIdx);
        _petImg.Source = walkSprite ?? _owner.GetCurrentPetImageSource();
        SyncPetWearOverlay(
            poseBucket,
            walking: true,
            hopping: false,
            dancing: walkMood == RoomWalkMood.Music,
            extraAngle: rot * 0.55);
    }

    private void CancelActiveActivity(bool closeArcade = false)
    {
        _activity = RoomPetActivity.None;
        _activityItemUid = null;
        _activityRemaining = 0;
        _activityPhase = 0;
        _pendingActivity = RoomPetActivity.None;
        _pendingActivityUid = null;
        _pendingOpenArcade = false;
        ResetPetBodyTransform();
        if (closeArcade) CloseArcadeOverlay();
    }

    private void ResetPetBodyTransform()
    {
        _petBodyRot.Angle = 0;
        _petBodyOffset.X = 0;
        _petBodyOffset.Y = 0;
    }

    internal void BeginWalkToBedTransition(bool curfew)
    {
        CancelActiveActivity(closeArcade: true);
        var bed = _layout.EnsureEssentialItem("bed");
        var bedDef = RoomCatalog.FindItem("bed")!;
        var tier = RoomCatalog.GetTier(_layout.Tier);
        _pendingSleepCurfew = curfew;

        var goal = new Point(
            Math.Clamp(bed.X + 44, -20, Math.Max(-20, tier.Width - 150)),
            Math.Clamp(bed.Y + bedDef.Height - 188, -6, Math.Max(10, tier.Height - 202)));
        SetPetPathTo(goal, ignoreUid: bed.Uid);
        _movePhase = RoomPetMovePhase.WalkToBed;
        _petRoomWalking = true;
    }

    internal void BeginHopOutOfBedTransition()
    {
        CancelActiveActivity(closeArcade: true);
        var bed = _layout.FindPlaced("bed");
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var bx = bed?.X ?? 14;
        var by = bed?.Y ?? (tier.Height - 124);
        _hopStartX = bx - 2;
        _hopStartY = by - 98;
        _hopEndX = Math.Clamp(bx + 54, -10, Math.Max(-10, tier.Width - 160));
        _hopEndY = Math.Clamp(by - 78, 8, Math.Max(10, tier.Height - 202));
        _petRoomX = _hopStartX;
        _petRoomY = _hopStartY;
        _hopElapsed = 0;
        _hopDuration = 0.36;
        _movePhase = RoomPetMovePhase.HopOffBed;
        _petRoomWalking = false;
    }

    internal void BeginWalkToDeskTransition()
    {
        CancelActiveActivity(closeArcade: true);
        var desk = _layout.EnsureEssentialItem("work_desk");
        var deskDef = RoomCatalog.FindItem("work_desk")!;
        var tier = RoomCatalog.GetTier(_layout.Tier);

        var goal = new Point(
            Math.Clamp(desk.X - 38, -20, Math.Max(-20, tier.Width - 150)),
            Math.Clamp(desk.Y + deskDef.Height - 188, -6, Math.Max(10, tier.Height - 202)));
        SetPetPathTo(goal, ignoreUid: desk.Uid);
        _movePhase = RoomPetMovePhase.WalkToDesk;
        _petRoomWalking = true;
    }

    internal void BeginHopOutOfDeskTransition()
    {
        CancelActiveActivity(closeArcade: true);
        var desk = _layout.FindPlaced("work_desk");
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var dx = desk?.X ?? Math.Max(258, tier.Width - 182);
        var dy = desk?.Y ?? (tier.Height - 166);
        _hopStartX = dx - 2;
        _hopStartY = dy - 56;
        _hopEndX = Math.Clamp(dx - 52, -10, Math.Max(-10, tier.Width - 160));
        _hopEndY = Math.Clamp(dy - 46, 8, Math.Max(10, tier.Height - 202));
        _petRoomX = _hopStartX;
        _petRoomY = _hopStartY;
        _hopElapsed = 0;
        _hopDuration = 0.34;
        _movePhase = RoomPetMovePhase.HopOutOfDesk;
        _petRoomWalking = false;
    }

    private void BeginWalkToActivity(PlacedRoomItem item, RoomItemDef def, RoomPetActivity targetActivity, bool openArcadeOnArrival = false)
    {
        if (_owner.IsSleepingForTest || _owner.IsWorkingForTest || _owner.Stats.ExpeditionActive || _decorateMode)
            return;

        CancelActiveActivity(closeArcade: !openArcadeOnArrival);

        var tier = RoomCatalog.GetTier(_layout.Tier);
        var (spotHost, facing) = RoomPathfinder.FindInteractionSpot(
            tier, ActiveFloorItems, item, def, new Point(_petRoomX, _petRoomY));

        _pendingActivity = targetActivity;
        _pendingActivityUid = item.Uid;
        _pendingActivityFacing = facing;
        _pendingOpenArcade = openArcadeOnArrival;

        SetPetPathTo(spotHost, ignoreUid: item.Uid);
        _movePhase = RoomPetMovePhase.WalkToActivity;
        _petRoomWalking = true;
    }

    private static RoomPetActivity ResolveActivityForItem(string itemId)
    {
        if (RoomCatalog.IsSouvenirItemId(itemId, out _)) return RoomPetActivity.AdmireSouvenir;
        return itemId.ToLowerInvariant() switch
        {
            "sofa" => RoomPetActivity.LoungeSofa,
            "beanbag" => RoomPetActivity.LoungeBeanbag,
            "arcade" => RoomPetActivity.PlayArcade,
            "gramophone" => RoomPetActivity.DanceGramophone,
            "focus_plant" => RoomPetActivity.WaterPlant,
            "bookshelf" => RoomPetActivity.ReadBookshelf,
            "fireplace" => RoomPetActivity.WarmByFire,
            "weather_window" => RoomPetActivity.Sunbathe,
            _ => RoomPetActivity.None
        };
    }

    internal void StepRoomTransitionForTest(double dt) => OnRoomTick(dt);

    private void SyncPetHostVisual()
    {
        if (_owner.Stats.ExpeditionActive)
        {
            _petHost.Visibility = Visibility.Collapsed;
            return;
        }

        // While indoor visual cooking is running, kitchen animations exclusively own _petHost position & sprite
        // so background UI/stats syncs can NEVER snap Nailong back to the work desk or idle spot!
        if (IsIndoorCookingActive) return;

        _petHost.Visibility = Visibility.Visible;
        var mode = _owner.IsPixelSkinActive ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality;
        RenderOptions.SetBitmapScalingMode(_petImg, mode);

        // Active smooth Walk / Hop transition overrides static sleep/work snap!
        if (_movePhase != RoomPetMovePhase.None)
        {
            Canvas.SetLeft(_petHost, _petRoomX);
            Canvas.SetTop(_petHost, _petRoomY);
            var isHopping = _movePhase is RoomPetMovePhase.HopOntoBed or RoomPetMovePhase.HopOffBed
                or RoomPetMovePhase.HopIntoDesk or RoomPetMovePhase.HopOutOfDesk or RoomPetMovePhase.HopOntoSeat;
            Panel.SetZIndex(_petHost, isHopping ? 450 : 100 + (int)Math.Round(_petRoomY + 198));
            ApplyWalkingPoseVisual(isHopping);
            return;
        }

        if (_owner.IsSleepingForTest)
        {
            var bed = _layout.FindPlaced("bed");
            var bedFloor = bed?.Floor ?? 1;
            if (bedFloor != _layout.CurrentFloor) { _petHost.Visibility = Visibility.Collapsed; return; }
            ResetPetBodyTransform();
            var bx = bed?.X ?? 14;
            var by = bed?.Y ?? (RoomCatalog.GetTier(_layout.Tier).Height - 124);
            var bedDef = RoomCatalog.FindItem("bed")!;
            var bedZ = bed is not null ? ComputeItemZIndex(bed, bedDef) : 100 + (int)Math.Round(by + bedDef.Height);
            Canvas.SetLeft(_petHost, bx - 2);
            Canvas.SetTop(_petHost, by - 98);
            Panel.SetZIndex(_petHost, bedZ - 1);
            _petScale.ScaleX = 1; _petScale.ScaleY = 1;
            _petImg.Source = _owner.GetSleepBedHeadSprite();
            _petWearImg.Visibility = Visibility.Collapsed;
            return;
        }

        if (_owner.IsWorkingForTest)
        {
            var desk = _layout.FindPlaced("work_desk");
            var deskFloor = desk?.Floor ?? 1;
            if (deskFloor != _layout.CurrentFloor) { _petHost.Visibility = Visibility.Collapsed; return; }
            ResetPetBodyTransform();
            var dx = desk?.X ?? Math.Max(258, RoomCatalog.GetTier(_layout.Tier).Width - 182);
            var dy = desk?.Y ?? (RoomCatalog.GetTier(_layout.Tier).Height - 166);
            var deskDef = RoomCatalog.FindItem("work_desk")!;
            var deskZ = desk is not null ? ComputeItemZIndex(desk, deskDef) : 100 + (int)Math.Round(dy + deskDef.Height);
            Canvas.SetLeft(_petHost, dx - 2);
            Canvas.SetTop(_petHost, dy - 56);
            Panel.SetZIndex(_petHost, deskZ - 2);
            _petScale.ScaleX = 1; _petScale.ScaleY = 1;
            _petImg.Source = _owner.GetWorkDeskSeatedSprite();
            SyncPetWearOverlay("work", walking: false, hopping: false, dancing: false);
            return;
        }

        // High-tier furniture interactive poses!
        if (_activity != RoomPetActivity.None)
        {
            ApplyActivityPetPose();
            return;
        }

        // Free idle / room-wandering state!
        Canvas.SetLeft(_petHost, _petRoomX);
        Canvas.SetTop(_petHost, _petRoomY);
        Panel.SetZIndex(_petHost, 100 + (int)Math.Round(_petRoomY + 198));
        ApplyWalkingPoseVisual(isHopping: false);
    }

    private void ApplyActivityPetPose()
    {
        var item = string.IsNullOrEmpty(_activityItemUid)
            ? null
            : _layout.PlacedItems.FirstOrDefault(p => p.Uid == _activityItemUid);
        var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;

        Canvas.SetLeft(_petHost, _petRoomX);
        Canvas.SetTop(_petHost, _petRoomY);
        _petImg.Source = _owner.GetCurrentPetImageSource();

        var staticPose = _owner.GetCurrentStaticPoseBucket();
        if (_activity is RoomPetActivity.LoungeSofa or RoomPetActivity.LoungeBeanbag)
        {
            var seatZ = item is not null && def is not null ? ComputeItemZIndex(item, def) + 2 : 100 + (int)Math.Round(_petRoomY + 198);
            Panel.SetZIndex(_petHost, seatZ);
            var breathe = Math.Sin(_activityPhase * 2.4);
            var kick = Math.Sin(_activityPhase * 4.8);
            _petScale.ScaleX = _activityFacing * (1.035 - breathe * 0.015);
            _petScale.ScaleY = 0.96 + breathe * 0.018;
            _petBodyRot.Angle = kick * 2.4;
            _petBodyOffset.X = 0;
            _petBodyOffset.Y = Math.Abs(breathe) * 1.4;
            SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: kick * 2.8);
            return;
        }

        Panel.SetZIndex(_petHost, 100 + (int)Math.Round(_petRoomY + 198));

        switch (_activity)
        {
            case RoomPetActivity.PlayArcade:
            {
                var mash = Math.Sin(_activityPhase * 18.0);
                var bounce = Math.Abs(Math.Sin(_activityPhase * 11.0));
                _petScale.ScaleX = _activityFacing * (1.0 + bounce * 0.03);
                _petScale.ScaleY = 1.0 - bounce * 0.035;
                _petBodyRot.Angle = mash * 3.8;
                _petBodyOffset.X = mash * 1.4;
                _petBodyOffset.Y = -bounce * 4.2;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: mash * 5.0);
                break;
            }
            case RoomPetActivity.DanceGramophone:
            {
                var beat = Math.Clamp(Math.Max(0.45, _owner.RoomMusicBeatLevel), 0.35, 1.0);
                var groove = Math.Sin(_activityPhase * 7.6);
                var hop = Math.Abs(Math.Sin(_activityPhase * 7.6));
                _petScale.ScaleX = _activityFacing * (1.0 + (1.0 - hop) * 0.04 * beat);
                _petScale.ScaleY = 1.0 + (hop - 0.35) * 0.06 * beat;
                _petBodyRot.Angle = groove * 6.8 * beat;
                _petBodyOffset.X = groove * 2.6 * beat;
                _petBodyOffset.Y = -hop * 6.0 * beat;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: true, extraAngle: groove * 7.5 * beat);
                break;
            }
            case RoomPetActivity.WaterPlant:
            {
                var tilt = Math.Sin(_activityPhase * 4.2);
                _petScale.ScaleX = _activityFacing;
                _petScale.ScaleY = 1.0;
                _petBodyRot.Angle = _activityFacing * (3.2 + tilt * 3.0);
                _petBodyOffset.X = _activityFacing * 1.5;
                _petBodyOffset.Y = -Math.Abs(tilt) * 1.8;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: tilt * 3.0);
                break;
            }
            case RoomPetActivity.ReadBookshelf:
            {
                var nod = Math.Sin(_activityPhase * 3.2);
                _petScale.ScaleX = _activityFacing;
                _petScale.ScaleY = 1.0 - Math.Max(0, nod) * 0.02;
                _petBodyRot.Angle = _activityFacing * nod * 2.2;
                _petBodyOffset.X = 0;
                _petBodyOffset.Y = Math.Max(0, nod) * 1.4;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: nod * 2.0);
                break;
            }
            case RoomPetActivity.AdmireSouvenir:
            {
                var delight = Math.Abs(Math.Sin(_activityPhase * 5.5));
                _petScale.ScaleX = _activityFacing * (1.0 + delight * 0.025);
                _petScale.ScaleY = 1.0 + delight * 0.03;
                _petBodyRot.Angle = Math.Sin(_activityPhase * 2.8) * 2.5;
                _petBodyOffset.X = 0;
                _petBodyOffset.Y = -delight * 3.5;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: Math.Sin(_activityPhase * 2.8) * 3.5);
                break;
            }
            case RoomPetActivity.Sunbathe:
            {
                var bask = Math.Sin(_activityPhase * 2.1);
                _petScale.ScaleX = _activityFacing * (1.05 - bask * 0.015);
                _petScale.ScaleY = 0.94 + bask * 0.02;
                _petBodyRot.Angle = bask * 3.2;
                _petBodyOffset.X = 0;
                _petBodyOffset.Y = 2.5 + Math.Abs(bask) * 1.2;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: bask * 3.5);
                break;
            }
            case RoomPetActivity.WarmByFire:
            {
                var cozy = Math.Sin(_activityPhase * 3.5);
                _petScale.ScaleX = _activityFacing * (1.02 + Math.Abs(cozy) * 0.015);
                _petScale.ScaleY = 0.975 - Math.Abs(cozy) * 0.015;
                _petBodyRot.Angle = cozy * 2.6;
                _petBodyOffset.X = 0;
                _petBodyOffset.Y = -Math.Abs(cozy) * 1.6;
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false, extraAngle: cozy * 3.0);
                break;
            }
            default:
                ResetPetBodyTransform();
                SyncPetWearOverlay(staticPose, walking: false, hopping: false, dancing: false);
                break;
        }
    }

    private void SyncPetWearOverlay(string roomPoseBucket, bool walking, bool hopping, bool dancing, double extraAngle = 0)
    {
        _lastAppliedRoomPose = roomPoseBucket;
        var (wear, pivotX, pivotY, baseOx, baseOy) = _owner.GetRoomWearForPose(roomPoseBucket, dancing);
        if (wear is not null)
        {
            _petWearImg.Source = wear;
            _petWearImg.Visibility = Visibility.Visible;
            _lastRoomWearVisible = true;

            _petWearRot.CenterX = pivotX;
            _petWearRot.CenterY = pivotY;

            if (walking && roomPoseBucket == "walk")
            {
                // Only walk_00 / walk_02 pixel walk frames shift head up by 2px
                var frameBob = _owner.IsPixelSkinActive && (_petRoomWalkIdx % 2 == 0) ? -2.0 : 0.0;
                _petWearRot.Angle = Math.Sin(_petRoomSwayPhase) * 3.6;
                _petWearOffset.X = baseOx + Math.Sin(_petRoomSwayPhase - 0.5) * 1.2;
                _petWearOffset.Y = baseOy - Math.Abs(Math.Sin(_petRoomSwayPhase * 2.0)) * 0.8 + frameBob;
            }
            else if (walking)
            {
                // Hungry / Sad / Sleepy frames share exact body transforms on _petHost; apply gentle lag only
                _petWearRot.Angle = extraAngle * 0.35;
                _petWearOffset.X = baseOx;
                _petWearOffset.Y = baseOy;
            }
            else if (hopping)
            {
                _petWearRot.Angle = -2.5;
                _petWearOffset.X = baseOx;
                _petWearOffset.Y = baseOy - 1.5;
            }
            else if (dancing)
            {
                _petWearRot.Angle = extraAngle;
                _petWearOffset.X = baseOx + Math.Sin(_activityPhase * 7.6) * 1.2;
                _petWearOffset.Y = baseOy - Math.Abs(Math.Sin(_activityPhase * 7.6)) * 1.5;
            }
            else
            {
                _petWearRot.Angle = extraAngle;
                _petWearOffset.X = baseOx;
                _petWearOffset.Y = baseOy;
            }
        }
        else
        {
            _petWearImg.Visibility = Visibility.Collapsed;
            _petWearImg.Source = null;
            _lastRoomWearVisible = false;
        }
    }

    // ==================== In-Room Pixel Particle System ====================

    private void SpawnRoomParticle(string particleFile, double stageX, double stageY, int count = 1)
    {
        var bmp = LoadCachedAsset($"particles/{particleFile}");
        if (bmp is null) return;

        for (var i = 0; i < count; i++)
        {
            while (_roomParticles.Count >= 24)
            {
                RoomParticlesCanvas.Children.Remove(_roomParticles[0].Visual);
                _roomParticles.RemoveAt(0);
            }

            var img = new Image
            {
                Source = bmp,
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);

            var px = stageX + (Random.Shared.NextDouble() - 0.5) * 20.0;
            var py = stageY + (Random.Shared.NextDouble() - 0.5) * 10.0;
            Canvas.SetLeft(img, px);
            Canvas.SetTop(img, py);
            RoomParticlesCanvas.Children.Add(img);

            _roomParticles.Add(new RoomParticle
            {
                Visual = img,
                X = px,
                Y = py,
                Vx = (Random.Shared.NextDouble() - 0.5) * 16.0,
                Vy = -(20.0 + Random.Shared.NextDouble() * 16.0),
                Age = 0,
                Life = 1.05 + Random.Shared.NextDouble() * 0.45
            });
        }
    }

    private void UpdateRoomParticles(double dt)
    {
        for (var i = _roomParticles.Count - 1; i >= 0; i--)
        {
            var p = _roomParticles[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                RoomParticlesCanvas.Children.Remove(p.Visual);
                _roomParticles.RemoveAt(i);
                continue;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vx *= 0.96;
            Canvas.SetLeft(p.Visual, p.X);
            Canvas.SetTop(p.Visual, p.Y);
            var progress = p.Age / p.Life;
            p.Visual.Opacity = progress < 0.2 ? progress / 0.2 : Math.Max(0, 1.0 - (progress - 0.2) / 0.8);
        }
    }

    // ==================== Main Room Frame Tick ====================

    private void OnRoomTick(double dt)
    {
        if (!IsVisible && !App.IsAutomatedTest) return;

        // Strictly prevent sleeping pet from lingering outdoors or cooking!
        ForceReturnIndoorsIfSleeping();

        TickFishingAnimations(dt);
        TickRoomBgm(dt);

        if (_inYardMode)
        {
            TickYardAnimations(dt);
            return;
        }
        if (_inLakeMode)
        {
            return;
        }
        if (_inStoreMode)
        {
            TickStoreAnimations(dt);
            return;
        }

        UpdateRoomParticles(dt);
        UpdateRoomDoorAnimTick(dt);
        if (_arcadeOpen && _arcadeRunning) UpdateArcadeMiniGame(dt);
        UpdateClimateAppliancesTick(dt);
        UpdateRoomVisitorTick(dt);

        // Poll system audio for Retro Gramophone linkage
        _owner.PollMusicForRoom(dt);
        UpdateGramophoneMusicLinkage(dt);

        // v0.96.0 Indoor Room Real-Scene Visual Cooking directly on placed stove/prep/grill furniture!
        TickIndoorKitchenAnimations(dt);
        if (IsIndoorCookingActive) return;

        // 1. Handle smooth A* Walk + Hop transitions to/from Bed, Work Desk & Interactive Furniture!
        if (_movePhase != RoomPetMovePhase.None)
        {
            AdvanceRoomMoveTransition(dt);
            SyncVisualsFromOwner();
            return;
        }

        // 2. Advance active furniture interaction animation
        if (_activity != RoomPetActivity.None)
        {
            UpdateActiveActivity(dt);
            SyncVisualsFromOwner();
            return;
        }

        SyncVisualsFromOwner();

        // 3. Autonomous obstacle-avoiding room wandering & spontaneous life interactions
        if (_decorateMode || _owner.IsSleepingForTest || _owner.IsWorkingForTest || _owner.Stats.ExpeditionActive)
        {
            _petRoomWalking = false;
            _petPath.Clear();
            return;
        }

        if (_petRoomWalking)
        {
            var arrived = AdvanceAlongPath(dt, speedScale: 1.0);
            if (arrived)
                _petRoomIdleTimer = 2.8 + Random.Shared.NextDouble() * 4.2;
        }
        else
        {
            _petRoomIdleTimer -= dt;
            if (_petRoomIdleTimer <= 0)
            {
                // 55% chance to autonomously interact with a placed living-room object; otherwise roam cleanly
                if (Random.Shared.NextDouble() < 0.55 && TryStartAutonomousInteraction())
                    return;

                var tier = RoomCatalog.GetTier(_layout.Tier);
                var nextGoal = RoomPathfinder.PickRandomWalkableHostPoint(
                    tier, ActiveFloorItems, new Point(_petRoomX, _petRoomY));
                if (nextGoal is not null)
                {
                    SetPetPathTo(nextGoal.Value);
                    _petRoomWalking = _petPath.Count > 0;
                }
                else
                {
                    _petRoomIdleTimer = 2.5;
                }
            }
        }
    }

    private void UpdateGramophoneMusicLinkage(double dt)
    {
        if (_manualGramophoneTimer > 0)
            _manualGramophoneTimer = Math.Max(0, _manualGramophoneTimer - dt);

        var gramItem = _layout.FindPlaced("gramophone");
        var musicActive = gramItem is not null && (_owner.IsRoomMusicActive || _manualGramophoneTimer > 0);
        _gramophonePlayingVisual = musicActive;

        if (gramItem is null || !_gramophoneVisuals.TryGetValue(gramItem.Uid, out var gramImg))
            return;

        if (!musicActive)
        {
            ApplyGramophoneTransform(gramImg, gramItem, pulse: 0);
            return;
        }

        var beat = Math.Max(0.45, _owner.RoomMusicBeatLevel);
        _gramophonePulsePhase += dt * (8.5 + beat * 4.5);
        ApplyGramophoneTransform(gramImg, gramItem, pulse: Math.Abs(Math.Sin(_gramophonePulsePhase)) * beat);

        _gramophoneNoteClock += dt;
        if (_gramophoneNoteClock >= 0.72)
        {
            _gramophoneNoteClock = 0;
            SpawnRoomParticle("note.png", gramItem.X + 22, gramItem.Y + 4, count: 1);
        }

        // Auto-summon idle pet over to the gramophone to dance along to the music!
        var canDanceNow = !_decorateMode
                          && !_arcadeOpen
                          && !_owner.IsSleepingForTest
                          && !_owner.IsWorkingForTest
                          && !_owner.Stats.ExpeditionActive
                          && _movePhase == RoomPetMovePhase.None
                          && _activity != RoomPetActivity.DanceGramophone
                          && _activity != RoomPetActivity.PlayArcade;

        if (canDanceNow)
        {
            var def = RoomCatalog.FindItem("gramophone")!;
            BeginWalkToActivity(gramItem, def, RoomPetActivity.DanceGramophone, openArcadeOnArrival: false);
        }
    }

    private void UpdateClimateAppliancesTick(double dt)
    {
        // Animate active retro fan blades (2-frame crisp NearestNeighbor spin)
        if (_fanVisuals.Count > 0)
        {
            _fanAnimClock += dt;
            if (_fanAnimClock >= 0.14)
            {
                _fanAnimClock = 0;
                _fanAnimIdx = (_fanAnimIdx + 1) % 2;
                foreach (var kv in _fanVisuals)
                {
                    var item = _layout.PlacedItems.FirstOrDefault(p => p.Uid == kv.Key);
                    if (item is not null && item.LightOn)
                    {
                        var bmp = LoadCachedAsset($"room/extra/furn_fan_on_{_fanAnimIdx}.png");
                        if (bmp is not null) kv.Value.Source = bmp;
                    }
                }
            }
        }

        // Emit gentle warm embers above a lit fireplace
        var fire = _layout.FindPlaced("fireplace");
        if (fire is not null && fire.LightOn)
        {
            _fireplaceParticleClock += dt;
            if (_fireplaceParticleClock >= 1.35)
            {
                _fireplaceParticleClock = 0;
                SpawnRoomParticle("star.png", fire.X + 28, fire.Y + 34, count: 1);
            }
        }
    }

    private bool TryStartAutonomousInteraction()
    {
        var candidates = new List<(PlacedRoomItem Item, RoomItemDef Def, RoomPetActivity Activity)>();
        var climate = _owner.GetCurrentRoomClimate();

        foreach (var item in ActiveFloorItems)
        {
            var def = RoomCatalog.FindItem(item.ItemId);
            if (def is null) continue;
            if (def.Id == "focus_plant" && !_owner.SettingsFocusPlantVisible) continue;
            if (def.Id == "fireplace" && !item.LightOn) continue;
            if (def.Id == "weather_window" && !climate.HasSunbeam) continue;

            var act = ResolveActivityForItem(def.Id);
            if (act is RoomPetActivity.WaterPlant
                or RoomPetActivity.ReadBookshelf
                or RoomPetActivity.AdmireSouvenir
                or RoomPetActivity.LoungeSofa
                or RoomPetActivity.LoungeBeanbag
                or RoomPetActivity.PlayArcade
                or RoomPetActivity.WarmByFire
                or RoomPetActivity.Sunbathe)
            {
                candidates.Add((item, def, act));
            }
        }

        if (candidates.Count == 0) return false;
        var pick = candidates[Random.Shared.Next(candidates.Count)];
        BeginWalkToActivity(pick.Item, pick.Def, pick.Activity, openArcadeOnArrival: false);
        return true;
    }

    private void UpdateActiveActivity(double dt)
    {
        if (_decorateMode || _owner.IsSleepingForTest || _owner.IsWorkingForTest || _owner.Stats.ExpeditionActive)
        {
            CancelActiveActivity(closeArcade: true);
            return;
        }

        // Verify target furniture still exists in the room
        if (!string.IsNullOrEmpty(_activityItemUid) && !_layout.PlacedItems.Any(p => p.Uid == _activityItemUid))
        {
            CancelActiveActivity(closeArcade: true);
            return;
        }

        _activityPhase += dt;
        _activityParticleClock += dt;

        if (_activity == RoomPetActivity.DanceGramophone)
        {
            if (!_gramophonePlayingVisual)
            {
                CancelActiveActivity();
                _petRoomIdleTimer = 2.4;
                return;
            }
            if (_activityParticleClock >= 1.15)
            {
                _activityParticleClock = 0;
                SpawnRoomParticle("note.png", _petRoomX + 86, _petRoomY + 52, count: 1);
            }
            return;
        }

        // Keep arcade animation playing while user is inside the embedded mini-game
        if (_activity == RoomPetActivity.PlayArcade && _arcadeOpen)
        {
            if (_activityParticleClock >= 1.05)
            {
                _activityParticleClock = 0;
                SpawnRoomParticle("star.png", _petRoomX + 86, _petRoomY + 62, count: 1);
            }
            return;
        }

        if (_activityParticleClock >= 1.45)
        {
            _activityParticleClock = 0;
            var pFile = _activity switch
            {
                RoomPetActivity.LoungeSofa or RoomPetActivity.LoungeBeanbag => Random.Shared.NextDouble() < 0.5 ? "heart.png" : "zzz.png",
                RoomPetActivity.PlayArcade => "star.png",
                RoomPetActivity.WaterPlant => "star.png",
                RoomPetActivity.ReadBookshelf => "star.png",
                RoomPetActivity.AdmireSouvenir => "heart.png",
                _ => "star.png"
            };
            SpawnRoomParticle(pFile, _petRoomX + 86, _petRoomY + 56, count: 1);
        }

        _activityRemaining -= dt;
        if (_activityRemaining <= 0)
        {
            var endedLounge = _activity is RoomPetActivity.LoungeSofa or RoomPetActivity.LoungeBeanbag;
            var itemUid = _activityItemUid;
            CancelActiveActivity();
            if (endedLounge && !string.IsNullOrEmpty(itemUid))
            {
                // Step back onto floor cleanly beside the sofa/beanbag
                var seat = _layout.PlacedItems.FirstOrDefault(p => p.Uid == itemUid);
                var seatDef = seat is not null ? RoomCatalog.FindItem(seat.ItemId) : null;
                if (seat is not null && seatDef is not null)
                {
                    var tier = RoomCatalog.GetTier(_layout.Tier);
                    var (floorSpot, _) = RoomPathfinder.FindInteractionSpot(tier, _layout.PlacedItems, seat, seatDef, new Point(_petRoomX, _petRoomY));
                    _petRoomX = floorSpot.X;
                    _petRoomY = floorSpot.Y;
                }
            }
            _petRoomIdleTimer = 2.6 + Random.Shared.NextDouble() * 3.5;
        }
    }

    private void AdvanceRoomMoveTransition(double dt)
    {
        if (_movePhase is RoomPetMovePhase.WalkToBed or RoomPetMovePhase.WalkToDesk or RoomPetMovePhase.WalkToActivity)
        {
            var arrived = AdvanceAlongPath(dt, speedScale: 2.15);
            if (!arrived) return;

            _petRoomWalking = false;

            if (_movePhase == RoomPetMovePhase.WalkToBed)
            {
                _hopStartX = _petRoomX;
                _hopStartY = _petRoomY;
                _hopElapsed = 0;
                _hopDuration = 0.34;
                var bed = _layout.EnsureEssentialItem("bed");
                _hopEndX = bed.X - 2;
                _hopEndY = bed.Y - 98;
                _petRoomFacing = -1;
                _movePhase = RoomPetMovePhase.HopOntoBed;
                _owner.PlayRoomUiSfx("sfx_pet");
                return;
            }

            if (_movePhase == RoomPetMovePhase.WalkToDesk)
            {
                _hopStartX = _petRoomX;
                _hopStartY = _petRoomY;
                _hopElapsed = 0;
                _hopDuration = 0.34;
                var desk = _layout.EnsureEssentialItem("work_desk");
                _hopEndX = desk.X - 2;
                _hopEndY = desk.Y - 56;
                _petRoomFacing = 1;
                _movePhase = RoomPetMovePhase.HopIntoDesk;
                _owner.PlayRoomUiSfx("sfx_pet");
                return;
            }

            // Arrived at interactive furniture!
            var targetItem = string.IsNullOrEmpty(_pendingActivityUid)
                ? null
                : _layout.PlacedItems.FirstOrDefault(p => p.Uid == _pendingActivityUid);
            var targetDef = targetItem is not null ? RoomCatalog.FindItem(targetItem.ItemId) : null;

            if (targetItem is null || targetDef is null)
            {
                _movePhase = RoomPetMovePhase.None;
                CancelActiveActivity();
                return;
            }

            // Sofa & Beanbag play a cute little parabolic hop onto the cushion!
            if (_pendingActivity is RoomPetActivity.LoungeSofa or RoomPetActivity.LoungeBeanbag)
            {
                _hopStartX = _petRoomX;
                _hopStartY = _petRoomY;
                _hopElapsed = 0;
                _hopDuration = 0.30;
                var seatLift = _pendingActivity == RoomPetActivity.LoungeSofa ? 16.0 : 11.0;
                _hopEndX = targetItem.X + targetDef.Width * 0.5 - RoomPathfinder.PetFootOffsetX;
                _hopEndY = targetItem.Y + targetDef.Height - RoomPathfinder.PetFootOffsetY - seatLift;
                _petRoomFacing = _pendingActivityFacing;
                _movePhase = RoomPetMovePhase.HopOntoSeat;
                _owner.PlayRoomUiSfx("sfx_pet");
                return;
            }

            _movePhase = RoomPetMovePhase.None;
            ActivatePendingActivity(targetItem, targetDef);
            return;
        }

        // Parabolic hop arc into/out of bed, chair, or sofa/beanbag!
        _hopElapsed += dt;
        var t = Math.Clamp(_hopElapsed / Math.Max(0.1, _hopDuration), 0.0, 1.0);
        var ease = 1.0 - (1.0 - t) * (1.0 - t);
        var arcY = -Math.Sin(t * Math.PI) * 24.0;
        _petRoomX = _hopStartX + (_hopEndX - _hopStartX) * ease;
        _petRoomY = _hopStartY + (_hopEndY - _hopStartY) * ease + arcY;

        if (t >= 1.0)
        {
            var finished = _movePhase;
            _movePhase = RoomPetMovePhase.None;
            _petRoomX = _hopEndX;
            _petRoomY = _hopEndY;
            _petRoomIdleTimer = 3.5;

            if (finished == RoomPetMovePhase.HopOntoBed)
                _owner.CompleteRoomSleepArrival(_pendingSleepCurfew);
            else if (finished == RoomPetMovePhase.HopIntoDesk)
                _owner.CompleteRoomWorkArrival();
            else if (finished == RoomPetMovePhase.HopOntoSeat)
            {
                var item = string.IsNullOrEmpty(_pendingActivityUid)
                    ? null
                    : _layout.PlacedItems.FirstOrDefault(p => p.Uid == _pendingActivityUid);
                var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;
                if (item is not null && def is not null)
                    ActivatePendingActivity(item, def);
            }
        }
    }

    private void ActivatePendingActivity(PlacedRoomItem item, RoomItemDef def)
    {
        _activity = _pendingActivity;
        _activityItemUid = item.Uid;
        _activityFacing = _pendingActivityFacing;
        _petRoomFacing = _activityFacing;
        _activityPhase = 0;
        _activityParticleClock = 0.8;
        _activityRemaining = _activity switch
        {
            RoomPetActivity.LoungeSofa => 10.5,
            RoomPetActivity.LoungeBeanbag => 9.0,
            RoomPetActivity.PlayArcade => 7.5,
            RoomPetActivity.WaterPlant => 5.5,
            RoomPetActivity.ReadBookshelf => 6.0,
            RoomPetActivity.AdmireSouvenir => 5.2,
            _ => 8.0
        };

        var openArcade = _pendingOpenArcade;
        _pendingActivity = RoomPetActivity.None;
        _pendingActivityUid = null;
        _pendingOpenArcade = false;

        switch (_activity)
        {
            case RoomPetActivity.LoungeSofa:
                SpawnRoomParticle("heart.png", _petRoomX + 86, _petRoomY + 54, count: 2);
                break;
            case RoomPetActivity.LoungeBeanbag:
                SpawnRoomParticle("heart.png", _petRoomX + 86, _petRoomY + 58, count: 2);
                break;
            case RoomPetActivity.PlayArcade:
                SpawnRoomParticle("star.png", _petRoomX + 86, _petRoomY + 56, count: 2);
                if (openArcade) OpenArcadeOverlay();
                break;
            case RoomPetActivity.DanceGramophone:
                SpawnRoomParticle("note.png", _petRoomX + 86, _petRoomY + 52, count: 2);
                break;
            case RoomPetActivity.WaterPlant:
                SpawnRoomParticle("star.png", item.X + def.Width * 0.5, item.Y + 6, count: 2);
                if (!App.IsAutomatedTest) ShowRoomBubble("给番茄钟小盆栽浇点像素露水，快快长高呀～", 3.2);
                break;
            case RoomPetActivity.ReadBookshelf:
                SpawnRoomParticle("star.png", item.X + def.Width * 0.5, item.Y + 12, count: 1);
                if (!App.IsAutomatedTest) ShowRoomBubble("在矮书柜前翻到一本超有趣的像素绘本！", 3.2);
                break;
            case RoomPetActivity.AdmireSouvenir:
                SpawnRoomParticle("heart.png", item.X + def.Width * 0.5, item.Y, count: 2);
                if (!App.IsAutomatedTest && RoomCatalog.IsSouvenirItemId(def.Id, out var sid))
                {
                    var s = SouvenirCatalog.Find(sid);
                    ShowRoomBubble($"对着「{s.Name}」冒爱心！好怀念「{s.Place}」的旅行呀～", 3.4);
                }
                break;
            case RoomPetActivity.Sunbathe:
                SpawnRoomParticle("heart.png", _petRoomX + 86, _petRoomY + 56, count: 2);
                if (!App.IsAutomatedTest) ShowRoomBubble("窗外的晴天阳光洒在地板上暖洋洋的，晒个日光浴～", 3.4);
                break;
            case RoomPetActivity.WarmByFire:
                SpawnRoomParticle("star.png", item.X + def.Width * 0.5, item.Y + 26, count: 2);
                if (!App.IsAutomatedTest) ShowRoomBubble("凑在小壁炉旁边烤烤手，浑身都暖呼呼的！", 3.4);
                break;
        }
    }

    // ==================== Embedded Retro Pixel Arcade Mini-Game ====================

    private void OpenArcadeOverlay()
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseIndoorKitchenDrawer();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        var tier = RoomCatalog.GetTier(_layout.Tier);
        Canvas.SetLeft(ArcadeOverlay, Math.Max(8, (tier.Width - ArcadeOverlay.Width) / 2.0));
        Canvas.SetTop(ArcadeOverlay, Math.Max(8, (tier.Height - ArcadeOverlay.Height) / 2.0));

        _arcadeOpen = true;
        ArcadeOverlay.Visibility = Visibility.Visible;
        StartNewArcadeRoundV2();
    }

    private void StartNewArcadeRound() => StartNewArcadeRoundV2();

    private void CloseArcadeOverlay()
    {
        _arcadeOpen = false;
        _arcadeRunning = false;
        ClearArcadeV2Elements();
        if (ArcadeOverlay is not null)
            ArcadeOverlay.Visibility = Visibility.Collapsed;
        if (_activity == RoomPetActivity.PlayArcade)
            CancelActiveActivity();
    }

    private void ClearArcadeDrops()
    {
        foreach (var d in _arcadeDrops)
            ArcadeCanvas.Children.Remove(d.Visual);
        _arcadeDrops.Clear();
    }

    private void UpdateArcadeHud()
    {
        ArcadeScoreText.Text = $"得分 {_arcadeScore}";
        ArcadeTimeText.Text = $"{Math.Ceiling(Math.Max(0, _arcadeTimeLeft)):F0}s";
    }

    private void UpdateArcadeMiniGame(double dt) => UpdateArcadeMiniGameV2(dt);

    private void SpawnArcadeDrop()
    {
        var roll = Random.Shared.NextDouble();
        var (file, pts, speed) = roll switch
        {
            < 0.56 => ("star.png", 10, 74.0 + Random.Shared.NextDouble() * 34.0),
            < 0.82 => ("coin.png", 20, 88.0 + Random.Shared.NextDouble() * 38.0),
            _      => ("anger.png", -10, 92.0 + Random.Shared.NextDouble() * 32.0)
        };

        var img = new Image
        {
            Source = LoadCachedAsset($"particles/{file}"),
            Width = 18,
            Height = 18,
            Stretch = Stretch.Uniform,
            IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        var x = 8.0 + Random.Shared.NextDouble() * Math.Max(10, ArcadeCanvas.Width - 34.0);
        Canvas.SetLeft(img, x);
        Canvas.SetTop(img, -16);
        ArcadeCanvas.Children.Add(img);

        _arcadeDrops.Add(new ArcadeDrop { Visual = img, X = x, Y = -16, Speed = speed, Points = pts });
    }

    private void FinishArcadeRound()
    {
        _arcadeRunning = false;
        _arcadeTimeLeft = 0;
        ClearArcadeDrops();
        UpdateArcadeHud();

        var moodGain = _arcadeScore >= 120 ? 6 : (_arcadeScore >= 60 ? 4 : 3);
        var bondGain = _arcadeScore >= 100 ? 2 : 1;
        var coinGain = Math.Clamp(_arcadeScore / 25, 0, 8);

        var rewardSummary = "手速超棒！";
        if ((DateTime.Now - _lastArcadeRewardAt).TotalSeconds >= 20)
        {
            _lastArcadeRewardAt = DateTime.Now;
            _owner.Stats.Mood = Math.Min(100, _owner.Stats.Mood + moodGain);
            _owner.Stats.AddBond(bondGain);
            if (coinGain > 0) _owner.Stats.EarnCoins(coinGain);
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            _owner.PlayRoomUiSfx("sfx_coin");
            rewardSummary = coinGain > 0
                ? $"心情 +{moodGain} · 亲密 +{bondGain} · +{coinGain} 币"
                : $"心情 +{moodGain} · 亲密 +{bondGain}";
        }
        else
        {
            rewardSummary = "热身成功！稍等片刻再玩可继续拿奖励～";
        }

        ArcadeEndTitle.Text = $"本局得分：{_arcadeScore}";
        ArcadeEndSub.Text = rewardSummary;
        ArcadeEndBanner.Visibility = Visibility.Visible;
        ShowRoomBubble($"像素街机结算 {_arcadeScore} 分！{rewardSummary}", 4.0);
    }

    private void OnArcadeOverlayMouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void OnArcadeCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (!_arcadeRunning) return;
        var pt = e.GetPosition(ArcadeCanvas);
        if (_activeCartridge == ArcadeCartridge.StarCatchPro && _arcadePlayerImg is not null)
        {
            _arcadePlayerX = Math.Clamp(pt.X - _arcadePlayerImg.Width / 2.0, 2, ArcadeCanvas.Width - _arcadePlayerImg.Width - 2);
            Canvas.SetLeft(_arcadePlayerImg, _arcadePlayerX);
        }
        else if (_activeCartridge == ArcadeCartridge.PixelBreakout && _boPaddle is not null)
        {
            _arcadePlayerX = Math.Clamp(pt.X - _boPaddle.Width / 2.0, 2, ArcadeCanvas.Width - _boPaddle.Width - 2);
            Canvas.SetLeft(_boPaddle, _arcadePlayerX);
        }
    }

    private void OnRestartArcadeClick(object sender, RoutedEventArgs e) => StartNewArcadeRound();
    private void OnCloseArcadeClick(object sender, RoutedEventArgs e) => CloseArcadeOverlay();

    // ==================== Header, Decorate Mode & Undo/Redo ====================

    private void UpdateHeaderAndCozyUi()
    {
        var cozy = _layout.ComputeCozy(_owner.Stats);
        var climate = _owner.GetCurrentRoomClimate();
        CozyBadgeText.Text = $"温馨 Lv.{cozy.Level}";
        var wallName = RoomCatalog.GetTheme(_layout.EffectiveWallThemeId).Name;
        var floorName = RoomCatalog.GetTheme(_layout.EffectiveFloorThemeId).Name;
        CozyBadge.ToolTip =
            $"小窝温馨评分：{cozy.Score} 分 · {cozy.Title}（墙纸：{wallName} / 地板：{floorName}）\n" +
            $"• 打工金币加成：+{(int)Math.Round((cozy.WorkCoinBonusRate + climate.WorkCoinBonusRate) * 100)}%\n" +
            $"• 睡觉健康恢复：+{cozy.SleepHealthPerMin + climate.SleepHealthBonusPerMin:F1}/分钟\n" +
            $"• 展示纪念品：{cozy.DisplayedSouvenirs} 件（探险稀有率 +{(int)Math.Round(cozy.ExpeditionRareBoost * 100)}% · 额外 +{cozy.ExpeditionBonusCoins} 币）";

        if (ClimateBadgeText is not null && ClimateBadge is not null)
        {
            ClimateBadgeText.Text = $"{climate.TemperatureC}°C {climate.StatusLabel}";
            (ClimateBadge.Background, ClimateBadge.BorderBrush, ClimateBadgeText.Foreground) = climate.IsIdeal
                ? (MakeBrush("#EAF7E4"), MakeBrush("#9FD08D"), MakeBrush("#2E6B26"))
                : (climate.IsTooCold
                    ? (MakeBrush("#EAF3FC"), MakeBrush("#A8C8EC"), MakeBrush("#2C588C"))
                    : (climate.IsTooHot
                        ? (MakeBrush("#FDEEE8"), MakeBrush("#EDB29C"), MakeBrush("#A64226"))
                        : (MakeBrush("#F6F1E2"), MakeBrush("#DFCEA2"), MakeBrush("#6F5B30"))));
            ClimateBadge.ToolTip =
                $"室内微气候：{climate.StatusLabel}\n" +
                $"• 温度：{climate.TemperatureC}°C（适宜 16–27°C）\n" +
                $"• 采光：{climate.Lighting}/100（适宜 ≥42）\n" +
                $"• 舒适度：{climate.Comfort}/100\n" +
                $"• 温室生长倍率：×{climate.GreenhouseGrowthMult:F2}\n" +
                $"提示：{climate.AdviceText}";
        }

        RoomCoinText.Text = $"{_owner.Stats.Coins} 币";
        var isSleeping = _owner.IsSleepingForTest;
        RoomSleepBtn.Content = isSleeping ? (_owner.IsCurfewSleepForTest ? "熟睡中" : "起床") : "睡觉";
        RoomWorkBtn.Content = _owner.IsWorkingForTest ? "下班" : "打工";
        if (YardToggleBtn is not null)
        {
            YardToggleBtn.Opacity = (isSleeping && _outdoorScene == OutdoorScene.None) ? 0.55 : 1.0;
        }
        if (KitchenBtn is not null)
        {
            KitchenBtn.IsEnabled = _outdoorScene == OutdoorScene.None;
            KitchenBtn.Opacity = (isSleeping || _outdoorScene != OutdoorScene.None) ? 0.55 : 1.0;
        }
        if (SocialBtn is not null)
        {
            var unread = _owner.Stats.GetUnreadMailboxCount();
            SocialBtn.Content = _pendingVisitor is not null
                ? "邻里·敲门"
                : (unread > 0 ? $"邻里({unread})" : (_activeVisitor is not null ? "邻里★" : "邻里"));
            SocialBtn.Background = (_pendingVisitor is not null || unread > 0 || _activeVisitor is not null)
                ? MakeBrush("#F9E7B6")
                : DecOffBg;
        }
        if (HallBtn is not null)
        {
            var claimable = AchievementCatalog.CountClaimable(_owner.Stats, _layout);
            HallBtn.Content = claimable > 0 ? $"成就({claimable})" : "成就";
            HallBtn.Background = claimable > 0 ? MakeBrush("#F9E7B6") : DecOffBg;
        }
        UpdateFloorSwitcherButtonsUi();
        UpdateDecorateModeUi();
    }

    private void UpdateDecorateModeUi()
    {
        DecorateToggleBtn.Content = _decorateMode ? "完成" : "移动";
        DecorateToggleBtn.Background = _decorateMode ? DecOnBg : DecOffBg;
        DecorateHintBar.Visibility = _decorateMode ? Visibility.Visible : Visibility.Collapsed;
        BtnUndo.IsEnabled = _undoStack.Count > 0;
        BtnRedo.IsEnabled = _redoStack.Count > 0;
        if (!_decorateMode)
        {
            _selectedUid = null;
            SelectionBox.Visibility = Visibility.Collapsed;
        }
        else
        {
            UpdateSelectionVisual();
        }
    }

    private void UpdateSelectionVisual()
    {
        BtnUndo.IsEnabled = _undoStack.Count > 0;
        BtnRedo.IsEnabled = _redoStack.Count > 0;

        if (!_decorateMode || string.IsNullOrEmpty(_selectedUid))
        {
            SelectionBox.Visibility = Visibility.Collapsed;
            BtnFlipSel.Visibility = Visibility.Collapsed;
            BtnLayerUp.Visibility = Visibility.Collapsed;
            BtnLayerDown.Visibility = Visibility.Collapsed;
            BtnStoreSel.Visibility = Visibility.Collapsed;
            DecorateSelText.Text = "装修：左键拖 · Ctrl+Z/Y 撤销";
            return;
        }

        var item = _layout.PlacedItems.FirstOrDefault(p => p.Uid == _selectedUid);
        var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;
        if (item is null || def is null)
        {
            _selectedUid = null;
            SelectionBox.Visibility = Visibility.Collapsed;
            return;
        }

        Canvas.SetLeft(SelectionBox, item.X - 2);
        Canvas.SetTop(SelectionBox, item.Y - 2);
        SelectionBox.Width = def.Width + 4;
        SelectionBox.Height = def.Height + 4;
        SelectionBox.Visibility = Visibility.Visible;
        var zTag = item.ZOrderOffset == 0 ? "" : $" ({(item.ZOrderOffset > 0 ? "+" : "")}{item.ZOrderOffset}层)";
        DecorateSelText.Text = $"{def.Name}{zTag}";
        BtnFlipSel.Visibility = def.CanFlip ? Visibility.Visible : Visibility.Collapsed;
        BtnLayerUp.Visibility = Visibility.Visible;
        BtnLayerDown.Visibility = Visibility.Visible;
        BtnStoreSel.Visibility = Visibility.Visible;
    }

    private void PushUndoSnapshot(RoomLayoutSnapshot? beforeSnap = null)
    {
        _undoStack.Add(beforeSnap ?? _layout.CaptureSnapshot());
        if (_undoStack.Count > MaxUndoDepth)
            _undoStack.RemoveAt(0);
        _redoStack.Clear();
        BtnUndo.IsEnabled = _undoStack.Count > 0;
        BtnRedo.IsEnabled = false;
    }

    private void PerformUndo()
    {
        if (_undoStack.Count == 0) return;
        _redoStack.Add(_layout.CaptureSnapshot());
        if (_redoStack.Count > MaxUndoDepth) _redoStack.RemoveAt(0);

        var prev = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _layout.RestoreSnapshot(prev);
        if (_owner.IsSleepingForTest) _layout.EnsureEssentialItem("bed");
        if (_owner.IsWorkingForTest) _layout.EnsureEssentialItem("work_desk");
        _layout.Save();

        if (!string.IsNullOrEmpty(_selectedUid) && !_layout.PlacedItems.Any(p => p.Uid == _selectedUid))
            _selectedUid = null;

        RebuildPlacedItemsCanvas();
        UpdateBackdropAndGlow();
        UpdateHeaderAndCozyUi();
        if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();
        ShowRoomBubble("已撤销上一步装修操作～", 2.0);
    }

    private void PerformRedo()
    {
        if (_redoStack.Count == 0) return;
        _undoStack.Add(_layout.CaptureSnapshot());
        if (_undoStack.Count > MaxUndoDepth) _undoStack.RemoveAt(0);

        var next = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        _layout.RestoreSnapshot(next);
        if (_owner.IsSleepingForTest) _layout.EnsureEssentialItem("bed");
        if (_owner.IsWorkingForTest) _layout.EnsureEssentialItem("work_desk");
        _layout.Save();

        if (!string.IsNullOrEmpty(_selectedUid) && !_layout.PlacedItems.Any(p => p.Uid == _selectedUid))
            _selectedUid = null;

        RebuildPlacedItemsCanvas();
        UpdateBackdropAndGlow();
        UpdateHeaderAndCozyUi();
        if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();
        ShowRoomBubble("已重做装修操作～", 2.0);
    }

    // ==================== Mouse Interactions (Zero Mis-Drag Separation!) ====================

    private void OnTopBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try { DragMove(); SaveWindowPos(); } catch { }
    }

    private PlacedRoomItem? HitTestPlacedItem(Point stagePt)
    {
        // Search from top visual layer downward respecting ZOrderOffset on the active floor
        var ordered = ActiveFloorItems
            .Select(p => (Item: p, Def: RoomCatalog.FindItem(p.ItemId)))
            .Where(x => x.Def is not null)
            .OrderByDescending(x => ComputeItemZIndex(x.Item, x.Def!));

        foreach (var (item, def) in ordered)
        {
            if (stagePt.X >= item.X && stagePt.X <= item.X + def!.Width
                && stagePt.Y >= item.Y && stagePt.Y <= item.Y + def.Height)
                return item;
        }
        return null;
    }

    private void OnStageMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (_arcadeOpen) return;

        var pt = e.GetPosition(RoomStage);
        _stagePressPos = pt;

        var hit = HitTestPlacedItem(pt);
        if (_decorateMode)
        {
            if (hit is not null)
            {
                var def = RoomCatalog.FindItem(hit.ItemId);
                if (def is not null)
                {
                    _selectedUid = hit.Uid;
                    _draggingItem = true;
                    _dragItem = hit;
                    _dragDef = def;
                    _dragOriginX = hit.X;
                    _dragOriginY = hit.Y;
                    _dragBeforeSnapshot = _layout.CaptureSnapshot();
                    _dragItemOffset = new Point(pt.X - hit.X, pt.Y - hit.Y);
                    RoomStage.CaptureMouse();
                    UpdateSelectionVisual();
                    e.Handled = true;
                    return;
                }
            }
            _selectedUid = null;
            UpdateSelectionVisual();
            return;
        }

        // Normal Mode: dragging empty space or >5px drags the window; clicking an item triggers its ecosystem action!
        _pendingClickItem = hit;
        _pendingClickDef = hit is not null ? RoomCatalog.FindItem(hit.ItemId) : null;
        _windowDragPending = true;
        RoomStage.CaptureMouse();
        e.Handled = true;
    }

    private void OnStageMouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingItem && _dragItem is not null && _dragDef is not null)
        {
            if (Mouse.LeftButton == MouseButtonState.Released) { EndItemDrag(); return; }
            var pt = e.GetPosition(RoomStage);
            var tier = RoomCatalog.GetTier(_layout.Tier);
            var rawX = pt.X - _dragItemOffset.X;
            var rawY = pt.Y - _dragItemOffset.Y;

            var (nx, ny) = RoomLayout.ClampItemPosition(_dragDef, rawX, rawY, tier);

            // Auto-snap Surface items (12 Expedition Souvenirs) cleanly onto any tabletop surface!
            if (_dragDef.Layer == RoomLayer.Surface)
                (nx, ny) = TrySnapToTabletopSurface(_dragDef, nx, ny);

            _dragItem.X = nx;
            _dragItem.Y = ny;
            PositionItemVisuals(_dragItem, _dragDef);
            if (string.Equals(_dragDef.Id, "weather_window", StringComparison.OrdinalIgnoreCase))
                UpdateBackdropAndGlow();
            if (string.Equals(_dragDef.Id, "bed", StringComparison.OrdinalIgnoreCase) || string.Equals(_dragDef.Id, "work_desk", StringComparison.OrdinalIgnoreCase))
                SyncPetHostVisual();

            UpdateSelectionVisual();
            return;
        }

        if (_windowDragPending && Mouse.LeftButton == MouseButtonState.Pressed)
        {
            var pt = e.GetPosition(RoomStage);
            if (Math.Abs(pt.X - _stagePressPos.X) + Math.Abs(pt.Y - _stagePressPos.Y) >= 6)
            {
                _windowDragPending = false;
                _pendingClickItem = null;
                _pendingClickDef = null;
                RoomStage.ReleaseMouseCapture();
                try { DragMove(); SaveWindowPos(); } catch { }
            }
        }
    }

    private void OnStageMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingItem)
        {
            EndItemDrag();
            e.Handled = true;
            return;
        }

        if (_windowDragPending)
        {
            _windowDragPending = false;
            RoomStage.ReleaseMouseCapture();
            if (_pendingClickItem is not null && _pendingClickDef is not null)
            {
                HandleNormalItemClick(_pendingClickItem, _pendingClickDef);
            }
            _pendingClickItem = null;
            _pendingClickDef = null;
            e.Handled = true;
        }
    }

    private void EndItemDrag()
    {
        var moved = _dragItem is not null && (Math.Abs(_dragItem.X - _dragOriginX) > 0.5 || Math.Abs(_dragItem.Y - _dragOriginY) > 0.5);
        if (moved && _dragBeforeSnapshot is not null)
            PushUndoSnapshot(_dragBeforeSnapshot);

        _draggingItem = false;
        _dragItem = null;
        _dragDef = null;
        _dragBeforeSnapshot = null;
        RoomStage.ReleaseMouseCapture();
        _layout.Save();
        UpdateHeaderAndCozyUi();
    }

    private (double X, double Y) TrySnapToTabletopSurface(RoomItemDef itemDef, double x, double y)
    {
        var itemCx = x + itemDef.Width / 2.0;
        var itemBottom = y + itemDef.Height;

        foreach (var host in ActiveFloorItems)
        {
            var hostDef = RoomCatalog.FindItem(host.ItemId);
            if (hostDef is null || !hostDef.HasSurface) continue;

            var surfLeft = host.X + hostDef.SurfacePadLeft;
            var surfRight = host.X + hostDef.Width - hostDef.SurfacePadRight;
            var surfY = host.Y + hostDef.SurfaceOffsetY;

            if (itemCx >= surfLeft && itemCx <= surfRight && Math.Abs(itemBottom - surfY) <= 18.0)
            {
                var clampedX = Math.Clamp(x, surfLeft, Math.Max(surfLeft, surfRight - itemDef.Width));
                return (RoomLayout.Snap2(clampedX), RoomLayout.Snap2(surfY - itemDef.Height));
            }
        }
        return (x, y);
    }

    internal bool ClickRoomDoorForTest() => HandleRoomDoorClick();

    private void PulseRoomDoorOpen(double seconds = 1.5, bool playSfx = true)
    {
        _doorOpenTimer = Math.Max(_doorOpenTimer, seconds);
        var openBmp = LoadCachedAsset("room/extra/furn_room_door_open.png");
        if (openBmp is not null)
        {
            foreach (var kv in _roomDoorVisuals)
                kv.Value.Source = openBmp;
        }
        if (playSfx && !App.IsAutomatedTest)
            _owner.PlayRoomUiSfx("sfx_door");
    }

    private void UpdateRoomDoorAnimTick(double dt)
    {
        if (_doorOpenTimer <= 0) return;
        _doorOpenTimer -= dt;
        if (_doorOpenTimer <= 0)
        {
            _doorOpenTimer = 0;
            var closedBmp = LoadCachedAsset("room/extra/furn_room_door.png");
            if (closedBmp is not null)
            {
                foreach (var kv in _roomDoorVisuals)
                    kv.Value.Source = closedBmp;
            }
        }
    }

    private bool HandleRoomDoorClick()
    {
        // If a neighbor is knocking outside, clicking the door welcomes them in!
        if (_pendingVisitor is not null)
            return AcceptPendingVisitor();

        // Otherwise stepping out the front door heads outdoors to farm, fish, or shop!
        if (IsBlockedBySleep("推门出门")) return false;
        PulseRoomDoorOpen(1.2, playSfx: true);
        SetOutdoorScene(OutdoorScene.Garden);
        return true;
    }

    private void HandleNormalItemClick(PlacedRoomItem item, RoomItemDef def)
    {
        switch (def.Id.ToLowerInvariant())
        {
            case "room_door":
                HandleRoomDoorClick();
                break;
            case "bed":
                _owner.ToggleSleepFromRoom();
                break;
            case "work_desk":
                _owner.ToggleWorkFromRoom();
                break;
            case "weather_window":
                _owner.RefreshWeatherFromRoom();
                break;
            case "adventure_board":
                _owner.OpenExpeditionFromRoom();
                break;
            case "focus_plant":
                _owner.InteractFocusPlantFromRoom();
                break;
            case "greenhouse_rack":
                OpenGreenhouseOverlay();
                break;
            case "kitchen_counter":
                _kitchenTab = 0;
                OpenKitchenOverlay();
                break;
            case "kitchen_prep_island":
                if (IsBlockedBySleep("在室内下厨")) break;
                _vkCategoryTab = 1;
                OpenIndoorKitchenDrawer();
                break;
            case "kitchen_wok_stove":
                if (IsBlockedBySleep("在室内下厨")) break;
                _vkCategoryTab = 0;
                OpenIndoorKitchenDrawer();
                break;
            case "kitchen_fish_grill":
                if (IsBlockedBySleep("在室内下厨")) break;
                _vkCategoryTab = 2;
                OpenIndoorKitchenDrawer();
                break;
            case "kitchen_fridge":
                _storageTab = 1;
                OpenStorageOverlay();
                break;
            case "easel":
                _kitchenTab = 1;
                OpenKitchenOverlay();
                break;
            case "mailbox":
                _socialTab = 2;
                OpenSocialOverlay();
                break;
            case "gacha_machine":
                OpenGachaOverlay();
                break;
            case "trophy_shelf":
                _hallTab = 0;
                OpenHallOverlay();
                break;
            case "diy_frame":
                _hallTab = 1;
                OpenHallOverlay();
                break;
            case "stairs":
                HandleStairsClick(goingDown: false);
                break;
            case "stairs_down":
                HandleStairsClick(goingDown: true);
                break;
            case "fireplace":
            case "retro_fan":
                item.LightOn = !item.LightOn;
                PositionItemVisuals(item, def);
                UpdateBackdropAndGlow();
                UpdateHeaderAndCozyUi();
                _layout.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                if (def.Id == "fireplace" && item.LightOn && !_owner.IsSleepingForTest && !_owner.IsWorkingForTest)
                    BeginWalkToActivity(item, def, RoomPetActivity.WarmByFire);
                ShowRoomBubble(def.Id == "fireplace"
                    ? (item.LightOn ? "像素暖心小壁炉点亮啦！室内升温 +10°C，暖烘烘的～" : "小壁炉已熄灭，恢复常温啦。")
                    : (item.LightOn ? "复古薄荷小风扇转起来啦！降温 -5°C 并加速薄荷生长～" : "复古小风扇已关闭。"), 3.2);
                break;
            case "clock":
            {
                var now = DateTime.Now;
                var msg = MainWindow.IsCurfewSleepTime(now)
                    ? $"现在是 {now:HH:mm}，处于夜间自动睡眠时段（23:00–07:00）哦～"
                    : $"现在是 {now:HH:mm}，距离晚上 23:00 自动入睡还有 {(new DateTime(now.Year, now.Month, now.Day, 23, 0, 0) - now).TotalHours:F1} 小时～";
                ShowRoomBubble(msg, 4.0);
                break;
            }
            case "focus_lamp":
            case "fairy_lights":
            case "neon_sign":
                item.LightOn = !item.LightOn;
                PositionItemVisuals(item, def);
                _layout.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                ShowRoomBubble($"{def.Name}已{(item.LightOn ? "点亮" : "熄灭")}～", 2.4);
                break;
            case "arcade":
            {
                if (_owner.IsSleepingForTest || _owner.IsWorkingForTest)
                {
                    ShowRoomBubble("奶娃正在睡觉或打工呢，等空闲了再一起玩复古街机吧～", 3.2);
                    break;
                }
                BeginWalkToActivity(item, def, RoomPetActivity.PlayArcade, openArcadeOnArrival: true);
                ShowRoomBubble("跑去复古像素街机来一局接星星挑战！", 2.8);
                break;
            }
            case "gramophone":
            {
                _manualGramophoneTimer = 9.5;
                SpawnRoomParticle("note.png", item.X + 22, item.Y + 4, count: 2);
                if (!_owner.IsSleepingForTest && !_owner.IsWorkingForTest)
                    BeginWalkToActivity(item, def, RoomPetActivity.DanceGramophone);
                AwardSmallFunMood("黑胶唱机转起来啦～电脑放歌时它也会自动跟着节拍蹦迪哦！");
                break;
            }
            case "beanbag":
            {
                if (!_owner.IsSleepingForTest && !_owner.IsWorkingForTest)
                    BeginWalkToActivity(item, def, RoomPetActivity.LoungeBeanbag);
                AwardSmallFunMood("一头扎进软乎乎的蜜桃豆袋里晃腿小憩～");
                break;
            }
            case "sofa":
            {
                if (!_owner.IsSleepingForTest && !_owner.IsWorkingForTest)
                    BeginWalkToActivity(item, def, RoomPetActivity.LoungeSofa);
                AwardSmallFunMood("跳上双人暖绒小沙发窝着摇晃休息～");
                break;
            }
            case "bookshelf":
            {
                if (!_owner.IsSleepingForTest && !_owner.IsWorkingForTest)
                    BeginWalkToActivity(item, def, RoomPetActivity.ReadBookshelf);
                AwardSmallFunMood("去像素矮书柜前挑一本治愈小故事翻翻看～");
                break;
            }
            default:
                if (RoomCatalog.IsSouvenirItemId(def.Id, out var souvId))
                {
                    var s = SouvenirCatalog.Find(souvId);
                    if (!_owner.IsSleepingForTest && !_owner.IsWorkingForTest)
                        BeginWalkToActivity(item, def, RoomPetActivity.AdmireSouvenir);
                    ShowRoomBubble($"这是从「{s.Place}」带回的「{s.Name}」，摆在房间里能提升下次探险掉率哦～", 4.0);
                }
                else
                {
                    ShowRoomBubble($"「{def.Name}」摆在这里真好看～", 2.8);
                }
                break;
        }
    }

    private void AwardSmallFunMood(string baseLine)
    {
        var line = baseLine;
        if ((DateTime.Now - _lastFunInteractAt).TotalSeconds >= 12)
        {
            _lastFunInteractAt = DateTime.Now;
            _owner.Stats.Mood = Math.Min(100, _owner.Stats.Mood + 2.0);
            _owner.Stats.AddBond(1);
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            _owner.PlayRoomUiSfx("sfx_pet");
            line += "（心情+2 · 亲密+1）";
        }
        ShowRoomBubble(line, 3.6);
    }

    private void OnRoomRightClick(object sender, MouseButtonEventArgs e)
    {
        // v0.96.0: Fishing right-click ONLY reels in safely & outdoor right-clicks NEVER open desktop MenuPopup!
        if (TryHandleFishingRightClick())
        {
            e.Handled = true;
            return;
        }
        if (_decorateMode)
        {
            var pt = e.GetPosition(RoomStage);
            var hit = HitTestPlacedItem(pt);
            if (hit is not null)
            {
                var def = RoomCatalog.FindItem(hit.ItemId);
                if (def is not null && def.CanFlip)
                {
                    PushUndoSnapshot();
                    _selectedUid = hit.Uid;
                    hit.Flipped = !hit.Flipped;
                    PositionItemVisuals(hit, def);
                    _layout.Save();
                    UpdateSelectionVisual();
                    e.Handled = true;
                    return;
                }
            }
        }
        e.Handled = true;
        _owner.OpenMenuNearRoomWindow(this);
    }

    private void OnRoomPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_indoorKitchenOpen && _vkPhase == VisualCookPhase.Cooking && e.Key is Key.Space or Key.Enter)
        {
            LockVisualKitchenHeat();
            e.Handled = true;
        }
    }

    private void OnRoomKeyDown(object sender, KeyEventArgs e)
    {
        if (_fishingEquipOpen && e.Key == Key.Escape)
        {
            CloseFishingEquipOverlay();
            e.Handled = true;
            return;
        }
        if (_indoorKitchenOpen)
        {
            if (e.Key == Key.Escape) { CloseIndoorKitchenDrawer(); e.Handled = true; return; }
            if (e.Key is Key.Space or Key.Enter && _vkPhase == VisualCookPhase.Cooking)
            {
                LockVisualKitchenHeat();
                e.Handled = true;
                return;
            }
        }
        if (_inLakeMode && _fishingPhase != PierFishingPhase.None)
        {
            if (e.Key == Key.Escape)
            {
                StopPierFishing();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Space || e.Key == Key.Enter)
            {
                if (_fishingPhase == PierFishingPhase.Biting) BeginFishTensionFight();
                else if (_fishingPhase == PierFishingPhase.Fighting) _fishingHoldInput = true;
                else if (_fishingPhase == PierFishingPhase.Result) StartPierFishingSession();
                e.Handled = true;
                return;
            }
        }
        if (_storageOpen && e.Key == Key.Escape)
        {
            CloseStorageOverlay();
            e.Handled = true;
            return;
        }
        if (_hallOpen && e.Key == Key.Escape)
        {
            CloseHallOverlay();
            e.Handled = true;
            return;
        }
        if (_gachaOpen && e.Key == Key.Escape)
        {
            CloseGachaOverlay();
            e.Handled = true;
            return;
        }
        if (_socialOpen && e.Key == Key.Escape)
        {
            CloseSocialOverlay();
            e.Handled = true;
            return;
        }
        if (_kitchenOpen && e.Key == Key.Escape)
        {
            CloseKitchenOverlay();
            e.Handled = true;
            return;
        }
        if (_greenhouseOpen && e.Key == Key.Escape)
        {
            CloseGreenhouseOverlay();
            e.Handled = true;
            return;
        }
        if (_arcadeOpen)
        {
            if (e.Key == Key.Escape) { CloseArcadeOverlay(); e.Handled = true; return; }
            if (_arcadeRunning)
            {
                if (_activeCartridge == ArcadeCartridge.BeatTap8Bit)
                {
                    if (e.Key is Key.A or Key.Left) { HitBeatLane(0); e.Handled = true; return; }
                    if (e.Key is Key.S or Key.Down) { HitBeatLane(1); e.Handled = true; return; }
                    if (e.Key is Key.D or Key.Right) { HitBeatLane(2); e.Handled = true; return; }
                }
                else if (_activeCartridge == ArcadeCartridge.PixelBreakout && _boPaddle is not null)
                {
                    if (e.Key is Key.Left or Key.A) { _arcadePlayerX = Math.Max(2, _arcadePlayerX - 20); Canvas.SetLeft(_boPaddle, _arcadePlayerX); e.Handled = true; return; }
                    if (e.Key is Key.Right or Key.D) { _arcadePlayerX = Math.Min(ArcadeCanvas.Width - _boPaddle.Width - 2, _arcadePlayerX + 20); Canvas.SetLeft(_boPaddle, _arcadePlayerX); e.Handled = true; return; }
                }
                else if (_arcadePlayerImg is not null)
                {
                    if (e.Key is Key.Left or Key.A)
                    {
                        _arcadePlayerX = Math.Max(2, _arcadePlayerX - 18);
                        Canvas.SetLeft(_arcadePlayerImg, _arcadePlayerX);
                        e.Handled = true;
                        return;
                    }
                    if (e.Key is Key.Right or Key.D)
                    {
                        _arcadePlayerX = Math.Min(ArcadeCanvas.Width - _arcadePlayerImg.Width - 2, _arcadePlayerX + 18);
                        Canvas.SetLeft(_arcadePlayerImg, _arcadePlayerX);
                        e.Handled = true;
                        return;
                    }
                }
            }
            return;
        }

        if (!_decorateMode) return;

        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        if (ctrl && e.Key == Key.Z)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift) PerformRedo();
            else PerformUndo();
            e.Handled = true;
            return;
        }
        if (ctrl && e.Key == Key.Y)
        {
            PerformRedo();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            _decorateMode = false;
            UpdateDecorateModeUi();
            e.Handled = true;
            return;
        }

        if (string.IsNullOrEmpty(_selectedUid)) return;
        if (e.Key == Key.R) { OnFlipSelectedClick(this, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.OemCloseBrackets) { OnLayerUpClick(this, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.OemOpenBrackets) { OnLayerDownClick(this, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key is Key.Delete or Key.Back) { OnStoreSelectedClick(this, new RoutedEventArgs()); e.Handled = true; }
    }

    private void OnRoomKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter)
            _fishingHoldInput = false;
    }

    // ==================== Toolbar & Decorate Actions ====================

    internal ImageSource? RoomPetSpriteForTest => _petImg?.Source;
    internal void ToggleDecorateForTest() => OnToggleDecorateMode(this, new RoutedEventArgs());
    internal void ToggleDrawerForTest() => OnToggleDrawer(this, new RoutedEventArgs());

    private void OnToggleDecorateMode(object sender, RoutedEventArgs e)
    {
        _decorateMode = !_decorateMode;
        if (_decorateMode)
        {
            CloseIndoorKitchenDrawer();
            CancelActiveActivity(closeArcade: true);
        }
        else _layout.Save();
        UpdateDecorateModeUi();
        if (_decorateMode) ShowRoomBubble("已进入移动模式：自由拖动、调层([/])、Ctrl+Z 撤销，纪念品靠近桌柜自动吸附！", 3.6);
    }

    private void OnToggleDrawer(object sender, RoutedEventArgs e)
    {
        var open = DrawerPanel.Visibility != Visibility.Visible;
        if (open) CloseIndoorKitchenDrawer();
        DrawerPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) RebuildDrawerUi();
        ClampWindowToWorkArea();
    }

    private void OnRoomSleepClick(object sender, RoutedEventArgs e)
    {
        if (!_owner.IsSleepingForTest)
        {
            // Going to sleep: cleanly stop fishing/cooking and come back indoors to bed!
            if (_fishingPhase != PierFishingPhase.None) StopPierFishing();
            if (_indoorKitchenOpen) CloseIndoorKitchenDrawer();
            if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None, bypassSleepCheck: true);
        }
        var bedFloor = _layout.FindPlaced("bed")?.Floor ?? 1;
        if (_layout.CurrentFloor != bedFloor) SwitchToFloor(bedFloor, silent: true);
        _owner.ToggleSleepFromRoom();
        UpdateHeaderAndCozyUi();
    }

    private void OnRoomWorkClick(object sender, RoutedEventArgs e)
    {
        if (!_owner.IsWorkingForTest && IsIndoorCookingActive)
            CloseIndoorKitchenDrawer();
        var deskFloor = _layout.FindPlaced("work_desk")?.Floor ?? 1;
        if (_layout.CurrentFloor != deskFloor) SwitchToFloor(deskFloor, silent: true);
        _owner.ToggleWorkFromRoom();
    }
    private void OnReturnDesktopClick(object sender, RoutedEventArgs e) => _ = _owner.RequestExitOpenRoomAsync();
    private void OnOpenGreenhouseClick(object sender, RoutedEventArgs e)
    {
        if (_greenhouseOpen) CloseGreenhouseOverlay();
        else OpenGreenhouseOverlay();
    }
    private void OnCloseGreenhouseClick(object sender, RoutedEventArgs e) => CloseGreenhouseOverlay();

    private void OpenGreenhouseOverlay()
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseIndoorKitchenDrawer();
        CloseArcadeOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        var tier = RoomCatalog.GetTier(_layout.Tier);
        Canvas.SetLeft(GreenhouseOverlay, Math.Max(8, (tier.Width - GreenhouseOverlay.Width) / 2.0));
        Canvas.SetTop(GreenhouseOverlay, Math.Max(8, (tier.Height - 246) / 2.0));
        Canvas.SetLeft(KitchenOverlay, Math.Max(8, (tier.Width - KitchenOverlay.Width) / 2.0));
        Canvas.SetTop(KitchenOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        Canvas.SetLeft(SocialOverlay, Math.Max(8, (tier.Width - SocialOverlay.Width) / 2.0));
        Canvas.SetTop(SocialOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        _greenhouseOpen = true;
        GreenhouseOverlay.Visibility = Visibility.Visible;
        RebuildGreenhouseUi();
    }

    private void CloseGreenhouseOverlay()
    {
        _greenhouseOpen = false;
        if (GreenhouseOverlay is not null)
            GreenhouseOverlay.Visibility = Visibility.Collapsed;
    }

    private void RebuildGreenhouseUi()
    {
        if (GreenhouseSlotsPanel is null) return;
        _owner.Stats.EnsureGreenhouseSlots();
        var climate = _owner.GetCurrentRoomClimate();
        var weather = _owner.GetCurrentWeatherKind();

        GreenhouseClimateSummary.Text = $"· {climate.TemperatureC}°C {climate.StatusLabel}（生长 ×{climate.GreenhouseGrowthMult:F2}）";
        GreenhouseDexText.Text = $"图鉴 {_owner.Stats.DiscoveredCrops.Count}/{GreenhouseCatalog.All.Length}";
        GreenhouseSlotsPanel.Children.Clear();

        foreach (var slot in _owner.Stats.GreenhouseSlots)
        {
            var slotIdx = slot.SlotIndex;
            var card = new Border
            {
                Background = CardBg,
                BorderBrush = slot.Unlocked && slot.IsMature ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(0, 0, 0, 5)
            };

            if (!slot.Unlocked)
            {
                var lockGrid = new Grid();
                var price = GreenhouseCatalog.SlotUnlockPrices[slotIdx];
                lockGrid.Children.Add(new TextBlock
                {
                    Text = $"花盆 #{slotIdx + 1} · 未解锁",
                    FontSize = 10, Foreground = MakeBrush("#8E826A"), VerticalAlignment = VerticalAlignment.Center
                });
                var unlockBtn = MakeCompactCardBtn($"{price} 币解锁", () =>
                {
                    if (_owner.Stats.TryUnlockGreenhouseSlot(slotIdx, out var msg))
                    {
                        _owner.Stats.Save();
                        _owner.PlayRoomUiSfx("sfx_buy");
                        _owner.RefreshUiFromRoom();
                        RebuildGreenhouseUi();
                        ShowRoomBubble(msg, 3.4);
                    }
                    else ShowRoomBubble(msg, 3.2);
                });
                unlockBtn.HorizontalAlignment = HorizontalAlignment.Right;
                lockGrid.Children.Add(unlockBtn);
                card.Child = lockGrid;
                GreenhouseSlotsPanel.Children.Add(card);
                continue;
            }

            var crop = GreenhouseCatalog.Find(slot.CropId);
            var (mult, _, matchNote) = RoomClimateEngine.EvaluateCropPreference(crop, climate, weather);
            var pct = (int)Math.Round(slot.ProgressRatio * 100);

            var root = new StackPanel();
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new Image { Source = LoadCachedAsset(crop.IconRelPath), Width = 24, Height = 24, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.NearestNeighbor);
            Grid.SetColumn(icon, 0);
            top.Children.Add(icon);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = $"#{slotIdx + 1} {crop.Name} · {(slot.IsMature ? "已成熟！" : $"{pct}% (×{mult:F2})")}",
                FontSize = 10.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428")
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{matchNote} · {crop.PreferenceHint}",
                FontSize = 8.6, Foreground = MakeBrush("#7D735D"), TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(info, 1);
            top.Children.Add(info);

            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (slot.IsMature)
            {
                acts.Children.Add(MakeCompactCardBtn("喂奶娃", () => HandleGreenhouseHarvest(slotIdx, store: false)));
                acts.Children.Add(MakeCompactCardBtn("存背包", () => HandleGreenhouseHarvest(slotIdx, store: true)));
            }
            else
            {
                acts.Children.Add(MakeCompactCardBtn("浇水", () =>
                {
                    if (_owner.Stats.TryWaterGreenhouseSlot(slotIdx, _owner.GetCurrentRoomClimate(), _owner.GetCurrentWeatherKind(), out var msg))
                    {
                        _owner.Stats.Save();
                        _owner.PlayRoomUiSfx("sfx_pet");
                        _owner.RefreshUiFromRoom();
                        SyncVisualsFromOwner();
                        RebuildGreenhouseUi();
                        ShowRoomBubble(msg, 3.4);
                    }
                    else ShowRoomBubble(msg, 3.0);
                }));
            }
            Grid.SetColumn(acts, 2);
            top.Children.Add(acts);
            root.Children.Add(top);

            // Seed switcher row
            var seedsRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            seedsRow.Children.Add(new TextBlock { Text = "换种：", FontSize = 8.6, Foreground = MakeBrush("#94876C"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) });
            foreach (var cDef in GreenhouseCatalog.All)
            {
                var cid = cDef.Id;
                var isCur = string.Equals(slot.CropId, cid, StringComparison.OrdinalIgnoreCase);
                var seedLabel = isCur ? $"✓{cDef.Name[..2]}" : (cDef.SeedPrice > 0 ? $"{cDef.Name[..2]}({cDef.SeedPrice}币)" : cDef.Name[..2]);
                seedsRow.Children.Add(MakeCompactCardBtn(seedLabel, () =>
                {
                    if (_owner.Stats.TryPlantCrop(slotIdx, cid, out var msg))
                    {
                        _owner.Stats.Save();
                        _owner.PlayRoomUiSfx("sfx_pet");
                        _owner.RefreshUiFromRoom();
                        SyncVisualsFromOwner();
                        RebuildGreenhouseUi();
                        ShowRoomBubble(msg, 3.2);
                    }
                    else ShowRoomBubble(msg, 3.0);
                }, enabled: !isCur));
            }
            root.Children.Add(seedsRow);

            card.Child = root;
            GreenhouseSlotsPanel.Children.Add(card);
        }

        var bagParts = GreenhouseCatalog.All
            .Select(c => (c.Name, Count: _owner.Stats.GetCropCount(c.Id)))
            .Where(x => x.Count > 0)
            .Select(x => $"{x.Name}×{x.Count}")
            .ToList();
        GreenhouseBagSummary.Text = bagParts.Count > 0
            ? "原料背包：" + string.Join(" · ", bagParts)
            : "原料背包：暂无库存";
    }

    private void HandleGreenhouseHarvest(int slotIdx, bool store)
    {
        if (_owner.Stats.TryHarvestGreenhouseSlot(slotIdx, store, _owner.GetCurrentRoomClimate(), _owner.GetCurrentWeatherKind(), out _, out var msg))
        {
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_coin");
            _owner.RefreshUiFromRoom();
            SyncVisualsFromOwner();
            RebuildGreenhouseUi();
            ShowRoomBubble(msg, 4.2);
        }
        else ShowRoomBubble(msg, 3.0);
    }

    // ==================== v0.50.0 Pixel Kitchen, Career Tree & Daily Orders Overlay ====================

    private void OnOpenKitchenClick(object sender, RoutedEventArgs e)
    {
        if (_kitchenOpen) CloseKitchenOverlay();
        else OpenKitchenOverlay();
    }

    private void OnCloseKitchenClick(object sender, RoutedEventArgs e) => CloseKitchenOverlay();

    private void OnSwitchKitchenTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _kitchenTab = Math.Clamp(idx, 0, 2);
            RebuildKitchenUi();
        }
    }

    private void OpenKitchenOverlay()
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseIndoorKitchenDrawer();
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        var tier = RoomCatalog.GetTier(_layout.Tier);
        Canvas.SetLeft(KitchenOverlay, Math.Max(8, (tier.Width - KitchenOverlay.Width) / 2.0));
        Canvas.SetTop(KitchenOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        Canvas.SetLeft(SocialOverlay, Math.Max(8, (tier.Width - SocialOverlay.Width) / 2.0));
        Canvas.SetTop(SocialOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        _kitchenOpen = true;
        KitchenOverlay.Visibility = Visibility.Visible;
        RebuildKitchenUi();
    }

    private void CloseKitchenOverlay()
    {
        _kitchenOpen = false;
        if (KitchenOverlay is not null)
            KitchenOverlay.Visibility = Visibility.Collapsed;
    }

    private void RebuildKitchenUi()
    {
        if (KitchenContentPanel is null) return;
        _owner.Stats.EnsureGreenhouseSlots();
        _owner.Stats.EnsureDailyOrders(DateTime.Now);

        var activeBuff = _owner.Stats.GetActiveFoodBuff(DateTime.Now);
        if (KitchenBuffBadge is not null)
        {
            if (activeBuff is not null && _owner.Stats.ActiveFoodBuffUntil.HasValue)
            {
                var mins = Math.Max(1, (int)Math.Ceiling((_owner.Stats.ActiveFoodBuffUntil.Value - DateTime.Now).TotalMinutes));
                KitchenBuffBadge.Text = $"· 【{activeBuff.BuffTag}】剩余 {mins} 分";
            }
            else
            {
                KitchenBuffBadge.Text = $"· 食谱 {_owner.Stats.DiscoveredRecipes.Count}/{KitchenCatalog.Recipes.Length}";
            }
        }

        KitTabCookBtn.Background = _kitchenTab == 0 ? DecOnBg : DecOffBg;
        KitTabCareerBtn.Background = _kitchenTab == 1 ? DecOnBg : DecOffBg;
        KitTabOrderBtn.Background = _kitchenTab == 2 ? DecOnBg : DecOffBg;

        KitchenContentPanel.Children.Clear();
        if (_kitchenTab == 0) BuildKitchenCookTab();
        else if (_kitchenTab == 1) BuildCareerTreeTab();
        else BuildDailyOrdersTab();
    }

    private void BuildKitchenCookTab()
    {
        var fav = KitchenCatalog.GetDailyFavoriteDish(DateTime.Now);
        KitchenContentPanel.Children.Add(new TextBlock
        {
            Text = $"今日奶娃最爱：「{fav.Name}」（投喂双倍亲密！）· 投入 2–3 种温室作物自由研发",
            FontSize = 9.2, Foreground = MakeBrush("#8A5E1E"), Margin = new Thickness(0, 0, 0, 5)
        });

        // 3-slot pot preview + cook/clear actions
        var potBox = new Border
        {
            Background = CardBg, BorderBrush = CardActiveBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 0, 0, 6)
        };
        var potGrid = new Grid();
        var potText = _potIngredients.Count > 0
            ? "锅中原料：" + string.Join(" + ", _potIngredients.Select(id => GreenhouseCatalog.Find(id).Name))
            : "锅中暂无原料，点下方作物投入 2–3 份";
        potGrid.Children.Add(new TextBlock { Text = potText, FontSize = 9.8, Foreground = MakeBrush("#4A3A1E"), VerticalAlignment = VerticalAlignment.Center });

        var potBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        potBtns.Children.Add(MakeCompactCardBtn("清空", () => { _potIngredients.Clear(); RebuildKitchenUi(); }, _potIngredients.Count > 0));
        potBtns.Children.Add(MakeCompactCardBtn("开火研发", () =>
        {
            if (_owner.Stats.TryCookIngredients(_potIngredients, out _, out _, out var msg))
            {
                _potIngredients.Clear();
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_coin");
                _owner.RefreshUiFromRoom();
                RebuildKitchenUi();
                ShowRoomBubble(msg, 4.2);
            }
            else ShowRoomBubble(msg, 3.2);
        }, _potIngredients.Count >= 2));
        potGrid.Children.Add(potBtns);
        potBox.Child = potGrid;
        KitchenContentPanel.Children.Add(potBox);

        // Ingredient picker buttons
        var ingWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        foreach (var crop in GreenhouseCatalog.All)
        {
            var cid = crop.Id;
            var owned = _owner.Stats.GetCropCount(cid);
            var used = _potIngredients.Count(x => string.Equals(x, cid, StringComparison.OrdinalIgnoreCase));
            var avail = Math.Max(0, owned - used);
            ingWrap.Children.Add(MakeCompactCardBtn($"{crop.Name[..2]}({avail})", () =>
            {
                if (_potIngredients.Count >= 3) { ShowRoomBubble("料理锅最多放入 3 种原料哦～", 2.4); return; }
                _potIngredients.Add(cid);
                RebuildKitchenUi();
            }, avail > 0 && _potIngredients.Count < 3));
        }
        KitchenContentPanel.Children.Add(ingWrap);

        // Cooked dish bag (Eat to activate buff!)
        var cookedAny = false;
        foreach (var rec in KitchenCatalog.Recipes.Append(KitchenCatalog.ExperimentalStew))
        {
            var count = _owner.Stats.GetDishCount(rec.Id);
            if (count <= 0) continue;
            cookedAny = true;
            var rid = rec.Id;
            var row = new Border
            {
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 4)
            };
            var g = new Grid();
            g.Children.Add(new TextBlock
            {
                Text = $"{rec.Name} ×{count} · {rec.BuffSummary}",
                FontSize = 9.5, Foreground = MakeBrush("#3A3428"), VerticalAlignment = VerticalAlignment.Center
            });
            var eatBtn = MakeCompactCardBtn("喂奶娃", () =>
            {
                if (_owner.Stats.TryEatDish(rid, DateTime.Now, out _, out var msg))
                {
                    _owner.Stats.Save();
                    _owner.PlayRoomUiSfx("sfx_pet");
                    _owner.RefreshUiFromRoom();
                    RebuildKitchenUi();
                    ShowRoomBubble(msg, 4.5);
                }
            });
            eatBtn.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(eatBtn);
            row.Child = g;
            KitchenContentPanel.Children.Add(row);
        }

        if (!cookedAny)
        {
            KitchenContentPanel.Children.Add(new TextBlock
            {
                Text = "提示：温室收获作物点「存背包」或探险带回作物后，即可在此自由研发 6 道强力 Buff 料理！",
                FontSize = 9.2, Foreground = MakeBrush("#94876C"), TextWrapping = TextWrapping.Wrap
            });
        }
    }

    private void BuildCareerTreeTab()
    {
        foreach (var c in CareerCatalog.All)
        {
            var kind = c.Kind;
            var exp = _owner.Stats.GetCareerExp(kind);
            var lv = _owner.Stats.GetCareerLevel(kind);
            var active = _owner.Stats.ActiveCareer == kind;
            var bonusPct = (int)Math.Round(CareerCatalog.WorkBonusForLevel(lv) * 100);

            var card = new Border
            {
                Background = CardBg, BorderBrush = active ? CardActiveBorder : CardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 0, 0, 5)
            };
            var g = new Grid();
            var info = new StackPanel();
            info.Children.Add(new TextBlock
            {
                Text = $"{c.Name} · Lv.{lv}（经验 {exp} · 打工金币 +{bonusPct}%）",
                FontSize = 10.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428")
            });
            info.Children.Add(new TextBlock
            {
                Text = c.PerkSummary,
                FontSize = 8.8, Foreground = MakeBrush("#7D735D"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1.5, 64, 0)
            });
            g.Children.Add(info);

            var btn = MakeCompactCardBtn(active ? "执业中" : "转职", () =>
            {
                _owner.Stats.ActiveCareer = kind;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                _owner.RefreshUiFromRoom();
                RebuildKitchenUi();
                ShowRoomBubble($"已切换职业为「{c.Name} Lv.{lv}」！打工立即享受专属加成～", 3.4);
            }, !active);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(btn);
            card.Child = g;
            KitchenContentPanel.Children.Add(card);
        }
    }

    private void BuildDailyOrdersTab()
    {
        foreach (var ord in _owner.Stats.DailyOrders)
        {
            var oid = ord.Id;
            var ready = !ord.Claimed && (ord.Kind == "dish"
                ? _owner.Stats.GetDishCount(ord.TargetId) >= ord.TargetCount
                : ord.Progress >= ord.TargetCount);

            var card = new Border
            {
                Background = CardBg, BorderBrush = ready ? CardActiveBorder : CardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 0, 0, 5)
            };
            var g = new Grid();
            var info = new StackPanel();
            var progStr = ord.Claimed ? "已领赏" : (ord.Kind == "dish" ? $"已有 {_owner.Stats.GetDishCount(ord.TargetId)}/{ord.TargetCount}" : $"进度 {ord.Progress}/{ord.TargetCount}");
            info.Children.Add(new TextBlock { Text = $"{ord.Title}（{progStr}）", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428") });
            info.Children.Add(new TextBlock { Text = $"奖励：+{ord.CoinReward} 币 · 职业经验 +{ord.CareerExpReward}", FontSize = 8.8, Foreground = MakeBrush("#8E7B56") });
            g.Children.Add(info);

            var btn = MakeCompactCardBtn(ord.Claimed ? "已完成" : (ready ? "交单领赏" : "进行中"), () =>
            {
                if (_owner.Stats.TryClaimDailyOrder(oid, out var msg))
                {
                    _owner.Stats.Save();
                    _owner.PlayRoomUiSfx("sfx_coin");
                    _owner.RefreshUiFromRoom();
                    RebuildKitchenUi();
                    ShowRoomBubble(msg, 4.2);
                }
                else ShowRoomBubble(msg, 3.0);
            }, ready);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(btn);
            card.Child = g;
            KitchenContentPanel.Children.Add(card);
        }
    }
    private void OnUndoClick(object sender, RoutedEventArgs e) => PerformUndo();
    private void OnRedoClick(object sender, RoutedEventArgs e) => PerformRedo();

    private void OnFlipSelectedClick(object sender, RoutedEventArgs e)
    {
        var item = _layout.PlacedItems.FirstOrDefault(p => p.Uid == _selectedUid);
        var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;
        if (item is null || def is null || !def.CanFlip) return;
        PushUndoSnapshot();
        item.Flipped = !item.Flipped;
        PositionItemVisuals(item, def);
        _layout.Save();
        UpdateSelectionVisual();
    }

    private void OnLayerUpClick(object sender, RoutedEventArgs e) => AdjustSelectedLayer(+1);
    private void OnLayerDownClick(object sender, RoutedEventArgs e) => AdjustSelectedLayer(-1);

    private void AdjustSelectedLayer(int delta)
    {
        if (string.IsNullOrEmpty(_selectedUid)) return;
        var snap = _layout.CaptureSnapshot();
        if (!_layout.AdjustItemZOrder(_selectedUid, delta)) return;

        PushUndoSnapshot(snap);
        var item = _layout.PlacedItems.FirstOrDefault(p => p.Uid == _selectedUid);
        var def = item is not null ? RoomCatalog.FindItem(item.ItemId) : null;
        if (item is not null && def is not null)
            PositionItemVisuals(item, def);
        _layout.Save();
        UpdateSelectionVisual();
    }

    private void OnStoreSelectedClick(object sender, RoutedEventArgs e)
    {
        var item = _layout.PlacedItems.FirstOrDefault(p => p.Uid == _selectedUid);
        if (item is null) return;
        var def = RoomCatalog.FindItem(item.ItemId);
        if (string.Equals(item.ItemId, "room_door", StringComparison.OrdinalIgnoreCase))
        {
            ShowRoomBubble("原木入户门是小窝出入与邻里来访的通道，不能收进仓库哦～可在移动模式下沿 1F 墙面微调位置", 3.4);
            return;
        }
        if (string.Equals(item.ItemId, "bed", StringComparison.OrdinalIgnoreCase) && _owner.IsSleepingForTest)
        {
            ShowRoomBubble("奶娃正在床上睡觉呢，先起床再收起小床哦～", 3.0);
            return;
        }
        if (string.Equals(item.ItemId, "work_desk", StringComparison.OrdinalIgnoreCase) && _owner.IsWorkingForTest)
        {
            ShowRoomBubble("奶娃正在工位打工呢，先下班再收起电脑桌哦～", 3.0);
            return;
        }
        PushUndoSnapshot();
        _layout.PlacedItems.Remove(item);
        _selectedUid = null;
        _layout.Save();
        RebuildPlacedItemsCanvas();
        if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();
        ShowRoomBubble($"已将「{def?.Name ?? item.ItemId}」收进仓库", 2.4);
    }

    private void OnResetLayoutClick(object sender, RoutedEventArgs e)
    {
        PushUndoSnapshot();
        _layout.ResetToDefaultLayout();
        _selectedUid = null;
        _layout.Save();
        RebuildPlacedItemsCanvas();
        if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();
        ShowRoomBubble("已恢复默认温馨房间布局～", 2.8);
    }

    // ==================== Warehouse, Souvenirs, Themes, Mix-Match & Presets Drawer ====================

    private void OnSwitchDrawerTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _drawerTab = Math.Clamp(idx, 0, 3);
            RebuildDrawerUi();
        }
    }

    internal void RebuildDrawerUi()
    {
        if (DrawerItemsWrap is null) return;
        SetTabVisual(TabFurnBtn, _drawerTab == 0);
        SetTabVisual(TabWallBtn, _drawerTab == 1);
        SetTabVisual(TabSouvBtn, _drawerTab == 2);
        SetTabVisual(TabExpandBtn, _drawerTab == 3);

        var tier = RoomCatalog.GetTier(_layout.Tier);
        DrawerCountText.Text = $"{_layout.CurrentFloor}F 已摆 {ActiveFloorItems.Count} · 全楼 {_layout.PlacedItems.Count}/{_layout.GetMaxTotalItems()} · {_owner.Stats.Coins}币";
        DrawerItemsWrap.Children.Clear();

        if (_drawerTab == 3)
        {
            BuildThemesAndExpansionDrawer();
            return;
        }

        if (_drawerTab == 2)
        {
            var ownedSet = new HashSet<string>(_owner.Stats.CollectedSouvenirs, StringComparer.OrdinalIgnoreCase);
            foreach (var souv in SouvenirCatalog.All)
            {
                var itemId = $"souv_{souv.Id}";
                var unlocked = ownedSet.Contains(souv.Id);
                var placed = _layout.IsItemPlaced(itemId);
                var sprite = unlocked ? _owner.GetGroundedSouvenirSprite(souv.Id) : null;
                var btnText = !unlocked ? "探险获得" : (placed ? "收回" : "摆入小窝");
                var card = BuildDrawerCard(
                    souv.Name,
                    unlocked ? $"来自「{souv.Place}」· 摆出后探险稀有率↑" : $"未收集（位于「{souv.Place}」）",
                    sprite, placed, unlocked, btnText,
                    () => OnPlaceOrToggleSouvenir(itemId, souv.Name, unlocked));
                DrawerItemsWrap.Children.Add(card);
            }
            return;
        }

        var cat = _drawerTab == 0 ? "furniture" : "wall";
        foreach (var def in RoomCatalog.Furniture.Where(f => f.Category == cat))
        {
            var unlocked = _layout.IsFurnitureUnlocked(def.Id, _owner.Stats);
            var placed = _layout.IsItemPlaced(def.Id);
            var bmp = LoadCachedAsset(def.AssetRelPath);
            var btnText = !unlocked ? (def.Price == -2 ? "扭蛋抽取" : (def.Price < 0 ? "探险掉落" : $"{def.Price} 币")) : (def.Unique && placed ? "已摆放" : "摆入小窝");
            var card = BuildDrawerCard(
                def.Name,
                $"{def.Description}（温馨+{def.CozyPoints}）",
                bmp, placed, true, btnText,
                () => OnBuyOrPlaceFurniture(def));
            DrawerItemsWrap.Children.Add(card);
        }
    }

    private void BuildThemesAndExpansionDrawer()
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var fullRowWidth = Math.Max(390.0, tier.Width - 36.0);
        var curFloor = _layout.CurrentFloor;
        var curWall = _layout.GetEffectiveWallTheme(curFloor);
        var curFloorTheme = _layout.GetEffectiveFloorTheme(curFloor);

        // 1. Horizontal Tier Expansion (up to Tier 4 840x310) + Vertical Multi-Floor Construction (up to 3F)
        BuildExpansionAndFloorCards(fullRowWidth);

        // 2. Mix-and-Match Wall & Floor Theme Cards (independent per floor!)
        DrawerItemsWrap.Children.Add(BuildDrawerSectionLabel(
            $"{curFloor}F 墙纸与地板混搭 · 墙纸「{RoomCatalog.GetTheme(curWall).Name}」/ 地板「{RoomCatalog.GetTheme(curFloorTheme).Name}」",
            fullRowWidth));

        var usableW = Math.Max(360.0, fullRowWidth - 22.0);
        var cols = usableW >= 680 ? 3 : 2;
        var themeCardW = Math.Max(176.0, Math.Floor((usableW - 6.0 * cols - 4.0) / cols));
        foreach (var th in RoomCatalog.Themes)
        {
            var unlocked = _layout.IsThemeUnlocked(th.Id);
            var wallOn = string.Equals(curWall, th.Id, StringComparison.OrdinalIgnoreCase);
            var floorOn = string.Equals(curFloorTheme, th.Id, StringComparison.OrdinalIgnoreCase);
            var tc = BuildThemeMixCard(th, unlocked, wallOn, floorOn, curFloor);
            tc.Width = themeCardW;
            DrawerItemsWrap.Children.Add(tc);
        }

        // 3. Multi-Room Preset Slots (Save / Switch)
        DrawerItemsWrap.Children.Add(BuildDrawerSectionLabel(
            "房间预设方案",
            fullRowWidth));

        for (var slot = 0; slot < RoomLayout.DefaultPresetNames.Length; slot++)
        {
            var capturedSlot = slot;
            var preset = _layout.GetOrCreatePresetSlot(capturedSlot);
            var pc = BuildPresetCard(preset, capturedSlot);
            pc.Width = themeCardW;
            DrawerItemsWrap.Children.Add(pc);
        }
    }

    private static TextBlock BuildDrawerSectionLabel(string text, double width) => new()
    {
        Text = text,
        Width = width,
        FontSize = 9.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = SectionHeaderFg,
        Margin = new Thickness(2, 4, 0, 4)
    };

    private Border BuildThemeMixCard(RoomThemeDef th, bool unlocked, bool wallOn, bool floorOn, int targetFloor = 1)
    {
        var card = new Border
        {
            Width = 204,
            Background = CardBg,
            BorderBrush = (wallOn || floorOn) ? CardActiveBorder : CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 5, 6, 5),
            Margin = new Thickness(0, 0, 6, 6)
        };

        var root = new StackPanel();
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconBox = new Border
        {
            Width = 32, Height = 32, Background = MakeBrush("#F7EFE0"),
            BorderBrush = MakeBrush("#E6DAC0"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(2), Margin = new Thickness(0, 0, 6, 0)
        };
        var icon = LoadCachedAsset($"room/room_bg_{th.Id}_day_t1.png");
        if (icon is not null)
        {
            var img = new Image { Source = icon, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            iconBox.Child = img;
        }

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var statusSuffix = wallOn && floorOn ? " · 整套使用中" : (wallOn ? " · 墙纸中" : (floorOn ? " · 地板中" : ""));
        info.Children.Add(new TextBlock
        {
            Text = $"{th.Name}{statusSuffix}",
            FontSize = 10.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428"),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        info.Children.Add(new TextBlock
        {
            Text = unlocked ? "已解锁 · 支持墙纸/地板混搭" : $"解锁全套壁纸与地板需 {th.Price} 币",
            FontSize = 8.6, Foreground = MakeBrush("#8E826A"), TextTrimming = TextTrimming.CharacterEllipsis
        });

        Grid.SetColumn(iconBox, 0); Grid.SetColumn(info, 1);
        top.Children.Add(iconBox); top.Children.Add(info);
        root.Children.Add(top);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) };
        if (!unlocked)
        {
            actions.Children.Add(MakeCompactCardBtn($"{th.Price} 币解锁", () => ApplyThemeAction(
                () => _layout.TryBuyOrSwitchThemeForFloor(targetFloor, th.Id, _owner.Stats, out var m, out var b) ? (true, m, b) : (false, m, b))));
        }
        else
        {
            actions.Children.Add(MakeCompactCardBtn(wallOn ? "✓墙纸" : "换墙纸", () => ApplyThemeAction(
                () => _layout.TryBuyOrSwitchWallThemeForFloor(targetFloor, th.Id, _owner.Stats, out var m, out var b) ? (true, m, b) : (false, m, b)), !wallOn));
            actions.Children.Add(MakeCompactCardBtn(floorOn ? "✓地板" : "换地板", () => ApplyThemeAction(
                () => _layout.TryBuyOrSwitchFloorThemeForFloor(targetFloor, th.Id, _owner.Stats, out var m, out var b) ? (true, m, b) : (false, m, b)), !floorOn));
            actions.Children.Add(MakeCompactCardBtn("整套", () => ApplyThemeAction(
                () => _layout.TryBuyOrSwitchThemeForFloor(targetFloor, th.Id, _owner.Stats, out var m, out var b) ? (true, m, b) : (false, m, b)), !(wallOn && floorOn)));
        }
        root.Children.Add(actions);

        card.Child = root;
        return card;
    }

    private void ApplyThemeAction(Func<(bool Ok, string Msg, bool Bought)> action)
    {
        var snap = _layout.CaptureSnapshot();
        var (ok, msg, bought) = action();
        if (ok)
        {
            PushUndoSnapshot(snap);
            _owner.Stats.Save();
            _layout.Save();
            _owner.PlayRoomUiSfx(bought ? "sfx_buy" : "sfx_pet");
            UpdateBackdropAndGlow();
            UpdateHeaderAndCozyUi();
            RebuildDrawerUi();
            _owner.RefreshUiFromRoom();
            ShowRoomBubble(msg, 3.6);
        }
        else
        {
            ShowRoomBubble(msg, 3.4);
        }
    }

    private Border BuildPresetCard(RoomPreset preset, int slot)
    {
        var card = new Border
        {
            Width = 204,
            Background = CardBg,
            BorderBrush = preset.HasSavedData ? CardActiveBorder : CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(7, 5, 7, 5),
            Margin = new Thickness(0, 0, 6, 6)
        };

        var root = new StackPanel();
        root.Children.Add(new TextBlock
        {
            Text = $"预设 {slot + 1} · {preset.Name}",
            FontSize = 10.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428"),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var sub = preset.HasSavedData
            ? $"已存 {preset.Items.Count} 件 · 墙「{RoomCatalog.GetTheme(preset.WallThemeId).Name}」/地「{RoomCatalog.GetTheme(preset.FloorThemeId).Name}」"
            : "空槽位 · 点下方保存当前房间布置";
        root.Children.Add(new TextBlock
        {
            Text = sub,
            FontSize = 8.6, Foreground = MakeBrush("#8E826A"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 4)
        });

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.Add(MakeCompactCardBtn("保存当前", () =>
        {
            var saved = _layout.SavePreset(slot);
            _layout.Save();
            _owner.PlayRoomUiSfx("sfx_pet");
            RebuildDrawerUi();
            ShowRoomBubble($"已将当前小窝布局存入「{saved.Name}」（共 {saved.Items.Count} 件物品）～", 3.4);
        }));
        row.Children.Add(MakeCompactCardBtn("应用方案", () =>
        {
            var snap = _layout.CaptureSnapshot();
            if (_layout.TryApplyPreset(slot, _owner.Stats, out var msg,
                keepBed: _owner.IsSleepingForTest, keepDesk: _owner.IsWorkingForTest))
            {
                PushUndoSnapshot(snap);
                _layout.Save();
                _selectedUid = null;
                CancelActiveActivity();
                RebuildPlacedItemsCanvas();
                UpdateBackdropAndGlow();
                UpdateHeaderAndCozyUi();
                RebuildDrawerUi();
                _owner.PlayRoomUiSfx("sfx_pet");
                ShowRoomBubble(msg, 3.6);
            }
            else
            {
                ShowRoomBubble(msg, 3.2);
            }
        }, enabled: preset.HasSavedData));

        root.Children.Add(row);
        card.Child = root;
        return card;
    }

    private Button MakeCompactCardBtn(string label, Action onClick, bool enabled = true)
    {
        var btn = new Button
        {
            Content = label,
            Style = (Style)FindResource("RoomPillBtn"),
            Padding = new Thickness(5.5, 1.5, 5.5, 1.5),
            FontSize = 9.0,
            IsEnabled = enabled
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Border BuildDrawerCard(string title, string desc, BitmapSource? icon, bool highlight, bool enabled, string btnLabel, Action onClick, bool wide = false)
    {
        var card = new Border
        {
            Width = wide ? 204 : 196,
            Background = CardBg,
            BorderBrush = highlight ? CardActiveBorder : CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 5, 6, 5),
            Margin = new Thickness(0, 0, 6, 6)
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconBox = new Border
        {
            Width = 34, Height = 34, Background = MakeBrush("#F7EFE0"),
            BorderBrush = MakeBrush("#E6DAC0"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(2), Margin = new Thickness(0, 0, 6, 0)
        };
        if (icon is not null)
        {
            var img = new Image { Source = icon, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            iconBox.Child = img;
        }
        else
        {
            iconBox.Child = new TextBlock { Text = "?", FontWeight = FontWeights.Bold, Foreground = MakeBrush("#B8AA8E"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock { Text = title, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428"), TextTrimming = TextTrimming.CharacterEllipsis });
        info.Children.Add(new TextBlock { Text = desc, FontSize = 8.8, Foreground = MakeBrush("#8E826A"), TextWrapping = TextWrapping.Wrap, MaxHeight = 26, Margin = new Thickness(0, 1, 0, 0) });

        var btn = new Button
        {
            Content = btnLabel,
            Style = (Style)FindResource("RoomPillBtn"),
            Padding = new Thickness(6, 2, 6, 2),
            FontSize = 9.5,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = enabled
        };
        btn.Click += (_, _) => onClick();

        Grid.SetColumn(iconBox, 0); Grid.SetColumn(info, 1); Grid.SetColumn(btn, 2);
        g.Children.Add(iconBox); g.Children.Add(info); g.Children.Add(btn);
        card.Child = g;
        return card;
    }

    private void OnBuyOrPlaceFurniture(RoomItemDef def)
    {
        if (!_layout.IsFurnitureUnlocked(def.Id, _owner.Stats))
        {
            if (!_layout.TryBuyFurniture(def.Id, _owner.Stats, out var msg))
            {
                ShowRoomBubble(msg, 3.4);
                return;
            }
            _owner.Stats.Save();
            _layout.Save();
            _owner.PlayRoomUiSfx("sfx_buy");
            _owner.RefreshUiFromRoom();
            ShowRoomBubble(msg, 3.4);
        }

        if (def.Unique && _layout.IsItemPlaced(def.Id))
        {
            var existing = _layout.FindPlaced(def.Id);
            if (existing is not null)
            {
                _decorateMode = true;
                CancelActiveActivity(closeArcade: true);
                _selectedUid = existing.Uid;
                UpdateDecorateModeUi();
                ShowRoomBubble($"已选中房间内的「{def.Name}」，直接拖动即可换位！", 3.0);
            }
            return;
        }

        PlaceNewItemIntoRoom(def);
    }

    private void OnPlaceOrToggleSouvenir(string itemId, string name, bool unlocked)
    {
        if (!unlocked) { ShowRoomBubble("先去点击墙上的「探险地图板」出发收集这件纪念品吧～", 3.4); return; }

        var existing = _layout.FindPlaced(itemId);
        if (existing is not null)
        {
            PushUndoSnapshot();
            _layout.PlacedItems.Remove(existing);
            if (_selectedUid == existing.Uid) _selectedUid = null;
            _layout.Save();
            RebuildPlacedItemsCanvas();
            RebuildDrawerUi();
            ShowRoomBubble($"已将「{name}」收进仓库", 2.4);
            return;
        }

        var def = RoomCatalog.FindItem(itemId);
        if (def is not null) PlaceNewItemIntoRoom(def);
    }

    private void PlaceNewItemIntoRoom(RoomItemDef def)
    {
        if (string.Equals(def.Id, "room_door", StringComparison.OrdinalIgnoreCase) && _layout.CurrentFloor != 1)
        {
            ShowRoomBubble("原木入户门仅可摆放在 1F 哦～", 3.0);
            return;
        }
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var maxTotal = _layout.GetMaxTotalItems();
        if (_layout.PlacedItems.Count >= maxTotal)
        {
            ShowRoomBubble($"当前全楼最多摆放 {maxTotal} 件物品，可去「主题/扩建/楼层」扩建更大户型或新楼层哦～", 4.0);
            return;
        }

        PushUndoSnapshot();

        double px = (tier.Width - def.Width) / 2.0;
        double py = def.Layer switch
        {
            RoomLayer.Wall => 42.0,
            RoomLayer.Rug => tier.Height - def.Height - 16.0,
            RoomLayer.Surface => tier.FloorTopY - 40.0,
            _ => tier.Height - def.Height - 18.0
        };

        // If placing a surface ornament, auto-place onto the first available tabletop surface on this floor!
        if (def.Layer == RoomLayer.Surface)
        {
            var host = ActiveFloorItems.FirstOrDefault(h => RoomCatalog.FindItem(h.ItemId)?.HasSurface == true);
            if (host is not null)
            {
                var hDef = RoomCatalog.FindItem(host.ItemId)!;
                px = host.X + hDef.SurfacePadLeft + Random.Shared.Next(0, Math.Max(4, hDef.Width - hDef.SurfacePadLeft - hDef.SurfacePadRight - def.Width));
                py = host.Y + hDef.SurfaceOffsetY - def.Height;
            }
        }

        var (cx, cy) = RoomLayout.ClampItemPosition(def, px, py, tier);
        var placed = new PlacedRoomItem { ItemId = def.Id, X = cx, Y = cy, Floor = _layout.CurrentFloor, LightOn = true };
        _layout.PlacedItems.Add(placed);
        _layout.Save();

        _decorateMode = true;
        CancelActiveActivity(closeArcade: true);
        _selectedUid = placed.Uid;
        RebuildPlacedItemsCanvas();
        RebuildDrawerUi();
        _owner.PlayRoomUiSfx("sfx_pet");
        ShowRoomBubble($"已把「{def.Name}」摆进 {_layout.CurrentFloor}F 啦！拖动它放到你喜欢的位置吧～", 3.4);
    }

    private static void SetTabVisual(Button btn, bool active)
    {
        btn.Background = active ? TabActiveBg : Brushes.Transparent;
        btn.Foreground = active ? TabActiveFg : TabInactiveFg;
    }

    internal void PositionNearAnchor(double anchorCenterX, double anchorCenterY)
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var approxW = tier.Width + 40;
        var approxH = tier.Height + 70;
        var wa = SystemParameters.WorkArea;

        double x, y;
        if (_layout.HasWindowPosition)
        {
            x = _layout.WindowLeft!.Value;
            y = _layout.WindowTop!.Value;
        }
        else
        {
            x = anchorCenterX - approxW / 2.0;
            y = anchorCenterY - approxH / 2.0;
        }

        Left = Math.Clamp(x, wa.Left + 8, Math.Max(wa.Left + 8, wa.Right - approxW - 8));
        Top = Math.Clamp(y, wa.Top + 8, Math.Max(wa.Top + 8, wa.Bottom - approxH - 8));
    }

    private void ClampWindowToWorkArea()
    {
        if (!IsLoaded) return;
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        var w = ActualWidth > 10 ? ActualWidth : RoomStage.Width + 40;
        var h = ActualHeight > 10 ? ActualHeight : RoomStage.Height + 70;
        Left = Math.Clamp(Left, wa.Left + 6, Math.Max(wa.Left + 6, wa.Right - w - 6));
        Top = Math.Clamp(Top, wa.Top + 6, Math.Max(wa.Top + 6, wa.Bottom - h - 6));
    }

    private void SaveWindowPos()
    {
        if (!IsLoaded) return;
        _layout.WindowLeft = Left;
        _layout.WindowTop = Top;
        _layout.Save();
    }
}
