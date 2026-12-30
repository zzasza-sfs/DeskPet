using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private enum FocusPhase { Off, Work, Break }
    private const int FocusBreakMinutes = 5;

    private static readonly SolidColorBrush ShopCardBg = MakeBrush("#FAF5E8");
    private static readonly SolidColorBrush ShopCardBorder = MakeBrush("#ECE2CA");
    private static readonly SolidColorBrush ShopIconBg = MakeBrush("#FFFDF7");
    private static readonly SolidColorBrush ShopIconBorder = MakeBrush("#E6DAC0");
    private static readonly SolidColorBrush ShopTitleBrush = MakeBrush("#3A3428");
    private static readonly SolidColorBrush ShopSubBrush = MakeBrush("#8E826A");
    private static readonly SolidColorBrush TabActiveBg = MakeBrush("#FFFDF7");
    private static readonly SolidColorBrush TabActiveFg = MakeBrush("#6F5118");
    private static readonly SolidColorBrush TabInactiveFg = MakeBrush("#8E826A");

    private static readonly HashSet<string> CodeProcesses = new(StringComparer.OrdinalIgnoreCase)
    { "code", "devenv", "rider64", "pycharm64", "idea64", "clion64", "webstorm64", "cursor", "windsurf", "wt", "windowsterminal", "powershell", "pwsh" };
    private static readonly HashSet<string> DocProcesses = new(StringComparer.OrdinalIgnoreCase)
    { "winword", "excel", "powerpnt", "wps", "et", "wpp", "obsidian", "notion", "typora", "onenote" };
    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    { "chrome", "msedge", "firefox", "brave", "arc", "opera" };

    private DispatcherTimer _focusTimer = null!;
    private FocusPhase _focusPhase = FocusPhase.Off;
    private int _focusRemainingSeconds;
    private int _focusActiveDurationMinutes = 25;
    private bool _suppressFocusSync;

    private DispatcherTimer _workTimer = null!;
    private bool _isWorking;
    private int _workElapsedSeconds;
    private int _workEarnedCoins;

    private int _shopTabIndex;
    private readonly Dictionary<string, BitmapImage> _wearSprites = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BitmapImage> _pixelWearSprites = new(StringComparer.OrdinalIgnoreCase);
    private BitmapImage? _toyBallSprite;
    private ToyBallWindow? _toyBall;

    private readonly SystemAudioMeter _audioMeter = new();
    private bool _isMusicDancing;
    private float? _testDesktopMusicPeakOverride;

    internal void SetDesktopMusicPeakOverrideForTest(float? peak)
    {
        _testDesktopMusicPeakOverride = peak;
        if (peak is null)
        {
            _musicActiveSec = 0;
            _musicSilentSec = 0;
            _musicSmoothLevel = 0;
            if (_isMusicDancing)
            {
                _isMusicDancing = false;
                _animator.SetMusicBeat(0);
                SyncMoodMotion();
                SyncAccessoryVisual();
                RefreshStatsUi();
            }
        }
    }

    internal void TickMusicDanceForTest(double dt) => UpdateMusicDance(dt);
    private double _musicPollClock, _musicActiveSec, _musicSilentSec, _musicSmoothLevel;
    private DateTime _lastMusicGreetAt = DateTime.MinValue;

    private int _sessionMinutes;
    private DateTime _lastLateNightCareAt = DateTime.MinValue;

    internal int LoadedWearCount => _wearSprites.Count;
    internal int LoadedPixelWearCount => _pixelWearSprites.Count;
    internal bool HasToyBallSprite => _toyBallSprite is not null;
    internal bool IsMusicDancingForTest => _isMusicDancing;
    internal bool IsToyBallActiveForTest => _toyBall is not null;

    private static readonly string[] WearPoseKeys = { "idle", "laugh", "hungry", "sad" };

    private void LoadWearAndToyAssets()
    {
        var wearDir = Path.Combine(AssetsDir, "wear");
        var pxWearDir = Path.Combine(AssetsDir, "pixel", "wear");
        foreach (var acc in Accessories.All)
        {
            if (acc.Id == "none") continue;
            foreach (var poseKey in WearPoseKeys)
            {
                var key = $"{acc.Id}:{poseKey}";
                var file = $"wear_{acc.Id}_{poseKey}.png";
                var img = TryLoadFxImage(Path.Combine(wearDir, file));
                if (img is not null) _wearSprites[key] = img;

                var pxImg = TryLoadFxImage(Path.Combine(pxWearDir, file));
                if (pxImg is not null) _pixelWearSprites[key] = pxImg;
            }
        }

        _toyBallSprite = TryLoadFxImage(Path.Combine(AssetsDir, "shop", "ball.png"));
        if (_toyBallSprite is not null && ShopBallPreviewImg is not null)
            ShopBallPreviewImg.Source = _toyBallSprite;
    }

    private void InitGameplayTimers()
    {
        _focusTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        _focusTimer.Tick += (_, _) => OnFocusTick();
        _workTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        _workTimer.Tick += (_, _) => OnWorkTick();
    }

    private void StopGameplayTimers() { _focusTimer?.Stop(); _workTimer?.Stop(); }

    private void UpdateMusicDance(double dt)
    {
        var blockedByTest = App.IsAutomatedTest && _testDesktopMusicPeakOverride is null;
        if (blockedByTest || !_settings.MusicDanceEnabled || (!IsVisible && _testDesktopMusicPeakOverride is null)
            || _stats.ExpeditionActive || _transitionRunning || _dragging || _isSleeping || _stats.SuppressesMusicDance)
        {
            _musicActiveSec = 0;
            _musicSilentSec = 0;
            if (_isMusicDancing)
            {
                _isMusicDancing = false;
                _animator.SetMusicBeat(0);
                SyncMoodMotion();
                SyncAccessoryVisual();
                RefreshStatsUi();
            }
            return;
        }

        _musicPollClock += dt;
        if (_musicPollClock < 0.07) return;
        var pollDt = _musicPollClock;
        _musicPollClock = 0;

        var peak = _testDesktopMusicPeakOverride ?? _audioMeter.GetPeakLevel();
        _musicSmoothLevel = _musicSmoothLevel * 0.55 + peak * 0.45;

        if (peak >= 0.032f)
        {
            _musicActiveSec += pollDt; _musicSilentSec = 0;
            if (!_isMusicDancing && _musicActiveSec >= 0.65)
            {
                _isMusicDancing = true;
                SyncMoodMotion(); SyncAccessoryVisual(); RefreshStatsUi();
                SpawnParticle(ParticleKind.Note, 2);
                if ((DateTime.Now - _lastMusicGreetAt).TotalMinutes >= 8)
                {
                    _lastMusicGreetAt = DateTime.Now;
                    TrySay(PetLines.MusicDance, 15.0);
                }
            }
        }
        else if (peak <= 0.014f)
        {
            _musicSilentSec += pollDt;
            _musicActiveSec = Math.Max(0, _musicActiveSec - pollDt * 0.5);
            if (_isMusicDancing && _musicSilentSec >= 2.2)
            {
                _isMusicDancing = false; _animator.SetMusicBeat(0);
                SyncMoodMotion(); SyncAccessoryVisual(); RefreshStatsUi();
            }
        }

        if (_isMusicDancing) _animator.SetMusicBeat(Math.Clamp(_musicSmoothLevel * 2.2, 0.25, 1.0));
    }

    private void OnOpenFocus(object sender, RoutedEventArgs e) => OpenFocusPanel();

    private void OpenFocusPanel()
    {
        CloseOtherDialogs(FocusPopup);
        SyncFocusEditorControls();
        RefreshFocusAndWorkUi();
        RefreshFocusPlantCardUi();
        PositionDialogNearPet(FocusPopup, 286, 404);
        FocusPopup.IsOpen = true;
    }

    private void OnCloseFocusPopup(object sender, RoutedEventArgs e) { CommitFocusCustomInputs(); FocusPopup.IsOpen = false; }

    private void OnFocusPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var mins))
            ApplyFocusDurationMinutes(mins);
    }

    private void OnFocusSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressFocusSync || _settings is null || !IsInitialized || FocusHoursInput is null) return;
        ApplyFocusDurationMinutes((int)Math.Round(e.NewValue));
    }

    private void OnFocusCustomInputCommit(object sender, RoutedEventArgs e) => CommitFocusCustomInputs();

    private void OnFocusInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        CommitFocusCustomInputs();
    }

    private void CommitFocusCustomInputs()
    {
        if (_settings is null || FocusHoursInput is null || FocusMinutesInput is null) return;
        int.TryParse(FocusHoursInput.Text.Trim(), out var hours);
        int.TryParse(FocusMinutesInput.Text.Trim(), out var minutes);
        hours = Math.Clamp(hours, 0, 24);
        minutes = hours >= 24 ? 0 : Math.Clamp(minutes, 0, 59);
        ApplyFocusDurationMinutes(Math.Clamp(hours * 60 + minutes, 1, 1440));
    }

    private void ApplyFocusDurationMinutes(int minutes)
    {
        if (_settings is null) return;
        _settings.SetFocusMinutes(minutes);
        _settings.Save();
        SyncFocusEditorControls();
        RefreshFocusAndWorkUi();
    }

    private void SyncFocusEditorControls()
    {
        if (_settings is null || FocusDurationSlider is null || FocusHoursInput is null || FocusMinutesInput is null) return;
        var mins = Math.Clamp(_settings.FocusDurationMinutes, 1, 1440);
        _suppressFocusSync = true;
        FocusDurationSlider.Value = mins;
        FocusHoursInput.Text = (mins / 60).ToString();
        FocusMinutesInput.Text = (mins % 60).ToString();
        FocusSliderLabel.Text = FormatDurationLabel(mins);
        _suppressFocusSync = false;
    }

    private static string FormatDurationLabel(int minutes) =>
        minutes < 60 ? $"{minutes} 分钟" : (minutes % 60 == 0 ? $"{minutes / 60} 小时" : $"{minutes / 60} 小时 {minutes % 60} 分");

    private void OnFocusActionClick(object sender, RoutedEventArgs e)
    {
        CommitFocusCustomInputs();
        ToggleFocusMode();
        if (_focusPhase == FocusPhase.Work) FocusPopup.IsOpen = false;
    }

    private void ToggleFocusMode() { if (_focusPhase == FocusPhase.Off) StartFocusWork(); else StopFocusMode(true); }

    private void StartFocusWork()
    {
        if (_action == PetAction.Walk) EndWalk();
        _focusActiveDurationMinutes = Math.Clamp(_settings.FocusDurationMinutes, 1, 1440);
        _focusPhase = FocusPhase.Work;
        _focusRemainingSeconds = _focusActiveDurationMinutes * 60;
        _focusTimer.Start();
        RefreshStatsUi(); SyncAccessoryVisual(); SyncPropsVisibility();
        _animator.PulseClick();
        ShowBubble($"番茄钟开启（{FormatDurationLabel(_focusActiveDurationMinutes)}）！点亮暖光小台灯陪你专注～", 4.0);
    }

    private void StopFocusMode(bool canceled)
    {
        _focusTimer.Stop(); _focusPhase = FocusPhase.Off; _focusRemainingSeconds = 0;
        RefreshStatsUi(); SyncAccessoryVisual(); SyncPropsVisibility();
        if (canceled) ShowBubble("番茄钟已暂停，随时可以重新开始哦", 3.0);
    }

    private void OnFocusTick()
    {
        if (_focusPhase == FocusPhase.Off) { _focusTimer.Stop(); return; }
        _focusRemainingSeconds--;

        if (_focusRemainingSeconds <= 0)
        {
            if (_focusPhase == FocusPhase.Work)
            {
                var prevLevel = _stats.BondLevel;
                var (_, questDone, bondGain, coinGain) = _stats.RecordPomodoro(_focusActiveDurationMinutes);
                var climate = GetCurrentRoomClimate();
                var foodBuff = _stats.GetActiveFoodBuff(DateTime.Now);
                var ghPoints = 1.1 * (1.0 + (foodBuff?.GreenhouseBoost ?? 0.0));
                var maturedExtra = _stats.AdvanceGreenhouseGrowth(ghPoints, climate, ResolveEffectiveWeather());
                _stats.Save();
                _focusPhase = FocusPhase.Break; _focusRemainingSeconds = FocusBreakMinutes * 60;
                _sfx.PlayWav("sfx_alarm", _settings.SoundEnabled);
                _animator.PulseFeed(); PlayEmote();
                SpawnParticle(ParticleKind.Star, 3); SpawnParticle(ParticleKind.Coin, 2);
                RefreshStatsUi(); SyncAccessoryVisual(); SyncPropsVisibility();

                var plantHint = maturedExtra > 0 || _stats.FocusPlantStage >= 3
                    ? " · 小窝温室里有成熟作物啦，快进小窝采摘吧！"
                    : $" · 小窝温室作物在「{climate.StatusLabel}」下茁壮成长啦";
                var unlocked = _stats.GetNewlyUnlockedAccessory(prevLevel);
                ShowBubble(unlocked is not null
                    ? $"专注完成！解锁头饰「{unlocked.Label}」（+{bondGain}亲密 · +{coinGain}币{plantHint}）"
                    : $"{PetLines.Pick(PetLines.FocusDone)}（+{bondGain}亲密 · +{coinGain}币{plantHint}）", 6.0);
                if (questDone) OnQuestCompleted();
            }
            else
            {
                _focusTimer.Stop(); _focusPhase = FocusPhase.Off; _focusRemainingSeconds = 0;
                RefreshStatsUi(); SyncAccessoryVisual(); SyncPropsVisibility();
                _animator.PulseClick();
                ShowBubble(PetLines.Pick(PetLines.FocusBreakDone), 4.5);
            }
            return;
        }
        RefreshFocusAndWorkUi();
    }

    private static string FormatCountdown(int totalSeconds)
    {
        var safe = Math.Max(0, totalSeconds);
        return safe >= 3600 ? $"{safe / 3600:00}:{(safe % 3600) / 60:00}:{safe % 60:00}" : $"{safe / 60:00}:{safe % 60:00}";
    }

    private void OnToggleWorkFromMenu(object sender, RoutedEventArgs e) { CloseMenu(); ToggleWorkMode(); }

    private void ToggleWorkMode()
    {
        if (_stats.ExpeditionActive) { ShowBubble("我正在像素门外探险呢，等回来再上班哦～", 3.2); return; }
        if (_isSleeping)
        {
            if (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now)) { ShowBubble("晚上 11 点后是强制睡觉时间，明早 7 点起床再打工哦～", 3.6); return; }
            ExitSleepMode(forceCurfewOverride: false, silent: true);
        }
        if (!_isWorking) StartWorking(); else StopWorking(false);
    }

    internal bool CanStartWorking(out string reason)
    {
        if (_stats.ExpeditionActive) { reason = "我正在像素门外探险呢，等回来再上班哦～"; return false; }
        if (_isSleeping && (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now))) { reason = "晚上 11 点后是强制睡觉时间，明早 7 点起床再打工哦～"; return false; }
        if (_stats.Health < 25) { reason = "我现在身体不太舒服（健康低于 25），先去小卖部买点药吃再去打工吧～"; return false; }
        if (_stats.Hunger < 12) { reason = "肚子实在太饿没力气搬砖啦，先投喂文件或买个饭团吧～"; return false; }
        reason = string.Empty;
        return true;
    }

    private void StartWorking()
    {
        if (!CanStartWorking(out var blockMsg)) { ShowBubble(blockMsg, 4.5); return; }
        if (_action == PetAction.Walk) EndWalk();

        _facing = 1;
        _isWorking = true; _workElapsedSeconds = 0; _workEarnedCoins = 0; _typingIdleSec = 9.0; _workAmbientClock = 0; ResetCoffeeBreakState(); Native.ResetTypingKeyPollState();
        _workTimer.Start();
        RefreshEmote(); RefreshStatsUi(); SyncAccessoryVisual(); SyncPropsVisibility();
        _animator.PulseClick();
        ShowBubble($"{PetLines.Pick(PetLines.WorkStart)}（{PetStats.CoinsPerHour} 金币/小时）", 4.2);
    }

    private void StopWorking(bool autoStopped)
    {
        if (!_isWorking) return;
        _workTimer.Stop(); _isWorking = false; ResetCoffeeBreakState();

        var earned = _workEarnedCoins;
        var mins = Math.Max(0, _workElapsedSeconds / 60);
        if (_workElapsedSeconds >= 30 && earned > 0) { _stats.AddBond(Math.Clamp(earned / 2, 1, 10)); _stats.RegisterInteraction(false); }
        _stats.Save();
        RefreshEmote(); RefreshStatsUi(); SyncAccessoryVisual(); SyncPropsVisibility();

        if (!autoStopped)
        {
            _animator.PulseClick();
            ShowBubble(earned > 0 ? $"打卡下班！本次打工{(mins > 0 ? $" {mins} 分钟" : "")}共赚到 {earned} 金币，钱包现有 {_stats.Coins} 币～" : "先下班歇一会儿，随时可以再让我去打工赚金币哦", 4.5);
        }
    }

    private void OnWorkTick()
    {
        if (!_isWorking) { _workTimer.Stop(); return; }
        _workElapsedSeconds++;

        if (_workElapsedSeconds % _stats.WageIntervalSeconds == 0)
        {
            var cozy = GetCurrentRoomCozy();
            var climate = GetCurrentRoomClimate();
            var careerLv = _stats.GetCareerLevel(_stats.ActiveCareer);
            var careerBonus = CareerCatalog.WorkBonusForLevel(careerLv);
            var foodBuff = _stats.GetActiveFoodBuff(DateTime.Now);
            _cozyWageRemainder += 1.0 + cozy.WorkCoinBonusRate + climate.WorkCoinBonusRate + careerBonus + (foodBuff?.WorkCoinBoost ?? 0.0);
            var earnNow = Math.Max(1, (int)Math.Floor(_cozyWageRemainder));
            _cozyWageRemainder -= earnNow;
            _stats.RecordWorkCoinEarned(earnNow, DateTime.Now); _workEarnedCoins += earnNow;
            SpawnParticle(ParticleKind.Coin, 1);
            _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
            RefreshStatsUi();
        }
        else RefreshFocusAndWorkUi();

        // v0.50.0 Career periodic perks during work
        if (_workElapsedSeconds > 0 && _workElapsedSeconds % 120 == 0 && _stats.ActiveCareer == CareerKind.Illustrator)
        {
            var tip = _roomLayout.IsItemPlaced("easel") ? 10 : 6;
            _stats.RecordWorkCoinEarned(tip, DateTime.Now);
            _workEarnedCoins += tip;
            _stats.Mood = Math.Min(100, _stats.Mood + 2);
            _stats.AddCareerExp(CareerKind.Illustrator, 8);
            ShowBubble($"像素插画师灵感爆发！卖出一张迷你像素画额外赚到 +{tip} 币～", 3.6);
        }
        else if (_workElapsedSeconds > 0 && _workElapsedSeconds % 150 == 0 && _stats.ActiveCareer == CareerKind.Barista)
        {
            _stats.EnsureGreenhouseSlots();
            var giftCrop = Random.Shared.NextDouble() < 0.65 ? "coffee" : "mint";
            _stats.CropInventory[giftCrop] = _stats.GetCropCount(giftCrop) + 1;
            _stats.RecordWorkCoinEarned(5, DateTime.Now);
            _workEarnedCoins += 5;
            _stats.AddCareerExp(CareerKind.Barista, 8);
            ShowBubble($"复古咖啡师收获客单小费 +5 币，并顺手留了 1 份「{GreenhouseCatalog.Find(giftCrop).Name}」入库～", 3.6);
        }

        if (_workElapsedSeconds == PetStats.WorkRestWarnSeconds)
        {
            RefreshStatsUi(); SpawnParticle(ParticleKind.Sweat, 2);
            ShowBubble("已经连续打工满 4 小时啦，有点累了，点击「下班」让我休息一会儿吧～", 6.0);
        }
        else if (_workElapsedSeconds > PetStats.WorkRestWarnSeconds && _workElapsedSeconds < PetStats.WorkHealthDrainSeconds && _workElapsedSeconds % 1800 == 0)
        {
            SpawnParticle(ParticleKind.Sweat, 1);
            ShowBubble($"已经连续打工 {_workElapsedSeconds / 3600.0:F1} 小时了，记得让我下班喘口气哦～", 5.0);
        }
        else if (_workElapsedSeconds == PetStats.WorkHealthDrainSeconds + 1)
        {
            RefreshStatsUi(); SpawnParticle(ParticleKind.Star, 2);
            ShowBubble("连续打工超过 6 小时啦！身体吃不消，健康值开始下降了，快让我下班休息吧！", 6.5);
        }
        else if (_workElapsedSeconds > PetStats.WorkHealthDrainSeconds && _workElapsedSeconds % 1200 == 0)
        {
            SpawnParticle(ParticleKind.Star, 1);
            ShowBubble("还在过劳打工中，健康值正在持续下降，快点「下班」救救我呀！", 5.5);
        }

        if (_workElapsedSeconds % 60 == 0)
        {
            _stats.ApplyWorkMinute(_workElapsedSeconds);
            _stats.Save();
            RefreshStatsUi();
            if (_stats.Hunger < 10 || _stats.Health < 20)
            {
                var earned = _workEarnedCoins;
                StopWorking(true);
                ShowBubble($"打工太久需要补充能量啦，已自动下班休息（共赚 {earned} 金币）", 5.5);
            }
        }
    }

    private void RefreshFocusAndWorkUi()
    {
        if (_settings is null || _stats is null || FocusBadge is null || MenuFocusHint is null || QuickDockFocusText is null) return;

        var parts = new List<string>(3);
        if (_stats.ExpeditionActive)
        {
            var rem = Math.Max(0, (int)Math.Ceiling(((_stats.ExpeditionEndTime ?? DateTime.Now) - DateTime.Now).TotalSeconds));
            parts.Add($"探险 {FormatCountdown(rem)}");
        }
        if (_focusPhase != FocusPhase.Off) parts.Add($"{(_focusPhase == FocusPhase.Work ? "专注" : "休息")} {FormatCountdown(_focusRemainingSeconds)}");
        if (_isWorking)
        {
            parts.Add(PetStats.GetWorkFatigueStage(_workElapsedSeconds) switch
            {
                WorkFatigueStage.HealthDrain => $"过劳 {_workElapsedSeconds / 3600}h+ · 掉健康",
                WorkFatigueStage.RestRecommended => $"打工 {_workElapsedSeconds / 3600}h+ · 需休息",
                _ => $"打工 +{_workEarnedCoins}币"
            });
        }
        else if (_isMusicDancing) parts.Add("听歌蹦迪中");

        FocusBadge.Visibility = parts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (parts.Count > 0) FocusBadgeText.Text = string.Join(" · ", parts);

        if (_focusPhase == FocusPhase.Off)
        {
            var durText = FormatDurationLabel(_settings.FocusDurationMinutes);
            MenuFocusHint.Text = durText; QuickDockFocusText.Text = "番茄钟";
            if (FocusPanelClock is not null)
            {
                FocusPanelClock.Text = FormatCountdown(_settings.FocusDurationMinutes * 60);
                FocusPanelStatus.Text = $"待机 · 已设为 {durText}（上限 24 小时）";
                FocusActionBtn.Content = "开始专注";
            }
        }
        else
        {
            var prefix = _focusPhase == FocusPhase.Work ? "专注" : "休息";
            var clock = FormatCountdown(_focusRemainingSeconds);
            MenuFocusHint.Text = $"{prefix} {clock}"; QuickDockFocusText.Text = $"{prefix} {clock}";
            if (FocusPanelClock is not null)
            {
                FocusPanelClock.Text = clock;
                FocusPanelStatus.Text = _focusPhase == FocusPhase.Work ? $"专注进行中（目标 {FormatDurationLabel(_focusActiveDurationMinutes)}）" : "休息倒计时中，放松一下眼睛吧";
                FocusActionBtn.Content = "停止计时";
            }
        }

        QuickDockExpeditionText.Text = _stats.ExpeditionActive ? "探险中…" : "去探险";
        QuickDockWorkText.Text = _isWorking ? $"下班(+{_workEarnedCoins})" : "去打工";
        MenuWorkHint.Text = _isWorking ? $"打工中 · +{_workEarnedCoins}币" : $"{PetStats.CoinsPerHour} 币/小时";
        QuickDockShopText.Text = $"小卖部({_stats.Coins})";
        if (ShopWorkShortcutBtn is not null) ShopWorkShortcutBtn.Content = _isWorking ? $"打工中(+{_workEarnedCoins})" : "去打工";
    }

    private void BuildShopItemsUi()
    {
        if (ShopFoodList is null || ShopMedicineList is null) return;
        ShopFoodList.Children.Clear(); ShopMedicineList.Children.Clear();

        foreach (var item in ShopCatalog.Items)
        {
            var row = BuildShopItemCard(item);
            if (item.Kind == ShopItemKind.Food) ShopFoodList.Children.Add(row);
            else ShopMedicineList.Children.Add(row);
        }

        RebuildWardrobeListUi();
        RebuildDeskThemesListUi();
        ApplyShopTabVisual();
    }

    private void RebuildWardrobeListUi()
    {
        if (ShopWardrobeList is null) return;
        ShopWardrobeList.Children.Clear();

        foreach (var acc in Accessories.All)
        {
            if (acc.Id == "none") continue;
            var unlocked = _stats.IsAccessoryUnlocked(acc.Id);
            var equipped = string.Equals(_stats.ActiveAccessory, acc.Id, StringComparison.OrdinalIgnoreCase);

            var card = new Border { Background = ShopCardBg, BorderBrush = equipped ? SwitchOnBrush : ShopCardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 6, 8, 6), Margin = new Thickness(0, 0, 0, 5) };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconFrame = new Border { Width = 42, Height = 36, Background = ShopIconBg, BorderBrush = ShopIconBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var shopIconPath = Path.Combine(AssetsDir, "shop", acc.IconFile);
            var previewSource = File.Exists(shopIconPath)
                ? LoadImage(shopIconPath)
                : (_wearSprites.TryGetValue($"{acc.Id}:idle", out var wearImg) ? wearImg : null);
            if (previewSource is not null)
            {
                var img = new Image { Source = previewSource, Width = 36, Height = 28, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                iconFrame.Child = img;
            }

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = acc.Label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ShopTitleBrush });
            info.Children.Add(new TextBlock { Text = acc.Description, FontSize = 9.5, Foreground = ShopSubBrush, Margin = new Thickness(0, 1.5, 0, 0) });

            var actionBtn = new Button { Content = equipped ? "摘下" : (unlocked ? "佩戴" : $"{acc.Price} 币"), Style = (Style)FindResource("ShopBuyButton"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Tag = acc.Id };
            actionBtn.Click += OnWardrobeItemClick;

            Grid.SetColumn(iconFrame, 0); Grid.SetColumn(info, 1); Grid.SetColumn(actionBtn, 2);
            grid.Children.Add(iconFrame); grid.Children.Add(info); grid.Children.Add(actionBtn);
            card.Child = grid;
            ShopWardrobeList.Children.Add(card);
        }
    }

    private UIElement BuildShopItemCard(ShopItemDef item)
    {
        var card = new Border { Background = ShopCardBg, BorderBrush = ShopCardBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 6, 8, 6), Margin = new Thickness(0, 0, 0, 5) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconFrame = new Border { Width = 38, Height = 38, Background = ShopIconBg, BorderBrush = ShopIconBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(3), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var iconPath = Path.Combine(AssetsDir, "shop", item.IconFile);
        if (File.Exists(iconPath))
        {
            var img = new Image { Source = LoadImage(iconPath), Width = 30, Height = 30, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            iconFrame.Child = img;
        }

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock { Text = item.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ShopTitleBrush });
        info.Children.Add(new TextBlock { Text = item.EffectSummary, FontSize = 10, Foreground = ShopSubBrush, Margin = new Thickness(0, 1.5, 0, 0) });

        var buyBtn = new Button { Content = $"{item.Price} 币", Style = (Style)FindResource("ShopBuyButton"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Tag = item.Id };
        buyBtn.Click += OnBuyShopItem;

        Grid.SetColumn(iconFrame, 0); Grid.SetColumn(info, 1); Grid.SetColumn(buyBtn, 2);
        grid.Children.Add(iconFrame); grid.Children.Add(info); grid.Children.Add(buyBtn);
        card.Child = grid;
        return card;
    }

    private void OnSwitchShopTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _shopTabIndex = Math.Clamp(idx, 0, 3);
            ApplyShopTabVisual();
        }
    }

    private void ApplyShopTabVisual()
    {
        if (ShopConsumeView is null || ShopWardrobeView is null || ShopDeskView is null || ShopToyView is null) return;
        ShopConsumeView.Visibility = _shopTabIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShopWardrobeView.Visibility = _shopTabIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        ShopDeskView.Visibility = _shopTabIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        ShopToyView.Visibility = _shopTabIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
        SetTabStyle(ShopTabConsumeBtn, _shopTabIndex == 0);
        SetTabStyle(ShopTabWardrobeBtn, _shopTabIndex == 1);
        SetTabStyle(ShopTabDeskBtn, _shopTabIndex == 2);
        SetTabStyle(ShopTabToyBtn, _shopTabIndex == 3);
    }

    private static void SetTabStyle(Button btn, bool active)
    {
        if (btn is null) return;
        btn.Background = active ? TabActiveBg : Brushes.Transparent;
        btn.Foreground = active ? TabActiveFg : TabInactiveFg;
    }

    private void OnOpenShop(object sender, RoutedEventArgs e) => OpenShopPanel();

    private void OpenShopPanel(int? initialTab = null)
    {
        if (initialTab.HasValue) _shopTabIndex = Math.Clamp(initialTab.Value, 0, 3);
        CloseOtherDialogs(ShopPopup);
        ApplyShopTabVisual();
        RefreshShopUi();
        ShopFeedbackText.Text = "点击按钮即可购买或切换使用";
        PositionDialogNearPet(ShopPopup, 338, 472);
        ShopPopup.IsOpen = true;
    }

    private void OnCloseShop(object sender, RoutedEventArgs e) => ShopPopup.IsOpen = false;
    private void OnShopWorkShortcut(object sender, RoutedEventArgs e) { ToggleWorkMode(); RefreshShopUi(); }

    private void RefreshShopUi()
    {
        if (ShopCoinText is null || ShopStatsPreview is null) return;
        ShopCoinText.Text = $"金币 {_stats.Coins}";
        ShopStatsPreview.Text = $"饱食 {_stats.Hunger:F0} · 健康 {_stats.Health:F0} · 心情 {_stats.Mood:F0}";
        RebuildWardrobeListUi();
        RebuildDeskThemesListUi();
        if (ShopBallActionBtn is not null)
            ShopBallActionBtn.Content = !_stats.ToyBallUnlocked ? $"{ShopCatalog.ToyBallPrice} 币" : (_toyBall is not null && !_activeToyIsPlane ? "收回球" : "扔出球");
        RefreshToyBoxUi();
    }

    private void OnBuyShopItem(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string id) return;
        var item = ShopCatalog.Find(id);
        if (item is null) return;

        var prevLevel = _stats.BondLevel;
        if (!_stats.BuyAndUseItem(item, out var msg)) { ShopFeedbackText.Text = msg; ShowBubble(msg, 3.2); return; }

        _stats.Save();
        RefreshStatsUi();
        ShopFeedbackText.Text = msg;

        if (item.Kind == ShopItemKind.Food)
        {
            TriggerEatAnimation(1.8); _animator.PulseFeed(); _sfx.PlayLaugh(_settings.SoundEnabled);
            SpawnParticle(ParticleKind.Star, 2); SpawnParticle(ParticleKind.Heart, 1);
            ShowBubble($"{PetLines.Pick(PetLines.ShopFood)}（{item.Name}）", 3.8);
        }
        else
        {
            _sfx.PlayWav("sfx_buy", _settings.SoundEnabled);
            _animator.PulseClick(); PlayEmote(); SpawnParticle(ParticleKind.Heart, 2);
            ShowBubble($"{PetLines.Pick(PetLines.ShopMedicine)}（{item.Name}）", 3.8);
        }

        var unlocked = _stats.GetNewlyUnlockedAccessory(prevLevel);
        if (unlocked is not null) ShowBubble($"亲密度升级 Lv.{_stats.BondLevel}！解锁新像素头饰「{unlocked.Label}」～", 4.8);
    }

    private void OnWardrobeItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string id) return;
        if (!_stats.BuyOrEquipAccessory(id, out var msg, out var purchased)) { ShopFeedbackText.Text = msg; ShowBubble(msg, 3.4); return; }

        _stats.Save(); SyncAccessoryVisual(); RefreshStatsUi(); ShopFeedbackText.Text = msg;
        if (purchased) { _sfx.PlayWav("sfx_buy", _settings.SoundEnabled); SpawnParticle(ParticleKind.Star, 3); }
        _animator.PulseClick();
        ShowBubble(msg, 3.4);
    }

    private void OnShopBallAction(object sender, RoutedEventArgs e)
    {
        if (!_stats.ToyBallUnlocked)
        {
            if (!_stats.BuyToyBall(out var msg)) { ShopFeedbackText.Text = msg; ShowBubble(msg, 3.4); return; }
            _stats.Save(); _sfx.PlayWav("sfx_buy", _settings.SoundEnabled); SpawnParticle(ParticleKind.Star, 3);
            ShopFeedbackText.Text = msg; RefreshStatsUi(); ShopPopup.IsOpen = false;
            SpawnToyBall(); ShowBubble(msg, 4.0);
            return;
        }
        ShopPopup.IsOpen = false;
        ToggleToyBall();
    }

    private void ToggleToyBall()
    {
        if (_toyBall is not null) { DismissToyBall(); ShowBubble("弹力球收回口袋啦，下次再玩～", 2.8); RefreshStatsUi(); }
        else { SpawnToyBall(); RefreshStatsUi(); }
    }

    private void SpawnToyBall()
    {
        if (_toyBall is not null || _toyBallSprite is null || App.IsAutomatedTest || _stats.ExpeditionActive) return;
        if (_isSleeping) { if (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now)) { ShowBubble("晚上 11 点后要乖乖睡觉，明天再玩弹力球吧～", 3.5); return; } ExitSleepMode(false, true); }
        var pos = GetCurrentWindowTopLeftDip();
        var startX = pos.X + (_facing >= 0 ? Width + 12 : -62);
        var startY = Math.Max(SystemParameters.WorkArea.Top + 20, pos.Y + 20);
        var ball = new ToyBallWindow(_toyBallSprite, startX, startY, (_facing >= 0 ? 1 : -1) * 260.0, -320.0);
        ball.WallBounced += () => _sfx.PlayWav("sfx_boing", _settings.SoundEnabled);
        ball.FloorTouched += ResetBallCombo;
        ball.DismissRequested += () => { DismissToyBall(); RefreshStatsUi(); ShowBubble("弹力球收回啦～", 2.4); };
        ball.Closed += (_, _) => { if (ReferenceEquals(_toyBall, ball)) { _toyBall = null; if (_action == PetAction.Idle) _animator.SetWalking(false); RefreshStatsUi(); } };
        _toyBall = ball;
        _activeToyIsPlane = false;
        ball.Show();
        _sfx.PlayWav("sfx_boing", _settings.SoundEnabled);
        ShowBubble("弹力球扔出去啦！鼠标可以抓起它用力甩，右键可收回～", 4.0);
    }

    private void DismissToyBall()
    {
        if (_toyBall is null) return;
        var b = _toyBall; _toyBall = null; _activeToyIsPlane = false;
        try { b.Close(); } catch { }
        _ballChasingActive = false; ResetBallCombo();
        if (_action == PetAction.Idle) _animator.SetWalking(false);
    }

    private void OnCycleAccessory(object sender, RoutedEventArgs e)
    {
        if (Accessories.All.Count(a => _stats.IsAccessoryUnlocked(a.Id)) <= 2)
        {
            ShowBubble("初始自带「潮流头戴耳机」，其他 5 款像素头饰去「小卖部 → 像素衣橱」用金币购买即可解锁哦～", 4.5);
            return;
        }
        var next = _stats.CycleAccessory();
        _stats.Save(); RefreshAccessoryHint(); SyncAccessoryVisual(); _animator.PulseClick();
        ShowBubble(next.Id == "none" ? "摘下头饰，清爽透气～" : $"换上「{next.Label}」啦，好看吗？", 3.0);
    }

    private void RefreshAccessoryHint()
    {
        var current = Accessories.Find(_stats.ActiveAccessory);
        AccessoryHint.Text = Accessories.All.Count(a => _stats.IsAccessoryUnlocked(a.Id)) <= 1 ? "去衣橱解锁" : current.Label;
    }

    private string _activeWearKey = string.Empty;
    private string _activeWearSkinTag = string.Empty;

    internal string CurrentWearKeyForTest => _activeWearKey;
    internal string CurrentWearSkinTagForTest => _activeWearSkinTag;

    /// <summary>
    /// 同步二次元像素头饰图层（自动匹配当前原版 3D / Q 版像素皮肤）：
    /// - idle / work / hungry 动作正常显示所有已佩戴头饰；
    /// - laugh / sad 动作仅保留「学者眼镜」，其余头饰在进入这两个动作时自动隐藏不显示。
    /// </summary>
    private void SyncAccessoryVisual(bool animate = false)
    {
        var effectiveId = _stats.ActiveAccessory;
        if (effectiveId == "none")
        {
            if (_isMusicDancing) effectiveId = "headphones";
            else if (_focusPhase == FocusPhase.Work && _stats.IsAccessoryUnlocked("headband")) effectiveId = "headband";
            else if (_isWorking && _stats.IsAccessoryUnlocked("glasses")) effectiveId = "glasses";
        }

        var poseBucket = CurrentPoseKey == "work" ? "idle" : CurrentPoseKey;
        var normId = effectiveId.ToLowerInvariant();

        // laugh / sad 动作下，除眼镜外隐藏其他所有装饰品；仅在真正盖被睡觉（非过场全身态）时隐藏头饰
        if ((_isSleeping && !_transitionRunning) || normId == "none" || ((poseBucket is "laugh" or "sad") && normId != "glasses"))
        {
            _activeWearKey = string.Empty;
            _activeWearSkinTag = string.Empty;
            WearImage.BeginAnimation(OpacityProperty, null);
            WearImage.Visibility = Visibility.Collapsed;
            WearImage.Source = null;
            return;
        }

        var usePixelWear = IsPixelSkinActive && _pixelWearSprites.Count > 0;
        var wearDict = usePixelWear ? _pixelWearSprites : _wearSprites;
        var skinTag = usePixelWear ? "pixel" : "3d";
        var key = $"{normId}:{poseBucket}";

        if (!wearDict.TryGetValue(key, out var sprite))
        {
            _activeWearKey = string.Empty;
            _activeWearSkinTag = string.Empty;
            WearImage.BeginAnimation(OpacityProperty, null);
            WearImage.Visibility = Visibility.Collapsed;
            WearImage.Source = null;
            return;
        }

        var changed = !string.Equals(_activeWearKey, key, StringComparison.Ordinal)
                      || !string.Equals(_activeWearSkinTag, skinTag, StringComparison.Ordinal);
        _activeWearKey = key;
        _activeWearSkinTag = skinTag;
        WearImage.Source = sprite;
        WearImage.Visibility = Visibility.Visible;

        if (animate && changed && IsLoaded && !App.IsAutomatedTest)
        {
            var ease = new System.Windows.Media.Animation.CubicEase
            {
                EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
            };
            AnimateUiDouble(WearImage, OpacityProperty, 0.35, 1.0, 140, ease);
        }
        else
        {
            WearImage.BeginAnimation(OpacityProperty, null);
            WearImage.Opacity = 1.0;
        }
    }

    private string? DetectActiveAppCategory()
    {
        if (!_settings.WindowAwarenessEnabled || _hwnd == IntPtr.Zero) return null;
        if (!Native.TryGetForegroundWindowInfo(_hwnd, out var procName, out _)) return null;
        if (CodeProcesses.Contains(procName)) return "编程开发";
        if (DocProcesses.Contains(procName)) return "文档办公";
        if (BrowserProcesses.Contains(procName)) return "网页浏览";
        return null;
    }

    private void TickCareReminders(DateTime now)
    {
        if (!_settings.CareReminderEnabled || !IsVisible || _hiddenByUser) return;
        _sessionMinutes++;
        if (IsLateNight(now) && (now - _lastLateNightCareAt).TotalMinutes >= 35)
        { _lastLateNightCareAt = now; TrySay(PetLines.LateNightCare, 600); return; }
        if (_focusPhase != FocusPhase.Work && _sessionMinutes > 0 && _sessionMinutes % 50 == 0)
            TrySay(PetLines.SitReminder, 600);
    }
}
