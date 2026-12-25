using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPet;

public partial class ToyBallWindow : Window
{
    private const double Gravity = 1380.0;
    private const double BounceDamping = 0.76;
    private const double FloorFriction = 0.965;

    private IntPtr _hwnd;
    private bool _dragging;
    private Point _dragOffset;
    private Point _lastCursorDip;

    private double _x;
    private double _y;
    private double _vx = 240.0;
    private double _vy = -280.0;
    private double _angle;
    private double _lastTime = -1;

    public IntPtr Handle => _hwnd;
    public double CenterX => _x + Width / 2.0;
    public double CenterY => _y + Height / 2.0;
    public bool IsGrabbed => _dragging;

    public event Action? WallBounced;
    public event Action? FloorTouched;
    public event Action? DismissRequested;

    public ToyBallWindow(BitmapSource sprite, double startX, double startY, double vx = 220.0, double vy = -300.0)
    {
        InitializeComponent();

        BallImage.Source = sprite;
        _x = startX;
        _y = startY;
        _vx = vx;
        _vy = vy;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = _x;
        Top = _y;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource src)
        {
            _hwnd = src.Handle;
            var exStyle = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64();
            Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, new IntPtr(exStyle | Native.WS_EX_TOOLWINDOW));
        }

        CompositionTarget.Rendering += OnFrame;
    }

    public void Kick(double vx, double vy)
    {
        if (_dragging) return;
        _vx = Math.Clamp(vx, -820.0, 820.0);
        _vy = Math.Clamp(vy, -760.0, -260.0);
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs args) return;
        var now = args.RenderingTime.TotalSeconds;
        if (_lastTime < 0) { _lastTime = now; return; }

        var dt = Math.Clamp(now - _lastTime, 0.0, 0.05);
        _lastTime = now;
        if (dt <= 0 || _dragging) return;

        var wa = SystemParameters.WorkArea;
        _vy += Gravity * dt;
        _x += _vx * dt;
        _y += _vy * dt;

        var bounced = false;
        if (_x < wa.Left) { _x = wa.Left; _vx = Math.Abs(_vx) * BounceDamping; bounced = Math.Abs(_vx) > 90; }
        else if (_x + Width > wa.Right) { _x = wa.Right - Width; _vx = -Math.Abs(_vx) * BounceDamping; bounced = Math.Abs(_vx) > 90; }

        if (_y < wa.Top) { _y = wa.Top; _vy = Math.Abs(_vy) * BounceDamping; bounced = Math.Abs(_vy) > 100; }
        else if (_y + Height >= wa.Bottom)
        {
            var hitFloorHard = Math.Abs(_vy) > 40;
            _y = wa.Bottom - Height;
            if (Math.Abs(_vy) > 120) { _vy = -Math.Abs(_vy) * BounceDamping; bounced = true; }
            else { _vy = 0; _vx *= FloorFriction; if (Math.Abs(_vx) < 8) _vx = 0; }
            if (hitFloorHard) FloorTouched?.Invoke();
        }

        _angle = (_angle + _vx * dt * 1.65) % 360.0;
        BallRotate.Angle = _angle;
        Left = _x;
        Top = _y;

        if (bounced) WallBounced?.Invoke();
    }

    private void OnBallMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _dragging = true; _vx = 0; _vy = 0;
        var pos = GetCursorDip();
        _lastCursorDip = pos;
        _dragOffset = new Point(pos.X - Left, pos.Y - Top);
        CaptureMouse();
        e.Handled = true;
    }

    private void OnBallMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        if (Mouse.LeftButton == MouseButtonState.Released) { _dragging = false; ReleaseMouseCapture(); return; }

        var pos = GetCursorDip();
        var dx = pos.X - _lastCursorDip.X;
        var dy = pos.Y - _lastCursorDip.Y;
        _lastCursorDip = pos;

        _vx = _vx * 0.55 + dx * 34.0;
        _vy = _vy * 0.55 + dy * 34.0;

        _x = pos.X - _dragOffset.X;
        _y = pos.Y - _dragOffset.Y;
        Left = _x;
        Top = _y;
    }

    private void OnBallMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        _vx = Math.Clamp(_vx, -900.0, 900.0);
        _vy = Math.Clamp(_vy, -900.0, 600.0);
        e.Handled = true;
    }

    private void OnBallRightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        DismissRequested?.Invoke();
    }

    private Point GetCursorDip()
    {
        Native.GetCursorPos(out var pt);
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Point(pt.X / dpi.DpiScaleX, pt.Y / dpi.DpiScaleY);
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= OnFrame;
        base.OnClosed(e);
    }
}
