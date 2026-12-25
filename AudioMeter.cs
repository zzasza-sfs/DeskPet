using System.Runtime.InteropServices;

namespace DeskPet;

/// <summary>
/// 仅在本地读取 Windows 默认音频输出设备的实时音量峰值（0.0 ~ 1.0），
/// 不录音、不解码音频流、不联网，用于驱动「听歌蹦迪模式」的节拍律动。
/// </summary>
internal sealed class SystemAudioMeter : IDisposable
{
    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioMeterInformation = new("C02216F6-8C67-4B5B-9D00-D008E73E0064");

    private const int ERender = 0;
    private const int EMultimedia = 1;
    private const uint ClsctxAll = 23;

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, uint stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint dwClsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePointer);
    }

    [ComImport]
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        [PreserveSig]
        int GetPeakValue(out float pfPeak);
    }

    private IMMDeviceEnumerator? _enumerator;
    private IMMDevice? _device;
    private IAudioMeterInformation? _meter;
    private DateTime _nextInitAttempt = DateTime.MinValue;
    private bool _disposed;

    public float GetPeakLevel()
    {
        if (_disposed) return 0f;

        if (_meter is null)
        {
            if (DateTime.UtcNow < _nextInitAttempt) return 0f;
            TryInit();
        }

        if (_meter is null) return 0f;

        try
        {
            var hr = _meter.GetPeakValue(out var peak);
            if (hr != 0)
            {
                ReleaseComObjects();
                _nextInitAttempt = DateTime.UtcNow.AddSeconds(5);
                return 0f;
            }

            return float.IsNaN(peak) ? 0f : Math.Clamp(peak, 0f, 1f);
        }
        catch
        {
            ReleaseComObjects();
            _nextInitAttempt = DateTime.UtcNow.AddSeconds(5);
            return 0f;
        }
    }

    private void TryInit()
    {
        ReleaseComObjects();
        _nextInitAttempt = DateTime.UtcNow.AddSeconds(8);

        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return;

            var obj = Activator.CreateInstance(type);
            if (obj is not IMMDeviceEnumerator enumerator) return;
            _enumerator = enumerator;

            if (_enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out var device) != 0 || device is null)
            {
                ReleaseComObjects();
                return;
            }

            _device = device;
            var iid = IidIAudioMeterInformation;
            if (_device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var meterObj) != 0 || meterObj is not IAudioMeterInformation meter)
            {
                ReleaseComObjects();
                return;
            }

            _meter = meter;
        }
        catch
        {
            ReleaseComObjects();
        }
    }

    private void ReleaseComObjects()
    {
        if (_meter is not null)
        {
            try { Marshal.ReleaseComObject(_meter); } catch { }
            _meter = null;
        }

        if (_device is not null)
        {
            try { Marshal.ReleaseComObject(_device); } catch { }
            _device = null;
        }

        if (_enumerator is not null)
        {
            try { Marshal.ReleaseComObject(_enumerator); } catch { }
            _enumerator = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        ReleaseComObjects();
    }
}
