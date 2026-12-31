using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private enum PetAction { Idle, Walk, Fall }

    private const double WalkSpeed = 54.0;
    private const double GravityAccel = 1480.0;
    private const double FallHoldThresholdSeconds = 3.0;
    private const double DizzyWindowSeconds = 2.8;
    private const int DizzyClickThreshold = 5;
    private const double PetRewardCooldownSeconds = 4.5;

    private PetAction _action = PetAction.Idle;
    private int _facing = 1;
    private int _walkTargetPx;
    private int _walkStepPx = 2;
    private DispatcherTimer _wanderTimer = null!;

    // v1.0.10 桌面平滑斜向 2D 漫游（柔和起伏的上下行进趋势，无生硬台阶顿挫感）
    private bool _walk2dActive;
    private double _walkStartX, _walkStartY, _walkEndX, _walkEndY;
    private double _walkElapsed, _walkDuration, _walkRippleCycles;

    internal bool IsStairWalkingForTest => _action == PetAction.Walk && _walk2dActive;
    internal void StartStairWalkForTest(int targetCenterX, int targetTopY) => BeginStairWalk(targetCenterX, targetTopY);

    private double _fallX, _fallY, _fallVx, _fallVy, _fallStartY, _fallFloorY, _fallMinX, _fallMaxX;

    private IntPtr _perchHwnd;
    private double _perchRelX = 0.5;
    private string _perchProcName = string.Empty;

    private bool _petTracking;
    private double _petLastX;
    private int _petLastDir;
    private double _petAccumDist;
    private int _petReversals;
    private DateTime _lastPetRewardAt = DateTime.MinValue;

    private double _gazeClock;
    private DateTime _lastBallKickAt = DateTime.MinValue;

    private readonly Queue<DateTime> _recentClicks = new();
    private DateTime _dizzyUntil = DateTime.MinValue;
    private int _clickTicks;

    internal bool IsPerched => _perchHwnd != IntPtr.Zero;

    private void InitMotionTimers()
    {
        _wanderTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) };
        _wanderTimer.Tick += (_, _) => OnWanderTick();
        _wanderTimer.Start();
    }

    private void StopMotionTimers() => _wanderTimer?.Stop();

    private void TickDizzyExpiry()
    {
        if (_dizzyUntil != DateTime.MinValue && DateTime.Now >= _dizzyUntil)
        {
            _dizzyUntil = DateTime.MinValue;
            SyncMoodMotion();
        }
    }

    private void TickDragHold()
    {
        if (!_dragging || _fallArmedNotified || !_settings.GravityDropEnabled || _isSleeping) return;
        if ((DateTime.Now - _dragPressedAt).TotalSeconds < FallHoldThresholdSeconds) return;

        _fallArmedNotified = true;
        _animator.PulseClick();
        ShowBubble(PetLines.Pick(PetLines.HoldDropArmed), 2.4);
    }

    private void SyncMoodMotion()
    {
        var now = DateTime.Now;
        var lateNight = App.IsAutomatedTest ? (ForceLateNightForTest ?? false) : IsLateNight(now);
        PetMoodMotion motion =
            now < _dizzyUntil ? PetMoodMotion.Dizzy :
            _laughActive ? PetMoodMotion.Laugh :
            _stats.IsSadStatus ? PetMoodMotion.Sad :
            _stats.Hunger < 15 ? PetMoodMotion.Hungry :
            _isMusicDancing ? PetMoodMotion.Dancing :
            _isWorking ? PetMoodMotion.Working :
            lateNight ? PetMoodMotion.Sleepy :
            PetMoodMotion.Normal;

        _animator.SetMoodMotion(motion);
    }

    private void UpdateMouseGaze(double dt)
    {
        if (_dragging || _action != PetAction.Idle || _isWorking || _isSleeping || _stats.ExpeditionActive || _transitionRunning) return;
        if (AnyModalDialogOpen || _hwnd == IntPtr.Zero) return;

        _gazeClock += dt;
        if (_gazeClock < 0.14) return;
        _gazeClock = 0;

        if (!Native.GetCursorPos(out var cursor) || !Native.GetWindowRect(_hwnd, out var rect)) return;

        var dx = cursor.X - (rect.Left + rect.Right) / 2;
        var dy = cursor.Y - (rect.Top + rect.Bottom) / 2;
        if (Math.Abs(dy) > 220 || Math.Abs(dx) > 280 || Math.Abs(dx) < 46) return;

        _facing = dx > 0 ? 1 : -1;
    }

    private bool TryPerchOnWindow(bool manualTrigger)
    {
        if (_hwnd == IntPtr.Zero || _stats.ExpeditionActive || _transitionRunning) return false;
        if (_isSleeping)
        {
            if (manualTrigger) ShowBubble("睡觉时不会自己乱跑爬窗口哦，直接用鼠标拖我就能挪动小床～", 3.4);
            return false;
        }
        if (!manualTrigger && !_settings.WindowPerchEnabled) return false;

        var work = GetCurrentMonitorWorkArea();
        var dpi = VisualTreeHelper.GetDpi(this);
        var petHeightPx = (int)Math.Round(Height * dpi.DpiScaleY);
        var minTopPx = work.Top + (int)Math.Round(petHeightPx * 0.55);
        var minWidthPx = (int)Math.Round(Width * dpi.DpiScaleX * 1.45);
        var toyHwnd = _toyBall?.Handle ?? IntPtr.Zero;

        var targets = Native.FindPerchableWindows(_hwnd, toyHwnd, work, minTopPx, minWidthPx);
        if (targets.Count == 0)
        {
            if (manualTrigger) ShowBubble("屏幕上暂时没有合适高度的窗口标题栏哦，打开一个非全屏窗口试试～", 3.5);
            return false;
        }

        var chosen = targets[Random.Shared.Next(targets.Count)];
        var winW = (int)Math.Round(Width * dpi.DpiScaleX);
        var winH = (int)Math.Round(Height * dpi.DpiScaleY);
        var padBottomPx = (int)Math.Round((Pad + 4) * dpi.DpiScaleY);

        _perchHwnd = chosen.Hwnd;
        _perchProcName = chosen.ProcessName;
        _perchRelX = 0.25 + Random.Shared.NextDouble() * 0.50;

        var targetX = (int)Math.Round(chosen.Bounds.Left + (chosen.Bounds.Right - chosen.Bounds.Left) * _perchRelX - winW / 2.0);
        targetX = Math.Clamp(targetX, chosen.Bounds.Left + 8, Math.Max(chosen.Bounds.Left + 8, chosen.Bounds.Right - winW - 8));
        var targetY = Math.Max(work.Top - 10, chosen.Bounds.Top - winH + padBottomPx);

        if (_action == PetAction.Walk) EndWalk(arrived: false);
        if (_action == PetAction.Fall) EndFall(landed: false);

        Native.SetWindowPos(_hwnd, IntPtr.Zero, targetX, targetY, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        SyncPositionFromNative();

        _animator.PulseFeed();
        SpawnParticle(ParticleKind.Star, 2);
        RefreshStatsUi();
        ShowBubble(PetLines.Pick(PetLines.PerchWindow), 3.6);
        return true;
    }

    private void LeaveWindowPerch(bool startFall)
    {
        if (_perchHwnd == IntPtr.Zero) return;
        _perchHwnd = IntPtr.Zero;
        _perchProcName = string.Empty;
        RefreshStatsUi();

        if (startFall && _hwnd != IntPtr.Zero)
        {
            if (!TryStartFall(0, forceDrop: true)) _animator.PulseLand(0.75);
        }
    }

    private void UpdateWindowPerch()
    {
        if (_perchHwnd == IntPtr.Zero || _dragging || _hwnd == IntPtr.Zero || _stats.ExpeditionActive) return;
        if (_isSleeping) { LeaveWindowPerch(startFall: false); return; }
        if (!Native.TryGetWindowBounds(_perchHwnd, out var fg)) { LeaveWindowPerch(startFall: true); return; }

        var work = GetCurrentMonitorWorkArea();
        var dpi = VisualTreeHelper.GetDpi(this);
        var winW = (int)Math.Round(Width * dpi.DpiScaleX);
        var winH = (int)Math.Round(Height * dpi.DpiScaleY);
        var padBottomPx = (int)Math.Round((Pad + 4) * dpi.DpiScaleY);

        if (fg.Top < work.Top + (int)Math.Round(winH * 0.42) || (fg.Right - fg.Left) < winW)
        {
            LeaveWindowPerch(startFall: true);
            return;
        }

        var targetY = Math.Max(work.Top - 10, fg.Top - winH + padBottomPx);
        var minX = fg.Left + 8;
        var maxX = Math.Max(minX, fg.Right - winW - 8);
        Native.GetWindowRect(_hwnd, out var cur);

        if (_action == PetAction.Walk)
        {
            var clampedX = Math.Clamp(cur.Left, minX, maxX);
            _perchRelX = Math.Clamp((clampedX + winW / 2.0 - fg.Left) / Math.Max(1.0, fg.Right - fg.Left), 0.12, 0.88);
            if (Math.Abs(cur.Top - targetY) > 1 || cur.Left != clampedX)
                Native.SetWindowPos(_hwnd, IntPtr.Zero, clampedX, targetY, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }
        else
        {
            var targetX = Math.Clamp((int)Math.Round(fg.Left + (fg.Right - fg.Left) * _perchRelX - winW / 2.0), minX, maxX);
            if (Math.Abs(cur.Left - targetX) > 1 || Math.Abs(cur.Top - targetY) > 1)
            {
                Native.SetWindowPos(_hwnd, IntPtr.Zero, targetX, targetY, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                if (BubblePopup.IsOpen) PositionBubble();
            }
        }
    }

    private void UpdateToyBallInteraction(double dt)
    {
        if (_toyBall is null || !_toyBall.IsLoaded || _dragging || _transitionRunning || _stats.ExpeditionActive) return;
        if (_isWorking || _focusPhase == FocusPhase.Work || _action == PetAction.Fall || _isSleeping || ChatPopup.IsOpen) return;
        if (_perchHwnd != IntPtr.Zero) LeaveWindowPerch(startFall: false);

        var pos = GetCurrentWindowTopLeftDip();
        var dx = _toyBall.CenterX - (pos.X + Width / 2.0);
        var dy = _toyBall.CenterY - (pos.Y + Height * 0.56);
        _facing = dx >= 0 ? 1 : -1;

        if (!_toyBall.IsGrabbed && Math.Abs(dx) < 62 && Math.Abs(dy) < 92)
        {
            if ((DateTime.Now - _lastBallKickAt).TotalSeconds >= 0.55)
            {
                _lastBallKickAt = DateTime.Now;
                _toyBall.Kick((dx >= 0 ? 1 : -1) * (240.0 + Random.Shared.NextDouble() * 210.0), -(470.0 + Random.Shared.NextDouble() * 210.0));
                _animator.PulseFeed();
                _sfx.PlayWav("sfx_boing", _settings.SoundEnabled);
                SpawnParticle(ParticleKind.Heart, 1);
                SpawnParticle(ParticleKind.Star, 1);
                _stats.Mood = Math.Min(100, _stats.Mood + 2.0);
                _stats.AddBond(1);
                _stats.RegisterInteraction(false);
                OnBallHeaderHit();
                _stats.Save();
                RefreshStatsUi();
                if (_ballCombo < 3) TrySay(PetLines.PlayBall, 6.5);
            }

            if (_action == PetAction.Walk) EndWalk(arrived: false);
            return;
        }

        if (Math.Abs(dx) > 48 && _hwnd != IntPtr.Zero)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            Native.GetWindowRect(_hwnd, out var rect);
            var step = Math.Max(2, (int)Math.Round(125.0 * dpi.DpiScaleX * dt));
            var work = GetCurrentMonitorWorkArea();
            var winW = rect.Right - rect.Left;
            var nextLeft = Math.Clamp(rect.Left + Math.Sign(dx) * step, work.Left, Math.Max(work.Left, work.Right - winW));

            _ballChasingActive = true;
            _animator.SetWalking(true);
            Native.SetWindowPos(_hwnd, IntPtr.Zero, nextLeft, rect.Top, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            if (BubblePopup.IsOpen) PositionBubble();
        }
        else if (_action == PetAction.Idle)
        {
            _ballChasingActive = false;
            _animator.SetWalking(false);
        }
    }

    private void BeginWalk(int targetPx)
    {
        if (_isSleeping || ChatPopup.IsOpen) return;
        _walk2dActive = false;
        var dpi = VisualTreeHelper.GetDpi(this);
        _walkStepPx = Math.Max(1, (int)Math.Round(WalkSpeed * dpi.DpiScaleX / 30.0));
        _walkTargetPx = targetPx;
        SetAction(PetAction.Walk);
    }

    /// <summary>
    /// v1.0.10 桌宠自主上下+左右 2D 漫游：连续平滑斜向行进，仅叠加极轻微的上下起伏趋势（无生硬顿挫台阶感）。
    /// </summary>
    private void BeginStairWalk(int targetCenterX, int targetTopY)
    {
        if (_isSleeping || ChatPopup.IsOpen || _hwnd == IntPtr.Zero) return;
        Native.GetWindowRect(_hwnd, out var rect);
        var winW = rect.Right - rect.Left;
        var winH = rect.Bottom - rect.Top;
        var work = GetCurrentMonitorWorkArea();

        var startLeft = (double)rect.Left;
        var startTop = (double)rect.Top;
        var endLeft = Math.Clamp(targetCenterX - winW / 2.0, work.Left, Math.Max(work.Left, work.Right - winW));
        var endTop = Math.Clamp((double)targetTopY, work.Top, Math.Max(work.Top, work.Bottom - winH));
        var dy = endTop - startTop;
        if (Math.Abs(dy) < 36.0)
        {
            BeginWalk(targetCenterX);
            return;
        }

        var dx = endLeft - startLeft;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        var dpi = VisualTreeHelper.GetDpi(this);
        var speedPx = WalkSpeed * dpi.DpiScaleX * 1.05;

        _walk2dActive = true;
        _walkStartX = startLeft;
        _walkStartY = startTop;
        _walkEndX = endLeft;
        _walkEndY = endTop;
        _walkElapsed = 0;
        _walkDuration = Math.Clamp(dist / Math.Max(30.0, speedPx), 0.75, 7.5);
        _walkRippleCycles = Math.Clamp(Math.Round(Math.Abs(dy) / 140.0), 1.0, 2.5);
        if (Math.Abs(dx) > 4.0) _facing = dx > 0 ? 1 : -1;
        SetAction(PetAction.Walk);
    }

    private void UpdateWalk(double dt)
    {
        if (_action != PetAction.Walk || _hwnd == IntPtr.Zero) return;
        if (_isSleeping || ChatPopup.IsOpen) { EndWalk(arrived: false); return; }

        if (_walk2dActive)
        {
            _walkElapsed += dt;
            var t = Math.Clamp(_walkElapsed / Math.Max(0.20, _walkDuration), 0.0, 1.0);
            // 柔和起止缓动 + 严格单调的极轻起伏趋势（导数恒在 0.72~1.28，丝滑不卡顿、无生硬台阶跳跃）
            var u = 0.65 * t + 0.35 * (t * t * (3.0 - 2.0 * t));
            var twoPiC = Math.PI * 2.0 * _walkRippleCycles;
            var yFrac = Math.Clamp(u - (Math.Sin(u * twoPiC) / twoPiC) * 0.28, 0.0, 1.0);

            var nx = (int)Math.Round(_walkStartX + (_walkEndX - _walkStartX) * u);
            var ny = (int)Math.Round(_walkStartY + (_walkEndY - _walkStartY) * yFrac);
            if (Math.Abs(_walkEndX - _walkStartX) > 4.0)
                _facing = _walkEndX > _walkStartX ? 1 : -1;

            Native.SetWindowPos(_hwnd, IntPtr.Zero, nx, ny, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            if (BubblePopup.IsOpen) PositionBubble();

            if (t >= 1.0)
                EndWalk(arrived: true);
            return;
        }

        Native.GetWindowRect(_hwnd, out var rect);
        var dx = _walkTargetPx - (rect.Left + (rect.Right - rect.Left) / 2);
        if (Math.Abs(dx) < 5)
        {
            EndWalk(true);
            return;
        }

        _facing = dx > 0 ? 1 : -1;
        var step = Math.Min(Math.Abs(dx), _walkStepPx);
        Native.SetWindowPos(_hwnd, IntPtr.Zero, rect.Left + Math.Sign(dx) * step, rect.Top, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        if (BubblePopup.IsOpen) PositionBubble();
    }

    private void EndWalk(bool arrived = false)
    {
        if (_action != PetAction.Walk) return;
        _walk2dActive = false;
        SyncPositionFromNative();
        SetAction(PetAction.Idle);
        if (!arrived) return;

        _stats.AddBond(1);
        if (_stats.AdvanceQuest(QuestKind.Walk)) OnQuestCompleted();
    }

    private bool TryStartFall(double releaseVelocityX, bool forceDrop = false)
    {
        if (_isSleeping || (_isWorking && !forceDrop) || (!_settings.GravityDropEnabled && !forceDrop) || _hwnd == IntPtr.Zero) return false;

        Native.GetWindowRect(_hwnd, out var rect);
        var work = GetCurrentMonitorWorkArea();
        var dpi = VisualTreeHelper.GetDpi(this);
        var winW = rect.Right - rect.Left;
        var winH = rect.Bottom - rect.Top;
        var floorY = work.Bottom - winH - (int)Math.Round(6 * dpi.DpiScaleY);

        if (rect.Top >= floorY - 18) return false;

        _fallX = rect.Left; _fallY = rect.Top; _fallStartY = rect.Top; _fallFloorY = floorY;
        _fallMinX = work.Left; _fallMaxX = Math.Max(work.Left, work.Right - winW);
        _fallVx = Math.Clamp(releaseVelocityX * 16.0, -240.0, 240.0);
        _fallVy = 0;

        SetAction(PetAction.Fall);
        return true;
    }

    private void UpdateFall(double dt)
    {
        if (_action != PetAction.Fall || _hwnd == IntPtr.Zero) return;
        if (_isSleeping) { EndFall(landed: false); return; }

        var dpi = VisualTreeHelper.GetDpi(this);
        _fallVy += GravityAccel * dpi.DpiScaleY * dt;
        _fallVx *= Math.Exp(-dt * 3.0);
        _fallX = Math.Clamp(_fallX + _fallVx * dt, _fallMinX, _fallMaxX);
        _fallY += _fallVy * dt;
        _animator.SetDragTilt(Math.Clamp(_fallVx * 0.025, -8.5, 8.5));

        if (_fallY >= _fallFloorY)
        {
            _fallY = _fallFloorY;
            Native.SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(_fallX), (int)Math.Round(_fallY), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            EndFall(landed: true);
            return;
        }

        Native.SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(_fallX), (int)Math.Round(_fallY), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        if (BubblePopup.IsOpen) PositionBubble();
    }

    private void EndFall(bool landed = false)
    {
        if (_action != PetAction.Fall) return;
        _animator.SetDragTilt(0);
        SyncPositionFromNative();
        SetAction(PetAction.Idle);
        if (!landed) return;

        var dropPx = Math.Max(0, _fallFloorY - _fallStartY);
        _animator.PulseLand(Math.Clamp(0.70 + dropPx / 460.0, 0.70, 1.30));
        if (dropPx >= 160) TrySay(PetLines.DropLand, 5.0);
    }

    private void SetAction(PetAction action)
    {
        if (_action == action) return;
        _action = action;
        _animator.SetWalking(action == PetAction.Walk);
    }

    private void ScheduleWander()
    {
        _wanderTimer.Interval = TimeSpan.FromSeconds(22 + Random.Shared.NextDouble() * 38);
        _wanderTimer.Start();
    }

    private void OnWanderTick()
    {
        _wanderTimer.Stop();
        ScheduleWander();

        if (_transitionRunning || _isExiting || _stats.ExpeditionActive || _dragging || _laughActive || _isSleeping || !IsVisible || _action != PetAction.Idle) return;
        if (_focusPhase == FocusPhase.Work || _isWorking || _isMusicDancing || _toyBall is not null) return;
        if (AnyModalDialogOpen || QuickDockPopup.IsOpen) return;
        if (_stats.Hunger < 12) return;

        if (_perchHwnd != IntPtr.Zero)
        {
            if (Random.Shared.NextDouble() < 0.25) { LeaveWindowPerch(startFall: true); return; }
            if (Native.TryGetWindowBounds(_perchHwnd, out var fg))
            {
                var dpiP = VisualTreeHelper.GetDpi(this);
                var wPx = (int)Math.Round(Width * dpiP.DpiScaleX);
                var minP = fg.Left + wPx / 2 + 12;
                var maxP = fg.Right - wPx / 2 - 12;
                if (maxP > minP + 40) BeginWalk(minP + Random.Shared.Next(maxP - minP));
            }
            return;
        }

        if (_settings.WindowPerchEnabled && Random.Shared.NextDouble() < 0.22 && TryPerchOnWindow(manualTrigger: false)) return;

        var work = GetCurrentMonitorWorkArea();
        var dpi = VisualTreeHelper.GetDpi(this);
        var widthPx = (int)Math.Round(Width * dpi.DpiScaleX);
        var minPx = work.Left + (int)(40 * dpi.DpiScaleX);
        var maxPx = work.Right - widthPx - (int)(40 * dpi.DpiScaleX);
        if (maxPx <= minPx) return;

        Native.GetWindowRect(_hwnd, out var rect);
        var centerPx = rect.Left + (rect.Right - rect.Left) / 2;

        var hasAvoidBand = false;
        int avoidLeft = 0, avoidRight = 0;

        if (_settings.WindowAwarenessEnabled &&
            Native.TryGetForegroundWindowInfo(_hwnd, out var procName, out var fgRect) &&
            !string.Equals(procName, "explorer", StringComparison.OrdinalIgnoreCase))
        {
            var fgW = fgRect.Right - fgRect.Left;
            if (rect.Bottom > fgRect.Top && rect.Top < fgRect.Bottom && fgW > 240 && fgW < (work.Right - work.Left) * 0.92)
            {
                hasAvoidBand = true;
                avoidLeft = fgRect.Left + (int)(fgW * 0.20);
                avoidRight = fgRect.Right - (int)(fgW * 0.20);
            }
        }

        var chosen = -1;
        for (var attempt = 0; attempt < 6; attempt++)
        {
            var candidate = minPx + Random.Shared.Next(maxPx - minPx);
            if (Math.Abs(candidate - centerPx) < 100) continue;
            if (!hasAvoidBand || candidate < avoidLeft || candidate > avoidRight) { chosen = candidate; break; }
            if (chosen < 0) chosen = candidate;
        }

        if (chosen >= 0)
        {
            // 50% chance to perform an autonomous stair-step ascent/descent across the screen work area!
            var winH = rect.Bottom - rect.Top;
            var minTopY = work.Top + (int)(56 * dpi.DpiScaleY);
            var maxTopY = Math.Max(minTopY, work.Bottom - winH - (int)(12 * dpi.DpiScaleY));
            if (maxTopY - minTopY >= 120 && Random.Shared.NextDouble() < 0.50)
            {
                var targetTopY = minTopY + Random.Shared.Next(maxTopY - minTopY);
                if (Math.Abs(targetTopY - rect.Top) >= 75)
                {
                    BeginStairWalk(chosen, targetTopY);
                    return;
                }
            }
            BeginWalk(chosen);
        }
    }

    private void ResetPetTracking() { _petTracking = false; _petAccumDist = 0; _petReversals = 0; _petLastDir = 0; }

    private void TrackHeadPetting(MouseEventArgs e)
    {
        if (_dragging || _action == PetAction.Fall || !IsLoaded || _stats.ExpeditionActive || _isSleeping) { ResetPetTracking(); return; }

        var local = e.GetPosition(PetImage);
        if (local.X < 0 || local.X > PetImage.ActualWidth || local.Y < 0 || local.Y > PetImage.ActualHeight * 0.46) { ResetPetTracking(); return; }
        if (!IsPetAt(PointToScreen(e.GetPosition(this)))) { ResetPetTracking(); return; }

        if (!_petTracking) { _petTracking = true; _petLastX = local.X; _petLastDir = 0; _petAccumDist = 0; _petReversals = 0; return; }

        var dx = local.X - _petLastX;
        if (Math.Abs(dx) < 1.5) return;
        _petLastX = local.X;
        var dir = dx > 0 ? 1 : -1;
        if (_petLastDir != 0 && dir != _petLastDir) _petReversals++;
        _petLastDir = dir;
        _petAccumDist += Math.Abs(dx);

        if (_petAccumDist >= 52.0 && _petReversals >= 1)
        {
            _petAccumDist = 0;
            _animator.PulsePet(dir * _facing);
            SpawnParticle(ParticleKind.Heart, 1);

            if ((DateTime.Now - _lastPetRewardAt).TotalSeconds >= PetRewardCooldownSeconds)
            {
                _lastPetRewardAt = DateTime.Now;
                var prevLevel = _stats.BondLevel;
                _stats.RegisterInteraction(false);
                _stats.Mood = Math.Min(100, _stats.Mood + 1.5);
                _stats.AddBond(1);
                _stats.Save();
                RefreshStatsUi();

                _sfx.PlayWav("sfx_pet", _settings.SoundEnabled);
                SpawnParticle(ParticleKind.Heart, 2);

                var unlocked = _stats.GetNewlyUnlockedAccessory(prevLevel);
                if (unlocked is not null) ShowBubble($"亲密度升级 Lv.{_stats.BondLevel}！解锁新像素头饰「{unlocked.Label}」～", 4.5);
                else TrySay(PetLines.PetHead, 5.5);
            }
        }
    }

    private void OnPetMouseLeave(object sender, MouseEventArgs e)
    {
        ResetPetTracking();
        ScheduleQuickDockHide();
        CancelHoverDialogShow();
        _hoverDialogSuppressedUntilLeave = false;
    }

    private void OnPetMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || _transitionRunning || _isExiting) return;
        if (_stats.ExpeditionActive) { OpenExpeditionPanel(); e.Handled = true; return; }

        ResetPetTracking();
        HideQuickDock();
        CancelHoverDialogShow();
        if (_perchHwnd != IntPtr.Zero) LeaveWindowPerch(startFall: false);
        if (_laughActive) EndEmote();
        if (_action == PetAction.Walk) EndWalk();
        if (_action == PetAction.Fall) EndFall();

        Native.GetCursorPos(out var cursor);
        Native.GetWindowRect(_hwnd, out var rect);

        _pressPoint = cursor;
        _lastCursorX = cursor.X;
        _dragOffsetX = cursor.X - rect.Left;
        _dragOffsetY = cursor.Y - rect.Top;
        _dragVelocity = 0;
        _dragPressedAt = DateTime.Now;
        _fallArmedNotified = false;
        _dragging = true;

        CaptureMouse();
        e.Handled = true;
    }

    private void OnPetMouseMove(object sender, MouseEventArgs e)
    {
        if (_transitionRunning || _isExiting) return;

        if (!_dragging)
        {
            TrackHeadPetting(e);
            if (IsLoaded && IsPetAt(PointToScreen(e.GetPosition(this))))
            {
                ScheduleQuickDockShow();
                ScheduleHoverDialogShow();
            }
            else
            {
                CancelHoverDialogShow();
            }
            return;
        }

        if (Mouse.LeftButton == MouseButtonState.Released) { FinishDrag(landed: false, allowFall: false); return; }

        Native.GetCursorPos(out var cursor);
        var dx = cursor.X - _lastCursorX;
        _lastCursorX = cursor.X;
        _dragVelocity = _dragVelocity * 0.75 + dx * 0.25;
        _animator.SetDragTilt(Math.Clamp(_dragVelocity * 0.52, -9.0, 9.0));

        Native.SetWindowPos(_hwnd, IntPtr.Zero, cursor.X - _dragOffsetX, cursor.Y - _dragOffsetY, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        if (BubblePopup.IsOpen) PositionBubble();
        if (ChatPopup.IsOpen) PositionChatBelowPet();
    }

    private void FinishDrag(bool landed, bool allowFall)
    {
        if (!_dragging) return;
        var releaseVx = _dragVelocity;
        _dragging = false;
        _fallArmedNotified = false;
        ReleaseMouseCapture();
        _animator.SetDragTilt(0);
        _dragVelocity = 0;

        SyncPositionFromNative();
        _stats.RegisterInteraction(false);

        if (allowFall) { if (!TryStartFall(releaseVx)) _animator.PulseLand(0.80); }
        else if (landed) { _animator.PulseLand(0.65); }
    }

    private void OnPetMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;

        Native.GetCursorPos(out var cursor);
        var moved = Math.Abs(cursor.X - _pressPoint.X) + Math.Abs(cursor.Y - _pressPoint.Y);
        var holdSeconds = (DateTime.Now - _dragPressedAt).TotalSeconds;
        var allowFall = holdSeconds >= FallHoldThresholdSeconds;

        FinishDrag(landed: moved >= 6, allowFall: allowFall);

        if (moved < 6 && !allowFall)
        {
            if (_isSleeping)
            {
                SpawnParticle(ParticleKind.Zzz, 1);
                var sleepLine = _isCurfewSleep
                    ? "呼噜呼噜…（23:00–07:00 自动熟睡中，拖动小床可以挪位置哦～）"
                    : "呼噜呼噜…（小憩恢复健康中，右键可叫醒，拖动可挪位置）";
                ShowBubble(sleepLine, 3.6);
                e.Handled = true;
                return;
            }
            var now = DateTime.Now;
            _recentClicks.Enqueue(now);
            while (_recentClicks.Count > 0 && (now - _recentClicks.Peek()).TotalSeconds > DizzyWindowSeconds) _recentClicks.Dequeue();

            var prevLevel = _stats.BondLevel;
            _stats.RegisterInteraction(true);
            _stats.Mood = Math.Min(100, _stats.Mood + 0.5);
            _stats.AddBond(1);

            var questDone = _stats.AdvanceQuest(QuestKind.Click);
            RefreshStatsUi();

            var unlocked = _stats.GetNewlyUnlockedAccessory(prevLevel);
            if (unlocked is not null)
            {
                ShowBubble($"亲密度升级 Lv.{_stats.BondLevel}！解锁新像素头饰「{unlocked.Label}」～", 4.5);
            }
            else if (_recentClicks.Count >= DizzyClickThreshold)
            {
                _recentClicks.Clear();
                _dizzyUntil = now.AddSeconds(1.5);
                _animator.PulseDizzy();
                SyncMoodMotion();
                SpawnParticle(ParticleKind.Anger, 2);
                SpawnParticle(ParticleKind.Star, 1);
                ShowBubble(PetLines.Pick(PetLines.Dizzy), 3.6);
            }
            else
            {
                _animator.PulseClick();
                _clickTicks++;
                ShowBubble(PickContextualClickLine(), 3.4);
            }

            if (questDone) OnQuestCompleted();
        }

        e.Handled = true;
    }
}
