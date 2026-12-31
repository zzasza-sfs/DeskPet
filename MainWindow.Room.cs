using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace DeskPet;

internal enum RoomWalkMood { Happy, Normal, Hungry, Sad, Sleepy, Music }

public partial class MainWindow
{
    private readonly BitmapImage?[] _roomDoorImgs = new BitmapImage?[3];
    private RoomLayout _roomLayout = null!;
    private RoomWindow? _roomWindow;
    private bool _inOpenRoom;
    private bool _roomTransitioning;
    private double _cozyWageRemainder;
    private double _roomMusicPollClock;
    private double _roomMusicActiveSec;
    private double _roomMusicSilentSec;
    private double _roomMusicSmooth;
    private float? _testRoomMusicPeakOverride;

    internal bool HasRoomDoorAssets => _roomDoorImgs[0] is not null && _roomDoorImgs[1] is not null && _roomDoorImgs[2] is not null;
    internal bool IsInOpenRoomForTest => _inOpenRoom && _roomWindow is not null;
    internal RoomLayout RoomLayoutForTest => _roomLayout;
    internal RoomWindow? RoomWindowForTest => _roomWindow;
    internal bool IsRoomMusicActive { get; private set; }
    internal double RoomMusicBeatLevel { get; private set; }

    internal void SetRoomMusicPeakOverrideForTest(float? peak)
    {
        _testRoomMusicPeakOverride = peak;
        if (peak is null)
        {
            _roomMusicActiveSec = 0;
            _roomMusicSilentSec = 0;
            _roomMusicSmooth = 0;
            IsRoomMusicActive = false;
            RoomMusicBeatLevel = 0;
        }
    }

    internal void PollMusicForRoom(double dt)
    {
        if (!_settings.MusicDanceEnabled || _stats.ExpeditionActive || _isSleeping || _stats.SuppressesMusicDance)
        {
            IsRoomMusicActive = false;
            RoomMusicBeatLevel = 0;
            _roomMusicActiveSec = 0;
            _roomMusicSilentSec = 0;
            return;
        }

        if (App.IsAutomatedTest && _testRoomMusicPeakOverride is null)
        {
            IsRoomMusicActive = false;
            RoomMusicBeatLevel = 0;
            return;
        }

        // Prevent DeskPet's own room BGM from triggering system-audio loopback gramophone dancing
        if (_roomWindow is { IsBgmAudibleForOwner: true } && _testRoomMusicPeakOverride is null)
        {
            IsRoomMusicActive = false;
            RoomMusicBeatLevel = 0;
            _roomMusicActiveSec = 0;
            _roomMusicSilentSec = 0;
            return;
        }

        _roomMusicPollClock += dt;
        if (_roomMusicPollClock < 0.07) return;
        var pollDt = _roomMusicPollClock;
        _roomMusicPollClock = 0;

        var peak = _testRoomMusicPeakOverride ?? _audioMeter.GetPeakLevel();
        _roomMusicSmooth = _roomMusicSmooth * 0.52 + peak * 0.48;

        if (peak >= 0.030f)
        {
            _roomMusicActiveSec += pollDt;
            _roomMusicSilentSec = 0;
            if (!IsRoomMusicActive && _roomMusicActiveSec >= 0.45)
                IsRoomMusicActive = true;
        }
        else if (peak <= 0.014f)
        {
            _roomMusicSilentSec += pollDt;
            _roomMusicActiveSec = Math.Max(0, _roomMusicActiveSec - pollDt * 0.5);
            if (IsRoomMusicActive && _roomMusicSilentSec >= 1.8)
            {
                IsRoomMusicActive = false;
                RoomMusicBeatLevel = 0;
            }
        }

        RoomMusicBeatLevel = IsRoomMusicActive ? Math.Clamp(_roomMusicSmooth * 2.2, 0.25, 1.0) : 0;
    }

    internal int LoadedRoomAssetCount
    {
        get
        {
            var count = 0;
            var roomDir = Path.Combine(AssetsDir, "room");
            if (Directory.Exists(roomDir))
                count = Directory.GetFiles(roomDir, "*.png").Length;
            return count;
        }
    }

    private void LoadOpenRoomAssetsAndLayout()
    {
        _roomLayout = RoomLayout.Load();
        var fxDir = Path.Combine(AssetsDir, "fx");
        for (var i = 0; i < 3; i++)
            _roomDoorImgs[i] = TryLoadFxImage(Path.Combine(fxDir, $"room_door_{i}.png"));
    }

    internal RoomCozySummary GetCurrentRoomCozy() => _roomLayout.ComputeCozy(_stats);

    internal RoomClimateSnapshot GetCurrentRoomClimate() =>
        RoomClimateEngine.Compute(
            _roomLayout,
            WeatherService.ResolveTimePhase(DateTime.Now),
            ResolveEffectiveWeather(),
            _focusPhase == FocusPhase.Work);

    internal WeatherKind GetCurrentWeatherKind() => ResolveEffectiveWeather();
    internal DayTimePhase GetCurrentDayTimePhase() => WeatherService.ResolveTimePhase(DateTime.Now);
    internal SeasonKind GetCurrentSeason() => WeatherService.ResolveSeason(DateTime.Now);

    private void OnOpenRoomFromMenu(object sender, RoutedEventArgs e)
    {
        CloseMenu();
        _ = EnterOpenRoomAsync(autoSleepOnEnter: false);
    }

    private void OnQuickDockOpenRoom(object sender, RoutedEventArgs e)
    {
        HideQuickDock();
        _ = EnterOpenRoomAsync(autoSleepOnEnter: false);
    }

    internal async Task EnterOpenRoomAsync(bool autoSleepOnEnter = false, bool autoWorkOnEnter = false)
    {
        if (_roomTransitioning || _isExiting) return;
        StopLaserChaseMode(silent: true);
        if (_stats.ExpeditionActive)
        {
            ShowBubble("我正在像素门外探险呢，等回来再开门回小窝吧～", 3.4);
            return;
        }

        if (_inOpenRoom && _roomWindow is not null)
        {
            if (autoSleepOnEnter && !_isSleeping)
            {
                _roomLayout.EnsureEssentialItem("bed");
                _roomWindow.ApplyTierSizeAndRebuild();
                if (App.IsAutomatedTest) EnterSleepMode(IsCurfewSleepTime(DateTime.Now), silent: false);
                else _roomWindow.BeginWalkToBedTransition(IsCurfewSleepTime(DateTime.Now));
            }
            else if (autoWorkOnEnter && !_isWorking)
            {
                _roomLayout.EnsureEssentialItem("work_desk");
                _roomWindow.ApplyTierSizeAndRebuild();
                if (App.IsAutomatedTest) StartWorking();
                else _roomWindow.BeginWalkToDeskTransition();
            }
            _roomWindow.Show();
            _roomWindow.Activate();
            _roomWindow.SyncVisualsFromOwner();
            return;
        }

        _roomTransitioning = true;
        HideAllPopups();
        if (_action == PetAction.Walk) EndWalk(arrived: false);
        if (_action == PetAction.Fall) EndFall(landed: false);
        if (_perchHwnd != IntPtr.Zero) LeaveWindowPerch(startFall: false);
        DismissToyBall();

        var anchorPos = GetCurrentWindowTopLeftDip();
        var anchorCx = anchorPos.X + Width / 2.0;
        var anchorCy = anchorPos.Y + Height / 2.0;

        try
        {
            // Step 1: Play dedicated 3-frame Warm Wooden Bedroom Door Opening Animation on Desktop!
            if (!App.IsAutomatedTest && _settings.TransitionFxEnabled && HasRoomDoorAssets && IsVisible)
            {
                _transitionRunning = true;
                SyncPropsVisibility();
                _sfx.PlayWav("sfx_door", _settings.SoundEnabled);

                var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };
                var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };
                var inEase = new CubicEase { EasingMode = EasingMode.EaseIn };

                IntroDoorImage.Source = _roomDoorImgs[0];
                IntroDoorImage.Opacity = 0;
                IntroDoorScale.ScaleX = 0.28;
                IntroDoorScale.ScaleY = 0.28;
                IntroDoorOffset.Y = 12;
                IntroDoorImage.Visibility = Visibility.Visible;

                AnimateUiDouble(IntroDoorImage, OpacityProperty, 0.0, 1.0, 180, outEase);
                AnimateDouble(IntroDoorScale, ScaleTransform.ScaleXProperty, 0.28, 1.0, 230, popEase);
                AnimateDouble(IntroDoorScale, ScaleTransform.ScaleYProperty, 0.28, 1.0, 230, popEase);
                AnimateDouble(IntroDoorOffset, TranslateTransform.YProperty, 12.0, 0.0, 230, outEase);
                await Task.Delay(240);

                // Push warm door ajar -> glowing light spills out
                IntroDoorImage.Source = _roomDoorImgs[1];
                await Task.Delay(130);

                // Swing door wide open -> pet happily hops into warm bedroom!
                IntroDoorImage.Source = _roomDoorImgs[2];
                await Task.Delay(80);

                AnimateUiDouble(PetTransitionHost, OpacityProperty, 1.0, 0.0, 280, inEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleXProperty, 1.0, 0.50, 300, inEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleYProperty, 1.0, 0.50, 300, inEase);
                AnimateDouble(PetFxOffset, TranslateTransform.YProperty, 0.0, -10.0, 300, inEase);
                await Task.Delay(310);

                // Gently close door behind pet
                IntroDoorImage.Source = _roomDoorImgs[1];
                await Task.Delay(100);
                IntroDoorImage.Source = _roomDoorImgs[0];
                AnimateUiDouble(IntroDoorImage, OpacityProperty, 1.0, 0.0, 180, inEase);
                await Task.Delay(190);

                ResetDoorVisual();
                ResetPetTransitionVisual();
                _transitionRunning = false;
            }

            // Ensure essential furniture is present before opening room
            if (autoSleepOnEnter || _isSleeping) _roomLayout.EnsureEssentialItem("bed");
            if (autoWorkOnEnter || _isWorking) _roomLayout.EnsureEssentialItem("work_desk");
            _roomLayout.Save();

            if (_roomWindow is null)
                _roomWindow = new RoomWindow(this, _roomLayout);

            _roomWindow.Topmost = _topmost;
            _roomWindow.PositionNearAnchor(anchorCx, anchorCy);
            _roomWindow.ApplyTierSizeAndRebuild();

            _inOpenRoom = true;
            SyncPropsVisibility();
            if (!App.IsAutomatedTest) Hide();
            _roomWindow.ResumeBgmOnEnter();
            _roomWindow.Show();
            _roomWindow.PlayOpenPopAnimation();

            if (autoSleepOnEnter && !_isSleeping)
            {
                if (App.IsAutomatedTest) EnterSleepMode(IsCurfewSleepTime(DateTime.Now), silent: false);
                else _roomWindow.BeginWalkToBedTransition(IsCurfewSleepTime(DateTime.Now));
            }
            else if (autoWorkOnEnter && !_isWorking)
            {
                if (App.IsAutomatedTest) StartWorking();
                else _roomWindow.BeginWalkToDeskTransition();
            }
            else
            {
                var cozy = GetCurrentRoomCozy();
                _roomWindow.ShowRoomBubble($"欢迎回到像素小窝！当前温馨度 Lv.{cozy.Level}（打工 +{(int)Math.Round(cozy.WorkCoinBonusRate * 100)}% · 睡眠 +{cozy.SleepHealthPerMin:F1}健康/分）", 4.2);
            }

            _roomWindow.SyncVisualsFromOwner();
            RefreshStatsUi();
        }
        finally
        {
            _transitionRunning = false;
            _roomTransitioning = false;
        }
    }

    internal async Task RequestExitOpenRoomAsync()
    {
        if (!_inOpenRoom || _roomWindow is null || _roomTransitioning) return;

        if (_isSleeping && (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now)))
        {
            _roomWindow.ShowRoomBubble("现在是晚上 11 点后的自动入睡时段（23:00–07:00，不可取消），明早 7 点再出门回桌面哦～", 4.6);
            return;
        }

        _roomTransitioning = true;
        HideAllPopups();
        try
        {
            if (_isSleeping)
                ExitSleepMode(forceCurfewOverride: false, silent: true);

            var roomCenterX = _roomWindow.Left + (_roomWindow.ActualWidth > 10 ? _roomWindow.ActualWidth : 460) / 2.0;
            var roomCenterY = _roomWindow.Top + (_roomWindow.ActualHeight > 10 ? _roomWindow.ActualHeight : 320) / 2.0;

            await _roomWindow.PlayCloseShrinkAnimationAsync();
            _roomWindow.SuspendBgmForExit();
            _roomWindow.Hide();
            _inOpenRoom = false;

            // Place desktop pet cleanly near where the room was
            var wa = SystemParameters.WorkArea;
            Left = Math.Clamp(roomCenterX - Width / 2.0, wa.Left + 8, Math.Max(wa.Left + 8, wa.Right - Width - 8));
            Top = Math.Clamp(roomCenterY - Height / 2.0, wa.Top + 8, Math.Max(wa.Top + 8, wa.Bottom - Height - 8));

            if (!App.IsAutomatedTest && _settings.TransitionFxEnabled && HasRoomDoorAssets)
            {
                _transitionRunning = true;
                if (!App.IsAutomatedTest) Show();
                SyncPropsVisibility();
                RefreshStatsUi();
                _sfx.PlayWav("sfx_door", _settings.SoundEnabled);

                var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };
                var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };

                PetTransitionHost.Opacity = 0;
                IntroDoorImage.Source = _roomDoorImgs[0];
                IntroDoorImage.Opacity = 0;
                IntroDoorScale.ScaleX = 0.35;
                IntroDoorScale.ScaleY = 0.35;
                IntroDoorOffset.Y = 8;
                IntroDoorImage.Visibility = Visibility.Visible;

                AnimateUiDouble(IntroDoorImage, OpacityProperty, 0.0, 1.0, 150, outEase);
                AnimateDouble(IntroDoorScale, ScaleTransform.ScaleXProperty, 0.35, 1.0, 200, popEase);
                AnimateDouble(IntroDoorScale, ScaleTransform.ScaleYProperty, 0.35, 1.0, 200, popEase);
                AnimateDouble(IntroDoorOffset, TranslateTransform.YProperty, 8.0, 0.0, 200, outEase);
                await Task.Delay(210);

                IntroDoorImage.Source = _roomDoorImgs[1];
                await Task.Delay(100);
                IntroDoorImage.Source = _roomDoorImgs[2];
                await Task.Delay(70);

                PetFxScale.ScaleX = 0.48;
                PetFxScale.ScaleY = 0.48;
                PetFxOffset.Y = -8;
                AnimateUiDouble(PetTransitionHost, OpacityProperty, 0.0, 1.0, 240, outEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleXProperty, 0.48, 1.0, 260, popEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleYProperty, 0.48, 1.0, 260, popEase);
                AnimateDouble(PetFxOffset, TranslateTransform.YProperty, -8.0, 0.0, 260, outEase);
                await Task.Delay(270);

                IntroDoorImage.Source = _roomDoorImgs[1];
                await Task.Delay(90);
                IntroDoorImage.Source = _roomDoorImgs[0];
                AnimateUiDouble(IntroDoorImage, OpacityProperty, 1.0, 0.0, 160, outEase);
                await Task.Delay(170);

                ResetDoorVisual();
                ResetPetTransitionVisual();
                _transitionRunning = false;
                SyncPropsVisibility();
            }
            else
            {
                if (!App.IsAutomatedTest) Show();
                SyncPropsVisibility();
                RefreshStatsUi();
            }

            ShowBubble("推门回到桌面继续自由溜达啦～", 3.0);
        }
        finally
        {
            _transitionRunning = false;
            _roomTransitioning = false;
            SyncPropsVisibility();
        }
    }

    private void CloseOpenRoomOnShutdown()
    {
        if (_roomWindow is null) return;
        var rw = _roomWindow;
        _roomWindow = null;
        _inOpenRoom = false;
        try { rw.Close(); } catch { }
    }

    // ==================== RoomWindow <-> MainWindow Live Ecosystem Bridge ====================

    internal BitmapSource? GetGroundedSouvenirSprite(string souvenirId) =>
        _souvenirDeskSprites.TryGetValue(souvenirId, out var s) ? s : null;

    internal BitmapSource GetCurrentWindowBitmap() => _weatherRenderer.Bitmap;
    internal bool SettingsFocusPlantVisible => _settings.FocusPlantVisible;

    internal BitmapImage? GetCurrentFocusPlantBitmap() =>
        _plantSprites[Math.Clamp(_stats.FocusPlantStage, 0, 3)];

    internal BitmapImage? GetCurrentBedBlanketBitmap() =>
        (_isSleeping && _sleepBreathIdx % 2 == 1 && _sleepBedBlanketBreathSprite is not null)
            ? _sleepBedBlanketBreathSprite
            : _sleepBedBlanketSprite;

    internal (BitmapImage? ChairBack, BitmapImage? ChairArm, BitmapImage? Desk) GetCurrentDeskThemeBitmaps()
    {
        ApplyActiveDeskThemeSprites();
        return (_workChairBackSprite, _workChairArmSprite, _deskFrameAlt && _workDesk1 is not null ? _workDesk1 : _workDesk0);
    }

    internal ImageSource? GetCurrentPetImageSource() => GetStandaloneFullBodySprite();

    internal ImageSource? GetCurrentWearImageSource() =>
        WearImage.Visibility == Visibility.Visible ? WearImage.Source : null;

    internal string GetCurrentStaticPoseBucket()
    {
        var key = CurrentPoseKey;
        return key == "work" ? "idle" : key;
    }

    /// <summary>
    /// 按小窝当前实际渲染的动作姿势（idle/walk/hungry/sad/laugh/sleepy）严格匹配对应头饰贴图与头部锚点，
    /// 彻底避免小窝行走或切换表情状态时头饰滞后错位或悬空。
    /// </summary>
    internal (ImageSource? Sprite, double PivotX, double PivotY, double OffsetX, double OffsetY) GetRoomWearForPose(
        string roomPoseBucket,
        bool dancingFallbackHeadphones = false)
    {
        if (_isSleeping) return (null, 76, 66, 0, 0);

        var effectiveId = _stats.ActiveAccessory;
        if (effectiveId == "none")
        {
            if (dancingFallbackHeadphones || _isMusicDancing) effectiveId = "headphones";
            else if (_focusPhase == FocusPhase.Work && _stats.IsAccessoryUnlocked("headband")) effectiveId = "headband";
            else if (_isWorking && _stats.IsAccessoryUnlocked("glasses")) effectiveId = "glasses";
        }

        var normId = effectiveId.ToLowerInvariant();
        if (normId == "none") return (null, 76, 66, 0, 0);

        var mappedPose = roomPoseBucket switch
        {
            "walk" or "sleepy" or "work" => "idle",
            "hungry" => "hungry",
            "sad" => "sad",
            "laugh" => "laugh",
            _ => "idle"
        };

        // 与主窗口一致的视觉红线：laugh / sad 姿势下仅保留学者眼镜，避免其他头饰与低头/大笑姿势错位
        if ((mappedPose is "laugh" or "sad") && normId != "glasses")
            return (null, 76, 66, 0, 0);

        var usePixelWear = IsPixelSkinActive && _pixelWearSprites.Count > 0;
        var dict = usePixelWear ? _pixelWearSprites : _wearSprites;
        var key = $"{normId}:{mappedPose}";
        if (!dict.TryGetValue(key, out var sprite))
            return (null, 76, 66, 0, 0);

        // 根据实测像素头部中心精准设定每套姿势的旋转锚点
        var (px, py) = usePixelWear
            ? mappedPose switch
            {
                "hungry" => (90.0, 76.0),
                "sad" => (64.0, 76.0),
                _ => (76.0, 66.0)
            }
            : mappedPose switch
            {
                "hungry" => (82.0, 40.0),
                "sad" => (64.0, 42.0),
                _ => (70.0, 32.0)
            };

        return (sprite, px, py, 0.0, 0.0);
    }

    internal ImageSource? GetHeadphonesWearSprite()
    {
        var dict = IsPixelSkinActive && _pixelWearSprites.Count > 0 ? _pixelWearSprites : _wearSprites;
        return dict.TryGetValue("headphones:idle", out var bmp) ? bmp : null;
    }

    internal BitmapImage? GetPixelWalkFrame(int idx) =>
        _walkAnimPixel is { Frames.Count: > 0 } ? _walkAnimPixel.Frames[Math.Abs(idx) % _walkAnimPixel.Frames.Count] : null;

    internal bool? ForceLateNightForTest { get; set; }

    internal RoomWalkMood GetCurrentRoomWalkMood()
    {
        if (_stats.IsSadStatus) return RoomWalkMood.Sad;
        if (_stats.Hunger < 30 || _stats.Condition is PetCondition.Hungry or PetCondition.Starving) return RoomWalkMood.Hungry;
        var lateNight = App.IsAutomatedTest ? (ForceLateNightForTest ?? false) : IsLateNight(DateTime.Now);
        if (lateNight || _animator.MoodMotion == PetMoodMotion.Sleepy) return RoomWalkMood.Sleepy;
        if (IsRoomMusicActive && !_stats.SuppressesMusicDance) return RoomWalkMood.Music;
        if (_stats.Condition == PetCondition.Happy || _stats.Mood >= 75) return RoomWalkMood.Happy;
        return RoomWalkMood.Normal;
    }

    internal (ImageSource? Sprite, string PoseBucket) GetRoomWalkSpriteAndPose(RoomWalkMood mood, int walkIdx)
    {
        if (IsPixelSkinActive)
        {
            return mood switch
            {
                RoomWalkMood.Sad when _sadSetPixel?.Frames is { Count: > 0 } sf =>
                    (sf[Math.Abs(walkIdx) % sf.Count], "sad"),
                RoomWalkMood.Hungry when _hungrySetPixel?.Frames is { Count: > 0 } hf =>
                    (hf[Math.Abs(walkIdx) % hf.Count], "hungry"),
                RoomWalkMood.Sleepy when _sleepyAnimPixel?.Frames is { Count: > 0 } slf =>
                    (slf[Math.Abs(walkIdx) % slf.Count], "sleepy"),
                _ => (GetPixelWalkFrame(walkIdx) ?? GetCurrentPetImageSource(), "walk")
            };
        }

        return mood switch
        {
            RoomWalkMood.Sad when _sadSet3d?.Frames is { Count: > 0 } sf3 => (sf3[Math.Abs(walkIdx) % sf3.Count], "sad"),
            RoomWalkMood.Hungry when _hungrySet3d?.Frames is { Count: > 0 } hf3 => (hf3[Math.Abs(walkIdx) % hf3.Count], "hungry"),
            _ => (GetCurrentPetImageSource(), "idle")
        };
    }

    internal ImageSource? GetRoomWalkSprite(RoomWalkMood mood, int walkIdx) =>
        GetRoomWalkSpriteAndPose(mood, walkIdx).Sprite;

    internal string GetCurrentWeatherSummary() => DescribeCurrentWindowWeather(DateTime.Now);

    internal void PlayRoomUiSfx(string wavName) => _sfx.PlayWav(wavName, _settings.SoundEnabled);
    internal void RefreshUiFromRoom() => RefreshStatsUi();

    internal bool BgmEnabledState => _settings.BgmEnabled;
    internal double BgmVolumeState => _settings.BgmVolume;
    internal string RoomAssetsDir => AssetsDir;

    internal bool ToggleBgmEnabled()
    {
        _settings.BgmEnabled = !_settings.BgmEnabled;
        _settings.Save();
        return _settings.BgmEnabled;
    }

    internal double AdjustBgmVolume(double delta)
    {
        _settings.BgmVolume = Math.Clamp(Math.Round((_settings.BgmVolume + delta) * 20.0) / 20.0, 0.05, 1.0);
        _settings.Save();
        return _settings.BgmVolume;
    }

    internal void InteractFocusPlantFromRoom()
    {
        if (_stats.FocusPlantStage >= 3)
        {
            if (_stats.HarvestFocusPlant(out var msg))
            {
                _stats.Save();
                _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
                RefreshStatsUi();
                _roomWindow?.SyncVisualsFromOwner();
                _roomWindow?.ShowRoomBubble(msg, 4.2);
            }
            return;
        }
        var st = Math.Clamp(_stats.FocusPlantStage, 0, 3);
        _roomWindow?.ShowRoomBubble($"番茄钟像素小盆栽 {st}/3 阶，每完成 1 轮番茄钟自动长 1 阶，满 3 阶点击采摘神秘果实！", 4.0);
    }

    internal void ToggleSleepFromRoom()
    {
        if (_stats.ExpeditionActive)
        {
            ShowBubble("我正在像素门外探险呢，等我回家再钻被窝哦～", 3.2);
            return;
        }

        if (_isSleeping)
        {
            if (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now))
            {
                ShowBubble("现在是晚上 11 点后的自动入睡时间（23:00–07:00，不可取消），明早 7 点再精神满满起床哦～", 4.6);
                return;
            }
            ExitSleepMode(forceCurfewOverride: false, silent: false);
            _roomWindow?.BeginHopOutOfBedTransition();
            return;
        }

        var existed = _roomLayout.IsItemPlaced("bed");
        _roomLayout.EnsureEssentialItem("bed");
        if (!existed)
        {
            _roomLayout.Save();
            _roomWindow?.ApplyTierSizeAndRebuild();
        }
        if (_isWorking) StopWorking(autoStopped: true);

        if (_roomWindow is not null && !App.IsAutomatedTest)
            _roomWindow.BeginWalkToBedTransition(IsCurfewSleepTime(DateTime.Now));
        else
            EnterSleepMode(IsCurfewSleepTime(DateTime.Now), silent: false);
    }

    internal bool StopWorkingForRoomActivity()
    {
        if (!_isWorking) return false;
        StopWorking(autoStopped: true);
        return true;
    }

    internal void ToggleWorkFromRoom()
    {
        if (_isWorking)
        {
            StopWorking(autoStopped: false);
            _roomWindow?.BeginHopOutOfDeskTransition();
            return;
        }

        if (!CanStartWorking(out var reason))
        {
            ShowBubble(reason, 4.2);
            return;
        }

        var existed = _roomLayout.IsItemPlaced("work_desk");
        _roomLayout.EnsureEssentialItem("work_desk");
        if (!existed)
        {
            _roomLayout.Save();
            _roomWindow?.ApplyTierSizeAndRebuild();
        }
        if (_isSleeping) ExitSleepMode(forceCurfewOverride: false, silent: true);

        if (_roomWindow is not null && !App.IsAutomatedTest)
            _roomWindow.BeginWalkToDeskTransition();
        else
            StartWorking();
    }

    internal void CompleteRoomSleepArrival(bool curfew)
    {
        if (!_isSleeping && !_stats.ExpeditionActive)
            EnterSleepMode(curfew || IsCurfewSleepTime(DateTime.Now), silent: false);
        _roomWindow?.SyncVisualsFromOwner();
    }

    internal void CompleteRoomWorkArrival()
    {
        if (!_isWorking && CanStartWorking(out _))
            StartWorking();
        _roomWindow?.SyncVisualsFromOwner();
    }

    internal void RefreshWeatherFromRoom()
    {
        _ = RefreshWeatherAsync(notifyUi: true);
    }

    internal void OpenExpeditionFromRoom()
    {
        OpenExpeditionPanel();
    }

    internal void HarvestPlantFromRoom()
    {
        TryHarvestFocusPlant();
        _roomWindow?.SyncVisualsFromOwner();
    }

    internal void OpenMenuNearRoomWindow(RoomWindow rw)
    {
        if (!EnsureMenuSize()) return;
        CloseOtherDialogs(MenuPopup);
        RefreshStatsUi();

        var m = ((FrameworkElement)MenuPopup.Child).Margin;
        var menuW = _menuContentSize.Width;
        var menuH = _menuContentSize.Height;
        var wa = SystemParameters.WorkArea;
        var rwW = rw.ActualWidth > 10 ? rw.ActualWidth : 460;
        var rwH = rw.ActualHeight > 10 ? rw.ActualHeight : 320;

        var x = rw.Left + rwW + 8;
        if (x + menuW > wa.Right - 8)
            x = rw.Left - menuW - 8 >= wa.Left + 8 ? rw.Left - menuW - 8 : Math.Max(wa.Left + 8, wa.Right - menuW - 8);
        var y = Math.Clamp(rw.Top + rwH / 2.0 - menuH / 2.0, wa.Top + 8, Math.Max(wa.Top + 8, wa.Bottom - menuH - 8));

        MenuPopup.PlacementTarget = rw;
        MenuPopup.Placement = PlacementMode.Absolute;
        MenuPopup.HorizontalOffset = x - m.Left;
        MenuPopup.VerticalOffset = y - m.Top;
        MenuPopup.IsOpen = true;
    }
}
