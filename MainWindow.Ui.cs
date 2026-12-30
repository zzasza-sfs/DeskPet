using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private static readonly SolidColorBrush HungerBrush = MakeBrush("#E0A030");
    private static readonly SolidColorBrush MoodBrush = MakeBrush("#E07A93");
    private static readonly SolidColorBrush HealthBrush = MakeBrush("#6FAF7C");
    private static readonly SolidColorBrush DangerBrush = MakeBrush("#D45B4B");
    private static readonly SolidColorBrush SwitchOnBrush = MakeBrush("#E3B34A");
    private static readonly SolidColorBrush SwitchOffBrush = MakeBrush("#E3DAC3");

    private static readonly SolidColorBrush BadgeHappyBg = MakeBrush("#EDF6E4");
    private static readonly SolidColorBrush BadgeNormalBg = MakeBrush("#F5EDDA");
    private static readonly SolidColorBrush BadgeWarnBg = MakeBrush("#FBEFD9");
    private static readonly SolidColorBrush BadgeDangerBg = MakeBrush("#FCE9E5");
    private static readonly SolidColorBrush BadgeWorkBg = MakeBrush("#E9F2FA");
    private static readonly SolidColorBrush BadgeDanceBg = MakeBrush("#F9EBF4");

    private static readonly SolidColorBrush BadgeHappyFg = MakeBrush("#4F7A38");
    private static readonly SolidColorBrush BadgeNormalFg = MakeBrush("#5C4F38");
    private static readonly SolidColorBrush BadgeWarnFg = MakeBrush("#9B651A");
    private static readonly SolidColorBrush BadgeDangerFg = MakeBrush("#A84534");
    private static readonly SolidColorBrush BadgeWorkFg = MakeBrush("#2E628E");
    private static readonly SolidColorBrush BadgeDanceFg = MakeBrush("#9C3C78");

    private static SolidColorBrush MakeBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private DispatcherTimer? _bubbleTimer;
    private DispatcherTimer? _typewriterTimer;
    private string _bubbleFullText = string.Empty;
    private int _bubbleCharIndex;
    private DateTime _lastBubbleAt = DateTime.MinValue;

    private DispatcherTimer _dockShowTimer = null!;
    private DispatcherTimer _dockHideTimer = null!;
    private DispatcherTimer _hoverDialogTimer = null!;
    private bool _hoverDialogSuppressedUntilLeave;

    internal int HoverDialogIntervalMsForTest => (int)Math.Round(_hoverDialogTimer.Interval.TotalMilliseconds);

    private void InitQuickDockTimers()
    {
        _dockShowTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(320) };
        _dockShowTimer.Tick += (_, _) => { _dockShowTimer.Stop(); ShowQuickDockIfAllowed(); };

        _dockHideTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(360) };
        _dockHideTimer.Tick += (_, _) => { _dockHideTimer.Stop(); if (!QuickDockRoot.IsMouseOver) QuickDockPopup.IsOpen = false; };

        _hoverDialogTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(2000) };
        _hoverDialogTimer.Tick += (_, _) => { _hoverDialogTimer.Stop(); TryAutoOpenDialogFromHover(); };
    }

    private void StopQuickDockTimers() { _dockShowTimer?.Stop(); _dockHideTimer?.Stop(); _hoverDialogTimer?.Stop(); }

    private void ScheduleHoverDialogShow()
    {
        if (_hoverDialogSuppressedUntilLeave || _isSleeping || _laserChaseActive || _transitionRunning || _isExiting || _dragging || _action == PetAction.Fall || _inOpenRoom || AnyModalDialogOpen)
            return;
        if (!_hoverDialogTimer.IsEnabled)
            _hoverDialogTimer.Start();
    }

    private void CancelHoverDialogShow() => _hoverDialogTimer?.Stop();

    internal void TriggerHoverDialogForTest() => TryAutoOpenDialogFromHover(skipCursorHitCheck: true);
    internal void ResetHoverDialogSuppressionForTest() => _hoverDialogSuppressedUntilLeave = false;

    private void TryAutoOpenDialogFromHover(bool skipCursorHitCheck = false)
    {
        if (_hoverDialogSuppressedUntilLeave || _isSleeping || _laserChaseActive || _transitionRunning || _isExiting || _dragging || _action == PetAction.Fall || _inOpenRoom || AnyModalDialogOpen)
            return;
        if (!IsVisible && !skipCursorHitCheck) return;

        if (!skipCursorHitCheck)
        {
            Native.GetCursorPos(out var cursor);
            if (!IsPetAt(new Point(cursor.X, cursor.Y)) && !_stats.ExpeditionActive) return;
        }

        OpenChatPanel(focusInput: false, fromHover: true);
    }

    private bool AnyModalDialogOpen =>
        MenuPopup.IsOpen || ChatPopup.IsOpen || SettingsPopup.IsOpen || ShopPopup.IsOpen || ToyBoxPopup.IsOpen || FocusPopup.IsOpen || ExpeditionPopup.IsOpen || JournalPopup.IsOpen;

    // 聊天对话框打开期间仍然允许悬停唤出首层悬浮功能栏（QuickDock）
    private bool AnyQuickDockBlockingDialogOpen =>
        MenuPopup.IsOpen || SettingsPopup.IsOpen || ShopPopup.IsOpen || ToyBoxPopup.IsOpen || FocusPopup.IsOpen || ExpeditionPopup.IsOpen || JournalPopup.IsOpen;

    internal bool CanShowQuickDockWhileChattingForTest => _settings.QuickDockEnabled && !AnyQuickDockBlockingDialogOpen;

    private void ScheduleQuickDockShow()
    {
        if (!_settings.QuickDockEnabled || _laserChaseActive || _transitionRunning || _isExiting || _dragging || _action == PetAction.Fall || AnyQuickDockBlockingDialogOpen) return;
        _dockHideTimer.Stop();
        if (!QuickDockPopup.IsOpen && !_dockShowTimer.IsEnabled) _dockShowTimer.Start();
    }

    private void ScheduleQuickDockHide()
    {
        _dockShowTimer.Stop();
        if (!QuickDockPopup.IsOpen) return;
        _dockHideTimer.Stop();
        _dockHideTimer.Start();
    }

    private void HideQuickDock() { _dockShowTimer?.Stop(); _dockHideTimer?.Stop(); QuickDockPopup.IsOpen = false; }

    private bool _suppressFpsSave;
    private bool _showApiKey;
    private Size _menuContentSize = Size.Empty;

    private void CloseOtherDialogs(Popup? keepOpen = null)
    {
        HideQuickDock();
        CancelHoverDialogShow();
        if (!ReferenceEquals(keepOpen, MenuPopup)) MenuPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, ChatPopup)) ChatPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, SettingsPopup)) SettingsPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, ShopPopup)) ShopPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, ToyBoxPopup)) ToyBoxPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, FocusPopup)) FocusPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, ExpeditionPopup)) ExpeditionPopup.IsOpen = false;
        if (!ReferenceEquals(keepOpen, JournalPopup)) JournalPopup.IsOpen = false;
    }

    private void HideAllPopups() { CloseOtherDialogs(null); BubblePopup.IsOpen = false; }

    private void ShowQuickDockIfAllowed()
    {
        if (!_settings.QuickDockEnabled || _laserChaseActive || !IsVisible || _dragging || _action == PetAction.Fall || AnyQuickDockBlockingDialogOpen) return;
        Native.GetCursorPos(out var cursor);
        if (!IsPetAt(new Point(cursor.X, cursor.Y)) && !_stats.ExpeditionActive) return;

        RefreshFocusAndWorkUi();
        PositionQuickDock();
        QuickDockPopup.IsOpen = true;
    }

    private void PositionQuickDock()
    {
        // 角色精灵四周含窗口 Pad(20) + 素材透明留白(约24~28px)，收紧水平偏移使其紧贴角色身体旁（约 12px 间距）
        const double dockW = 104.0, dockH = 334.0, bodyInset = 32.0, edge = 8.0;
        var pos = GetCurrentWindowTopLeftDip();
        var wa = GetCurrentMonitorWorkAreaDip();
        var margin = QuickDockRoot.Margin;

        var rightX = pos.X + Width - bodyInset;
        var leftX = pos.X + bodyInset - dockW;
        var x = rightX + dockW <= wa.Right - edge ? rightX
            : leftX >= wa.Left + edge ? leftX
            : Math.Max(wa.Left + edge, wa.Right - dockW - edge);

        var y = Math.Max(wa.Top + edge, Math.Min(pos.Y + Height * 0.52 - dockH / 2.0, wa.Bottom - dockH - edge));
        QuickDockPopup.PlacementTarget = this;
        QuickDockPopup.Placement = PlacementMode.Absolute;
        QuickDockPopup.HorizontalOffset = x - margin.Left;
        QuickDockPopup.VerticalOffset = y - margin.Top;
    }

    private void OnQuickDockMouseEnter(object sender, MouseEventArgs e) => _dockHideTimer.Stop();
    private void OnQuickDockMouseLeave(object sender, MouseEventArgs e) => ScheduleQuickDockHide();
    private void OnQuickDockChat(object sender, RoutedEventArgs e) { HideQuickDock(); OpenChatPanel(); }
    private void OnQuickDockFocus(object sender, RoutedEventArgs e) { HideQuickDock(); OpenFocusPanel(); }
    private void OnQuickDockWork(object sender, RoutedEventArgs e) { HideQuickDock(); ToggleWorkMode(); }
    private void OnQuickDockShop(object sender, RoutedEventArgs e) { HideQuickDock(); OpenShopPanel(); }
    private void OnQuickDockClipboard(object sender, RoutedEventArgs e) { HideQuickDock(); CloseMenu(); RunClipboardAssist("auto"); }
    private void OnQuickDockMenu(object sender, RoutedEventArgs e) { CloseOtherDialogs(MenuPopup); RefreshStatsUi(); PositionMenuOnRight(); MenuPopup.IsOpen = true; }
    private void OnQuickDockSettings(object sender, RoutedEventArgs e) { HideQuickDock(); OnOpenSettings(sender, e); }

    private void OnTogglePerchFromMenu(object sender, RoutedEventArgs e)
    {
        CloseMenu();
        if (_perchHwnd != IntPtr.Zero) { LeaveWindowPerch(startFall: true); ShowBubble("跳回桌面啦～", 2.4); }
        else TryPerchOnWindow(manualTrigger: true);
    }

    private void OnToggleToyBallFromMenu(object sender, RoutedEventArgs e)
    {
        CloseMenu();
        if (!_stats.ToyBallUnlocked) { OpenShopPanel(initialTab: 3); return; }
        ToggleToyBall();
    }

    private void RefreshStatsUi()
    {
        HungerBar.Value = _stats.Hunger; MoodBar.Value = _stats.Mood; HealthBar.Value = _stats.Health;
        HungerText.Text = $"{_stats.Hunger:F0}"; MoodText.Text = $"{_stats.Mood:F0}"; HealthText.Text = $"{_stats.Health:F0}";
        HungerBar.Foreground = _stats.Hunger < 30 ? DangerBrush : HungerBrush;
        MoodBar.Foreground = _stats.Mood < 30 ? DangerBrush : MoodBrush;
        HealthBar.Foreground = _stats.Health < 60 ? DangerBrush : HealthBrush;

        if (_stats.ExpeditionActive) { ConditionText.Text = "状态：探险中"; ConditionBadge.Background = BadgeWorkBg; ConditionText.Foreground = BadgeWorkFg; }
        else if (_isSleeping) { ConditionText.Text = _isCurfewSleep ? "状态：夜间熟睡" : "状态：小憩中"; ConditionBadge.Background = BadgeSleepBg; ConditionText.Foreground = BadgeSleepFg; }
        else if (_isMusicDancing) { ConditionText.Text = "状态：听歌蹦迪"; ConditionBadge.Background = BadgeDanceBg; ConditionText.Foreground = BadgeDanceFg; }
        else if (_isWorking)
        {
            (ConditionText.Text, ConditionBadge.Background, ConditionText.Foreground) = PetStats.GetWorkFatigueStage(_workElapsedSeconds) switch
            {
                WorkFatigueStage.HealthDrain => ("状态：过劳打工", BadgeDangerBg, BadgeDangerFg),
                WorkFatigueStage.RestRecommended => ("状态：打工偏累", BadgeWarnBg, BadgeWarnFg),
                _ => ("状态：打工中", BadgeWorkBg, BadgeWorkFg)
            };
        }
        else if (_focusPhase == FocusPhase.Work) { ConditionText.Text = "状态：专注中"; ConditionBadge.Background = BadgeHappyBg; ConditionText.Foreground = BadgeHappyFg; }
        else
        {
            ConditionText.Text = $"状态：{_stats.ConditionLabel}";
            (ConditionBadge.Background, ConditionText.Foreground) = _stats.Condition switch
            {
                PetCondition.Happy => (BadgeHappyBg, BadgeHappyFg),
                PetCondition.Hungry => (BadgeWarnBg, BadgeWarnFg),
                PetCondition.Starving or PetCondition.Sick => (BadgeDangerBg, BadgeDangerFg),
                _ => (BadgeNormalBg, BadgeNormalFg)
            };
        }

        MenuCoinText.Text = $"金币 {_stats.Coins}";
        MoodNote.Text = $"互动 {_stats.Interactions}";
        CompanionSummary.Text = _stats.WorkMinutesTotal > 0
            ? $"陪伴 {Math.Max(1, _stats.StreakDays)} 天 · 专注 {_stats.PomodorosCompleted} 次 · 打工 {_stats.WorkMinutesTotal} 分"
            : $"陪伴 {Math.Max(1, _stats.StreakDays)} 天 · 专注 {_stats.PomodorosCompleted} 次";

        BondTitleText.Text = _stats.BondTitle;
        BondText.Text = $"Lv.{_stats.BondLevel}";
        BondBar.Value = _stats.BondMaxed ? 100 : Math.Clamp((_stats.BondPoints - _stats.BondLevelFloor) * 100.0 / Math.Max(1, _stats.BondLevelCeiling - _stats.BondLevelFloor), 0, 100);

        HungerRow.ToolTip = $"饱食度 {_stats.Hunger:F1}/100 · 可投喂文件或在「小卖部」购买食物补充";
        MoodRow.ToolTip = $"心情值 {_stats.Mood:F1}/100 · 摸头、玩弹力球、听歌、完成番茄钟或吃美食都能提升心情";
        HealthRow.ToolTip = $"健康值 {_stats.Health:F1}/100 · 连续打工超 6 小时掉健康，可在「小卖部」买药快速恢复";
        BondRow.ToolTip = _stats.BondMaxed
            ? $"亲密度 {_stats.BondPoints}（已满级 · 投喂 ×{_stats.FeedMultiplier:F1} · 打工 {PetStats.CoinsPerHour} 币/小时）"
            : $"亲密度 {_stats.BondPoints}/{_stats.BondLevelCeiling}（距下一级还差 {_stats.BondLevelCeiling - _stats.BondPoints} 点 · 打工 {PetStats.CoinsPerHour} 币/小时）";

        var quest = _stats.CurrentQuest;
        QuestReward.Text = _stats.QuestDone ? "已领取" : $"+{quest.Reward} 亲密 · +15币";
        QuestTitle.Text = _stats.QuestDone ? $"{quest.Title} · 已完成" : $"{quest.Title}　{_stats.QuestProgress}/{quest.Target}";
        QuestBar.Value = _stats.QuestDone ? 100 : Math.Clamp(_stats.QuestProgress * 100.0 / Math.Max(1, quest.Target), 0, 100);

        CleanStats.Text = _stats.FilesCleaned > 0 ? $"已投喂清理 {_stats.FilesCleaned} 个文件 · {FormatBytes(_stats.BytesCleaned)}" : "把不需要的文件拖到我身上即可投喂清理";
        MenuExpeditionHint.Text = _stats.ExpeditionActive ? "探险中…" : $"图鉴 {_stats.CollectedSouvenirs.Count}/{SouvenirCatalog.All.Length}";
        if (MenuHabitTitleHint is not null) MenuHabitTitleHint.Text = _stats.GetPrimaryHabitTitle();
        if (MenuRoomHint is not null && _roomLayout is not null) { var cz = GetCurrentRoomCozy(); MenuRoomHint.Text = $"温馨 Lv.{cz.Level} · {RoomCatalog.GetTier(_roomLayout.Tier).Name}"; }
        if (_inOpenRoom && _roomWindow is not null) _roomWindow.SyncVisualsFromOwner();
        if (MenuSleepLabel is not null && MenuSleepHint is not null)
        {
            if (_isSleeping && (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now)))
            {
                MenuSleepLabel.Text = "夜间熟睡中";
                MenuSleepHint.Text = "明早 7 点起床";
            }
            else if (_isSleeping)
            {
                MenuSleepLabel.Text = "叫醒起床";
                MenuSleepHint.Text = "恢复健康中…";
            }
            else
            {
                MenuSleepLabel.Text = "去床上睡觉";
                MenuSleepHint.Text = "恢复健康 · 23点自动";
            }
        }
        if (QuickDockSleepText is not null)
            QuickDockSleepText.Text = _isSleeping ? (_isCurfewSleep ? "熟睡中" : "叫醒它") : "去睡觉";
        MenuPerchHint.Text = _perchHwnd != IntPtr.Zero ? $"在 {_perchProcName} 顶 · 回桌面" : "跳上去坐坐";

        RefreshAccessoryHint();
        RefreshFocusAndWorkUi();
        RefreshShopUi();
        RefreshToyBoxUi();
        SyncPropsVisibility();
        UpdateHints();

        _animator.SetSadness(_stats.Sadness);
        SyncMoodMotion();
    }

    private static void ApplySwitch(Border track, Ellipse knob, bool isOn)
    {
        track.Background = isOn ? SwitchOnBrush : SwitchOffBrush;
        knob.HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    private void SyncSettingsFlags()
    {
        ApplySwitch(PixelSkinTrack, PixelSkinDot, _settings.PixelSkinEnabled);
        ApplySwitch(TypingSyncTrack, TypingSyncDot, _settings.TypingSyncEnabled);
        ApplySwitch(FocusPlantTrack, FocusPlantDot, _settings.FocusPlantVisible);
        ApplySwitch(TopmostTrack, TopmostDot, _topmost);
        ApplySwitch(HideFullscreenTrack, HideFullscreenDot, _settings.HideOnFullscreen);
        ApplySwitch(PixelHitTrack, PixelHitDot, _pixelHitTest);
        ApplySwitch(AutoStartTrack, AutoStartDot, _autoStart);
        ApplySwitch(GravityTrack, GravityDot, _settings.GravityDropEnabled);
        ApplySwitch(QuickDockTrack, QuickDockDot, _settings.QuickDockEnabled);
        ApplySwitch(PerchTrack, PerchDot, _settings.WindowPerchEnabled);
        ApplySwitch(MusicDanceTrack, MusicDanceDot, _settings.MusicDanceEnabled);
        ApplySwitch(AwarenessTrack, AwarenessDot, _settings.WindowAwarenessEnabled);
        ApplySwitch(CareTrack, CareDot, _settings.CareReminderEnabled);
        ApplySwitch(SoundTrack, SoundDot, _settings.SoundEnabled);
        ApplySwitch(TransitionFxTrack, TransitionFxDot, _settings.TransitionFxEnabled);
    }

    private bool EnsureMenuSize()
    {
        if (MenuPopup.Child is not FrameworkElement child) return false;
        if (_menuContentSize.Width < 2)
        {
            var m = child.Margin;
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _menuContentSize = new Size(child.DesiredSize.Width - m.Left - m.Right, child.DesiredSize.Height - m.Top - m.Bottom);
        }
        return _menuContentSize.Width >= 2 && _menuContentSize.Height >= 2;
    }

    private void PositionMenuOnRight()
    {
        if (!EnsureMenuSize()) return;
        var m = ((FrameworkElement)MenuPopup.Child).Margin;
        var menuW = _menuContentSize.Width; var menuH = _menuContentSize.Height;
        const double bodyInset = 28.0, edge = 8.0;
        var pos = GetCurrentWindowTopLeftDip(); var wa = GetCurrentMonitorWorkAreaDip();

        var rightX = pos.X + Width - bodyInset;
        var leftX = pos.X + bodyInset - menuW;
        var x = rightX + menuW <= wa.Right - edge ? rightX
            : leftX >= wa.Left + edge ? leftX
            : Math.Max(wa.Left + edge, wa.Right - menuW - edge);
        var y = Math.Max(wa.Top + edge, Math.Min(pos.Y + Height / 2 - menuH / 2, wa.Bottom - menuH - edge));

        MenuPopup.PlacementTarget = this; MenuPopup.Placement = PlacementMode.Absolute;
        MenuPopup.HorizontalOffset = x - m.Left; MenuPopup.VerticalOffset = y - m.Top;
    }

    private void PositionMenuAtCursor()
    {
        if (!EnsureMenuSize()) return;
        var m = ((FrameworkElement)MenuPopup.Child).Margin;
        var menuW = _menuContentSize.Width; var menuH = _menuContentSize.Height;
        const double edge = 8.0;
        Native.GetCursorPos(out var cursor);
        var dpi = VisualTreeHelper.GetDpi(this);
        var wa = SystemParameters.WorkArea;
        var x = Math.Max(wa.Left + edge, Math.Min(cursor.X / dpi.DpiScaleX - menuW / 2, wa.Right - menuW - edge));
        var y = Math.Max(wa.Top + edge, Math.Min(cursor.Y / dpi.DpiScaleY - menuH - 12, wa.Bottom - menuH - edge));

        MenuPopup.PlacementTarget = this; MenuPopup.Placement = PlacementMode.Absolute;
        MenuPopup.HorizontalOffset = x - m.Left; MenuPopup.VerticalOffset = y - m.Top;
    }

    private void PositionDialogNearPet(Popup popup, double dialogW, double approxH)
    {
        const double gap = 8.0, edge = 10.0;
        var useRoom = _inOpenRoom && _roomWindow is not null && _roomWindow.IsVisible;
        var anchorW = useRoom ? (_roomWindow!.ActualWidth > 10 ? _roomWindow.ActualWidth : 460) : Width;
        var anchorH = useRoom ? (_roomWindow!.ActualHeight > 10 ? _roomWindow.ActualHeight : 320) : Height;
        var pos = useRoom ? new Point(_roomWindow!.Left, _roomWindow.Top) : GetCurrentWindowTopLeftDip();
        var wa = useRoom ? SystemParameters.WorkArea : GetCurrentMonitorWorkAreaDip();
        var margin = (popup.Child as FrameworkElement)?.Margin ?? new Thickness(12);

        // 桌面端扣除头顶透明留白（Pad 20 + 角色头顶偏移约 44），使弹窗紧贴桌宠上方/侧边而不漂远
        var visualTopOffset = useRoom ? 0.0 : (Pad + 36.0);
        var sideInset = useRoom ? -gap : 28.0;
        var x = pos.X + anchorW / 2.0 - dialogW / 2.0;
        var y = pos.Y + visualTopOffset - approxH - gap;

        if (y < wa.Top + edge)
        {
            y = Math.Max(wa.Top + edge, Math.Min(pos.Y + anchorH / 2.0 - approxH / 2.0, wa.Bottom - approxH - edge));
            var rightX = pos.X + anchorW - sideInset; var leftX = pos.X + sideInset - dialogW;
            x = rightX + dialogW <= wa.Right - edge ? rightX : leftX >= wa.Left + edge ? leftX : Math.Max(wa.Left + edge, wa.Right - dialogW - edge);
        }
        else x = Math.Max(wa.Left + edge, Math.Min(x, wa.Right - dialogW - edge));

        popup.PlacementTarget = useRoom ? (UIElement)_roomWindow! : this;
        popup.Placement = PlacementMode.Absolute;
        popup.HorizontalOffset = x - margin.Left; popup.VerticalOffset = y - margin.Top;
    }

    internal double ChatVerticalOffsetForTest => ChatPopup.VerticalOffset;
    internal double BubbleHorizontalOffsetForTest => BubblePopup.HorizontalOffset;
    internal double BubbleVerticalOffsetForTest => BubblePopup.VerticalOffset;

    /// <summary>
    /// v0.91.2 Galgame 聊天对话框始终紧贴居中固定在桌宠正下方（若贴近屏幕底边则自动贴底防裁切）。
    /// </summary>
    private void PositionChatBelowPet()
    {
        const double dialogW = 464.0, edge = 8.0;
        var approxH = 216.0 + (_chatModelPanelOpen ? 190.0 : 0.0) + (_galLogOpen ? 155.0 : 0.0);
        var useRoom = _inOpenRoom && _roomWindow is not null && _roomWindow.IsVisible;
        var anchorW = useRoom ? (_roomWindow!.ActualWidth > 10 ? _roomWindow.ActualWidth : 460) : Width;
        var anchorH = useRoom ? (_roomWindow!.ActualHeight > 10 ? _roomWindow.ActualHeight : 320) : Height;
        var pos = useRoom ? new Point(_roomWindow!.Left, _roomWindow.Top) : GetCurrentWindowTopLeftDip();
        var wa = useRoom ? SystemParameters.WorkArea : GetCurrentMonitorWorkAreaDip();
        var margin = (ChatPopup.Child as FrameworkElement)?.Margin ?? new Thickness(12);

        var x = Math.Clamp(pos.X + anchorW / 2.0 - dialogW / 2.0, wa.Left + edge, Math.Max(wa.Left + edge, wa.Right - dialogW - edge));
        // Tightly below pet's visual feet
        var rawY = useRoom ? (pos.Y + anchorH + 4.0) : (pos.Y + anchorH - Pad + 1.0);
        var y = Math.Clamp(rawY, wa.Top + edge, Math.Max(wa.Top + edge, wa.Bottom - approxH - edge));

        ChatPopup.PlacementTarget = useRoom ? (UIElement)_roomWindow! : this;
        ChatPopup.Placement = PlacementMode.Absolute;
        ChatPopup.HorizontalOffset = x - margin.Left;
        ChatPopup.VerticalOffset = y - margin.Top;
    }

    private void ToggleWindowFromTray()
    {
        if (_inOpenRoom && _roomWindow is not null)
        {
            if (_roomWindow.IsVisible && !_hiddenByUser)
            {
                _hiddenByUser = true;
                HideAllPopups();
                _roomWindow.Hide();
                if (!App.IsAutomatedTest && IsVisible) Hide();
            }
            else
            {
                _hiddenByUser = false;
                if (!App.IsAutomatedTest && IsVisible) Hide();
                _roomWindow.Show();
                _roomWindow.Activate();
                _roomWindow.SyncVisualsFromOwner();
            }
            return;
        }

        if (IsVisible && !_hiddenByUser) { _hiddenByUser = true; HideAllPopups(); StopFrameLoop(); _emoteTimer?.Stop(); Hide(); }
        else { _hiddenByUser = false; Show(); EnsureEmoteTimer(); StartFrameLoop(); Dispatcher.BeginInvoke(() => ShowBubble(PetLines.Pick(PetLines.Greeting), 3.5), DispatcherPriority.Background); }
    }

    private void ShowMenuAtCursor()
    {
        if (_inOpenRoom && _roomWindow is not null)
        {
            if (!_roomWindow.IsVisible)
            {
                _hiddenByUser = false;
                _roomWindow.Show();
                _roomWindow.SyncVisualsFromOwner();
            }
            if (!App.IsAutomatedTest && IsVisible) Hide();
            CloseOtherDialogs(MenuPopup); RefreshStatsUi(); PositionMenuAtCursor(); MenuPopup.IsOpen = true;
            return;
        }

        if (!IsVisible) { _hiddenByUser = false; Show(); EnsureEmoteTimer(); StartFrameLoop(); }
        CloseOtherDialogs(MenuPopup); RefreshStatsUi(); PositionMenuAtCursor(); MenuPopup.IsOpen = true;
    }

    private void CloseMenu() => MenuPopup.IsOpen = false;

    private void UpdateHints()
    {
        if (ChatHint is not null)
        {
            ChatHint.Text = _settings.HasAiConfig
                ? $"API · {(string.IsNullOrWhiteSpace(_settings.ChatModel) ? "模型" : _settings.ChatModel)}"
                : "无模型对话";
        }
    }

    private void ShowBubble(string text, double seconds = 3.0, bool animateTypewriter = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        _bubbleFullText = text.Trim();
        _typewriterTimer?.Stop();

        if (_inOpenRoom && _roomWindow is not null && _roomWindow.IsVisible)
        {
            _lastBubbleAt = DateTime.Now;
            _roomWindow.ShowRoomBubble(_bubbleFullText, seconds);
            return;
        }

        BubbleText.Text = _bubbleFullText;
        BubblePopup.PlacementTarget = this;
        PositionBubble();

        var wasOpen = BubblePopup.IsOpen;
        BubblePopup.IsOpen = true;
        _lastBubbleAt = DateTime.Now;

        if (!wasOpen)
        {
            BubbleRoot.BeginAnimation(OpacityProperty, null);
            BubbleSlide.BeginAnimation(TranslateTransform.YProperty, null);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BubbleRoot.Opacity = 0; BubbleSlide.Y = 6;
            BubbleRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            BubbleSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        }

        if (animateTypewriter && _bubbleFullText.Length > 2)
        {
            _bubbleCharIndex = 1;
            BubbleText.Text = _bubbleFullText[..1];
            var intervalMs = Math.Clamp(1100 / Math.Max(1, _bubbleFullText.Length), 16, 30);
            if (_typewriterTimer is null)
            {
                _typewriterTimer = new DispatcherTimer(DispatcherPriority.Normal);
                _typewriterTimer.Tick += (_, _) =>
                {
                    if (_bubbleCharIndex >= _bubbleFullText.Length) { _typewriterTimer!.Stop(); return; }
                    _bubbleCharIndex = Math.Min(_bubbleFullText.Length, _bubbleCharIndex + 1);
                    BubbleText.Text = _bubbleFullText[.._bubbleCharIndex];
                };
            }
            _typewriterTimer.Interval = TimeSpan.FromMilliseconds(intervalMs);
            _typewriterTimer.Start();
        }
        else BubbleText.Text = _bubbleFullText;

        if (_bubbleTimer is null)
        {
            _bubbleTimer = new DispatcherTimer(DispatcherPriority.Normal);
            _bubbleTimer.Tick += (_, _) => { _bubbleTimer!.Stop(); _typewriterTimer?.Stop(); BubblePopup.IsOpen = false; };
        }
        _bubbleTimer.Stop();
        _bubbleTimer.Interval = TimeSpan.FromSeconds(seconds);
        _bubbleTimer.Start();
    }

    /// <summary>
    /// v0.91.2 互动消息条紧贴桌宠头部左右侧（扣除窗口 Pad 与精灵图两侧透明留白，距离头部仅 ~8px）并随移动实时跟随！
    /// </summary>
    private void PositionBubble()
    {
        const double edge = 8.0;
        const double headSideInset = 54.0; // Window Pad(20) + head side transparent margin(~34) -> sits right beside pet's cheek!
        BubbleCard.Measure(new Size(228, double.PositiveInfinity));
        var cardW = Math.Max(46.0, BubbleCard.DesiredSize.Width);
        var cardH = Math.Max(30.0, BubbleCard.DesiredSize.Height);
        var margin = BubbleRoot.Margin;

        var pos = GetCurrentWindowTopLeftDip();
        var wa = GetCurrentMonitorWorkAreaDip();

        // Align vertically right beside the pet's head/face (sprite head starts at y≈44 inside Stage)
        var headY = Math.Clamp(pos.Y + Pad + 36.0, wa.Top + edge, Math.Max(wa.Top + edge, wa.Bottom - cardH - edge));
        var rightX = pos.X + Width - headSideInset;
        var leftX = pos.X + headSideInset - cardW;

        double x;
        if (_facing >= 0)
        {
            x = rightX + cardW <= wa.Right - edge ? rightX
                : leftX >= wa.Left + edge ? leftX
                : Math.Max(wa.Left + edge, wa.Right - cardW - edge);
        }
        else
        {
            x = leftX >= wa.Left + edge ? leftX
                : rightX + cardW <= wa.Right - edge ? rightX
                : Math.Max(wa.Left + edge, wa.Right - cardW - edge);
        }

        BubbleTailHost.Visibility = Visibility.Collapsed;
        BubblePopup.HorizontalOffset = x - margin.Left;
        BubblePopup.VerticalOffset = headY - margin.Top;
    }

    private void TrySay(string[] pool, double minGapSeconds)
    {
        if ((DateTime.Now - _lastBubbleAt).TotalSeconds < minGapSeconds) return;
        ShowBubble(PetLines.Pick(pool));
    }

    private void OnDialogDrag(object sender, DragDeltaEventArgs e)
    {
        var popup = ((sender as FrameworkElement)?.Tag as string) switch
        {
            "chat" => ChatPopup, "settings" => SettingsPopup, "focus" => FocusPopup, "shop" => ShopPopup, "toybox" => ToyBoxPopup, "expedition" => ExpeditionPopup, "journal" => JournalPopup, _ => null
        };
        if (popup is null) return;
        popup.HorizontalOffset += e.HorizontalChange;
        popup.VerticalOffset += e.VerticalChange;
    }

    private void OnOpenSettings(object sender, RoutedEventArgs e)
    {
        CloseOtherDialogs(SettingsPopup);
        _suppressFpsSave = true;
        FpsSlider.Value = _settings.AnimationFps;
        FpsValue.Text = _settings.AnimationFps.ToString();
        _suppressFpsSave = false;

        AiEndpointInput.Text = _settings.ChatEndpoint;
        AiKeyPassword.Password = _settings.ChatApiKey;
        AiKeyInput.Text = _settings.ChatApiKey;
        AiModelInput.Text = _settings.ChatModel;
        SetApiKeyVisibility(false);
        AiStatus.Text = _settings.HasAiConfig ? "已启用 AI" : "当前为本地聊天";

        SyncSettingsFlags();
        SyncWeatherSettingsUi();
        PositionDialogNearPet(SettingsPopup, 292, 588);
        SettingsPopup.IsOpen = true;
    }

    private void OnCloseSettings(object sender, RoutedEventArgs e)
    {
        _settings.SetFps((int)Math.Round(FpsSlider.Value));
        if (WeatherCityInput is not null) _settings.WeatherCity = WeatherCityInput.Text.Trim();
        _settings.Save();
        UpdateHints();
        SettingsPopup.IsOpen = false;
    }

    private void OnFpsSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (FpsValue is null || _settings is null) return;
        var fps = (int)Math.Round(e.NewValue);
        FpsValue.Text = fps.ToString();
        if (_suppressFpsSave || !IsInitialized) return;
        _settings.SetFps(fps);
    }

    private void OnUseDeepSeek(object sender, RoutedEventArgs e)
    {
        AiEndpointInput.Text = "https://api.deepseek.com/chat/completions";
        AiModelInput.Text = "deepseek-chat";
        AiStatus.Text = "已填入 DeepSeek 配置，填密钥后保存";
    }

    private void SetApiKeyVisibility(bool show)
    {
        if (show) AiKeyInput.Text = AiKeyPassword.Password;
        else AiKeyPassword.Password = AiKeyInput.Text;
        _showApiKey = show;
        AiKeyInput.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        AiKeyPassword.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        AiKeyToggleBtn.Content = show ? "隐藏" : "显示";
    }

    private void OnToggleApiKeyVisibility(object sender, RoutedEventArgs e) => SetApiKeyVisibility(!_showApiKey);

    private void OnSaveAi(object sender, RoutedEventArgs e)
    {
        var keyText = _showApiKey ? AiKeyInput.Text : AiKeyPassword.Password;
        AiKeyInput.Text = keyText; AiKeyPassword.Password = keyText;
        _settings.ChatEndpoint = AiEndpointInput.Text.Trim();
        _settings.ChatApiKey = keyText.Trim();
        _settings.ChatModel = AiModelInput.Text.Trim();
        _settings.UseAiChat = !string.IsNullOrWhiteSpace(_settings.ChatApiKey);
        _settings.Save();
        UpdateHints();
        SyncChatModelSettingsUi();
        AiStatus.Text = _settings.HasAiConfig ? "已启用 AI" : "当前为本地聊天";
        ShowBubble(_settings.HasAiConfig ? "AI 人格、多轮记忆与旅行明信片已就绪" : "已切换为本地聊天");
    }

    private void OnTogglePixelSkin(object sender, RoutedEventArgs e)
    {
        _settings.PixelSkinEnabled = !_settings.PixelSkinEnabled;
        _settings.Save();
        ApplySwitch(PixelSkinTrack, PixelSkinDot, _settings.PixelSkinEnabled);
        ApplySkin(_settings.PixelSkinEnabled, crossfade: true);
        ShowBubble(IsPixelSkinActive ? "切换为 Q 版像素皮肤啦～" : "切回原版 3D 形象啦～", 2.4);
    }

    private void OnToggleTopmost(object sender, RoutedEventArgs e) { _topmost = !_topmost; Topmost = _topmost; if (_roomWindow is not null) _roomWindow.Topmost = _topmost; ApplySwitch(TopmostTrack, TopmostDot, _topmost); }
    private void OnToggleHideOnFullscreen(object sender, RoutedEventArgs e)
    {
        _settings.HideOnFullscreen = !_settings.HideOnFullscreen;
        _settings.Save();
        ApplySwitch(HideFullscreenTrack, HideFullscreenDot, _settings.HideOnFullscreen);
        SyncFullscreenState();
    }
    private void OnTogglePixelHitTest(object sender, RoutedEventArgs e) { _pixelHitTest = !_pixelHitTest; ApplySwitch(PixelHitTrack, PixelHitDot, _pixelHitTest); }
    private void OnToggleAutoStart(object sender, RoutedEventArgs e) { var next = !_autoStart; if (AppSettings.SetAutoStart(next)) { _autoStart = next; ApplySwitch(AutoStartTrack, AutoStartDot, _autoStart); } }
    private void OnToggleGravityDrop(object sender, RoutedEventArgs e) { _settings.GravityDropEnabled = !_settings.GravityDropEnabled; _settings.Save(); ApplySwitch(GravityTrack, GravityDot, _settings.GravityDropEnabled); if (!_settings.GravityDropEnabled && _action == PetAction.Fall) EndFall(false); }
    private void OnToggleQuickDock(object sender, RoutedEventArgs e) { _settings.QuickDockEnabled = !_settings.QuickDockEnabled; _settings.Save(); ApplySwitch(QuickDockTrack, QuickDockDot, _settings.QuickDockEnabled); if (!_settings.QuickDockEnabled) HideQuickDock(); }
    private void OnToggleWindowPerch(object sender, RoutedEventArgs e) { _settings.WindowPerchEnabled = !_settings.WindowPerchEnabled; _settings.Save(); ApplySwitch(PerchTrack, PerchDot, _settings.WindowPerchEnabled); if (!_settings.WindowPerchEnabled && _perchHwnd != IntPtr.Zero) LeaveWindowPerch(true); }
    private void OnToggleMusicDance(object sender, RoutedEventArgs e) { _settings.MusicDanceEnabled = !_settings.MusicDanceEnabled; _settings.Save(); ApplySwitch(MusicDanceTrack, MusicDanceDot, _settings.MusicDanceEnabled); if (!_settings.MusicDanceEnabled && _isMusicDancing) { _isMusicDancing = false; _animator.SetMusicBeat(0); SyncMoodMotion(); SyncAccessoryVisual(); RefreshStatsUi(); } }
    private void OnToggleWindowAwareness(object sender, RoutedEventArgs e) { _settings.WindowAwarenessEnabled = !_settings.WindowAwarenessEnabled; _settings.Save(); ApplySwitch(AwarenessTrack, AwarenessDot, _settings.WindowAwarenessEnabled); }
    private void OnToggleCareReminder(object sender, RoutedEventArgs e) { _settings.CareReminderEnabled = !_settings.CareReminderEnabled; _settings.Save(); ApplySwitch(CareTrack, CareDot, _settings.CareReminderEnabled); }
    private void OnToggleSound(object sender, RoutedEventArgs e) { _settings.SoundEnabled = !_settings.SoundEnabled; _settings.Save(); ApplySwitch(SoundTrack, SoundDot, _settings.SoundEnabled); }
    private void OnToggleTransitionFx(object sender, RoutedEventArgs e) { _settings.TransitionFxEnabled = !_settings.TransitionFxEnabled; _settings.Save(); ApplySwitch(TransitionFxTrack, TransitionFxDot, _settings.TransitionFxEnabled); }
}
