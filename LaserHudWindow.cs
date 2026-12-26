using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DeskPet;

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
