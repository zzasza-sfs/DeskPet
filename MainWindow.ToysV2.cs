using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPet;

public partial class MainWindow
{
    private BitmapImage? _paperPlaneSprite;
    private BitmapImage? _laserDotSprite;
    private BitmapImage? _laserPointerSprite;
    private bool _laserChaseActive;
    private bool _activeToyIsPlane;
    private double _laserRewardCooldown;
    private double _laserGraceSeconds;
    private double _desktopTheaterClock = 240.0;
    private LaserHudWindow? _laserHudWindow;
    private LaserDotOverlayWindow? _laserDotWindow;

    internal bool IsLaserChaseActiveForTest => _laserChaseActive;
    internal bool HasLaserHudOpenForTest => _laserHudWindow is not null && _laserHudWindow.IsVisible;
    internal bool IsToyBoxOpenForTest => ToyBoxPopup is not null && ToyBoxPopup.IsOpen;
    internal bool HasV070ToySpritesForTest => _paperPlaneSprite is not null && _laserDotSprite is not null;
    internal bool HasV091LaserPointerSpriteForTest => _laserPointerSprite is not null;
    internal bool IsStickyNoteVisibleForTest => DesktopStickyNoteBorder is not null && DesktopStickyNoteBorder.Visibility == Visibility.Visible;

    internal void OpenToyBoxForTest() => OpenToyBoxPanel();
    internal void CloseToyBoxForTest() => ToyBoxPopup.IsOpen = false;
    internal FrameworkElement? ToyBoxContent => ToyBoxPopup.Child as FrameworkElement;

    private void LoadV070ToyAssets()
    {
        var toyDir = Path.Combine(AssetsDir, "toys");
        _paperPlaneSprite = TryLoadFxImage(Path.Combine(toyDir, "toy_paper_plane.png"));
        _laserDotSprite = TryLoadFxImage(Path.Combine(toyDir, "toy_laser_dot.png"));
        _laserPointerSprite = TryLoadFxImage(Path.Combine(toyDir, "toy_laser_pointer.png"));

        if (_toyBallSprite is not null && ToyBoxBallImg is not null)
            ToyBoxBallImg.Source = _toyBallSprite;
        if (_laserPointerSprite is not null)
        {
            if (ShopLaserPreviewImg is not null) ShopLaserPreviewImg.Source = _laserPointerSprite;
            if (ToyBoxLaserImg is not null) ToyBoxLaserImg.Source = _laserPointerSprite;
        }
        if (_paperPlaneSprite is not null)
        {
            if (ShopPlanePreviewImg is not null) ShopPlanePreviewImg.Source = _paperPlaneSprite;
            if (ToyBoxPlaneImg is not null) ToyBoxPlaneImg.Source = _paperPlaneSprite;
        }

        SyncDesktopStickyNoteVisual();
    }

    internal void OpenToyBoxPanel()
    {
        CloseOtherDialogs(ToyBoxPopup);
        RefreshToyBoxUi();
        PositionDialogNearPet(ToyBoxPopup, 306, 268);
        ToyBoxPopup.IsOpen = true;
    }

    private void RefreshToyBoxUi()
    {
        if (ToyBoxBallImg is not null && _toyBallSprite is not null) ToyBoxBallImg.Source = _toyBallSprite;
        if (ToyBoxLaserImg is not null && _laserPointerSprite is not null) ToyBoxLaserImg.Source = _laserPointerSprite;
        if (ToyBoxPlaneImg is not null && _paperPlaneSprite is not null) ToyBoxPlaneImg.Source = _paperPlaneSprite;

        var ballOut = _toyBall is not null && !_activeToyIsPlane;
        var planeOut = _toyBall is not null && _activeToyIsPlane;

        if (ToyBoxBallBtn is not null)
            ToyBoxBallBtn.Content = !_stats.ToyBallUnlocked ? $"{ShopCatalog.ToyBallPrice}币购买" : (ballOut ? "收回" : "扔出");
        if (ToyBoxLaserBtn is not null)
            ToyBoxLaserBtn.Content = !_stats.ToyLaserUnlocked ? $"{ShopCatalog.ToyLaserPrice}币购买" : (_laserChaseActive ? "结束" : "开启");
        if (ToyBoxPlaneBtn is not null)
            ToyBoxPlaneBtn.Content = !_stats.ToyPaperPlaneUnlocked ? $"{ShopCatalog.ToyPaperPlanePrice}币购买" : (planeOut ? "收回" : "放飞");

        if (ShopLaserActionBtn is not null)
            ShopLaserActionBtn.Content = !_stats.ToyLaserUnlocked ? $"{ShopCatalog.ToyLaserPrice} 币" : (_laserChaseActive ? "结束追逐" : "开启追逐");
        if (ShopPlaneActionBtn is not null)
            ShopPlaneActionBtn.Content = !_stats.ToyPaperPlaneUnlocked ? $"{ShopCatalog.ToyPaperPlanePrice} 币" : (planeOut ? "收回飞机" : "放飞飞机");

        if (QuickDockToyBoxText is not null)
            QuickDockToyBoxText.Text = _laserChaseActive ? "玩具盒★" : "玩具盒";
    }

    private void OnQuickDockToyBox(object sender, RoutedEventArgs e)
    {
        HideQuickDock();
        OpenToyBoxPanel();
    }

    private void OnCloseToyBox(object sender, RoutedEventArgs e) => ToyBoxPopup.IsOpen = false;

    private void OnToyBoxGoShop(object sender, RoutedEventArgs e)
    {
        ToyBoxPopup.IsOpen = false;
        OpenShopPanel(initialTab: 3);
    }

    private void OnToyBoxBallClick(object sender, RoutedEventArgs e)
    {
        if (!_stats.ToyBallUnlocked) { ToyBoxPopup.IsOpen = false; OpenShopPanel(initialTab: 3); return; }
        ToyBoxPopup.IsOpen = false;
        if (_toyBall is not null && _activeToyIsPlane) DismissToyBall();
        ToggleToyBall();
        RefreshToyBoxUi();
    }

    private void OnToyBoxLaserClick(object sender, RoutedEventArgs e)
    {
        if (!_stats.ToyLaserUnlocked) { ToyBoxPopup.IsOpen = false; OpenShopPanel(initialTab: 3); return; }
        ToyBoxPopup.IsOpen = false;
        ToggleLaserChaseMode();
    }

    private void OnToyBoxPlaneClick(object sender, RoutedEventArgs e)
    {
        if (!_stats.ToyPaperPlaneUnlocked) { ToyBoxPopup.IsOpen = false; OpenShopPanel(initialTab: 3); return; }
        ToyBoxPopup.IsOpen = false;
        if (_toyBall is not null && _activeToyIsPlane)
        {
            DismissToyBall();
            ShowBubble("像素纸飞机收回玩具盒啦～", 2.2);
            RefreshToyBoxUi();
            return;
        }
        LaunchPaperPlaneToy();
    }

    private void OnShopLaserAction(object sender, RoutedEventArgs e)
    {
        if (!_stats.ToyLaserUnlocked)
        {
            if (!_stats.BuyToyLaser(out var msg)) { ShopFeedbackText.Text = msg; ShowBubble(msg, 3.4); return; }
            _stats.Save();
            _sfx.PlayWav("sfx_buy", _settings.SoundEnabled);
            SpawnParticle(ParticleKind.Star, 3);
            ShopFeedbackText.Text = msg;
            RefreshStatsUi();
            ShowBubble(msg, 3.8);
            return;
        }
        ShopPopup.IsOpen = false;
        ToggleLaserChaseMode();
    }

    private void OnShopPlaneAction(object sender, RoutedEventArgs e)
    {
        if (!_stats.ToyPaperPlaneUnlocked)
        {
            if (!_stats.BuyToyPaperPlane(out var msg)) { ShopFeedbackText.Text = msg; ShowBubble(msg, 3.4); return; }
            _stats.Save();
            _sfx.PlayWav("sfx_buy", _settings.SoundEnabled);
            SpawnParticle(ParticleKind.Star, 3);
            ShopFeedbackText.Text = msg;
            RefreshStatsUi();
            ShowBubble(msg, 3.8);
            return;
        }
        ShopPopup.IsOpen = false;
        if (_toyBall is not null && _activeToyIsPlane)
        {
            DismissToyBall();
            ShowBubble("像素纸飞机收回玩具盒啦～", 2.2);
            RefreshStatsUi();
        }
        else LaunchPaperPlaneToy();
    }

    internal void ToggleLaserChaseMode(bool bypassUnlockCheck = false)
    {
        if (_laserChaseActive)
        {
            StopLaserChaseMode();
            return;
        }

        if (!bypassUnlockCheck && !App.IsAutomatedTest && !_stats.ToyLaserUnlocked)
        {
            OpenShopPanel(initialTab: 3);
            ShowBubble($"请先在小卖部解锁「逗猫激光笔」（{ShopCatalog.ToyLaserPrice} 币）哦～", 3.2);
            return;
        }

        if (_stats.ExpeditionActive || _isSleeping)
        {
            ShowBubble("我现在正在睡觉或外出探险，等空闲再来追激光笔红点吧～", 3.0);
            return;
        }

        if (_isWorking) StopWorking(autoStopped: true);
        HideAllPopups();
        _laserChaseActive = true;
        _laserGraceSeconds = 0.45;
        _animator.PulseClick();

        if (!App.IsAutomatedTest)
        {
            var waDip = GetCurrentMonitorWorkAreaDip();
            _laserHudWindow = new LaserHudWindow(waDip);
            _laserHudWindow.StopRequested += () => StopLaserChaseMode();
            _laserHudWindow.Show();

            _laserDotWindow = new LaserDotOverlayWindow(_laserDotSprite);
            _laserDotWindow.Show();
            UpdateLaserDotPosition();
        }

        RefreshToyBoxUi();
        ShowBubble("逗猫激光笔开启！按 Esc、右键，或点屏幕顶部固定「结束激光笔」条随时退出～", 3.4);
    }

    internal void StopLaserChaseMode(bool silent = false)
    {
        var wasActive = _laserChaseActive;
        _laserChaseActive = false;
        _ballChasingActive = false;
        if (_action == PetAction.Idle) _animator.SetWalking(false);

        if (_laserHudWindow is not null)
        {
            var hud = _laserHudWindow;
            _laserHudWindow = null;
            try { hud.Close(); } catch { }
        }
        if (_laserDotWindow is not null)
        {
            var dot = _laserDotWindow;
            _laserDotWindow = null;
            try { dot.Close(); } catch { }
        }

        RefreshToyBoxUi();
        if (wasActive && !silent)
            ShowBubble("呼呼～追激光笔好过瘾，歇一会儿！", 2.6);
    }

    private void UpdateLaserDotPosition()
    {
        if (_laserDotWindow is null || !Native.GetCursorPos(out var cur)) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        var sx = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        var sy = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
        _laserDotWindow.MoveToCursorDip(cur.X / sx, cur.Y / sy);
    }

    internal void LaunchPaperPlaneToy()
    {
        if (!App.IsAutomatedTest && !_stats.ToyPaperPlaneUnlocked)
        {
            OpenShopPanel(initialTab: 3);
            ShowBubble($"请先在小卖部解锁「像素纸飞机」（{ShopCatalog.ToyPaperPlanePrice} 币）哦～", 3.2);
            return;
        }
        if (_stats.ExpeditionActive || _isSleeping)
        {
            ShowBubble("现在不方便折纸飞机，等我起床或回家一起扔吧～", 3.0);
            return;
        }
        if (_paperPlaneSprite is null) return;
        DismissToyBall();

        var pos = GetCurrentWindowTopLeftDip();
        var dir = _facing >= 0 ? 1.0 : -1.0;
        var plane = new ToyBallWindow(_paperPlaneSprite, pos.X + Width * 0.5, pos.Y + 24, vx: dir * 310.0, vy: -215.0);
        plane.WallBounced += () => _sfx.PlayWav("sfx_boing", _settings.SoundEnabled);
        plane.FloorTouched += () => { _ballCombo = 0; };
        plane.DismissRequested += () => { DismissToyBall(); RefreshStatsUi(); ShowBubble("像素纸飞机收回玩具盒啦～", 2.2); };
        plane.Closed += (_, _) =>
        {
            if (ReferenceEquals(_toyBall, plane))
            {
                _toyBall = null;
                _activeToyIsPlane = false;
                if (_action == PetAction.Idle) _animator.SetWalking(false);
                RefreshStatsUi();
            }
        };
        _toyBall = plane;
        _activeToyIsPlane = true;
        plane.Topmost = _topmost;
        plane.Show();
        _animator.PulseClick();
        RefreshStatsUi();
        ShowBubble("咻——像素纸飞机起飞！我来跳起来截获它～（右键飞机可收回）", 3.2);
    }

    internal void SetDesktopStickyNote(string? noteText)
    {
        _stats.DesktopStickyNote = (noteText ?? string.Empty).Trim();
        _stats.Save();
        SyncDesktopStickyNoteVisual();
    }

    private void SyncDesktopStickyNoteVisual()
    {
        if (DesktopStickyNoteBorder is null || DesktopStickyNoteText is null) return;
        var hasNote = !string.IsNullOrWhiteSpace(_stats.DesktopStickyNote)
                      && !_inOpenRoom && !_stats.ExpeditionActive && !_transitionRunning;
        DesktopStickyNoteText.Text = _stats.DesktopStickyNote;
        DesktopStickyNoteBorder.Visibility = hasNote ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCompleteStickyNoteClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (string.IsNullOrWhiteSpace(_stats.DesktopStickyNote)) return;
        var doneText = _stats.DesktopStickyNote;
        _stats.DesktopStickyNote = string.Empty;
        _stats.EarnCoins(8);
        _stats.Mood = Math.Min(100, _stats.Mood + 4);
        _stats.AddBond(2);
        _stats.Save();
        SyncDesktopStickyNoteVisual();
        RefreshStatsUi();
        _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);
        SpawnParticle(ParticleKind.Star, 2);
        OpenDialogWithPetLine($"太棒啦！待办「{doneText}」已打卡完成（+8币 · 心情+4）！", focusInput: false);
    }

    private void UpdateV070ToysAndTheater(double dt)
    {
        // 1. Laser Pointer Chase Mode with Triple Unblockable Exit (Fixed Top HUD + Global Esc + Right-Click!)
        if (_laserChaseActive && !App.IsAutomatedTest)
        {
            if (_laserGraceSeconds > 0) _laserGraceSeconds -= dt;

            // Global Esc or Right-Click immediately ends laser mode even when another window has focus!
            var escPressed = (Native.GetAsyncKeyState(Native.VK_ESCAPE) & 0x8000) != 0;
            var rmbPressed = _laserGraceSeconds <= 0 && (Native.GetAsyncKeyState(Native.VK_RBUTTON) & 0x8000) != 0;
            if (escPressed || rmbPressed || !IsVisible || _inOpenRoom || _isSleeping || _stats.ExpeditionActive)
            {
                StopLaserChaseMode();
                return;
            }

            UpdateLaserDotPosition();

            // Pause pet chasing when user hovers over the fixed top HUD bar so clicking "结束激光笔" is 100% effortless!
            if (_laserHudWindow is { IsPointerOverHud: true })
            {
                _ballChasingActive = false;
                if (_action == PetAction.Idle) _animator.SetWalking(false);
                return;
            }

            if (!_dragging && !_transitionRunning)
            {
                if (_laserRewardCooldown > 0) _laserRewardCooldown -= dt;
                if (Native.GetCursorPos(out var cur) && Native.GetWindowRect(_hwnd, out var rect))
                {
                    var petCx = (rect.Left + rect.Right) / 2;
                    var dx = cur.X - petCx;
                    if (Math.Abs(dx) > 48)
                    {
                        var wa = GetCurrentMonitorWorkArea();
                        var stepPx = (int)Math.Round(Math.Sign(dx) * Math.Min(Math.Abs(dx), 230.0 * dt));
                        var nx = Math.Clamp(rect.Left + stepPx, wa.Left, Math.Max(wa.Left, wa.Right - (rect.Right - rect.Left)));
                        _facing = dx >= 0 ? 1 : -1;
                        Native.SetWindowPos(_hwnd, IntPtr.Zero, nx, rect.Top, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                        SyncPositionFromNative();
                        _ballChasingActive = true;
                        _animator.SetWalking(true);
                    }
                    else
                    {
                        _ballChasingActive = false;
                        if (_action == PetAction.Idle) _animator.SetWalking(false);
                        if (_laserRewardCooldown <= 0)
                        {
                            _laserRewardCooldown = 3.2;
                            _animator.PulseClick();
                            SpawnParticle(ParticleKind.Heart, 1);
                            _stats.Mood = Math.Min(100, _stats.Mood + 1.0);
                        }
                    }
                }
            }
            return;
        }
        else if (!_laserChaseActive && _toyBall is null)
        {
            _ballChasingActive = false;
        }

        // 2. Spontaneous Desktop Mini-Theater
        if (!App.IsAutomatedTest && IsVisible && !_inOpenRoom && !_isSleeping && !_stats.ExpeditionActive && !AnyModalDialogOpen)
        {
            _desktopTheaterClock -= dt;
            if (_desktopTheaterClock <= 0)
            {
                _desktopTheaterClock = 360.0 + Random.Shared.NextDouble() * 180.0;
                var appCat = DetectActiveAppCategory();
                var line = appCat switch
                {
                    "编程开发" => "敲代码敲了好一阵啦，喝口温水活动下肩膀吧～（在对话框输入「便签：xxx」我可以帮你举着待办哦）",
                    "文档办公" => "写文档辛苦啦！要不要打开「玩具盒」放飞像素纸飞机，或进小窝街机打两把砖块？",
                    _ => "偷偷探头看看你在忙什么～随时可以点我或打开「玩具盒」一起玩哦！"
                };
                ShowBubble(line, 4.5);
            }
        }
    }
}
