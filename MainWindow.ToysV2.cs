using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace DeskPet;

public partial class MainWindow
{
    private BitmapImage? _paperPlaneSprite;
    private BitmapImage? _laserDotSprite;
    private bool _laserChaseActive;
    private double _laserRewardCooldown;
    private double _desktopTheaterClock = 240.0;

    internal bool IsLaserChaseActiveForTest => _laserChaseActive;
    internal bool HasV070ToySpritesForTest => _paperPlaneSprite is not null && _laserDotSprite is not null;
    internal bool IsStickyNoteVisibleForTest => DesktopStickyNoteBorder is not null && DesktopStickyNoteBorder.Visibility == Visibility.Visible;

    private void LoadV070ToyAssets()
    {
        var toyDir = Path.Combine(AssetsDir, "toys");
        _paperPlaneSprite = TryLoadFxImage(Path.Combine(toyDir, "toy_paper_plane.png"));
        _laserDotSprite = TryLoadFxImage(Path.Combine(toyDir, "toy_laser_dot.png"));
        SyncDesktopStickyNoteVisual();
    }

    internal void ToggleLaserChaseMode()
    {
        if (_stats.ExpeditionActive || _isSleeping)
        {
            ShowBubble("我现在正在睡觉或外出探险，等空闲再来追激光笔红点吧～", 3.0);
            return;
        }
        _laserChaseActive = !_laserChaseActive;
        if (_laserChaseActive && _isWorking) StopWorking(autoStopped: true);
        if (_laserChaseActive)
        {
            _animator.PulseClick();
            OpenDialogWithPetLine("逗猫激光笔模式开启！快移动你的鼠标，看我满桌面追红点～（再点一次可关闭）", focusInput: false);
        }
        else
        {
            ShowBubble("呼呼～追激光笔好过瘾，歇一会儿！", 2.6);
        }
    }

    internal void LaunchPaperPlaneToy()
    {
        if (_stats.ExpeditionActive || _isSleeping)
        {
            ShowBubble("现在不方便折纸飞机，等我起床或回家一起扔吧～", 3.0);
            return;
        }
        if (_paperPlaneSprite is null) return;
        DismissToyBall();

        var pos = GetCurrentWindowTopLeftDip();
        var dir = _facing >= 0 ? 1.0 : -1.0;
        // Glide with lighter speed & upward lift like a real paper plane!
        var plane = new ToyBallWindow(_paperPlaneSprite, pos.X + Width * 0.5, pos.Y + 24, vx: dir * 320.0, vy: -220.0);
        plane.WallBounced += () => _sfx.PlayWav("sfx_boing", _settings.SoundEnabled);
        plane.FloorTouched += () => { _ballCombo = 0; };
        plane.DismissRequested += () => { DismissToyBall(); ShowBubble("像素纸飞机收回玩具箱啦～", 2.2); };
        _toyBall = plane;
        plane.Topmost = _topmost;
        plane.Show();
        _animator.PulseClick();
        ShowBubble("咻——像素纸飞机起飞！我来跳起来截获它～（右键飞机可收回）", 3.2);
    }

    private void OnToggleLaserChaseFromMenu(object sender, RoutedEventArgs e)
    {
        MenuPopup.IsOpen = false;
        ToggleLaserChaseMode();
    }

    private void OnLaunchPaperPlaneFromMenu(object sender, RoutedEventArgs e)
    {
        MenuPopup.IsOpen = false;
        LaunchPaperPlaneToy();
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
        // 1. Laser Pointer Chase Mode: pet energetically runs toward mouse cursor across the desktop!
        if (_laserChaseActive && IsVisible && !_inOpenRoom && !_isSleeping && !_dragging && !_stats.ExpeditionActive && !_transitionRunning && !App.IsAutomatedTest)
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
                }
                else
                {
                    _ballChasingActive = false;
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
        else if (!_laserChaseActive && _toyBall is null)
        {
            _ballChasingActive = false;
        }

        // 2. Spontaneous Desktop Mini-Theater (gentle care & playful invitations during long sessions)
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
                    "文档办公" => "写文档辛苦啦！要不要扔一架像素纸飞机或进小窝街机打两把砖块放松下？",
                    _ => "偷偷探头看看你在忙什么～随时可以点我或进小窝玩街机扭蛋哦！"
                };
                ShowBubble(line, 4.5);
            }
        }
    }
}
