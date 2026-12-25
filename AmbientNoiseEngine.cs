using System.IO;
using System.Windows.Media;

namespace DeskPet;

/// <summary>
/// v0.80.0 零依赖多轨程序化白噪音混音台（雨声 / 壁炉噼啪 / 咖啡馆底噪 / 夏夜虫鸣）
/// 通过纯 C# 合成无缝循环 16-bit PCM WAV 缓存至本机目录，由独立 MediaPlayer 多轨混音播放。
/// </summary>
internal sealed class AmbientNoiseEngine : IDisposable
{
    public static readonly (string Id, string Label)[] Tracks =
    {
        ("rain",      "雨声"),
        ("fireplace", "壁炉"),
        ("cafe",      "咖啡馆"),
        ("night",     "夏夜虫鸣")
    };

    private readonly Dictionary<string, MediaPlayer> _players = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _volumes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _enabled = new(StringComparer.OrdinalIgnoreCase);
    private string _cacheDir = string.Empty;
    private bool _disposed;

    public AmbientNoiseEngine()
    {
        foreach (var (id, _) in Tracks)
        {
            _volumes[id] = 0.45;
            _enabled[id] = false;
        }
    }

    public void Init(string baseDataFolder)
    {
        _cacheDir = Path.Combine(baseDataFolder, "audio_cache");
        try { Directory.CreateDirectory(_cacheDir); } catch { }
    }

    public bool IsTrackEnabled(string trackId) =>
        _enabled.TryGetValue(trackId, out var on) && on;

    public double GetTrackVolume(string trackId) =>
        _volumes.TryGetValue(trackId, out var v) ? v : 0.45;

    public int ActiveTrackCount => _enabled.Values.Count(v => v);

    public string EnsureTrackWav(string trackId)
    {
        if (string.IsNullOrEmpty(_cacheDir)) Init(App.DataFolder);
        var path = Path.Combine(_cacheDir, $"ambient_{trackId}.wav");
        if (File.Exists(path) && new FileInfo(path).Length > 1024)
            return path;

        var samples = SynthesizeTrackSamples(trackId, sampleRate: 16000, seconds: 4);
        WritePcm16MonoWav(path, samples, sampleRate: 16000);
        return path;
    }

    public void SetTrack(string trackId, bool enabled, double volume)
    {
        var vol = Math.Clamp(volume, 0.0, 1.0);
        _volumes[trackId] = vol;
        _enabled[trackId] = enabled;

        if (_disposed || App.IsAutomatedTest) return;

        try
        {
            if (!enabled || vol <= 0.01)
            {
                if (_players.TryGetValue(trackId, out var p))
                    p.Pause();
                return;
            }

            if (!_players.TryGetValue(trackId, out var player))
            {
                var wavPath = EnsureTrackWav(trackId);
                player = new MediaPlayer();
                player.MediaEnded += (_, _) =>
                {
                    if (!_disposed && IsTrackEnabled(trackId))
                    {
                        player.Position = TimeSpan.Zero;
                        player.Play();
                    }
                };
                player.Open(new Uri(wavPath, UriKind.Absolute));
                _players[trackId] = player;
            }

            player.Volume = vol;
            player.Play();
        }
        catch
        {
            // Audio device unavailable; keep state silent safely
        }
    }

    public void StopAll()
    {
        foreach (var id in Tracks.Select(t => t.Id))
            _enabled[id] = false;

        foreach (var p in _players.Values)
        {
            try { p.Stop(); } catch { }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var p in _players.Values)
        {
            try { p.Stop(); p.Close(); } catch { }
        }
        _players.Clear();
    }

    private static short[] SynthesizeTrackSamples(string trackId, int sampleRate, int seconds)
    {
        var n = sampleRate * seconds;
        var buf = new double[n];
        var rng = new Random(trackId.GetHashCode(StringComparison.OrdinalIgnoreCase) ^ 0x5A3C);

        double lp = 0, lp2 = 0;
        for (var i = 0; i < n; i++)
        {
            var white = rng.NextDouble() * 2.0 - 1.0;
            var t = (double)i / sampleRate;

            switch (trackId)
            {
                case "rain":
                    // Soft pink/brown rain wash
                    lp = lp * 0.86 + white * 0.14;
                    lp2 = lp2 * 0.96 + lp * 0.04;
                    buf[i] = (lp * 0.55 + lp2 * 0.45) * 0.42;
                    break;

                case "fireplace":
                    // Warm low ember rumble + gentle wood crackles
                    lp = lp * 0.97 + white * 0.03;
                    var crackle = rng.NextDouble() < 0.0016 ? (rng.NextDouble() * 2.0 - 1.0) * 0.52 : 0.0;
                    buf[i] = lp * 0.65 + crackle;
                    break;

                case "cafe":
                    // Warm muffled ambient room murmur
                    lp = lp * 0.93 + white * 0.07;
                    var hum = Math.Sin(2.0 * Math.PI * 110.0 * t) * 0.03 + Math.Sin(2.0 * Math.PI * 165.0 * t) * 0.02;
                    var mod = 0.72 + 0.28 * Math.Sin(2.0 * Math.PI * 0.5 * t);
                    buf[i] = (lp * 0.34 * mod + hum);
                    break;

                default: // "night" summer crickets & gentle breeze
                    lp = lp * 0.96 + white * 0.04;
                    var cycle = t % 1.0;
                    var chirpEnv = (cycle is >= 0.15 and <= 0.35 || cycle is >= 0.42 and <= 0.60)
                        ? Math.Sin((cycle % 0.05) / 0.05 * Math.PI) * 0.14 : 0.0;
                    var cricket = Math.Sin(2.0 * Math.PI * 4200.0 * t) * chirpEnv;
                    buf[i] = lp * 0.28 + cricket;
                    break;
            }
        }

        // Cross-fade last 800 samples into start for click-free looping
        var fade = Math.Min(800, n / 8);
        var pcm = new short[n];
        for (var i = 0; i < n; i++)
        {
            var s = buf[i];
            if (i < fade)
            {
                var a = (double)i / fade;
                s = s * a + buf[n - fade + i] * (1.0 - a);
            }
            pcm[i] = (short)Math.Clamp(s * 28000.0, short.MinValue, short.MaxValue);
        }
        return pcm;
    }

    private static void WritePcm16MonoWav(string path, short[] samples, int sampleRate)
    {
        var dataBytes = samples.Length * 2;
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        using var bw = new BinaryWriter(fs);
        bw.Write("RIFF"u8.ToArray());
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8.ToArray());
        bw.Write("fmt "u8.ToArray());
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8.ToArray());
        bw.Write(dataBytes);
        for (var i = 0; i < samples.Length; i++)
            bw.Write(samples[i]);
    }
}
