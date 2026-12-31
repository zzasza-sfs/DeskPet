using System.IO;
using System.Windows.Media;

namespace DeskPet;

internal static class BgmTracks
{
    // 首批 9 首场景与状态专属配乐
    public const string RoomCozyDay = "bgm_room_cozy_day";
    public const string RoomNostalgicNight = "bgm_room_nostalgic_night";
    public const string RoomNeighborParty = "bgm_room_neighbor_party";
    public const string FarmSunnyWork = "bgm_farm_sunny_work";
    public const string FarmHarvestJoy = "bgm_farm_harvest_joy";
    public const string FishingIdle = "bgm_fishing_idle";
    public const string FishingFightUrgent = "bgm_fishing_fight_urgent";
    public const string StoreBrowse = "bgm_store_browse";
    public const string StoreHotDeal = "bgm_store_hot_deal";

    // 第二批 4 首昼夜四时段纯音乐（日常随机穿插播放）
    public const string TimeMorning = "bgm_time_morning";
    public const string TimeNoon = "bgm_time_noon";
    public const string TimeDusk = "bgm_time_dusk";
    public const string TimeNight = "bgm_time_night";

    public static readonly string[] AllCalmPool =
    {
        RoomCozyDay,
        FarmSunnyWork,
        FishingIdle,
        StoreBrowse,
        TimeMorning,
        TimeNoon,
        TimeDusk,
        TimeNight,
        RoomNostalgicNight
    };

    public static string ForTimePhase(DayTimePhase phase) => phase switch
    {
        DayTimePhase.Morning => TimeMorning,
        DayTimePhase.Day => TimeNoon,
        DayTimePhase.Dusk => TimeDusk,
        _ => TimeNight
    };

    private static readonly (string TrackId, string[] Aliases)[] KnownAliases =
    {
        (RoomCozyDay, new[] { "sunlight_on_the_rug", "sunlightontherug" }),
        (RoomNostalgicNight, new[] { "tracing_the_pane", "tracingthepane" }),
        (RoomNeighborParty, new[] { "pudding_on_the_porch", "puddingontheporch" }),
        (FarmSunnyWork, new[] { "morning_in_the_garden", "morninginthegarden" }),
        (FarmHarvestJoy, new[] { "golden_harvest_jubilee", "goldenharvestjubilee" }),
        (FishingIdle, new[] { "last_ripple_at_the_pier", "lastrippleatthepier" }),
        (FishingFightUrgent, new[] { "tug_of_the_river_giant", "tugoftherivergiant" })
    };

    public static string NormalizeTrackKey(string rawFileNameWithoutExt)
    {
        if (string.IsNullOrWhiteSpace(rawFileNameWithoutExt)) return string.Empty;
        var trimmed = rawFileNameWithoutExt.Trim();
        // Strip trailing duplicate download suffix like " (1)"
        var cleaned = System.Text.RegularExpressions.Regex.Replace(trimmed, @"\s*\(\d+\)\s*$", "");
        var norm = System.Text.RegularExpressions.Regex.Replace(cleaned.ToLowerInvariant(), @"[^a-z0-9\u4e00-\u9fff]+", "_").Trim('_');

        if (norm.StartsWith("bgm_", StringComparison.Ordinal))
            return norm;

        foreach (var (trackId, aliases) in KnownAliases)
        {
            foreach (var alias in aliases)
            {
                if (string.Equals(norm, alias, StringComparison.Ordinal) || norm.Contains(alias, StringComparison.Ordinal))
                    return trackId;
            }
        }

        return trimmed;
    }

    public static string DisplayTitle(string? trackKey) => trackKey switch
    {
        RoomCozyDay => "小窝 · 晴日暖居",
        RoomNostalgicNight => "小窝 · 深夜雨窗",
        RoomNeighborParty => "小窝 · 邻里串门",
        FarmSunnyWork => "菜园 · 晨风耕作",
        FarmHarvestJoy => "菜园 · 丰收欢庆",
        FishingIdle => "湖畔 · 静水候鱼",
        FishingFightUrgent => "湖畔 · 巨物咬钩",
        StoreBrowse => "杂货铺 · 市集漫步",
        StoreHotDeal => "杂货铺 · 高价热卖",
        TimeMorning => "时段纯乐 · 晨光初晓",
        TimeNoon => "时段纯乐 · 暖阳午后",
        TimeDusk => "时段纯乐 · 琥珀黄昏",
        TimeNight => "时段纯乐 · 星夜微澜",
        null or "" => "待机静音",
        _ => trackKey.Replace('_', ' ').Trim()
    };
}

internal enum BgmSceneKind { Room, Garden, Lake, Store }

internal readonly record struct BgmContext(
    BgmSceneKind Scene,
    DayTimePhase TimePhase,
    WeatherKind Weather,
    bool IsNeighborVisiting,
    bool IsFishingUrgent,
    bool IsPetSadOrSleeping,
    string? CelebrationTrackId);

/// <summary>
/// 零依赖双轨平滑交叉淡入淡出 BGM 引擎：
/// - 高优先级状态（钓鱼咬钩搏鱼、邻居串门、丰收/高价成交欢庆、深夜雨雪/低落怀念）即时平滑切歌；
/// - 日常状态从当前场景曲 + 当前时段纯音乐中纯随机播放，支持随时右键切歌与动态扫描 Assets/bgm 目录。
/// </summary>
internal sealed class BgmEngine : IDisposable
{
    private sealed class Deck
    {
        public MediaPlayer? Player;
        public string? TrackKey;
        public double MixGain; // 0.0 ~ 1.0 relative to master volume
        public bool Ended;
    }

    private readonly Dictionary<string, string> _trackFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Deck _deckA = new();
    private readonly Deck _deckB = new();
    private Deck _active;
    private Deck _fading;

    private readonly List<string> _bgmSearchDirs = new();
    private bool _enabled = true;
    private double _masterVolume = 0.42;
    private double _fadeSpeed = 1.0 / 1.15;
    private bool _isHighPriority;
    private BgmSceneKind _lastScene = BgmSceneKind.Room;
    private DayTimePhase _lastTimePhase = DayTimePhase.Day;
    private string? _lastFinishedTrack;
    private bool _disposed;

    public BgmEngine()
    {
        _active = _deckA;
        _fading = _deckB;
    }

    public string? CurrentTrackKey => _active.TrackKey;
    public string CurrentTrackTitle => BgmTracks.DisplayTitle(_active.TrackKey);
    public int AvailableTrackCount => _trackFiles.Count;
    public bool IsEnabled => _enabled;
    public double MasterVolume => _masterVolume;
    public bool IsActivelyAudible =>
        !_disposed
        && _enabled
        && _masterVolume > 0.01
        && _active.TrackKey is not null
        && (_active.MixGain > 0.02 || _fading.MixGain > 0.02);

    public void Init(string assetsDir)
    {
        _bgmSearchDirs.Clear();
        if (!string.IsNullOrWhiteSpace(assetsDir))
            AddSearchDir(Path.Combine(assetsDir, "bgm"));

        // 正常运行时自动兼容开发源码 Assets\bgm 与用户数据目录 %AppData%\DeskPet\bgm，热放入 MP3 无需重编译即可刷新生效
        if (!App.IsAutomatedTest)
        {
            var probe = new DirectoryInfo(AppContext.BaseDirectory);
            for (var depth = 0; depth < 5 && probe is not null; depth++, probe = probe.Parent)
            {
                if (File.Exists(Path.Combine(probe.FullName, "DeskPet.csproj")))
                {
                    AddSearchDir(Path.Combine(probe.FullName, "Assets", "bgm"));
                    break;
                }
            }
            AddSearchDir(Path.Combine(App.DataFolder, "bgm"));
        }

        RefreshCatalog();
    }

    private void AddSearchDir(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return;
        var full = Path.GetFullPath(dir);
        if (!_bgmSearchDirs.Any(d => string.Equals(d, full, StringComparison.OrdinalIgnoreCase)))
            _bgmSearchDirs.Add(full);
    }

    public int RefreshCatalog()
    {
        _trackFiles.Clear();
        if (_bgmSearchDirs.Count == 0)
            return 0;

        // Priority order: .mp3 -> .m4a -> .wav -> .mp4 across all configured BGM search directories
        string[] exts = { "*.mp3", "*.m4a", "*.wav", "*.mp4" };
        foreach (var dir in _bgmSearchDirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var pattern in exts)
            {
                foreach (var file in Directory.GetFiles(dir, pattern))
                {
                    try
                    {
                        if (new FileInfo(file).Length < 4096) continue;
                        var rawStem = Path.GetFileNameWithoutExtension(file);
                        var key = BgmTracks.NormalizeTrackKey(rawStem);
                        if (string.IsNullOrWhiteSpace(key)) continue;
                        if (!_trackFiles.ContainsKey(key))
                            _trackFiles[key] = file;
                    }
                    catch
                    {
                    }
                }
            }
        }
        return _trackFiles.Count;
    }

    public bool HasTrack(string trackKey) => _trackFiles.ContainsKey(trackKey);

    public void SetAudioPreferences(bool enabled, double volume)
    {
        var wasEnabled = _enabled;
        _enabled = enabled;
        _masterVolume = Math.Clamp(volume, 0.05, 1.0);

        if (!_enabled && wasEnabled)
        {
            // Smooth fast fade out on mute
            SwapToSilence(fadeSeconds: 0.30);
            return;
        }

        ApplyVolumes();
    }

    public void Update(BgmContext ctx, double dt)
    {
        if (_disposed) return;
        dt = Math.Clamp(dt, 0.0, 0.25);

        if (!_enabled || _trackFiles.Count == 0)
        {
            AdvanceCrossfade(dt);
            return;
        }

        // 1. Evaluate high-priority event tracks first (instant smooth switch!)
        var (priorityTrack, fadeSec) = ResolveHighPriorityTrack(ctx);
        if (priorityTrack is not null)
        {
            _isHighPriority = true;
            if (!string.Equals(_active.TrackKey, priorityTrack, StringComparison.OrdinalIgnoreCase) || _active.Ended)
            {
                StartTrack(priorityTrack, fadeSec);
            }
            _lastScene = ctx.Scene;
            _lastTimePhase = ctx.TimePhase;
            AdvanceCrossfade(dt);
            return;
        }

        // 2. Daily ambient mode: pure random selection from eligible daily pool!
        var returningFromEvent = _isHighPriority;
        _isHighPriority = false;

        var dailyPool = BuildDailyPool(ctx);
        var sceneChanged = ctx.Scene != _lastScene;
        var phaseChanged = ctx.TimePhase != _lastTimePhase;
        _lastScene = ctx.Scene;
        _lastTimePhase = ctx.TimePhase;

        var needPick =
            _active.TrackKey is null
            || _active.Ended
            || returningFromEvent
            || (sceneChanged && !IsTrackInPool(_active.TrackKey, dailyPool))
            || (phaseChanged && IsTimeTrack(_active.TrackKey) && !IsTrackInPool(_active.TrackKey, dailyPool));

        if (needPick && dailyPool.Count > 0)
        {
            if (_active.Ended)
                _lastFinishedTrack = _active.TrackKey;

            var chosen = PickRandomFromPool(dailyPool, avoidKey: _active.TrackKey ?? _lastFinishedTrack);
            StartTrack(chosen, fadeSeconds: returningFromEvent ? 1.15 : 1.05);
        }

        AdvanceCrossfade(dt);
    }

    public string? SkipToRandomNext(BgmContext ctx)
    {
        RefreshCatalog();
        if (_trackFiles.Count == 0) return null;

        var (priorityTrack, fadeSec) = ResolveHighPriorityTrack(ctx);
        if (priorityTrack is not null)
        {
            StartTrack(priorityTrack, fadeSec);
            return priorityTrack;
        }

        var pool = BuildDailyPool(ctx);
        // If current scene+time pool only has 1 file on disk, expand to all available calm tracks so Skip feels responsive!
        if (pool.Count < 2)
        {
            foreach (var key in BgmTracks.AllCalmPool)
            {
                if (_trackFiles.ContainsKey(key) && !IsTrackInPool(key, pool))
                    pool.Add(key);
            }
        }
        if (pool.Count == 0)
            pool.AddRange(_trackFiles.Keys);

        var next = PickRandomFromPool(pool, avoidKey: _active.TrackKey);
        StartTrack(next, fadeSeconds: 0.75);
        return next;
    }

    public void FadeOutAndStop()
    {
        SwapToSilence(fadeSeconds: 0.25);
        StopDeckImmediate(_active);
        StopDeckImmediate(_fading);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CloseDeck(_deckA);
        CloseDeck(_deckB);
    }

    private (string? TrackKey, double FadeSeconds) ResolveHighPriorityTrack(BgmContext ctx)
    {
        // Priority 1: Fishing Bite / Fighting tension (fastest switch for instant adrenaline!)
        if (ctx.Scene == BgmSceneKind.Lake && ctx.IsFishingUrgent)
        {
            if (HasTrack(BgmTracks.FishingFightUrgent))
                return (BgmTracks.FishingFightUrgent, 0.35);
        }

        // Priority 2: Timed celebration bursts (Garden harvest joy / Store hot deal)
        if (!string.IsNullOrEmpty(ctx.CelebrationTrackId) && HasTrack(ctx.CelebrationTrackId))
            return (ctx.CelebrationTrackId, 0.60);

        // Priority 3: Neighbor visiting inside Room
        if (ctx.Scene == BgmSceneKind.Room && ctx.IsNeighborVisiting && HasTrack(BgmTracks.RoomNeighborParty))
            return (BgmTracks.RoomNeighborParty, 0.85);

        // Priority 4: Sad/Sleeping pet or Rainy/Snowy cozy room -> nostalgic gentle melody
        if (ctx.Scene == BgmSceneKind.Room
            && (ctx.IsPetSadOrSleeping || ctx.Weather is WeatherKind.Rain or WeatherKind.Snow)
            && HasTrack(BgmTracks.RoomNostalgicNight))
        {
            return (BgmTracks.RoomNostalgicNight, 1.25);
        }

        return (null, 1.15);
    }

    private List<string> BuildDailyPool(BgmContext ctx)
    {
        var pool = new List<string>(4);
        void TryAdd(string key)
        {
            if (_trackFiles.ContainsKey(key) && !IsTrackInPool(key, pool))
                pool.Add(key);
        }

        // 1. Current scene's calm signature BGM
        switch (ctx.Scene)
        {
            case BgmSceneKind.Room:
                if (ctx.TimePhase == DayTimePhase.Night)
                {
                    TryAdd(BgmTracks.RoomNostalgicNight);
                    TryAdd(BgmTracks.RoomCozyDay);
                }
                else
                {
                    TryAdd(BgmTracks.RoomCozyDay);
                    if (ctx.TimePhase == DayTimePhase.Dusk)
                        TryAdd(BgmTracks.RoomNostalgicNight);
                }
                break;
            case BgmSceneKind.Garden:
                TryAdd(BgmTracks.FarmSunnyWork);
                break;
            case BgmSceneKind.Lake:
                TryAdd(BgmTracks.FishingIdle);
                break;
            case BgmSceneKind.Store:
                TryAdd(BgmTracks.StoreBrowse);
                break;
        }

        // 2. Current time-of-day pure instrumental track (Morning / Noon / Dusk / Night)
        TryAdd(BgmTracks.ForTimePhase(ctx.TimePhase));

        // 3. Graceful fallback if this scene's dedicated track hasn't been downloaded yet
        if (pool.Count == 0)
        {
            foreach (var key in BgmTracks.AllCalmPool)
                TryAdd(key);
        }
        if (pool.Count == 0)
        {
            foreach (var key in _trackFiles.Keys)
                TryAdd(key);
        }

        return pool;
    }

    private static bool IsTrackInPool(string? key, List<string> pool) =>
        !string.IsNullOrEmpty(key) && pool.Any(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));

    private static bool IsTimeTrack(string? key) =>
        key is BgmTracks.TimeMorning or BgmTracks.TimeNoon or BgmTracks.TimeDusk or BgmTracks.TimeNight;

    private static string PickRandomFromPool(List<string> pool, string? avoidKey)
    {
        if (pool.Count == 1) return pool[0];
        var filtered = string.IsNullOrEmpty(avoidKey)
            ? pool
            : pool.Where(k => !string.Equals(k, avoidKey, StringComparison.OrdinalIgnoreCase)).ToList();
        var src = filtered.Count > 0 ? filtered : pool;
        return src[Random.Shared.Next(src.Count)];
    }

    private void StartTrack(string trackKey, double fadeSeconds)
    {
        if (!_trackFiles.TryGetValue(trackKey, out var filePath)) return;

        // Move current active deck into fading slot
        StopDeckImmediate(_fading);
        (_active, _fading) = (_fading, _active);

        _fadeSpeed = 1.0 / Math.Clamp(fadeSeconds, 0.20, 3.0);
        _active.TrackKey = trackKey;
        _active.Ended = false;
        _active.MixGain = 0.0;

        if (App.IsAutomatedTest)
        {
            _active.MixGain = 1.0;
            _fading.MixGain = 0.0;
            _fading.TrackKey = null;
            return;
        }

        try
        {
            CloseDeck(_active);
            _active.TrackKey = trackKey;
            _active.Ended = false;
            _active.MixGain = 0.08;

            var player = new MediaPlayer();
            var capturedDeck = _active;
            player.MediaOpened += (_, _) =>
            {
                if (_disposed || !ReferenceEquals(capturedDeck.Player, player)) return;
                if (_enabled && ReferenceEquals(_active, capturedDeck))
                {
                    try
                    {
                        player.Volume = Math.Clamp(capturedDeck.MixGain * _masterVolume, 0.0, 1.0);
                        player.Play();
                    }
                    catch
                    {
                    }
                }
            };
            player.MediaEnded += (_, _) =>
            {
                if (_disposed) return;
                capturedDeck.Ended = true;
            };
            player.MediaFailed += (_, _) =>
            {
                if (_disposed) return;
                capturedDeck.Ended = true;
            };
            player.Volume = Math.Clamp(_active.MixGain * _masterVolume, 0.0, 1.0);
            player.Open(new Uri(filePath, UriKind.Absolute));
            player.Play();
            _active.Player = player;
        }
        catch
        {
            _active.Ended = true;
        }
    }

    private void SwapToSilence(double fadeSeconds)
    {
        StopDeckImmediate(_fading);
        (_active, _fading) = (_fading, _active);
        _fadeSpeed = 1.0 / Math.Clamp(fadeSeconds, 0.15, 2.0);
        _active.TrackKey = null;
        _active.Ended = false;
        _active.MixGain = 0.0;
    }

    private void AdvanceCrossfade(double dt)
    {
        var step = _fadeSpeed * dt;

        if (_active.TrackKey is not null && _enabled)
        {
            _active.MixGain = Math.Min(1.0, _active.MixGain + step);
        }
        else
        {
            _active.MixGain = Math.Max(0.0, _active.MixGain - step);
        }

        if (_fading.MixGain > 0.0)
        {
            _fading.MixGain = Math.Max(0.0, _fading.MixGain - step);
            if (_fading.MixGain <= 0.001)
                StopDeckImmediate(_fading);
        }

        ApplyVolumes();
    }

    private void ApplyVolumes()
    {
        if (App.IsAutomatedTest) return;
        try
        {
            if (_active.Player is not null)
                _active.Player.Volume = Math.Clamp(_active.MixGain * _masterVolume, 0.0, 1.0);
            if (_fading.Player is not null)
                _fading.Player.Volume = Math.Clamp(_fading.MixGain * _masterVolume, 0.0, 1.0);
        }
        catch
        {
        }
    }

    private static void StopDeckImmediate(Deck deck)
    {
        deck.MixGain = 0.0;
        deck.Ended = false;
        deck.TrackKey = null;
        if (deck.Player is null) return;
        try
        {
            deck.Player.Stop();
            deck.Player.Close();
        }
        catch
        {
        }
        deck.Player = null;
    }

    private static void CloseDeck(Deck deck) => StopDeckImmediate(deck);
}
