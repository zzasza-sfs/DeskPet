using System.IO;
using System.Media;
using System.Windows.Media;

namespace DeskPet;

/// <summary>
/// 统一音效管理器：管理 7 个轻量化 8-bit 像素短音效（WAV）与用户自定义大笑音频（M4A）。
/// </summary>
internal sealed class SoundFx : IDisposable
{
    private readonly Dictionary<string, byte[]> _wavCache = new(StringComparer.OrdinalIgnoreCase);
    private MediaPlayer? _laughPlayer;
    private string? _laughAudioPath;

    public bool HasLaughAudio => !string.IsNullOrEmpty(_laughAudioPath) && File.Exists(_laughAudioPath);
    public int LoadedWavCount => _wavCache.Count;

    public void Init(string assetsDir, bool automatedTest)
    {
        var sfxDir = Path.Combine(assetsDir, "sfx");
        if (Directory.Exists(sfxDir))
        {
            foreach (var file in Directory.GetFiles(sfxDir, "sfx_*.wav"))
            {
                try
                {
                    var key = Path.GetFileNameWithoutExtension(file);
                    _wavCache[key] = File.ReadAllBytes(file);
                }
                catch
                {
                }
            }
        }

        string[] laughCandidates = { "sfx_laugh.m4a", "sfx_laugh.mp3", "sfx_laugh.wav" };
        foreach (var name in laughCandidates)
        {
            var p = Path.Combine(assetsDir, name);
            if (File.Exists(p))
            {
                _laughAudioPath = p;
                break;
            }
        }

        if (automatedTest || _laughAudioPath is null) return;

        try
        {
            _laughPlayer = new MediaPlayer();
            _laughPlayer.MediaFailed += (_, _) => _laughPlayer = null;
            _laughPlayer.Open(new Uri(_laughAudioPath, UriKind.Absolute));
        }
        catch
        {
            _laughPlayer = null;
        }
    }

    public void PlayWav(string key, bool enabled)
    {
        if (!enabled || App.IsAutomatedTest) return;
        if (!_wavCache.TryGetValue(key, out var bytes) || bytes.Length == 0) return;

        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            using var sp = new SoundPlayer(ms);
            sp.Play();
        }
        catch
        {
        }
    }

    public void PlayLaugh(bool enabled)
    {
        if (!enabled || App.IsAutomatedTest) return;
        if (string.IsNullOrEmpty(_laughAudioPath) || !File.Exists(_laughAudioPath)) return;

        try
        {
            if (_laughPlayer is null)
            {
                _laughPlayer = new MediaPlayer();
                _laughPlayer.MediaFailed += (_, _) => _laughPlayer = null;
                _laughPlayer.Open(new Uri(_laughAudioPath, UriKind.Absolute));
            }

            _laughPlayer.Stop();
            _laughPlayer.Position = TimeSpan.Zero;
            _laughPlayer.Volume = 0.85;
            _laughPlayer.Play();
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        try { _laughPlayer?.Close(); } catch { }
        _laughPlayer = null;
        _wavCache.Clear();
    }
}
