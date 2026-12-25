using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPet;

public partial class MainWindow
{
    private EmoteSet? _walkAnimPixel;
    private EmoteSet? _workTapAnimPixel;
    private EmoteSet? _workSipPixel;
    private EmoteSet? _eatAnimPixel;
    private EmoteSet? _sleepyAnimPixel;
    private readonly Dictionary<string, EmoteSet> _workSipByTheme = new(StringComparer.OrdinalIgnoreCase);

    // 7-step physical coffee break timeline: Grab(0) -> Lift(1) -> Sip(2) -> Gulp(3) -> Un-tilt(2) -> Lower(1) -> Place(0)
    private static readonly int[] SipFrameTimeline = { 0, 1, 2, 3, 2, 1, 0 };
    private static readonly double[] SipStepDurations = { 0.34, 0.32, 0.44, 0.62, 0.30, 0.32, 0.34 };

    private bool _sipAnimActive;
    private int _sipStepIndex;
    private double _sipStepElapsed;
    private double _sipCooldownSec = 6.0;
    private bool _sipFastPutDown;
    private bool _deskMugHidden;

    private DateTime _eatAnimUntil = DateTime.MinValue;
    private double _qAnimClock;
    private int _qAnimIdx;
    private double _pixelAnimHeadOffsetY;
    private double _typingPollClock;
    private double _typingRateSmoothed;
    private double _typingIdleSec = 9.0;
    private double _typingBurstFxCooldown;
    private double _workAmbientClock;
    private bool _ballChasingActive;

    private readonly Dictionary<string, (BitmapImage? Chair, BitmapImage? ChairArm, BitmapImage? Desk0, BitmapImage? Desk1, BitmapImage? DeskNoMug0, BitmapImage? DeskNoMug1)> _deskThemeSprites = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BitmapSource> _souvenirDeskSprites = new(StringComparer.OrdinalIgnoreCase);
    private readonly BitmapImage?[] _plantSprites = new BitmapImage?[4];

    private string _selectedExpeditionPack = "none";
    private int _ballCombo;
    private double _comboBadgeRemaining;

    internal int LoadedQAnimFramesCount =>
        (_walkAnimPixel?.Frames.Count ?? 0)
        + (_workTapAnimPixel?.Frames.Count ?? 0)
        + (_workSipPixel?.Frames.Count ?? 0)
        + (_eatAnimPixel?.Frames.Count ?? 0)
        + (_sleepyAnimPixel?.Frames.Count ?? 0);

    internal int LoadedDeskThemesCount => _deskThemeSprites.Count;
    internal int LoadedDeskNoMugThemesCount => _deskThemeSprites.Values.Count(v => v.DeskNoMug0 is not null && v.DeskNoMug1 is not null);
    internal int LoadedChairArmThemesCount => _deskThemeSprites.Values.Count(v => v.ChairArm is not null);
    internal int LoadedGroundedOrnamentsCount => _souvenirDeskSprites.Count;
    internal int LoadedSipAnimFramesCount => _workSipByTheme.Values.Sum(s => s.Frames.Count);
    internal int LoadedPlantStagesCount => _plantSprites.Count(p => p is not null);
    internal bool IsHoldingDeskMugForTest => _sipAnimActive && _deskMugHidden;
    internal int SipStepIndexForTest => _sipStepIndex;

    internal void StartCoffeeBreakForTest()
    {
        _sipAnimActive = true;
        _sipStepIndex = 0;
        _sipStepElapsed = 0;
        _sipFastPutDown = false;
        SyncDeskMugVisibility(true);
    }

    internal void StepCoffeeBreakForTest(double dt) => AdvanceCoffeeBreakState(dt);
    internal bool IsJournalOpen => JournalPopup.IsOpen;
    internal int BallComboForTest => _ballCombo;
    internal bool IsDesktopFocusPlantOrLampVisibleForTest => FocusPlantProp.Visibility == Visibility.Visible || FocusLampProp.Visibility == Visibility.Visible;
    internal void OpenJournalForTest() => OpenJournalPanel();
    internal void CloseJournalForTest() => JournalPopup.IsOpen = false;

    private void LoadV020Assets()
    {
        var animDir = Path.Combine(AssetsDir, "pixel", "anim");
        _walkAnimPixel = LoadNamedFrameSet(animDir, "walk_00.png", "walk_01.png", "walk_02.png", "walk_03.png");
        _workTapAnimPixel = LoadNamedFrameSet(animDir, "work_00.png", "work_01.png");
        _workSipPixel = LoadNamedFrameSet(animDir, "work_02.png");
        _eatAnimPixel = LoadNamedFrameSet(animDir, "eat_00.png", "eat_01.png");
        _sleepyAnimPixel = LoadNamedFrameSet(animDir, "sleepy_00.png", "sleepy_01.png");

        foreach (var theme in DeskThemes.All)
        {
            var sipSet = LoadNamedFrameSet(animDir,
                $"work_sip_{theme.Id}_00.png", $"work_sip_{theme.Id}_01.png",
                $"work_sip_{theme.Id}_02.png", $"work_sip_{theme.Id}_03.png");
            if (sipSet is not null && sipSet.Frames.Count == 4)
                _workSipByTheme[theme.Id] = sipSet;
        }

        var propDir = Path.Combine(AssetsDir, "props");
        foreach (var theme in DeskThemes.All)
        {
            var ch = TryLoadFxImage(Path.Combine(propDir, theme.ChairFile));
            var armFile = theme.Id == "wood" ? "work_chair_arm.png" : $"work_chair_arm_{theme.Id}.png";
            var arm = TryLoadFxImage(Path.Combine(propDir, armFile));
            var d0 = TryLoadFxImage(Path.Combine(propDir, theme.Desk0File));
            var d1 = TryLoadFxImage(Path.Combine(propDir, theme.Desk1File));
            var nm0File = theme.Id == "wood" ? "work_desk_nomug_0.png" : $"work_desk_{theme.Id}_nomug_0.png";
            var nm1File = theme.Id == "wood" ? "work_desk_nomug_1.png" : $"work_desk_{theme.Id}_nomug_1.png";
            var nm0 = TryLoadFxImage(Path.Combine(propDir, nm0File));
            var nm1 = TryLoadFxImage(Path.Combine(propDir, nm1File));
            if (ch is not null && d0 is not null && d1 is not null)
                _deskThemeSprites[theme.Id] = (ch, arm, d0, d1, nm0, nm1);
        }

        for (var i = 0; i < 4; i++)
            _plantSprites[i] = TryLoadFxImage(Path.Combine(propDir, $"plant_{i}.png"));

        var souvDir = Path.Combine(AssetsDir, "souvenirs");
        foreach (var s in SouvenirCatalog.All)
        {
            var img = TryLoadFxImage(Path.Combine(souvDir, s.IconFile));
            if (img is not null)
                _souvenirDeskSprites[s.Id] = BuildBottomAlignedDeskSprite(img, 22, 22);
        }
    }

    private EmoteSet? LoadNamedFrameSet(string dir, params string[] files)
    {
        if (!Directory.Exists(dir)) return null;
        var frames = new List<BitmapImage>();
        var masks = new List<MaskData>();
        foreach (var fn in files)
        {
            var full = Path.Combine(dir, fn);
            if (!File.Exists(full)) continue;
            var bmp = LoadImage(full);
            if (_idleW > 0 && (bmp.PixelWidth != _idleW || bmp.PixelHeight != _idleH)) continue;
            frames.Add(bmp);
            masks.Add(BuildMask(bmp));
        }
        return frames.Count == 0 ? null : new EmoteSet(frames, masks);
    }


    /// <summary>
    /// 裁剪纪念品透明底边并严格底端贴齐到 targetW x targetH 画布（最近邻采样），确保摆上工位桌零悬空。
    /// </summary>
    private static BitmapSource BuildBottomAlignedDeskSprite(BitmapSource src, int targetW, int targetH)
    {
        var bgra = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int sw = bgra.PixelWidth, sh = bgra.PixelHeight;
        var srcBytes = new byte[sw * sh * 4];
        bgra.CopyPixels(srcBytes, sw * 4, 0);

        int minX = sw, minY = sh, maxX = -1, maxY = -1;
        for (var y = 0; y < sh; y++)
        {
            var rowOff = y * sw * 4;
            for (var x = 0; x < sw; x++)
            {
                if (srcBytes[rowOff + x * 4 + 3] > 20)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY) return src;

        int cw = maxX - minX + 1, ch = maxY - minY + 1;
        var scale = Math.Min((double)targetW / cw, (double)targetH / ch);
        var nw = Math.Max(1, (int)Math.Round(cw * scale));
        var nh = Math.Max(1, (int)Math.Round(ch * scale));
        var ox = (targetW - nw) / 2;
        var oy = targetH - nh; // 严格底端贴齐到最后一行像素！

        var dst = new byte[targetW * targetH * 4];
        for (var y = 0; y < nh; y++)
        {
            var sy = minY + Math.Min(ch - 1, (int)(y * (double)ch / nh));
            var dstRow = (oy + y) * targetW * 4;
            var srcRow = sy * sw * 4;
            for (var x = 0; x < nw; x++)
            {
                var sx = minX + Math.Min(cw - 1, (int)(x * (double)cw / nw));
                var di = dstRow + (ox + x) * 4;
                var si = srcRow + sx * 4;
                dst[di] = srcBytes[si];
                dst[di + 1] = srcBytes[si + 1];
                dst[di + 2] = srcBytes[si + 2];
                dst[di + 3] = srcBytes[si + 3];
            }
        }

        var wb = new WriteableBitmap(targetW, targetH, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, targetW, targetH), dst, targetW * 4, 0);
        wb.Freeze();
        return wb;
    }

    internal void TriggerEatAnimation(double seconds = 1.8)
    {
        _eatAnimUntil = DateTime.Now.AddSeconds(seconds);
    }

    private void UpdateV020Frame(double dt)
    {
        if (_comboBadgeRemaining > 0)
        {
            _comboBadgeRemaining -= dt;
            if (_comboBadgeRemaining <= 0)
                ComboBadge.Visibility = Visibility.Collapsed;
        }

        if (_isWorking && _settings.TypingSyncEnabled && !App.IsAutomatedTest && !_stats.ExpeditionActive)
        {
            _typingPollClock += dt;
            if (_typingPollClock >= 0.04)
            {
                var pDt = _typingPollClock;
                _typingPollClock = 0;
                var pulses = Native.PollTypingKeyPulses();
                if (pulses > 0)
                {
                    _typingIdleSec = 0;
                    var instantRate = pulses / Math.Max(0.04, pDt);
                    _typingRateSmoothed = Math.Min(16.0, _typingRateSmoothed * 0.65 + instantRate * 0.35);

                    var bonus = _stats.RecordTypingPulses(pulses, DateTime.Now);
                    if (bonus > 0)
                    {
                        _workEarnedCoins += bonus;
                        SpawnParticle(ParticleKind.Coin, 1);
                        _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
                        RefreshStatsUi();
                    }

                    if (_typingRateSmoothed >= 5.5 && _typingBurstFxCooldown <= 0)
                    {
                        _typingBurstFxCooldown = 2.6;
                        SpawnParticle(Random.Shared.NextDouble() < 0.55 ? ParticleKind.Star : ParticleKind.Sweat, 1);
                    }
                }
                else
                {
                    _typingIdleSec += pDt;
                    _typingRateSmoothed *= Math.Pow(0.25, pDt);
                }

                if (_typingBurstFxCooldown > 0) _typingBurstFxCooldown -= pDt;
            }
        }
        else
        {
            _typingIdleSec = 9.0;
            _typingRateSmoothed = 0;
        }

        UpdateQPixelFrameAnim(dt);
    }

    private void UpdateQPixelFrameAnim(double dt)
    {
        if (!IsPixelSkinActive || _transitionRunning || _stats.ExpeditionActive || _isSleeping)
        {
            _pixelAnimHeadOffsetY = 0;
            return;
        }

        if (ReferenceEquals(_currentSet, _laughSet) || ReferenceEquals(_currentSet, _sadSet) || ReferenceEquals(_currentSet, _hungrySet))
        {
            _pixelAnimHeadOffsetY = 0;
            return;
        }

        EmoteSet? animSet = null;
        double frameInterval = 0.25;

        if (DateTime.Now < _eatAnimUntil && _eatAnimPixel is not null)
        {
            animSet = _eatAnimPixel;
            frameInterval = 0.20;
        }
        else if (_isWorking && _workTapAnimPixel is not null)
        {
            _workAmbientClock += dt;
            if (_sipCooldownSec > 0) _sipCooldownSec = Math.Max(0, _sipCooldownSec - dt);

            var sipSet = GetActiveThemeSipSet();
            var userActivelyTyping = _settings.TypingSyncEnabled && !App.IsAutomatedTest && _typingIdleSec < 1.2;

            // If user resumes typing mid-sip, smoothly fast-forward to lowering & placing cup back on desk!
            if (_sipAnimActive && userActivelyTyping && _sipStepIndex < 5)
            {
                _sipFastPutDown = true;
                if (_sipStepIndex is 2 or 3 or 4)
                {
                    _sipStepIndex = 5;
                    _sipStepElapsed = 0;
                }
            }

            // Trigger full 7-step pick-up -> drink -> put-down break when pausing typing or on periodic ambient cycle
            if (!_sipAnimActive && sipSet is not null && _sipCooldownSec <= 0)
            {
                var pauseTrigger = _settings.TypingSyncEnabled && !App.IsAutomatedTest && _typingIdleSec >= 2.8 && _typingIdleSec < 4.5;
                var ambientTrigger = _workAmbientClock >= 9.5;
                if (pauseTrigger || ambientTrigger)
                {
                    _sipAnimActive = true;
                    _sipStepIndex = 0;
                    _sipStepElapsed = 0;
                    _sipFastPutDown = false;
                    _workAmbientClock = 0;
                    SyncDeskMugVisibility(hideDeskMug: true);
                }
            }

            if (_sipAnimActive && sipSet is not null)
            {
                AdvanceCoffeeBreakState(dt);
                if (_sipAnimActive)
                {
                    var fIdx = SipFrameTimeline[Math.Clamp(_sipStepIndex, 0, SipFrameTimeline.Length - 1)];
                    var bmp = sipSet.Frames[fIdx];
                    if (!ReferenceEquals(PetImage.Source, bmp))
                    {
                        PetImage.Source = bmp;
                        _mask = sipSet.Masks[fIdx];
                    }
                    return;
                }
            }

            SyncDeskMugVisibility(hideDeskMug: false);
            animSet = _workTapAnimPixel;
            if (_settings.TypingSyncEnabled && !App.IsAutomatedTest && _typingIdleSec < 2.8)
            {
                var fps = Math.Clamp(3.2 + _typingRateSmoothed * 0.9, 3.2, 12.0);
                frameInterval = 1.0 / fps;
            }
            else
            {
                frameInterval = 0.34;
            }
        }
        else if ((_action == PetAction.Walk || _ballChasingActive) && _walkAnimPixel is not null)
        {
            animSet = _walkAnimPixel;
            frameInterval = 0.125;
        }
        else if ((_animator.MoodMotion == PetMoodMotion.Sleepy || IsLateNight(DateTime.Now)) && _sleepyAnimPixel is not null && !_dragging && _action == PetAction.Idle)
        {
            animSet = _sleepyAnimPixel;
            frameInterval = 1.15;
        }

        if (animSet is null)
        {
            _pixelAnimHeadOffsetY = 0;
            if (_currentSet is not null && _currentSet.Frames.Count > 0 && !ReferenceEquals(PetImage.Source, _currentSet.Frames[0]))
            {
                PetImage.Source = _currentSet.Frames[0];
                _mask = _currentSet.Masks[0];
            }
            return;
        }

        _qAnimClock += dt;
        var needSwitch = PetImage.Source is not BitmapImage curBmp || !animSet.Frames.Contains(curBmp);
        if (_qAnimClock >= frameInterval || needSwitch)
        {
            if (_qAnimClock >= frameInterval)
            {
                _qAnimClock = 0;
                _qAnimIdx = (_qAnimIdx + 1) % animSet.Frames.Count;
            }
            var idx = _qAnimIdx % animSet.Frames.Count;
            PetImage.Source = animSet.Frames[idx];
            _mask = animSet.Masks[idx];
        }

        _pixelAnimHeadOffsetY = ReferenceEquals(animSet, _walkAnimPixel) && (_qAnimIdx % 2 == 0) ? -2.0 : 0.0;
    }

    private bool IsStaticOpenEyeFrameForBlink() =>
        _currentSet is not null && _currentSet.Frames.Count > 0 && ReferenceEquals(PetImage.Source, _currentSet.Frames[0]);

    private EmoteSet? GetActiveThemeSipSet()
    {
        var themeId = _stats.IsDeskThemeUnlocked(_stats.ActiveDeskTheme) ? _stats.ActiveDeskTheme : "wood";
        if (_workSipByTheme.TryGetValue(themeId, out var set)) return set;
        return _workSipByTheme.TryGetValue("wood", out var fallback) ? fallback : null;
    }

    private void ResetCoffeeBreakState()
    {
        _sipAnimActive = false;
        _sipStepIndex = 0;
        _sipStepElapsed = 0;
        _sipFastPutDown = false;
        _sipCooldownSec = 6.0;
        SyncDeskMugVisibility(hideDeskMug: false);
    }

    private void SyncDeskMugVisibility(bool hideDeskMug)
    {
        var effectiveHide = hideDeskMug && _isWorking && IsPixelSkinActive;
        if (_deskMugHidden == effectiveHide) return;
        _deskMugHidden = effectiveHide;
        ApplyActiveDeskThemeSprites();
    }

    private void AdvanceCoffeeBreakState(double dt)
    {
        if (!_sipAnimActive) return;
        _sipStepElapsed += dt;
        var stepDur = SipStepDurations[Math.Clamp(_sipStepIndex, 0, SipStepDurations.Length - 1)];
        if (_sipFastPutDown) stepDur *= 0.55;

        if (_sipStepElapsed >= stepDur)
        {
            _sipStepElapsed -= stepDur;
            _sipStepIndex++;
            if (_sipStepIndex >= SipFrameTimeline.Length)
            {
                _sipAnimActive = false;
                _sipStepIndex = 0;
                _sipStepElapsed = 0;
                _sipFastPutDown = false;
                _sipCooldownSec = 10.5;
                _workAmbientClock = 0;
                SyncDeskMugVisibility(hideDeskMug: false);
            }
        }
    }

    private void ApplyActiveDeskThemeSprites()
    {
        var themeId = _stats.IsDeskThemeUnlocked(_stats.ActiveDeskTheme) ? _stats.ActiveDeskTheme : "wood";
        if (!_deskThemeSprites.TryGetValue(themeId, out var set) && !_deskThemeSprites.TryGetValue("wood", out set))
            return;

        _workChairBackSprite = set.Chair;
        _workChairArmSprite = set.ChairArm;
        var useNoMug = _deskMugHidden && _isWorking && IsPixelSkinActive && set.DeskNoMug0 is not null && set.DeskNoMug1 is not null;
        _workDesk0 = useNoMug ? set.DeskNoMug0 : set.Desk0;
        _workDesk1 = useNoMug ? set.DeskNoMug1 : set.Desk1;

        if (_workChairBackSprite is not null) WorkChairBackProp.Source = _workChairBackSprite;
        if (_workChairArmSprite is not null) WorkChairArmProp.Source = _workChairArmSprite;
        if (_workDesk0 is not null) WorkDeskProp.Source = _deskFrameAlt && _workDesk1 is not null ? _workDesk1 : _workDesk0;
    }

    private void SyncDeskOrnamentsAndPlantProps()
    {
        ApplyActiveDeskThemeSprites();

        var showDesk = _isWorking && !_stats.ExpeditionActive && !_transitionRunning && _workDesk0 is not null;
        var deskTop = IsPixelSkinActive ? 92.0 : 98.0;
        // 桌面顶面位于 deskTop + 35，摆件高 22px 且已严格底端贴齐 -> Canvas.Top = deskTop + 14，底边精准落在桌面平面零悬空
        Canvas.SetTop(DeskOrnamentLeftProp, deskTop + 14.0);
        Canvas.SetTop(DeskOrnamentRightProp, deskTop + 14.0);

        if (showDesk && !string.IsNullOrEmpty(_stats.DeskOrnamentLeft) && _souvenirDeskSprites.TryGetValue(_stats.DeskOrnamentLeft, out var leftImg))
        {
            DeskOrnamentLeftProp.Source = leftImg;
            DeskOrnamentLeftProp.Visibility = Visibility.Visible;
        }
        else
        {
            DeskOrnamentLeftProp.Visibility = Visibility.Collapsed;
        }

        if (showDesk && !string.IsNullOrEmpty(_stats.DeskOrnamentRight) && _souvenirDeskSprites.TryGetValue(_stats.DeskOrnamentRight, out var rightImg))
        {
            DeskOrnamentRightProp.Source = rightImg;
            DeskOrnamentRightProp.Visibility = Visibility.Visible;
        }
        else
        {
            DeskOrnamentRightProp.Visibility = Visibility.Collapsed;
        }

        // v0.23.1: 番茄钟小盆栽仅展示在像素小窝内，桌面端不显示
        FocusPlantProp.Visibility = Visibility.Collapsed;

        RefreshFocusPlantCardUi();
    }

    private void RefreshFocusPlantCardUi()
    {
        if (FocusPlantPreviewImg is null || FocusPlantStatusText is null || FocusPlantHarvestBtn is null) return;
        var stage = Math.Clamp(_stats.FocusPlantStage, 0, 3);
        FocusPlantPreviewImg.Source = _plantSprites[stage];
        FocusPlantStatusText.Text = stage switch
        {
            0 => $"小窝盆栽发芽中 (0/3) · 桌面专注照常浇水成长（已收获 {_stats.FocusPlantHarvests} 颗）",
            1 => "小窝盆栽嫩叶舒展 (1/3) · 再专注 2 轮即可结果",
            2 => "小窝盆栽开花啦 (2/3) · 再专注 1 轮结出神秘果实！",
            _ => "小窝里的神秘像素果实已成熟！点此或进小窝采摘～"
        };
        FocusPlantHarvestBtn.Visibility = stage >= 3 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnFocusPlantClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        TryHarvestFocusPlant();
    }

    private void OnHarvestFocusPlantClick(object sender, RoutedEventArgs e) => TryHarvestFocusPlant();

    private void TryHarvestFocusPlant()
    {
        if (!_stats.HarvestFocusPlant(out var msg))
        {
            ShowBubble(msg, 3.2);
            return;
        }

        _stats.Save();
        TriggerEatAnimation(2.0);
        _animator.PulseFeed();
        _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
        SpawnParticle(ParticleKind.Heart, 2);
        SpawnParticle(ParticleKind.Star, 3);
        SpawnParticle(ParticleKind.Coin, 2);
        RefreshStatsUi();
        ShowBubble(msg, 4.8);
    }

    private void RebuildDeskThemesListUi()
    {
        if (ShopDeskList is null) return;
        ShopDeskList.Children.Clear();

        foreach (var theme in DeskThemes.All)
        {
            var unlocked = _stats.IsDeskThemeUnlocked(theme.Id);
            var active = string.Equals(_stats.ActiveDeskTheme, theme.Id, StringComparison.OrdinalIgnoreCase);

            var card = new Border
            {
                Background = ShopCardBg, BorderBrush = active ? SwitchOnBrush : ShopCardBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 6, 8, 6), Margin = new Thickness(0, 0, 0, 5)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconFrame = new Border
            {
                Width = 46, Height = 36, Background = ShopIconBg, BorderBrush = ShopIconBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
            };
            var iconPath = Path.Combine(AssetsDir, "shop", theme.IconFile);
            if (File.Exists(iconPath))
            {
                var img = new Image { Source = LoadImage(iconPath), Width = 40, Height = 28, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                iconFrame.Child = img;
            }

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = theme.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ShopTitleBrush });
            info.Children.Add(new TextBlock { Text = theme.Description, FontSize = 9.5, Foreground = ShopSubBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1.5, 0, 0) });

            var btn = new Button
            {
                Content = active ? "使用中" : (unlocked ? "切换" : $"{theme.Price} 币"),
                Style = (Style)FindResource("ShopBuyButton"),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
                Tag = theme.Id
            };
            btn.Click += OnDeskThemeItemClick;

            Grid.SetColumn(iconFrame, 0); Grid.SetColumn(info, 1); Grid.SetColumn(btn, 2);
            grid.Children.Add(iconFrame); grid.Children.Add(info); grid.Children.Add(btn);
            card.Child = grid;
            ShopDeskList.Children.Add(card);
        }
    }

    private void OnDeskThemeItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string id) return;
        if (!_stats.BuyOrEquipDeskTheme(id, out var msg, out var purchased))
        {
            ShopFeedbackText.Text = msg;
            ShowBubble(msg, 3.4);
            return;
        }

        _stats.Save();
        ApplyActiveDeskThemeSprites();
        RefreshStatsUi();
        ShopFeedbackText.Text = msg;
        if (purchased) { _sfx.PlayWav("sfx_buy", _settings.SoundEnabled); SpawnParticle(ParticleKind.Star, 3); }
        _animator.PulseClick();
        ShowBubble(msg, 3.6);
    }

    private void OnBallHeaderHit()
    {
        _ballCombo++;
        _comboBadgeRemaining = 2.6;
        if (_ballCombo >= 2)
        {
            ComboBadgeText.Text = $"COMBO ×{_ballCombo}";
            ComboBadge.Visibility = Visibility.Visible;
        }

        var (isNew, bonus) = _stats.RecordBallCombo(_ballCombo, DateTime.Now);
        if (bonus > 0)
        {
            SpawnParticle(ParticleKind.Coin, 2);
            SpawnParticle(ParticleKind.Star, 2);
            _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
            var recTag = isNew ? "破纪录！" : "";
            ShowBubble($"顶球连击 ×{_ballCombo}！{recTag}奖励 +{bonus} 金币～", 3.2);
        }
    }

    private void ResetBallCombo()
    {
        _ballCombo = 0;
        _comboBadgeRemaining = 0;
        ComboBadge.Visibility = Visibility.Collapsed;
    }

    private void OnSelectExpeditionPack(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string id) return;
        _selectedExpeditionPack = ExpeditionPacks.Find(id).Id;
        SyncExpeditionPackButtons();
    }

    private void SyncExpeditionPackButtons()
    {
        if (PackNoneBtn is null || PackBentoBtn is null || PackVitaminBtn is null) return;
        ApplyPackChipStyle(PackNoneBtn, _selectedExpeditionPack == "none");
        ApplyPackChipStyle(PackBentoBtn, _selectedExpeditionPack == "bento");
        ApplyPackChipStyle(PackVitaminBtn, _selectedExpeditionPack == "vitamin");
    }

    private static void ApplyPackChipStyle(Button btn, bool selected)
    {
        btn.Background = selected ? MakeBrush("#F3DC9E") : MakeBrush("#FAF4E6");
        btn.BorderBrush = selected ? MakeBrush("#D7A947") : MakeBrush("#E6DAC0");
        btn.Foreground = selected ? MakeBrush("#5A3E0E") : MakeBrush("#6F634C");
    }

    private void OnExpeditionEncounterChoice(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag || !int.TryParse(tag, out var idx)) return;
        if (!_stats.ResolveEncounterChoice(idx, out var res)) return;

        _stats.Save();
        _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
        SpawnParticle(ParticleKind.Heart, 2);
        SpawnParticle(ParticleKind.Star, 2);
        RefreshStatsUi();
        RefreshExpeditionUi();
        ShowBubble(res, 5.0);
    }

    private void OnQuickDockJournal(object sender, RoutedEventArgs e) { HideQuickDock(); OpenJournalPanel(); }
    private void OnOpenJournal(object sender, RoutedEventArgs e) { CloseMenu(); OpenJournalPanel(); }
    private void OnCloseJournal(object sender, RoutedEventArgs e) => JournalPopup.IsOpen = false;

    private void OpenJournalPanel()
    {
        CloseOtherDialogs(JournalPopup);
        RefreshJournalUi();
        PositionDialogNearPet(JournalPopup, 338, 438);
        JournalPopup.IsOpen = true;
    }

    private void RefreshJournalUi()
    {
        if (JournalHabitTitle is null) return;
        _stats.EnsureDailyJournal(DateTime.Now);

        var primary = _stats.GetPrimaryHabitTitle();
        JournalHabitTitle.Text = primary;
        JournalSubHeader.Text = $"{DateTime.Now:yyyy-MM-dd} · 连续陪伴 {Math.Max(1, _stats.StreakDays)} 天 · 亲密度 Lv.{_stats.BondLevel} ({_stats.BondTitle})";

        JournalKeysText.Text = $"{_stats.TodayKeystrokes} 次";
        JournalFocusText.Text = $"{_stats.TodayFocusMinutes} 分钟";
        JournalCoinsText.Text = $"{_stats.TodayWorkCoins} 币";
        JournalFeedsText.Text = $"{_stats.TodayFeeds} 次";
        JournalExpText.Text = $"{_stats.TodayExpeditions} 次";
        JournalComboText.Text = $"{Math.Max(_stats.TodayBallBestCombo, _stats.BestBallCombo)} 连";

        var themeName = DeskThemes.Find(_stats.ActiveDeskTheme).Name;
        var ornCount = (string.IsNullOrEmpty(_stats.DeskOrnamentLeft) ? 0 : 1) + (string.IsNullOrEmpty(_stats.DeskOrnamentRight) ? 0 : 1);
        var sleepStr = _stats.TodaySleepMinutes > 0 ? $" · 今日熟睡 {_stats.TodaySleepMinutes} 分钟" : "";
        JournalPlantText.Text = $"盆栽 {_stats.FocusPlantStage}/3 阶（收获 {_stats.FocusPlantHarvests}） · 工位「{themeName}」（摆件 {ornCount}/2）{sleepStr}";
        JournalNoteText.Text = _stats.BuildDailyJournalNote();

        JournalTitlesWrap.Children.Clear();
        foreach (var title in _stats.GetUnlockedHabitTitles())
        {
            var isPrimary = string.Equals(title, primary, StringComparison.Ordinal);
            var chip = new Border
            {
                Background = isPrimary ? MakeBrush("#FBF1D6") : MakeBrush("#F4EFE0"),
                BorderBrush = isPrimary ? MakeBrush("#E3B34A") : MakeBrush("#E4D9BF"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 5, 4),
                Child = new TextBlock
                {
                    Text = title, FontSize = 10.5,
                    FontWeight = isPrimary ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = isPrimary ? MakeBrush("#8A5B14") : MakeBrush("#6F634C")
                }
            };
            JournalTitlesWrap.Children.Add(chip);
        }
    }

    private void OnToggleTypingSync(object sender, RoutedEventArgs e)
    {
        _settings.TypingSyncEnabled = !_settings.TypingSyncEnabled;
        _settings.Save();
        ApplySwitch(TypingSyncTrack, TypingSyncDot, _settings.TypingSyncEnabled);
        Native.ResetTypingKeyPollState();
    }

    private void OnToggleFocusPlant(object sender, RoutedEventArgs e)
    {
        _settings.FocusPlantVisible = !_settings.FocusPlantVisible;
        _settings.Save();
        ApplySwitch(FocusPlantTrack, FocusPlantDot, _settings.FocusPlantVisible);
        SyncPropsVisibility();
    }
}
