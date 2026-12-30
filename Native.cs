using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DeskPet;

internal sealed record PerchTarget(IntPtr Hwnd, Native.RECT Bounds, string ProcessName);

internal static class Native
{
    public const int GWL_STYLE = -16;
    public const int GWL_EXSTYLE = -20;
    public const long WS_CAPTION = 0x00C00000L;
    public const long WS_EX_TRANSPARENT = 0x00000020L;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const long WS_EX_LAYERED = 0x00080000L;
    public const long WS_EX_NOACTIVATE = 0x08000000L;
    public const int COMPLEXREGION = 3;

    public const int WM_NCHITTEST = 0x0084;
    public const int HTTRANSPARENT = -1;
    public const int VK_RBUTTON = 0x02;
    public const int VK_ESCAPE = 0x1B;

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;

    public const int QUNS_BUSY = 2;
    public const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
    public const int QUNS_PRESENTATION_MODE = 4;
    public const int QUNS_APP = 6;

    public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    public const int DWMWA_CLOAKED = 14;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWCP_ROUND = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
        => IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLongPtr32(hWnd, nIndex);

    public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        => IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLongPtr32(hWnd, nIndex, dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowRgn(IntPtr hWnd, IntPtr hRgn);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int x1, int y1, int x2, int y2);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out int state);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT rect, int attrSize);

    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static extern int DwmGetWindowAttributeInt(IntPtr hwnd, int attr, out int value, int attrSize);

    public static void TrySetRoundedCorners(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            var preference = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
        }
    }

    public static bool TryGetWindowBounds(IntPtr hwnd, out RECT rect)
    {
        rect = default;
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || !IsWindowVisible(hwnd) || IsIconic(hwnd))
            return false;

        try
        {
            if (DwmGetWindowAttributeInt(hwnd, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;

            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<RECT>()) == 0)
                return rect.Right > rect.Left && rect.Bottom > rect.Top;
        }
        catch
        {
        }

        return GetWindowRect(hwnd, out rect) && rect.Right > rect.Left && rect.Bottom > rect.Top;
    }

    private static readonly HashSet<string> ShellFullscreenExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "TaskListThumbnailWnd",
        "XamlExplorerHostIslandWindow",
        "Windows.UI.Core.CoreWindow",
        "ForegroundStaging",
        "MultitaskingViewFrame",
        "Shell_InputSwitchTopLevelWindow"
    };

    private static readonly HashSet<string> ScreenRecorderProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "bdcam", "bdcam64", "bandicam",
        "obs64", "obs32", "obs",
        "evcapture", "evcapture64", "evscreenrecorder",
        "ocam", "fsrecorder", "fscapture",
        "sharex", "screentogif", "snipaste", "pixpin",
        "snippingtool", "screenclippinghost", "gamebar", "gamebarftserver",
        "camtasia", "camrecorder", "camtasiastudio",
        "apowerrec", "kkcapture", "kkrecorder", "hiformat", "xjrecorder", "recmaster", "lusun",
        "action", "action_x64", "fraps", "d3dgear",
        "xsplit", "xsplit.core", "streamlabs", "prism", "captura", "licecap", "gifcam", "loom", "medal", "overwolf",
        "qqscreenshot", "screencapture", "wechatcapture", "screenrecorder"
    };

    public static bool IsScreenRecorderOrCaptureProcess(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return false;
        var p = processName.Trim();
        if (ScreenRecorderProcesses.Contains(p)) return true;
        return p.Contains("screenrec", StringComparison.OrdinalIgnoreCase)
               || p.Contains("screencap", StringComparison.OrdinalIgnoreCase)
               || p.Contains("screenshot", StringComparison.OrdinalIgnoreCase)
               || p.Contains("snipping", StringComparison.OrdinalIgnoreCase);
    }

    public static bool ShouldTreatWindowAsBlockingFullscreen(
        string? className,
        string? processName,
        long style,
        long exStyle,
        bool isHollowOrEmptyRegion,
        RECT windowRect,
        RECT monitorRect,
        RECT workRect)
    {
        if (!string.IsNullOrWhiteSpace(className))
        {
            if (ShellFullscreenExcludedClasses.Contains(className)) return false;
            if (className.Contains("Screenshot", StringComparison.OrdinalIgnoreCase)
                || className.Contains("ScreenCapture", StringComparison.OrdinalIgnoreCase)
                || className.Contains("ScreenRecord", StringComparison.OrdinalIgnoreCase))
                return false;
        }
        if (IsScreenRecorderOrCaptureProcess(processName)) return false;

        // 录屏红框、透明浮层、鼠标穿透层、工具浮窗一律不算“全屏应用”
        if ((exStyle & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED)) != 0)
            return false;
        if (isHollowOrEmptyRegion)
            return false;

        const int tol = 2;
        var coversMonitor = windowRect.Left <= monitorRect.Left + tol
                            && windowRect.Top <= monitorRect.Top + tol
                            && windowRect.Right >= monitorRect.Right - tol
                            && windowRect.Bottom >= monitorRect.Bottom - tol;
        if (!coversMonitor) return false;

        // 任务栏自动隐藏导致工作区与显示器重合时，排除带标准标题栏的普通最大化窗口
        var workMatchesMonitor = Math.Abs(workRect.Left - monitorRect.Left) <= tol
                                 && Math.Abs(workRect.Top - monitorRect.Top) <= tol
                                 && Math.Abs(workRect.Right - monitorRect.Right) <= tol
                                 && Math.Abs(workRect.Bottom - monitorRect.Bottom) <= tol;
        if (workMatchesMonitor && (style & WS_CAPTION) == WS_CAPTION)
            return false;

        return true;
    }

    /// <summary>
    /// 精准判定桌宠所在显示器上是否运行着真正遮挡全屏的游戏/视频应用。
    /// 彻底摒弃误报率极高的 SHQueryUserNotificationState(QUNS_BUSY/QUNS_PRESENTATION_MODE)，
    /// 防止 Bandicam 屏幕录制、OBS、EV 录屏、微信/QQ 录屏、截屏红框等第三方录屏工具触发桌宠消失。
    /// </summary>
    public static bool IsTrueFullscreenAppOnMonitor(IntPtr targetHwnd)
    {
        try
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == targetHwnd) return false;
            if (!IsWindow(fg) || !IsWindowVisible(fg) || IsIconic(fg)) return false;

            GetWindowThreadProcessId(fg, out var fgPid);
            if (fgPid == 0 || fgPid == (uint)Environment.ProcessId) return false;

            if (DwmGetWindowAttributeInt(fg, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;

            var petMon = targetHwnd != IntPtr.Zero
                ? MonitorFromWindow(targetHwnd, MONITOR_DEFAULTTONEAREST)
                : IntPtr.Zero;
            var fgMon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
            if (fgMon == IntPtr.Zero) return false;
            if (petMon != IntPtr.Zero && fgMon != petMon) return false;

            var monInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(fgMon, ref monInfo)) return false;
            if (!GetWindowRect(fg, out var fgRect)) return false;

            var sb = new System.Text.StringBuilder(128);
            _ = GetClassName(fg, sb, sb.Capacity);
            var className = sb.ToString();

            var procName = string.Empty;
            try
            {
                using var proc = Process.GetProcessById((int)fgPid);
                procName = proc.ProcessName;
            }
            catch
            {
            }

            var style = GetWindowLongPtr(fg, GWL_STYLE).ToInt64();
            var exStyle = GetWindowLongPtr(fg, GWL_EXSTYLE).ToInt64();

            var isHollowOrEmptyRegion = false;
            var hrgn = CreateRectRgn(0, 0, 0, 0);
            if (hrgn != IntPtr.Zero)
            {
                try
                {
                    var rgnType = GetWindowRgn(fg, hrgn);
                    isHollowOrEmptyRegion = rgnType is 1 or COMPLEXREGION;
                }
                finally
                {
                    DeleteObject(hrgn);
                }
            }

            return ShouldTreatWindowAsBlockingFullscreen(
                className, procName, style, exStyle, isHollowOrEmptyRegion,
                fgRect, monInfo.rcMonitor, monInfo.rcWork);
        }
        catch
        {
            return false;
        }
    }

    public static bool TryGetForegroundWindowInfo(IntPtr selfHwnd, out string processName, out RECT rect)
    {
        processName = string.Empty;
        rect = default;

        try
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == selfHwnd) return false;
            if (!TryGetWindowBounds(fg, out rect)) return false;

            GetWindowThreadProcessId(fg, out var pid);
            if (pid == 0) return false;

            using var proc = Process.GetProcessById((int)pid);
            processName = proc.ProcessName;
            return !string.IsNullOrWhiteSpace(processName);
        }
        catch
        {
            return false;
        }
    }

    public static List<PerchTarget> FindPerchableWindows(IntPtr selfHwnd, IntPtr toyHwnd, RECT workArea, int minTopPx, int minWidthPx)
    {
        var results = new List<PerchTarget>();
        var selfPid = (uint)Environment.ProcessId;

        try
        {
            EnumWindows((hwnd, _) =>
            {
                if (hwnd == selfHwnd || hwnd == toyHwnd) return true;
                if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
                if (GetWindowTextLength(hwnd) == 0) return true;

                var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;

                GetWindowThreadProcessId(hwnd, out var pid);
                if (pid == 0 || pid == selfPid) return true;

                if (!TryGetWindowBounds(hwnd, out var rc)) return true;

                var w = rc.Right - rc.Left;
                var h = rc.Bottom - rc.Top;
                if (w < minWidthPx || h < 140) return true;

                if (rc.Top < minTopPx || rc.Top > workArea.Bottom - 80) return true;
                if (rc.Right < workArea.Left + 120 || rc.Left > workArea.Right - 120) return true;

                string procName;
                try
                {
                    using var p = Process.GetProcessById((int)pid);
                    procName = p.ProcessName;
                }
                catch
                {
                    return true;
                }

                if (string.Equals(procName, "explorer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(procName, "TextInputHost", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(procName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                    return true;

                results.Add(new PerchTarget(hwnd, rc, procName));
                return results.Count < 8;
            }, IntPtr.Zero);
        }
        catch
        {
        }

        return results;
    }

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    private static readonly int[] TypingVirtualKeys =
    {
        0x08, 0x09, 0x0D, 0x20,
        0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39,
        0x41, 0x42, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x4D,
        0x4E, 0x4F, 0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A,
        0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xDB, 0xDC, 0xDD, 0xDE
    };

    private static readonly bool[] _prevKeyDown = new bool[TypingVirtualKeys.Length];

    /// <summary>
    /// 轻量级按键节奏感知：仅统计按键按下脉冲次数，绝不读取或记录任何按键字符内容。
    /// </summary>
    public static int PollTypingKeyPulses()
    {
        var pulses = 0;
        try
        {
            for (var i = 0; i < TypingVirtualKeys.Length; i++)
            {
                var down = (GetAsyncKeyState(TypingVirtualKeys[i]) & 0x8000) != 0;
                if (down && !_prevKeyDown[i]) pulses++;
                _prevKeyDown[i] = down;
            }
        }
        catch
        {
        }
        return pulses;
    }

    public static void ResetTypingKeyPollState()
    {
        Array.Clear(_prevKeyDown, 0, _prevKeyDown.Length);
    }
}
