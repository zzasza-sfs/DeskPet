using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private static readonly SolidColorBrush BadgeSleepBg = MakeBrush("#ECEAF8");
    private static readonly SolidColorBrush BadgeSleepFg = MakeBrush("#4F4A8C");

    private BitmapImage? _sleepBedBackSprite;
    private BitmapImage? _sleepBedBlanketSprite;
    private BitmapImage? _sleepBedBlanketBreathSprite;
    private BitmapImage? _weatherUmbrellaSprite;
    private BitmapImage? _weatherSnowmanSprite;
    private DateTime _lastSnowmanClickAt = DateTime.MinValue;
    private EmoteSet? _sleepAnimPixel;
    private EmoteSet? _sleepSet3d;
    private readonly Dictionary<string, BitmapImage> _windowSprites = new(StringComparer.OrdinalIgnoreCase);
    private readonly WeatherWindowRenderer _weatherRenderer = new();
    private readonly Dictionary<string, BitmapImage> _sleepRoomSprites = new(StringComparer.OrdinalIgnoreCase);

    private bool _isSleeping;
    private bool _isCurfewSleep;
    private int _sleepElapsedMinutes;
    private double _sleepHealthRecovered;
    private double _sleepBreathClock;
    private int _sleepBreathIdx;
    private double _windowAnimClock;
    private double _sleepCurfewCheckClock;

    private WeatherSnapshot _weatherSnapshot = new(WeatherKind.Clear, string.Empty, null, false, DateTime.MinValue);
    private DispatcherTimer? _weatherTimer;
    private bool _weatherFetching;
    private bool? _fireworksUserOverride;

    internal bool IsFireworksEffectivelyActive(DateTime now)
    {
        if (_fireworksUserOverride.HasValue) return _fireworksUserOverride.Value;
        var phase = WeatherService.ResolveTimePhase(now);
        var fest = FestivalEngine.GetActiveFestival(now);
        return fest is { HasFireworks: true } && phase is DayTimePhase.Night or DayTimePhase.Dusk;
    }

    internal bool IsFireworksPreviewEnabled => IsFireworksEffectivelyActive(DateTime.Now);
    internal bool WeatherRendererFireworksActiveForTest => _weatherRenderer.FireworksActive;

    internal void ToggleFireworksPreview()
    {
        var now = DateTime.Now;
        var next = !IsFireworksEffectivelyActive(now);
        _fireworksUserOverride = next;
        _weatherRenderer.FireworksActive = next;
        _weatherRenderer.UpdateAndRender(0, WeatherService.ResolveTimePhase(now), ResolveEffectiveWeather());
        RefreshSleepWindowVisual();
        _roomWindow?.SyncVisualsFromOwner();
    }

    internal bool HasSleepBedAssets => _sleepBedBackSprite is not null && _sleepBedBlanketSprite is not null;
    internal int LoadedSleepAnimCount => (_sleepAnimPixel?.Frames.Count ?? 0) + (_sleepSet3d?.Frames.Count ?? 0);
    internal int LoadedWindowSpritesCount => _windowSprites.Count;
    internal int LoadedSleepRoomCount => _sleepRoomSprites.Count;
    internal bool IsSleepingForTest => _isSleeping;
    internal bool IsCurfewSleepForTest => _isCurfewSleep;
    internal void ForceWakeForTest() => ExitSleepMode(forceCurfewOverride: true, silent: true);
    internal bool IsDesktopSleepVisibleForTest =>
        SleepBedBackProp.Visibility == Visibility.Visible
        || SleepBedBlanketProp.Visibility == Visibility.Visible
        || SleepRoomBgProp.Visibility == Visibility.Visible;
    internal bool IsDesktopUmbrellaVisibleForTest => WeatherUmbrellaProp.Visibility == Visibility.Visible;
    internal bool IsDesktopSnowmanVisibleForTest => WeatherSnowmanProp.Visibility == Visibility.Visible;
    internal bool HasV030WeatherPropsForTest => _weatherUmbrellaSprite is not null && _weatherSnowmanSprite is not null;

    internal void SetWeatherModeForTest(string mode)
    {
        _settings.WeatherMode = mode;
        SyncPropsVisibility();
    }

    internal static bool IsCurfewSleepTime(DateTime now) => now.Hour >= 23 || now.Hour < 7;

    internal void SetSleepForTest(bool sleeping, bool curfew = false)
    {
        if (sleeping) EnterSleepMode(curfew, silent: true);
        else ExitSleepMode(forceCurfewOverride: true, silent: true);
    }

    internal bool TryAutoMoveWhileSleepingForTest()
    {
        if (!_isSleeping) return false;
        BeginWalk(500);
        var walked = _action == PetAction.Walk;
        var perched = TryPerchOnWindow(manualTrigger: false);
        var fell = TryStartFall(0, forceDrop: true);
        return walked || perched || fell;
    }

    internal (double ScaleY, double OffsetY) MeasureWorkingAnimatorPoseForTest()
    {
        var probe = new PetAnimator();
        probe.SetMoodMotion(PetMoodMotion.Working);
        probe.Update(0.05);
        return (probe.ScaleY, probe.OffsetY);
    }

    internal bool TryManualWakeForTest(DateTime simulatedNow)
    {
        if (_isSleeping && (_isCurfewSleep || IsCurfewSleepTime(simulatedNow)))
            return false;
        ExitSleepMode(forceCurfewOverride: false, silent: true);
        return true;
    }

    private void LoadSleepAndWeatherAssets()
    {
        var propDir = Path.Combine(AssetsDir, "props");
        _sleepBedBackSprite = TryLoadFxImage(Path.Combine(propDir, "sleep_bed_back.png"));
        _sleepBedBlanketSprite = TryLoadFxImage(Path.Combine(propDir, "sleep_bed_blanket.png"));
        _sleepBedBlanketBreathSprite = TryLoadFxImage(Path.Combine(propDir, "sleep_bed_blanket_1.png"));
        if (_sleepBedBackSprite is not null) SleepBedBackProp.Source = _sleepBedBackSprite;
        if (_sleepBedBlanketSprite is not null) SleepBedBlanketProp.Source = _sleepBedBlanketSprite;

        _weatherUmbrellaSprite = TryLoadFxImage(Path.Combine(propDir, "weather_umbrella.png"));
        _weatherSnowmanSprite = TryLoadFxImage(Path.Combine(propDir, "weather_snowman.png"));
        if (_weatherUmbrellaSprite is not null) WeatherUmbrellaProp.Source = _weatherUmbrellaSprite;
        if (_weatherSnowmanSprite is not null) WeatherSnowmanProp.Source = _weatherSnowmanSprite;

        var animDir = Path.Combine(AssetsDir, "pixel", "anim");
        _sleepAnimPixel = LoadNamedFrameSet(animDir, "sleep_00.png", "sleep_01.png");
        _sleepSet3d = LoadSingleSpriteSet(Path.Combine(AssetsDir, "character_sleep.png"));

        foreach (var tp in new[] { "morning", "day", "dusk", "night" })
        {
            var rImg = TryLoadFxImage(Path.Combine(propDir, $"sleep_room_{tp}.png"));
            if (rImg is not null) _sleepRoomSprites[tp] = rImg;
        }

        var winDir = Path.Combine(propDir, "window");
        if (Directory.Exists(winDir))
        {
            foreach (var tp in new[] { "morning", "day", "dusk", "night" })
            {
                foreach (var wt in new[] { "clear", "cloudy", "rain", "snow" })
                {
                    for (var fi = 0; fi < 2; fi++)
                    {
                        var key = $"{tp}_{wt}_{fi}";
                        var img = TryLoadFxImage(Path.Combine(winDir, $"win_{key}.png"));
                        if (img is not null) _windowSprites[key] = img;
                    }
                }
            }
        }
    }

    private void InitSleepAndWeatherTimers()
    {
        SyncWeatherSettingsUi();
        if (!App.IsAutomatedTest)
        {
            _weatherTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(30) };
            _weatherTimer.Tick += (_, _) => _ = RefreshWeatherAsync();
            _weatherTimer.Start();
            _ = RefreshWeatherAsync();
        }
    }

    private void StopSleepAndWeatherTimers() => _weatherTimer?.Stop();

    private void CheckCurfewScheduleOnStartup()
    {
        if (App.IsAutomatedTest || _stats.ExpeditionActive) return;
        if (IsCurfewSleepTime(DateTime.Now) && !_isSleeping)
            EnterSleepMode(isCurfew: true, silent: true);
    }

    private void CheckCurfewScheduleTick()
    {
        if (App.IsAutomatedTest || _stats.ExpeditionActive || _transitionRunning) return;

        var now = DateTime.Now;
        var inCurfew = IsCurfewSleepTime(now);

        if (inCurfew)
        {
            if (!_isSleeping)
            {
                if (!_inOpenRoom)
                {
                    _ = EnterOpenRoomAsync(autoSleepOnEnter: true);
                }
                else if (_roomWindow is not null)
                {
                    _roomLayout.EnsureEssentialItem("bed");
                    _roomWindow.ApplyTierSizeAndRebuild();
                    if (!App.IsAutomatedTest && IsVisible) Hide();
                    if (!_roomWindow.IsTransitioningInRoomForTest)
                        _roomWindow.BeginWalkToBedTransition(curfew: true);
                }
                else
                {
                    EnterSleepMode(isCurfew: true, silent: false);
                }
            }
            else if (!_isCurfewSleep)
            {
                _isCurfewSleep = true;
                if (_inOpenRoom && !App.IsAutomatedTest && IsVisible) Hide();
                SyncSleepPropsVisibility();
                RefreshStatsUi();
                ShowBubble("已经晚上 11 点啦，进入自动睡眠时段（明早 7 点自动起床，安心睡吧）～", 4.5);
            }
            else if (_inOpenRoom && !App.IsAutomatedTest && IsVisible)
            {
                Hide();
                SyncSleepPropsVisibility();
            }
        }
        else if (_isSleeping && _isCurfewSleep)
        {
            ExitSleepMode(forceCurfewOverride: true, silent: false, morningAutoWake: true);
        }
    }

    private void OnToggleSleepFromMenu(object sender, RoutedEventArgs e)
    {
        CloseMenu();
        ToggleSleepFromUi();
    }

    private void OnQuickDockSleep(object sender, RoutedEventArgs e)
    {
        HideQuickDock();
        ToggleSleepFromUi();
    }

    private void ToggleSleepFromUi()
    {
        if (_inOpenRoom && _roomWindow is not null)
        {
            ToggleSleepFromRoom();
            return;
        }

        if (_stats.ExpeditionActive)
        {
            ShowBubble("我正在像素门外探险呢，等我回家再钻被窝哦～", 3.2);
            return;
        }

        if (_isSleeping)
        {
            if (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now))
            {
                SpawnParticle(ParticleKind.Zzz, 1);
                ShowBubble("现在是晚上 11 点后的自动入睡时间（23:00–07:00，不可取消），明早 7 点我再精神满满地起床哦～", 4.8);
                return;
            }
            ExitSleepMode(forceCurfewOverride: false, silent: false);
        }
        else
        {
            EnterSleepMode(isCurfew: IsCurfewSleepTime(DateTime.Now), silent: false);
        }
    }

    private void EnterSleepMode(bool isCurfew, bool silent)
    {
        CloseChatOnSleep();
        StopLaserChaseMode(silent: true);
        if (_isWorking) StopWorking(autoStopped: true);
        if (_action == PetAction.Walk) EndWalk(arrived: false);
        if (_action == PetAction.Fall) EndFall(false);
        if (_perchHwnd != IntPtr.Zero) LeaveWindowPerch(startFall: false);
        DismissToyBall();
        if (_isMusicDancing) { _isMusicDancing = false; _animator.SetMusicBeat(0); }

        _facing = 1;
        _laughActive = false;
        _isSleeping = true;
        _isCurfewSleep = isCurfew;
        _sleepElapsedMinutes = 0;
        _sleepHealthRecovered = 0;
        _sleepBreathClock = 0;
        _sleepBreathIdx = 0;

        ApplySleepSpriteFrame();
        SyncMoodMotion();
        SyncAccessoryVisual();
        SyncPropsVisibility();
        if (_inOpenRoom)
        {
            if (!App.IsAutomatedTest && IsVisible) Hide();
            _roomWindow?.SyncVisualsFromOwner();
        }
        RefreshStatsUi();

        if (!silent)
        {
            SpawnParticle(ParticleKind.Zzz, 2);
            var env = DescribeCurrentWindowWeather(DateTime.Now);
            var msg = isCurfew
                ? $"晚上 11 点到啦，奶娃钻进小床睡觉咯（23:00–07:00 自动入睡，不可取消 · 睡觉持续恢复健康度 · 窗外：{env}）"
                : $"钻进暖呼呼的小被窝午睡啦～睡觉会持续恢复健康度哦（窗外：{env}）";
            ShowBubble(msg, 5.0);
        }
    }

    private void ExitSleepMode(bool forceCurfewOverride, bool silent, bool morningAutoWake = false)
    {
        if (!_isSleeping) return;
        if (!forceCurfewOverride && (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now))) return;

        var mins = _sleepElapsedMinutes;
        var healed = (int)Math.Round(_sleepHealthRecovered);
        _isSleeping = false;
        _isCurfewSleep = false;
        _sleepElapsedMinutes = 0;
        _sleepHealthRecovered = 0;

        _currentSet = ResolveEmote();
        _frameIndex = 0;
        ApplyCurrentFrame(crossfade: !silent);
        SyncMoodMotion();
        SyncAccessoryVisual();
        SyncPropsVisibility();
        RefreshStatsUi();

        if (!silent)
        {
            _animator.PulseFeed();
            SpawnParticle(ParticleKind.Star, 2);
            var healNote = healed > 0 ? $"（睡了 {mins} 分钟，健康 +{healed}）" : "";
            var msg = morningAutoWake
                ? $"早安！早上 7 点自然醒来啦，精神满满的一天开始咯～{healNote}"
                : $"伸个大懒腰起床啦～元气满满！{healNote}";
            ShowBubble(msg, 4.5);
        }
    }

    private void ApplySleepSpriteFrame()
    {
        if (!_isSleeping || _transitionRunning) return;

        EmoteSet? target = IsPixelSkinActive && _sleepAnimPixel is not null
            ? _sleepAnimPixel
            : (_sleepSet3d ?? _sleepAnimPixel);

        if (target is null || target.Frames.Count == 0) return;

        var idx = _sleepBreathIdx % target.Frames.Count;
        var bmp = target.Frames[idx];
        if (!ReferenceEquals(PetImage.Source, bmp))
        {
            PetImage.Source = bmp;
            _mask = target.Masks[idx];
        }

        var blk = (_sleepBreathIdx % 2 == 1 && _sleepBedBlanketBreathSprite is not null)
            ? _sleepBedBlanketBreathSprite
            : _sleepBedBlanketSprite;
        if (blk is not null && !ReferenceEquals(SleepBedBlanketProp.Source, blk))
            SleepBedBlanketProp.Source = blk;
    }

    private void UpdateSleepAndWindowFrame(double dt)
    {
        _sleepCurfewCheckClock += dt;
        if (_sleepCurfewCheckClock >= 10.0)
        {
            _sleepCurfewCheckClock = 0;
            CheckCurfewScheduleTick();
        }

        if ((_inOpenRoom || _isSleeping) && !_transitionRunning)
        {
            _windowAnimClock += dt;
            if (_windowAnimClock >= 0.05)
            {
                var wDt = _windowAnimClock;
                _windowAnimClock = 0;
                var now = DateTime.Now;
                var phase = WeatherService.ResolveTimePhase(now);
                _weatherRenderer.FireworksActive = IsFireworksEffectivelyActive(now);
                _weatherRenderer.UpdateAndRender(wDt, phase, ResolveEffectiveWeather());
                if (_isSleeping && !_inOpenRoom) RefreshSleepWindowVisual();
            }
        }
        if (!_isSleeping || _transitionRunning || _stats.ExpeditionActive) return;

        _facing = 1;
        _sleepBreathClock += dt;
        if (_sleepBreathClock >= 1.15)
        {
            _sleepBreathClock = 0;
            _sleepBreathIdx = (_sleepBreathIdx + 1) % 2;
            ApplySleepSpriteFrame();
        }
        else
        {
            ApplySleepSpriteFrame();
        }
    }

    private WeatherKind ResolveEffectiveWeather() =>
        WeatherService.ParseOverrideMode(_settings.WeatherMode) ?? _weatherSnapshot.Condition;

    private string DescribeCurrentWindowWeather(DateTime now)
    {
        var phase = WeatherService.ResolveTimePhase(now);
        var weather = ResolveEffectiveWeather();
        var phaseText = WeatherService.TimePhaseLabel(phase);
        var weatherText = WeatherService.WeatherLabel(weather);
        var overrideMode = WeatherService.ParseOverrideMode(_settings.WeatherMode);
        if (overrideMode is not null)
            return $"{phaseText} · {weatherText}";

        var loc = string.IsNullOrWhiteSpace(_weatherSnapshot.LocationName) ? "" : $"{_weatherSnapshot.LocationName} · ";
        var temp = _weatherSnapshot.TemperatureC.HasValue ? $" {_weatherSnapshot.TemperatureC.Value}°C" : "";
        return $"{loc}{phaseText} · {weatherText}{temp}";
    }

    private void RefreshSleepWindowVisual()
    {
        var now = DateTime.Now;
        var phase = WeatherService.ResolveTimePhase(now);
        var weather = ResolveEffectiveWeather();
        var tpKey = WeatherService.TimePhaseKey(phase);

        _weatherRenderer.FireworksActive = IsFireworksEffectivelyActive(now);
        _weatherRenderer.UpdateAndRender(0, phase, weather);
        SleepWindowProp.Source = _weatherRenderer.Bitmap;

        if (_sleepRoomSprites.TryGetValue(tpKey, out var roomBmp) || _sleepRoomSprites.TryGetValue("night", out roomBmp))
            SleepRoomBgProp.Source = roomBmp;

        SleepWindowProp.ToolTip = $"卧室小窗 · {DescribeCurrentWindowWeather(now)}";
    }

    private void SyncSleepPropsVisibility()
    {
        var showSleep = _isSleeping && !_inOpenRoom && !_stats.ExpeditionActive && !_transitionRunning && HasSleepBedAssets;
        SleepRoomBgProp.Visibility = showSleep && _sleepRoomSprites.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SleepWindowProp.Visibility = showSleep && _windowSprites.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SleepBedBackProp.Visibility = showSleep ? Visibility.Visible : Visibility.Collapsed;
        SleepBedBlanketProp.Visibility = showSleep ? Visibility.Visible : Visibility.Collapsed;

        // v0.30.0: 桌面动态天气演出（雨天迷你像素小黄伞 + 雪天可点击像素小雪人）
        var weather = ResolveEffectiveWeather();
        var canShowDesktopWeatherProp = !_inOpenRoom && !_isSleeping && !_stats.ExpeditionActive && !_transitionRunning;
        WeatherUmbrellaProp.Visibility = canShowDesktopWeatherProp && !_isWorking && weather == WeatherKind.Rain && _weatherUmbrellaSprite is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
        WeatherSnowmanProp.Visibility = canShowDesktopWeatherProp && !_isWorking && weather == WeatherKind.Snow && _weatherSnowmanSprite is not null
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (showSleep)
        {
            RefreshSleepWindowVisual();
            ApplySleepSpriteFrame();
        }
    }

    private void OnSnowmanClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        e.Handled = true;
        _animator.PulseClick();
        SpawnParticle(ParticleKind.Heart, 2);
        SpawnParticle(ParticleKind.Star, 1);
        _sfx.PlayWav("sfx_pet", _settings.SoundEnabled);

        var bonusText = "";
        if ((DateTime.Now - _lastSnowmanClickAt).TotalSeconds >= 15)
        {
            _lastSnowmanClickAt = DateTime.Now;
            _stats.Mood = Math.Min(100, _stats.Mood + 3.0);
            _stats.AddBond(1);
            _stats.Save();
            RefreshStatsUi();
            bonusText = "（心情+3 · 亲密+1）";
        }
        OpenDialogWithPetLine($"我在桌角堆的像素小雪人可爱吧！等放晴它就会慢慢融化哦～{bonusText}", focusInput: false);
    }

    private void TickSleepHealthMinute()
    {
        if (!_isSleeping || _stats.ExpeditionActive) return;
        _sleepElapsedMinutes++;
        var cozy = GetCurrentRoomCozy();
        var climate = GetCurrentRoomClimate();
        var recovered = _stats.ApplySleepMinute(cozy.SleepHealthPerMin + climate.SleepHealthBonusPerMin);
        _sleepHealthRecovered += recovered;
        if (_sleepElapsedMinutes % 2 == 0)
            SpawnParticle(ParticleKind.Zzz, 1);
    }

    private async Task RefreshWeatherAsync(bool notifyUi = false)
    {
        if (_weatherFetching || App.IsAutomatedTest) return;
        _weatherFetching = true;
        try
        {
            var snap = await WeatherService.FetchAsync(_settings.WeatherCity);
            if (snap.IsLive || _weatherSnapshot.FetchedAt == DateTime.MinValue)
                _weatherSnapshot = snap;

            Dispatcher.Invoke(() =>
            {
                RefreshSleepWindowVisual();
                SyncWeatherSettingsUi();
                if (notifyUi)
                    ShowBubble($"窗外天气已同步：{DescribeCurrentWindowWeather(DateTime.Now)}", 3.6);
            });
        }
        finally
        {
            _weatherFetching = false;
        }
    }

    private void SyncWeatherSettingsUi()
    {
        if (WeatherStatusText is null) return;
        if (WeatherCityInput is not null && !WeatherCityInput.IsFocused)
            WeatherCityInput.Text = _settings.WeatherCity;

        var mode = (_settings.WeatherMode ?? "auto").ToLowerInvariant();
        ApplyPackChipStyle(WeatherAutoBtn, mode == "auto");
        ApplyPackChipStyle(WeatherClearBtn, mode == "clear");
        ApplyPackChipStyle(WeatherCloudyBtn, mode == "cloudy");
        ApplyPackChipStyle(WeatherRainBtn, mode == "rain");
        ApplyPackChipStyle(WeatherSnowBtn, mode == "snow");
        WeatherStatusText.Text = $"窗外：{DescribeCurrentWindowWeather(DateTime.Now)}";
    }

    private void OnSelectWeatherMode(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        _settings.WeatherMode = tag;
        _settings.Save();
        RefreshSleepWindowVisual();
        SyncPropsVisibility();
        SyncWeatherSettingsUi();
        if (_inOpenRoom && _roomWindow is not null) _roomWindow.SyncVisualsFromOwner();
        if (tag == "auto") _ = RefreshWeatherAsync(notifyUi: true);
        else ShowBubble($"卧室小窗天气已切换为：{DescribeCurrentWindowWeather(DateTime.Now)}", 3.2);
    }

    private void OnRefreshWeatherClick(object sender, RoutedEventArgs e)
    {
        if (WeatherCityInput is not null)
            _settings.WeatherCity = WeatherCityInput.Text.Trim();
        _settings.WeatherMode = "auto";
        _settings.Save();
        SyncWeatherSettingsUi();
        _ = RefreshWeatherAsync(notifyUi: true);
    }

    private void OnPreviewBedroomFromSettings(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        if (_stats.ExpeditionActive)
        {
            ShowBubble("我正在像素门外探险呢，等回来就能看到我的卧室啦～", 3.2);
            return;
        }
        _ = EnterOpenRoomAsync(autoSleepOnEnter: false);
    }
}
