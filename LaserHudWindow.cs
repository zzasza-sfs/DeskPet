using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DeskPet;

/// <summary>
/// v0.91.0 固定在屏幕顶部中央的「激光笔退出控制条」（绝不跟随桌宠移动！），
/// 配合全局 Esc / 右键退出彻底解决激光笔模式下点不到关闭按钮的问题。
/// </summary>
internal sealed class LaserHudWindow : Window
{
    public event Action? StopRequested;

    public bool IsPointerOverHud { get; private set; }

    public LaserHudWindow(Rect monitorWorkAreaDip)
    {
        Title = "DeskPet 激光笔控制条";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowActivated = false;

        var stopBtn = new Button
        {
            Content = "结束激光笔",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(255, 253, 247)),
            Background = new SolidColorBrush(Color.FromRgb(220, 72, 68)),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(11, 3.5, 11, 3.5),
            Margin = new Thickness(10, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        stopBtn.Click += (_, _) => StopRequested?.Invoke();

        var dot = new Ellipse
        {
            Width = 9,
            Height = 9,
            Fill = new SolidColorBrush(Color.FromRgb(255, 74, 80)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 7, 0)
        };

        var label = new TextBlock
        {
            Text = "激光笔追逐中 · 按 Esc 或右键随时结束",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(255, 246, 232)),
            VerticalAlignment = VerticalAlignment.Center
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(dot);
        row.Children.Add(label);
        row.Children.Add(stopBtn);

        var card = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(236, 36, 28, 24)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(234, 184, 92)),
            BorderThickness = new Thickness(1.4),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 7, 10, 7),
            Margin = new Thickness(10),
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.28, Color = Colors.Black },
            Child = row
        };

        Content = card;

        MouseEnter += (_, _) => IsPointerOverHud = true;
        MouseLeave += (_, _) => IsPointerOverHud = false;
        MouseRightButtonUp += (_, e) => { e.Handled = true; StopRequested?.Invoke(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; StopRequested?.Invoke(); } };

        Loaded += (_, _) =>
        {
            Left = monitorWorkAreaDip.Left + Math.Max(8, (monitorWorkAreaDip.Width - ActualWidth) / 2.0);
            Top = monitorWorkAreaDip.Top + 12;
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource src)
        {
            var exStyle = Native.GetWindowLongPtr(src.Handle, Native.GWL_EXSTYLE).ToInt64();
            Native.SetWindowLongPtr(src.Handle, Native.GWL_EXSTYLE, new IntPtr(exStyle | Native.WS_EX_TOOLWINDOW));
        }
    }
}

/// <summary>
/// 跟随鼠标光标的纯视觉红色激光红点（完全鼠标穿透 WS_EX_TRANSPARENT，不拦截任何点击）。
/// </summary>
internal sealed class LaserDotOverlayWindow : Window
{
    private const long WsExTransparent = 0x00000020L;

    public LaserDotOverlayWindow(BitmapSource? dotSprite)
    {
        Title = "DeskPet Laser Dot";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowActivated = false;
        IsHitTestVisible = false;
        Width = 22;
        Height = 22;

        if (dotSprite is not null)
        {
            var img = new Image { Source = dotSprite, Width = 18, Height = 18, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            Content = img;
        }
        else
        {
            Content = new Ellipse
            {
                Width = 12,
                Height = 12,
                Fill = new SolidColorBrush(Color.FromArgb(220, 255, 64, 72))
            };
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource src)
        {
            var exStyle = Native.GetWindowLongPtr(src.Handle, Native.GWL_EXSTYLE).ToInt64();
            Native.SetWindowLongPtr(src.Handle, Native.GWL_EXSTYLE,
                new IntPtr(exStyle | Native.WS_EX_TOOLWINDOW | WsExTransparent));
        }
    }

    public void MoveToCursorDip(double xDip, double yDip)
    {
        Left = xDip - Width * 0.5;
        Top = yDip - Height * 0.5;
    }
}
