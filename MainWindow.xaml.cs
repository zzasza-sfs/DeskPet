using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow : Window
{
    private const int Pad = 20;
    private const int AlphaThreshold = 40;
    private static readonly TimeSpan EmoteDuration = TimeSpan.FromSeconds(1.8);
    private static readonly TimeSpan EmoteCrossfadeDuration = TimeSpan.FromMilliseconds(140);

    private sealed record MaskData(byte[] Data, int Width, int Height);
    private sealed record EmoteSet(List<BitmapImage> Frames, List<MaskData> Masks);

    private HwndSource? _source;
    private IntPtr _hwnd;

    private bool _dragging;
    private int _dragOffsetX, _dragOffsetY, _lastCursorX;
    private double _dragVelocity;
    private Native.POINT _pressPoint;
    private DateTime _dragPressedAt;
    private bool _fallArmedNotified;

    private readonly DispatcherTimer _watchdog;
    private readonly DispatcherTimer _statsTimer;
    private bool _hiddenByFullscreen;

    private int _idleW, _idleH;
    private MaskData? _mask;
    private bool _pixelHitTest = true;
    private bool _topmost = true;

    private EmoteSet? _idleSet3d, _workSet3d, _laughSet3d, _hungrySet3d, _sadSet3d;
    private EmoteSet? _idleSetPixel, _workSetPixel, _laughSetPixel, _hungrySetPixel, _sadSetPixel;
    private EmoteSet? _idleSet, _workSet, _laughSet, _hungrySet, _sadSet, _currentSet;

    private DispatcherTimer? _emoteTimer;
    private int _frameIndex, _crossfadeSeq;
    private bool _laughActive;
    private DateTime _laughUntil;

    private readonly PetStats _stats;
    private readonly PetAnimator _animator = new();
    private readonly AppSettings _settings;
    private readonly TrayIcon _tray = new();
    private readonly SoundFx _sfx = new();

    private bool _autoStart, _hiddenByUser, _trayVisible, _feeding;

    private double _lastFrame = -1, _frameAccumulator;
    private double FrameInterval => _settings.AnimationFps <= 0 ? double.MaxValue : 1.0 / _settings.AnimationFps;

    private double _appliedSx = 1, _appliedSy = 1, _appliedRot, _appliedOx, _appliedOy;
    private double _appliedWearRot, _appliedWearOx, _appliedWearOy;

    public MainWindow()
    {
        _stats = PetStats.Load();
        _settings = AppSettings.Load();
        _autoStart = AppSettings.IsAutoStartEnabled();

        InitializeComponent();

        LoadIdle();
        LoadEmoteSets();
        LoadTransitionAssets();
        LoadParticleAndPropAssets();
        LoadWearAndToyAssets();
        LoadV070ToyAssets();
        LoadV020Assets();
        LoadSleepAndWeatherAssets();
        LoadOpenRoomAssetsAndLayout();
        ApplyLayout();
        ApplySkin(_settings.PixelSkinEnabled, crossfade: false);

        var now = DateTime.Now;
        var checkedInToday = _stats.RecordCheckIn(now);
        var reunion = _stats.ApplyReunionBonus();
        // 退出软件后离线期间维持饱食/心情/健康状态条不衰减（避免每次开机打开桌宠状态都变差）
        _stats.PauseOfflineDecayOnResume(now);
        _stats.EnsureDailyQuest(now);
        _stats.EnsureDailyJournal(now);
        _stats.Save();

        RestorePosition();

        _watchdog = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _watchdog.Tick += (_, _) => SyncFullscreenState();

        _statsTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        _statsTimer.Tick += (_, _) => TickStats();

        InitMotionTimers();
        InitQuickDockTimers();
        InitGameplayTimers();
        InitExpeditionTimer();
        InitReminderTimer();
        InitSleepAndWeatherTimers();
        InitV080Systems();
        BuildShopItemsUi();
        SyncFocusEditorControls();
        _sfx.Init(AssetsDir, App.IsAutomatedTest);

        RefreshStatsUi();
        SyncMoodMotion();
        CheckCurfewScheduleOnStartup();
        SyncAccessoryVisual();
        SyncPropsVisibility();

        LocationChanged += (_, _) =>
        {
            if (MenuPopup.IsOpen) PositionMenuOnRight();
            if (BubblePopup.IsOpen) PositionBubble();
            if (QuickDockPopup.IsOpen) PositionQuickDock();
            if (ChatPopup.IsOpen) PositionChatBelowPet();
        };

        if (reunion > 0 && !_stats.ExpeditionActive) PlayEmote();
        PrepareIntroVisualIfNeeded();

        Loaded += (_, _) =>
        {
            var onboardingLine = App.IsAutomatedTest ? string.Empty : TriggerPublicBetaOnboardingIfNeeded();
            var greeting = !string.IsNullOrEmpty(onboardingLine)
                ? onboardingLine
                : (checkedInToday && _stats.StreakDays > 1
                    ? $"{PetLines.Pick(PetLines.Greeting)}！已经连续陪伴 {_stats.StreakDays} 天啦（签到 +10 金币）"
                    : PetLines.Pick(PetLines.Greeting));
            PlayIntroAnimationAsync(greeting);
        };
    }

    private void RestorePosition()
    {
        if (_settings.HasPosition)
        {
            Left = _settings.Left!.Value;
            Top = _settings.Top!.Value;
            if (IsPositionVisible()) return;
        }
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 24;
        Top = workArea.Bottom - Height - 24;
    }

    private bool IsPositionVisible()
    {
        const double margin = 80;
        var vl = SystemParameters.VirtualScreenLeft; var vt = SystemParameters.VirtualScreenTop;
        var vw = SystemParameters.VirtualScreenWidth; var vh = SystemParameters.VirtualScreenHeight;
        return Left + Width > vl + margin && Left < vl + vw - margin && Top + Height > vt + margin && Top < vt + vh - margin;
    }

    private static string FormatBytes(long bytes) =>
        bytes < 1024 ? $"{bytes} B" :
        bytes < 1024 * 1024 ? $"{bytes / 1024.0:F0} KB" :
        bytes < 1024L * 1024 * 1024 ? $"{bytes / (1024.0 * 1024):F1} MB" :
        $"{bytes / (1024.0 * 1024 * 1024):F2} GB";

    private static bool IsLateNight(DateTime now) => (now.Hour == 23 && now.Minute >= 30) || now.Hour < 5 || (now.Hour == 5 && now.Minute < 30);
    private static string AssetsDir => Path.Combine(AppContext.BaseDirectory, "Assets");

    private static BitmapImage LoadImage(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        image.EndInit();
        image.Freeze();
        return image;
    }

    internal bool HasPixelSkinAssets =>
        _idleSetPixel is not null && _workSetPixel is not null
        && _laughSetPixel is not null && _hungrySetPixel is not null && _sadSetPixel is not null;

    internal bool IsPixelSkinActive => _settings.PixelSkinEnabled && HasPixelSkinAssets;
    internal bool PixelSkinState => _settings.PixelSkinEnabled;

    internal void SetPixelSkinForTest(bool enabled)
    {
        _settings.PixelSkinEnabled = enabled;
        ApplySkin(enabled, crossfade: false);
    }

    private EmoteSet? LoadSingleSpriteSet(string path)
    {
        if (!File.Exists(path)) return null;
        var img = LoadImage(path);
        if (_idleW > 0 && (img.PixelWidth != _idleW || img.PixelHeight != _idleH)) return null;
        return new EmoteSet(new List<BitmapImage> { img }, new List<MaskData> { BuildMask(img) });
    }

    private void LoadIdle()
    {
        var path = Path.Combine(AssetsDir, "character.png");
        if (!File.Exists(path)) throw new FileNotFoundException($"缺少角色素材：{path}");
        var image = LoadImage(path);
        _idleW = image.PixelWidth; _idleH = image.PixelHeight;
        _idleSet3d = new EmoteSet(new List<BitmapImage> { image }, new List<MaskData> { BuildMask(image) });
        _workSet3d = LoadSingleSpriteSet(Path.Combine(AssetsDir, "character_work.png"));

        var pxDir = Path.Combine(AssetsDir, "pixel");
        _idleSetPixel = LoadSingleSpriteSet(Path.Combine(pxDir, "character.png"));
        _workSetPixel = LoadSingleSpriteSet(Path.Combine(pxDir, "character_work.png"));

        _idleSet = _idleSet3d;
        _workSet = _workSet3d;
        _currentSet = _idleSet;
        _mask = _idleSet.Masks[0];
    }

    private void LoadEmoteSets()
    {
        _laughSet3d = LoadEmoteSet("emote_laugh");
        _hungrySet3d = LoadEmoteSet("emote_hungry");
        _sadSet3d = LoadEmoteSet("emote_sad");

        _laughSetPixel = LoadEmoteSet(Path.Combine("pixel", "emote_laugh"));
        _hungrySetPixel = LoadEmoteSet(Path.Combine("pixel", "emote_hungry"));
        _sadSetPixel = LoadEmoteSet(Path.Combine("pixel", "emote_sad"));

        _laughSet = _laughSet3d;
        _hungrySet = _hungrySet3d;
        _sadSet = _sadSet3d;
    }

    private void ApplySkin(bool usePixel, bool crossfade)
    {
        var pixel = usePixel && HasPixelSkinAssets;
        _idleSet = pixel ? _idleSetPixel : _idleSet3d;
        _workSet = pixel ? _workSetPixel : _workSet3d;
        _laughSet = pixel ? _laughSetPixel : _laughSet3d;
        _hungrySet = pixel ? _hungrySetPixel : _hungrySet3d;
        _sadSet = pixel ? _sadSetPixel : _sadSet3d;

        var mode = pixel ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality;
        RenderOptions.SetBitmapScalingMode(PetImage, mode);
        RenderOptions.SetBitmapScalingMode(PetBlinkOverlay, mode);
        RenderOptions.SetBitmapScalingMode(PetImageOverlay, mode);

        ResetCoffeeBreakState();
        SyncSkinBlinkAndProps(pixel);

        _currentSet = ResolveEmote();
        _frameIndex = 0;
        ApplyCurrentFrame(crossfade);
        SyncAccessoryVisual(animate: false);
        SyncPropsVisibility();
    }

    private EmoteSet? LoadEmoteSet(string folder)
    {
        var dir = Path.Combine(AssetsDir, folder);
        if (!Directory.Exists(dir)) return null;

        var frames = new List<BitmapImage>();
        var masks = new List<MaskData>();
        foreach (var file in Directory.GetFiles(dir, "frame_*.png").OrderBy(f => f, StringComparer.Ordinal))
        {
            var bmp = LoadImage(file);
            if (bmp.PixelWidth != _idleW || bmp.PixelHeight != _idleH) continue;
            frames.Add(bmp);
            masks.Add(BuildMask(bmp));
        }
        return frames.Count == 0 ? null : new EmoteSet(frames, masks);
    }

    private static MaskData BuildMask(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var data = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(data, stride, 0);
        return new MaskData(data, converted.PixelWidth, converted.PixelHeight);
    }

    private void ApplyLayout()
    {
        PetImage.Source = _idleSet!.Frames[0]; PetImage.Width = _idleW; PetImage.Height = _idleH;
        PetImageOverlay.Source = null; PetImageOverlay.Opacity = 0; PetImageOverlay.Width = _idleW; PetImageOverlay.Height = _idleH;
        Stage.Width = _idleW; Stage.Height = _idleH;
        Body.Width = _idleW; Body.Height = _idleH;
        AccessoryLayer.Width = _idleW; AccessoryLayer.Height = _idleH;
        WearImage.Width = _idleW; WearImage.Height = _idleH + Pad;
        System.Windows.Controls.Canvas.SetTop(WearImage, -Pad);
        ApplyTransitionLayout();
        ApplyParticleAndPropLayout();
        Width = _idleW + Pad * 2;
        Height = _idleH + Pad * 2;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _source = PresentationSource.FromVisual(this) as HwndSource;
        if (_source is null) return;
        _hwnd = _source.Handle;

        var exStyle = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, new IntPtr(exStyle | Native.WS_EX_TOOLWINDOW));
        Native.TrySetRoundedCorners(_hwnd);

        _source.AddHook(WndProc);
        _trayVisible = _tray.Show(_hwnd, Path.Combine(AssetsDir, "app.ico"), "DeskPet 桌宠 v1.0.10");

        _watchdog.Start(); _statsTimer.Start(); EnsureEmoteTimer(); StartFrameLoop();
    }

    internal void PlayEmote()
    {
        if (_laughSet is null) return;
        _laughActive = true; _laughUntil = DateTime.Now + EmoteDuration;
        EnsureEmoteTimer(); RefreshEmote();
    }

    internal void EndEmote() { if (!_laughActive) return; _laughActive = false; RefreshEmote(); }

    private void EnsureEmoteTimer()
    {
        if (_emoteTimer is not null) { if (!_emoteTimer.IsEnabled) _emoteTimer.Start(); return; }
        _emoteTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(110) };
        _emoteTimer.Tick += (_, _) => RefreshEmote();
        _emoteTimer.Start();
    }

    private void RefreshEmote()
    {
        if (_transitionRunning) { SyncStandaloneTransitionSprite(); return; }
        if (_isSleeping) { ApplySleepSpriteFrame(); return; }
        if (_laughActive && DateTime.Now >= _laughUntil) _laughActive = false;
        var target = ResolveEmote();

        if (!ReferenceEquals(target, _currentSet))
        {
            _currentSet = target; _frameIndex = 0;
            ApplyCurrentFrame(crossfade: true); SyncMoodMotion(); SyncAccessoryVisual(animate: true);
            return;
        }

        SyncMoodMotion();
        if (target is not null && target.Frames.Count > 1) { _frameIndex = (_frameIndex + 1) % target.Frames.Count; ApplyCurrentFrame(false); }
    }

    private EmoteSet? ResolveEmote() =>
        _laughActive && _laughSet is not null ? _laughSet :
        _sadSet is not null && _stats.IsSadStatus ? _sadSet :
        _hungrySet is not null && _stats.Hunger < 15 ? _hungrySet :
        _isWorking && !_transitionRunning && _workSet is not null ? _workSet :
        _idleSet;

    /// <summary>
    /// Always returns a complete FULL-BODY standing sprite (never head-only sleep_00/01, never seated desk work_00/01).
    /// Used during all desktop transitions (startup portal, room door, exit beam, expedition portal),
    /// in-room walking/hopping/activities, outdoor garden idle, and lakeside tackle box preview!
    /// </summary>
    internal ImageSource? GetStandaloneFullBodySprite(bool preferSleepy = false)
    {
        if ((preferSleepy || _isSleeping) && IsPixelSkinActive && _sleepyAnimPixel is { Frames.Count: > 0 })
            return _sleepyAnimPixel.Frames[0];
        if (_laughActive && _laughSet is { Frames.Count: > 0 })
            return _laughSet.Frames[0];
        if (_stats.IsSadStatus && _sadSet is { Frames.Count: > 0 })
            return _sadSet.Frames[0];
        if (_stats.Hunger < 15 && _hungrySet is { Frames.Count: > 0 })
            return _hungrySet.Frames[0];
        return _idleSet is { Frames.Count: > 0 } ? _idleSet.Frames[0] : PetImage.Source;
    }

    /// <summary>Returns the bed-tucked sleeping head frame — used ONLY when rendered inside a visible bed + blanket!</summary>
    internal ImageSource? GetSleepBedHeadSprite()
    {
        EmoteSet? target = IsPixelSkinActive && _sleepAnimPixel is not null
            ? _sleepAnimPixel
            : (_sleepSet3d ?? _sleepAnimPixel);
        if (target is { Frames.Count: > 0 })
            return target.Frames[_sleepBreathIdx % target.Frames.Count];
        return GetStandaloneFullBodySprite(preferSleepy: true);
    }

    /// <summary>Returns the seated typing/sipping sprite — used ONLY when rendered behind a visible work desk!</summary>
    internal ImageSource? GetWorkDeskSeatedSprite()
    {
        if (IsPixelSkinActive)
        {
            if (_sipAnimActive)
            {
                var sipSet = GetActiveThemeSipSet();
                if (sipSet is { Frames.Count: > 0 })
                {
                    var fIdx = SipFrameTimeline[Math.Clamp(_sipStepIndex, 0, SipFrameTimeline.Length - 1)];
                    return sipSet.Frames[Math.Clamp(fIdx, 0, sipSet.Frames.Count - 1)];
                }
            }
            if (_workTapAnimPixel is { Frames.Count: > 0 })
                return _workTapAnimPixel.Frames[_qAnimIdx % _workTapAnimPixel.Frames.Count];
        }
        if (_workSet is { Frames.Count: > 0 })
            return _workSet.Frames[0];
        return GetStandaloneFullBodySprite();
    }

    private void SyncStandaloneTransitionSprite()
    {
        if (_transitionRunning)
        {
            // During ANY transition (startup portal, room door, exit beam, expedition), bed & desk props are hidden:
            // guarantee PetImage shows a FULL-BODY standing/sleepy sprite (never a floating sleep head or seated desk pose)!
            BitmapImage? bmp = null;
            MaskData? mask = null;
            if (_isSleeping && IsPixelSkinActive && _sleepyAnimPixel is { Frames.Count: > 0 })
            {
                bmp = _sleepyAnimPixel.Frames[0];
                mask = _sleepyAnimPixel.Masks[0];
            }
            else
            {
                var fullSet = ResolveEmote() ?? _idleSet;
                if (fullSet is { Frames.Count: > 0 })
                {
                    bmp = fullSet.Frames[0];
                    mask = fullSet.Masks[0];
                }
            }
            if (bmp is not null && !ReferenceEquals(PetImage.Source, bmp))
            {
                PetImageOverlay.BeginAnimation(OpacityProperty, null);
                PetImageOverlay.Opacity = 0;
                PetImageOverlay.Source = null;
                PetImage.Source = bmp;
                if (mask is not null) _mask = mask;
            }
            SyncAccessoryVisual(animate: false);
            return;
        }

        // Transition ended: restore proper contextual sprite in lockstep with visible bed / work desk props!
        if (_isSleeping && !_inOpenRoom)
        {
            ApplySleepSpriteFrame();
            SyncAccessoryVisual(animate: false);
            return;
        }
        var normalTarget = ResolveEmote();
        if (normalTarget is { Frames.Count: > 0 })
        {
            _currentSet = normalTarget;
            _frameIndex = 0;
            if (!ReferenceEquals(PetImage.Source, normalTarget.Frames[0]))
            {
                PetImage.Source = normalTarget.Frames[0];
                _mask = normalTarget.Masks[0];
            }
            SyncAccessoryVisual(animate: false);
        }
    }

    internal void SetTransitionRunningForTest(bool running)
    {
        _transitionRunning = running;
        SyncPropsVisibility();
    }

    internal bool IsCurrentDesktopSpriteCompositePartialForTest
    {
        get
        {
            var src = PetImage.Source;
            if (src is null) return false;
            if (_sleepAnimPixel is not null && _sleepAnimPixel.Frames.Any(f => ReferenceEquals(f, src))) return true;
            if (_sleepSet3d is not null && _sleepSet3d.Frames.Any(f => ReferenceEquals(f, src))) return true;
            if (_workSet is not null && _workSet.Frames.Any(f => ReferenceEquals(f, src))) return true;
            if (_workTapAnimPixel is not null && _workTapAnimPixel.Frames.Any(f => ReferenceEquals(f, src))) return true;
            foreach (var sip in _workSipByTheme.Values)
                if (sip.Frames.Any(f => ReferenceEquals(f, src))) return true;
            return false;
        }
    }

    private void ApplyCurrentFrame(bool crossfade = false)
    {
        if (_currentSet is null || _currentSet.Frames.Count == 0) return;
        var i = Math.Clamp(_frameIndex, 0, _currentSet.Frames.Count - 1);
        var prevSource = PetImage.Source;
        var nextSource = _currentSet.Frames[i];
        PetImage.Source = nextSource; _mask = _currentSet.Masks[i];

        if (!crossfade || !IsLoaded || prevSource is null || ReferenceEquals(prevSource, nextSource)) return;
        var seq = ++_crossfadeSeq;
        PetImageOverlay.BeginAnimation(OpacityProperty, null);
        PetImageOverlay.Source = prevSource; PetImageOverlay.Opacity = 1.0;

        var fade = new DoubleAnimation(1.0, 0.0, new Duration(EmoteCrossfadeDuration)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => { if (seq == _crossfadeSeq) { PetImageOverlay.Opacity = 0; PetImageOverlay.Source = null; } };
        PetImageOverlay.BeginAnimation(OpacityProperty, fade);
        _animator.PulseEmoteSwitch();
    }

    private void StartFrameLoop() { _lastFrame = -1; CompositionTarget.Rendering -= OnFrame; CompositionTarget.Rendering += OnFrame; }
    private void StopFrameLoop() => CompositionTarget.Rendering -= OnFrame;

    private void OnFrame(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs args) return;
        var now = args.RenderingTime.TotalSeconds;
        if (_lastFrame < 0) { _lastFrame = now; return; }
        var dt = now - _lastFrame; _lastFrame = now;
        if (dt <= 0) return;

        _frameAccumulator += dt;
        if (_frameAccumulator < FrameInterval) return;
        var step = Math.Min(_frameAccumulator, 0.1);
        _frameAccumulator = 0;

        TickDizzyExpiry();
        TickDragHold();
        UpdateMusicDance(step);
        UpdateMouseGaze(step);

        _animator.Update(step);
        UpdateWalk(step);
        UpdateFall(step);
        UpdateWindowPerch();
        UpdateToyBallInteraction(step);
        UpdateV070ToysAndTheater(step);
        UpdateSleepAndWindowFrame(step);
        UpdateV020Frame(step);
        UpdateParticlesBlinkAndProps(step);
        ApplyTransforms();
    }

    private void ApplyTransforms()
    {
        if (_isSleeping)
        {
            if (Math.Abs(1.0 - _appliedSx) > 1e-4) { PetScale.ScaleX = 1.0; _appliedSx = 1.0; }
            if (Math.Abs(1.0 - _appliedSy) > 1e-4) { PetScale.ScaleY = 1.0; _appliedSy = 1.0; }
            if (Math.Abs(_appliedRot) > 1e-3) { PetRotate.Angle = 0; _appliedRot = 0; }
            if (Math.Abs(_appliedOx) > 1e-3) { PetOffset.X = 0; _appliedOx = 0; }
            if (Math.Abs(_appliedOy) > 1e-3) { PetOffset.Y = 0; _appliedOy = 0; }
            if (Math.Abs(_appliedWearRot) > 1e-3) { WearRotate.Angle = 0; _appliedWearRot = 0; }
            if (Math.Abs(_appliedWearOx) > 1e-3) { WearOffset.X = 0; _appliedWearOx = 0; }
            if (Math.Abs(_appliedWearOy) > 1e-3) { WearOffset.Y = 0; _appliedWearOy = 0; }
            return;
        }
        var targetSx = _animator.ScaleX * _facing;
        if (Math.Abs(targetSx - _appliedSx) > 1e-4) { PetScale.ScaleX = targetSx; _appliedSx = targetSx; }
        if (Math.Abs(_animator.ScaleY - _appliedSy) > 1e-4) { PetScale.ScaleY = _animator.ScaleY; _appliedSy = _animator.ScaleY; }
        if (Math.Abs(_animator.Rotate - _appliedRot) > 1e-3) { PetRotate.Angle = _animator.Rotate; _appliedRot = _animator.Rotate; }
        if (Math.Abs(_animator.OffsetX - _appliedOx) > 1e-3) { PetOffset.X = _animator.OffsetX; _appliedOx = _animator.OffsetX; }
        if (Math.Abs(_animator.OffsetY - _appliedOy) > 1e-3) { PetOffset.Y = _animator.OffsetY; _appliedOy = _animator.OffsetY; }

        var pivotX = IsPixelSkinActive ? 76.0 : 70.0;
        var pivotY = IsPixelSkinActive ? 66.0 : 32.0;
        if (Math.Abs(WearRotate.CenterX - pivotX) > 0.5) WearRotate.CenterX = pivotX;
        if (Math.Abs(WearRotate.CenterY - pivotY) > 0.5) WearRotate.CenterY = pivotY;

        var targetWearRot = _animator.WearAngle;
        var targetWearOx = _animator.WearOffsetX;
        var targetWearOy = _animator.WearOffsetY + _pixelAnimHeadOffsetY;
        if (Math.Abs(targetWearRot - _appliedWearRot) > 1e-3) { WearRotate.Angle = targetWearRot; UmbrellaRotate.Angle = targetWearRot * 0.7; _appliedWearRot = targetWearRot; }
        if (Math.Abs(targetWearOx - _appliedWearOx) > 1e-3) { WearOffset.X = targetWearOx; UmbrellaOffset.X = targetWearOx; _appliedWearOx = targetWearOx; }
        if (Math.Abs(targetWearOy - _appliedWearOy) > 1e-3) { WearOffset.Y = targetWearOy; UmbrellaOffset.Y = targetWearOy; _appliedWearOy = targetWearOy; }
    }

    private Native.RECT GetCurrentMonitorWorkArea()
    {
        var monitor = Native.MonitorFromWindow(_hwnd, Native.MONITOR_DEFAULTTONEAREST);
        var info = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
        if (monitor != IntPtr.Zero && Native.GetMonitorInfo(monitor, ref info)) return info.rcWork;
        Native.GetWindowRect(_hwnd, out var fallback);
        return fallback;
    }

    private Rect GetCurrentMonitorWorkAreaDip()
    {
        if (_hwnd == IntPtr.Zero) return SystemParameters.WorkArea;
        var rc = GetCurrentMonitorWorkArea();
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Rect(rc.Left / dpi.DpiScaleX, rc.Top / dpi.DpiScaleY, Math.Max(1.0, (rc.Right - rc.Left) / dpi.DpiScaleX), Math.Max(1.0, (rc.Bottom - rc.Top) / dpi.DpiScaleY));
    }

    private Point GetCurrentWindowTopLeftDip()
    {
        if (_hwnd != IntPtr.Zero && Native.GetWindowRect(_hwnd, out var rect))
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Point(rect.Left / dpi.DpiScaleX, rect.Top / dpi.DpiScaleY);
        }
        return new Point(Left, Top);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == TrayIcon.CallbackMessage)
        {
            var evt = (int)(lParam.ToInt64() & 0xFFFF);
            if (evt == 0x0202) ToggleWindowFromTray();
            else if (evt == 0x0205) ShowMenuAtCursor();
            handled = true;
            return IntPtr.Zero;
        }
        if (msg != Native.WM_NCHITTEST) return IntPtr.Zero;

        var packed = lParam.ToInt64();
        if (!IsPetAt(new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF))))
        {
            handled = true;
            return new IntPtr(Native.HTTRANSPARENT);
        }
        return IntPtr.Zero;
    }

    private bool IsPetAt(Point screenPoint)
    {
        if (_stats.ExpeditionActive)
        {
            var doorLocal = IntroDoorImage.PointFromScreen(screenPoint);
            return doorLocal.X >= 14 && doorLocal.Y >= 14 && doorLocal.X <= IntroDoorImage.ActualWidth - 14 && doorLocal.Y <= IntroDoorImage.ActualHeight - 10;
        }

        var local = PetImage.PointFromScreen(screenPoint);
        if (local.X < 0 || local.Y < 0 || local.X >= PetImage.ActualWidth || local.Y >= PetImage.ActualHeight) return false;
        if (_isSleeping)
        {
            if (local.X >= 2 && local.X <= 177 && local.Y >= 12 && local.Y <= 198) return true;
        }
        if (!_pixelHitTest) return true;

        var mask = _mask;
        if (mask is null || mask.Width == 0) return false;
        var scale = mask.Width / PetImage.ActualWidth;
        var px = (int)(local.X * scale); var py = (int)(local.Y * scale);
        return px >= 0 && py >= 0 && px < mask.Width && py < mask.Height && mask.Data[(py * mask.Width + px) * 4 + 3] > AlphaThreshold;
    }

    private void SyncPositionFromNative()
    {
        if (_hwnd == IntPtr.Zero) return;
        Native.GetWindowRect(_hwnd, out var rect);
        var dpi = VisualTreeHelper.GetDpi(this);
        var left = rect.Left / dpi.DpiScaleX; var top = rect.Top / dpi.DpiScaleY;
        if (Math.Abs(Left - left) > 0.5) Left = left;
        if (Math.Abs(Top - top) > 0.5) Top = top;
    }

    private void OnDragEnter(object sender, DragEventArgs e) => HandleDragOver(e);
    private void OnDragOver(object sender, DragEventArgs e) => HandleDragOver(e);

    private void HandleDragOver(DragEventArgs e)
    {
        var ok = !_stats.ExpeditionActive && e.Data.GetDataPresent(DataFormats.FileDrop) && IsCursorOverPet(e);
        e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
        _animator.SetHover(ok);
        if (ok) HideQuickDock();
    }

    private void OnDragLeave(object sender, DragEventArgs e) { _animator.SetHover(false); e.Handled = true; }

    private void OnDrop(object sender, DragEventArgs e)
    {
        _animator.SetHover(false); e.Handled = true;
        if (_stats.ExpeditionActive) return;
        if (_action == PetAction.Fall) EndFall();
        if (!IsCursorOverPet(e)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;

        if (_feeding) { MessageBox.Show("上一批还在处理，请稍等一下。", "投喂中", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        _animator.PulseClick();
        _ = FeedAsync(files);
    }

    private async Task FeedAsync(string[] files)
    {
        _feeding = true;
        try
        {
            var result = await RecycleBin.ProcessAsync(files);
            if (!result.Success) { MessageBox.Show(result.Message, "投喂失败", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            var flavor = RecycleBin.Classify(files, result.Bytes);
            var prevLevel = _stats.BondLevel;
            var gain = _stats.Feed(files.Length, RecycleBin.GetFlavorMultiplier(flavor));
            var coinBonus = Math.Clamp(files.Length * 2, 2, 10);
            _stats.EarnCoins(coinBonus);
            _stats.RegisterCleanup(files.Length, result.Bytes);
            _stats.RegisterInteraction(false);
            _stats.AddBond(files.Length * 2);
            var questDone = _stats.AdvanceQuest(QuestKind.Feed, files.Length);
            _stats.Save();

            TriggerEatAnimation(1.8); _animator.PulseFeed(); PlayEmote(); _sfx.PlayLaugh(_settings.SoundEnabled);
            SpawnParticle(ParticleKind.Star, 2); SpawnParticle(ParticleKind.Coin, 1);
            RefreshStatsUi();

            var unlocked = _stats.GetNewlyUnlockedAccessory(prevLevel);
            ShowBubble(unlocked is not null
                ? $"亲密度升级 Lv.{_stats.BondLevel}！解锁新像素头饰「{unlocked.Label}」，快去衣橱戴上吧～"
                : $"{PetLines.Pick(PetLines.PoolForFlavor(flavor))}（{RecycleBin.GetFlavorLabel(flavor)} +{gain} · +{coinBonus}币）", unlocked is not null ? 5.0 : 4.0);
            if (questDone) OnQuestCompleted();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "投喂失败", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { _feeding = false; }
    }

    private bool IsCursorOverPet(DragEventArgs e) => IsLoaded && IsPetAt(PointToScreen(e.GetPosition(this)));

    private void TickStats()
    {
        var now = DateTime.Now;
        _stats.RecordCheckIn(now);
        if (_isSleeping)
            TickSleepHealthMinute();
        else if ((now - _stats.LastUpdate).TotalMinutes > 5.0)
            _stats.PauseOfflineDecayOnResume(now); // 电脑休眠/合盖唤醒后同样维持状态条不暴跌
        else
            _stats.ApplyDecay(now);
        _stats.EnsureDailyQuest(now); _stats.EnsureDailyJournal(now);
        CheckCurfewScheduleTick();
        string? fgProc = null;
        if (!App.IsAutomatedTest && Native.TryGetForegroundWindowInfo(_hwnd, out var pName, out _)) fgProc = pName;
        _stats.RecordHabitMinute(fgProc, _isMusicDancing);
        var questDone = IsVisible && !_hiddenByUser && _stats.AdvanceQuest(QuestKind.Stay);

        if (!_stats.ExpeditionActive)
        {
            if (_stats.Hunger < 20) TrySay(PetLines.Hungry, 300);
            else if (_stats.Mood < 30) TrySay(PetLines.Sad, 300);
            else TickCareReminders(now);
        }

        _stats.Save(); RefreshStatsUi(); SyncMoodMotion();
        if (questDone) OnQuestCompleted();
    }

    private void OnQuestCompleted()
    {
        _animator.PulseFeed(); PlayEmote(); _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
        SpawnParticle(ParticleKind.Coin, 2); SpawnParticle(ParticleKind.Star, 2);
        _stats.Save(); RefreshStatsUi();
        ShowBubble($"{PetLines.Pick(PetLines.QuestDone)}（额外 +15 金币）", 4.0);
    }

    private void SyncFullscreenState()
    {
        var activeHwnd = (_inOpenRoom && _roomWindow is not null && _roomWindow.RoomHandle != IntPtr.Zero)
            ? _roomWindow.RoomHandle
            : _hwnd;
        var shouldHide = _settings.HideOnFullscreen && Native.IsTrueFullscreenAppOnMonitor(activeHwnd);

        if (shouldHide && !_hiddenByFullscreen)
        {
            _hiddenByFullscreen = true; HideAllPopups(); StopFrameLoop(); _emoteTimer?.Stop();
            if (_inOpenRoom && _roomWindow is not null) { _roomWindow.SuspendBgmForExit(); _roomWindow.Hide(); }
            else Hide();
        }
        else if (!shouldHide && _hiddenByFullscreen && !_hiddenByUser)
        {
            _hiddenByFullscreen = false;
            if (_inOpenRoom && _roomWindow is not null)
            {
                if (!App.IsAutomatedTest && IsVisible) Hide();
                _roomWindow.ResumeBgmOnEnter();
                _roomWindow.Show();
                _roomWindow.SyncVisualsFromOwner();
            }
            else Show();
            EnsureEmoteTimer(); StartFrameLoop();
        }
    }

    private void OnExit(object sender, RoutedEventArgs e) => PlayExitAnimationAndShutdown();

    protected override void OnClosed(EventArgs e)
    {
        _introCts?.Cancel(); _introCts?.Dispose(); _introCts = null;
        HideAllPopups(); StopLaserChaseMode(silent: true); DismissToyBall(); DisposeV080Systems(); CloseOpenRoomOnShutdown(); StopFrameLoop();
        _watchdog?.Stop(); _statsTimer?.Stop(); StopMotionTimers(); StopQuickDockTimers();
        StopGameplayTimers(); StopExpeditionTimer(); StopReminderTimer();
        _bubbleTimer?.Stop(); _typewriterTimer?.Stop(); _galTypeTimer?.Stop(); _emoteTimer?.Stop();

        if (_settings is not null) { _settings.Left = Left; _settings.Top = Top; _settings.Save(); }
        _audioMeter.Dispose(); _sfx.Dispose(); _tray.Dispose();
        _stats?.Save(); _source?.RemoveHook(WndProc);

        if (App.WriteCloseFlag)
        {
            try { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "closed.flag"), $"{DateTime.Now:O} closed"); } catch { }
        }
        base.OnClosed(e);
    }

    // =========================================================================
    // 内部测试与渲染导出接口
    // =========================================================================
    internal PetStats Stats => _stats;
    internal PetAnimator Animator => _animator;
    internal IntPtr Handle => _hwnd;
    internal int EmoteFrameCount => _laughSet?.Frames.Count ?? 0;
    internal bool IsEmoteActive => _laughActive;
    internal bool GravityDropState => _settings.GravityDropEnabled;
    internal bool QuickDockState => _settings.QuickDockEnabled;
    internal bool WindowAwarenessState => _settings.WindowAwarenessEnabled;
    internal bool WindowPerchState => _settings.WindowPerchEnabled;
    internal bool MusicDanceState => _settings.MusicDanceEnabled;
    internal bool CareReminderState => _settings.CareReminderEnabled;
    internal bool SoundEnabledState => _settings.SoundEnabled;
    internal bool HasLaughAudioAsset => _sfx.HasLaughAudio;
    internal int LoadedWavSfxCount => _sfx.LoadedWavCount;
    internal bool HasWorkSprite => _workSet is not null;
    internal bool TopmostState => _topmost;
    internal bool HideOnFullscreenState => _settings.HideOnFullscreen;
    internal bool PixelHitState => _pixelHitTest;
    internal bool TrayVisible => _trayVisible;
    internal bool IsSettingsOpen => SettingsPopup.IsOpen;
    internal bool IsChatOpen => ChatPopup.IsOpen;
    internal bool IsShopOpen => ShopPopup.IsOpen;
    internal bool IsFocusPopupOpen => FocusPopup.IsOpen;
    internal bool IsBubbleOpen => BubblePopup.IsOpen;
    internal bool IsFocusActiveForTest => _focusPhase != FocusPhase.Off;
    internal bool IsWorkingForTest => _isWorking;
    internal int FocusMinutesSettingForTest => _settings.FocusDurationMinutes;
    internal string ActiveAccessoryForTest => _stats.ActiveAccessory;
    internal string BubbleTextForTest => _bubbleFullText;
    internal string CurrentFpsTextForTest => FpsValue.Text;
    internal string ActionName => _action.ToString();
    internal int Facing => _facing;
    internal int ChatHistoryCountForTest => _chatHistory.Count;
    internal bool ApiKeyVisibleForTest => _showApiKey;

    internal FrameworkElement? MenuContent => MenuPopup.Child as FrameworkElement;
    internal FrameworkElement? SettingsContent => SettingsPopup.Child as FrameworkElement;
    internal FrameworkElement? ChatContent => ChatPopup.Child as FrameworkElement;
    internal FrameworkElement? ShopContent => ShopPopup.Child as FrameworkElement;
    internal FrameworkElement? FocusContent => FocusPopup.Child as FrameworkElement;

    internal int WindowLeftPx { get { Native.GetWindowRect(_hwnd, out var rect); return rect.Left; } }
    internal string CurrentEmoteName => ReferenceEquals(_currentSet, _sadSet) ? "sad" : ReferenceEquals(_currentSet, _hungrySet) ? "hungry" : ReferenceEquals(_currentSet, _laughSet) ? "laugh" : "idle";
    private string CurrentPoseKey => ReferenceEquals(_currentSet, _sadSet) ? "sad" : ReferenceEquals(_currentSet, _hungrySet) ? "hungry" : ReferenceEquals(_currentSet, _laughSet) ? "laugh" : ReferenceEquals(_currentSet, _workSet) ? "work" : "idle";

    internal string MenuPlacementInfo
    {
        get
        {
            var child = MenuPopup.Child as FrameworkElement;
            var ds = child?.DesiredSize ?? default; var m = child?.Margin ?? default; var wa = SystemParameters.WorkArea;
            return $"{MenuPopup.Placement} x={MenuPopup.HorizontalOffset:F0} y={MenuPopup.VerticalOffset:F0} desired={ds.Width:F0}x{ds.Height:F0} margin={m.Left:F0},{m.Top:F0} workarea={wa.Width:F0}x{wa.Height:F0} right={wa.Right:F0}";
        }
    }

    internal bool IsPetAtScreen(Point screenPoint) => IsPetAt(screenPoint);
    internal bool HasToolWindowStyle() => _hwnd != IntPtr.Zero && (Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_TOOLWINDOW) != 0;
    internal bool HasTopmostStyle() => _hwnd != IntPtr.Zero && (Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64() & 0x00000008) != 0;

    internal void SetPixelHitTest(bool enabled) => _pixelHitTest = enabled;
    internal void ToggleTopmostForTest() => OnToggleTopmost(this, new RoutedEventArgs());
    internal void ToggleHideOnFullscreenForTest() => OnToggleHideOnFullscreen(this, new RoutedEventArgs());
    internal void TogglePixelHitForTest() => OnTogglePixelHitTest(this, new RoutedEventArgs());
    internal void ToggleGravityDropForTest() => OnToggleGravityDrop(this, new RoutedEventArgs());
    internal void ToggleQuickDockForTest() => OnToggleQuickDock(this, new RoutedEventArgs());
    internal void ToggleSoundForTest() => OnToggleSound(this, new RoutedEventArgs());
    internal void ToggleWindowPerchForTest() => OnToggleWindowPerch(this, new RoutedEventArgs());
    internal void ToggleMusicDanceForTest() => OnToggleMusicDance(this, new RoutedEventArgs());
    internal void ToggleApiKeyVisibilityForTest() => OnToggleApiKeyVisibility(this, new RoutedEventArgs());
    internal void ToggleFocusForTest() => ToggleFocusMode();
    internal void ToggleWorkForTest() => ToggleWorkMode();
    internal void SetFocusDurationForTest(int minutes) => ApplyFocusDurationMinutes(minutes);

    internal void MoveWindowForTest(int x, int y) => Native.SetWindowPos(_hwnd, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    internal void SyncPositionForTest() => SyncPositionFromNative();
    internal void RequestExitForTest() => OnExit(this, new RoutedEventArgs());
    internal void OpenSettingsForTest() => OnOpenSettings(this, new RoutedEventArgs());
    internal void CloseSettingsForTest() => OnCloseSettings(this, new RoutedEventArgs());
    internal void OpenChatForTest() => OpenChatPanel();
    internal void CloseChatForTest() => OnChatClose(this, new RoutedEventArgs());
    internal void OpenShopForTest() => OpenShopPanel();
    internal void CloseShopForTest() => OnCloseShop(this, new RoutedEventArgs());
    internal void OpenFocusForTest() => OpenFocusPanel();
    internal void CloseFocusForTest() => OnCloseFocusPopup(this, new RoutedEventArgs());
    internal void ShowBubbleForTest(string text) => ShowBubble(text, 2.0, animateTypewriter: false);
    internal void StartWalkForTest(int targetPx) => BeginWalk(targetPx);
    internal void TickWalkForTest(double dt) => UpdateWalk(dt);
    internal void AddChatHistoryForTest(bool isUser, string text) => AppendChatEntry(isUser, text);
    internal void ClearChatHistoryForTest() => ClearChatHistory();

    internal void OpenMenuForTest() { RefreshStatsUi(); SyncSettingsFlags(); PositionMenuOnRight(); MenuPopup.IsOpen = true; }
    internal void FinishEmoteTransitionForTest() { _crossfadeSeq++; PetImageOverlay.BeginAnimation(OpacityProperty, null); PetImageOverlay.Opacity = 0; PetImageOverlay.Source = null; }
    internal void SetStatsForTest(double hunger, double mood) { _stats.Hunger = hunger; _stats.Mood = mood; RefreshEmote(); SyncAccessoryVisual(animate: false); }
}
