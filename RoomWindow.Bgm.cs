using System.Windows;
using System.Windows.Input;

namespace DeskPet;

public partial class RoomWindow
{
    private readonly BgmEngine _bgm = new();
    private string? _bgmCelebrateTrack;
    private double _bgmCelebrateRemaining;
    private bool _bgmSuspendedForExit;
    private string? _lastBgmUiTrackKey;
    private bool _lastBgmUiEnabled;
    private int _lastBgmUiVolPct = -1;

    internal bool IsBgmAudibleForOwner => _bgm.IsActivelyAudible;
    internal string? CurrentBgmTrackForTest => _bgm.CurrentTrackKey;
    internal int LoadedBgmCountForTest => _bgm.AvailableTrackCount;
    internal void TriggerBgmTickForTest(double dt = 0.05) => TickRoomBgm(dt);

    private void InitRoomBgm()
    {
        _bgm.Init(_owner.RoomAssetsDir);
        _bgm.SetAudioPreferences(_owner.BgmEnabledState && _owner.SoundEnabledState, _owner.BgmVolumeState);
        UpdateBgmButtonUi(force: true);
    }

    internal void SuspendBgmForExit()
    {
        _bgmSuspendedForExit = true;
        _bgm.FadeOutAndStop();
    }

    internal void ResumeBgmOnEnter()
    {
        _bgmSuspendedForExit = false;
    }

    private void DisposeRoomBgm()
    {
        _bgmSuspendedForExit = true;
        _bgm.Dispose();
    }

    private void TriggerBgmCelebration(string trackKey, double durationSeconds = 28.0)
    {
        if (!_bgm.HasTrack(trackKey)) return;
        _bgmCelebrateTrack = trackKey;
        _bgmCelebrateRemaining = Math.Max(_bgmCelebrateRemaining, durationSeconds);
    }

    private BgmContext BuildCurrentBgmContext()
    {
        var scene = _outdoorScene switch
        {
            OutdoorScene.Garden => BgmSceneKind.Garden,
            OutdoorScene.Lake => BgmSceneKind.Lake,
            OutdoorScene.Store => BgmSceneKind.Store,
            _ => BgmSceneKind.Room
        };

        // Clear scene-bound celebration burst immediately if the player leaves that scene
        if (_bgmCelebrateTrack == BgmTracks.FarmHarvestJoy && scene != BgmSceneKind.Garden)
            _bgmCelebrateRemaining = 0;
        else if (_bgmCelebrateTrack == BgmTracks.StoreHotDeal && scene != BgmSceneKind.Store)
            _bgmCelebrateRemaining = 0;

        var celebrate = _bgmCelebrateRemaining > 0 ? _bgmCelebrateTrack : null;
        var fishingUrgent = scene == BgmSceneKind.Lake
            && _fishingPhase is PierFishingPhase.Biting or PierFishingPhase.Fighting;
        var neighborVisiting = scene == BgmSceneKind.Room
            && _activeVisitor is not null
            && !_visitorLeaving;
        var sadOrSleep = _owner.Stats.IsSadStatus || _owner.IsSleepingForTest;

        return new BgmContext(
            Scene: scene,
            TimePhase: _owner.GetCurrentDayTimePhase(),
            Weather: _owner.GetCurrentWeatherKind(),
            IsNeighborVisiting: neighborVisiting,
            IsFishingUrgent: fishingUrgent,
            IsPetSadOrSleeping: sadOrSleep,
            CelebrationTrackId: celebrate);
    }

    private void TickRoomBgm(double dt)
    {
        if (_bgmSuspendedForExit || (!IsVisible && !App.IsAutomatedTest))
            return;

        if (_bgmCelebrateRemaining > 0)
        {
            _bgmCelebrateRemaining = Math.Max(0, _bgmCelebrateRemaining - dt);
            if (_bgmCelebrateRemaining <= 0)
                _bgmCelebrateTrack = null;
        }

        var effectiveOn = _owner.BgmEnabledState && _owner.SoundEnabledState;
        _bgm.SetAudioPreferences(effectiveOn, _owner.BgmVolumeState);
        _bgm.Update(BuildCurrentBgmContext(), dt);
        UpdateBgmButtonUi(force: false);
    }

    private void UpdateBgmButtonUi(bool force)
    {
        if (BgmToggleBtn is null) return;
        var effectiveOn = _owner.BgmEnabledState && _owner.SoundEnabledState;
        var volPct = (int)Math.Round(_owner.BgmVolumeState * 100);
        var trackKey = _bgm.CurrentTrackKey;

        if (!force
            && effectiveOn == _lastBgmUiEnabled
            && volPct == _lastBgmUiVolPct
            && string.Equals(trackKey, _lastBgmUiTrackKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _lastBgmUiEnabled = effectiveOn;
        _lastBgmUiVolPct = volPct;
        _lastBgmUiTrackKey = trackKey;

        var hasTracks = _bgm.AvailableTrackCount > 0;
        BgmToggleBtn.Content = effectiveOn ? (hasTracks ? "配乐♪" : "配乐") : "静音";
        BgmToggleBtn.Background = effectiveOn && hasTracks ? DecOnBg : DecOffBg;

        var nowPlaying = hasTracks
            ? (effectiveOn ? $"正在播放：{_bgm.CurrentTrackTitle}" : "已静音")
            : "尚未放入配乐文件（Assets/bgm/*.mp3）";

        BgmToggleBtn.ToolTip =
            $"小窝背景音乐 · {nowPlaying}\n"
            + $"音量：{volPct}% · 已加载 {_bgm.AvailableTrackCount} 首\n"
            + "左键：开启/静音 ｜ 右键：随机切歌并刷新曲库 ｜ 滚轮：调节音量";
    }

    private void OnBgmToggleClick(object sender, RoutedEventArgs e)
    {
        var count = _bgm.RefreshCatalog();
        if (count == 0)
        {
            UpdateBgmButtonUi(force: true);
            _owner.PlayRoomUiSfx("sfx_pet");
            ShowRoomBubble("Assets/bgm 目录里还没有检测到配乐文件哦，放好 MP3 后右键「配乐」就能立刻加载播放～", 4.2);
            return;
        }

        var nextOn = _owner.ToggleBgmEnabled();
        var effectiveOn = nextOn && _owner.SoundEnabledState;
        _bgm.SetAudioPreferences(effectiveOn, _owner.BgmVolumeState);
        if (effectiveOn)
            _bgm.Update(BuildCurrentBgmContext(), 0.05);

        UpdateBgmButtonUi(force: true);
        _owner.PlayRoomUiSfx("sfx_pet");

        if (nextOn && !_owner.SoundEnabledState)
        {
            ShowRoomBubble("配乐开关已打开，但「偏好设置 → 全套音效」当前已关闭，请先打开全套音效哦～", 4.2);
            return;
        }

        var pct = (int)Math.Round(_owner.BgmVolumeState * 100);
        ShowRoomBubble(
            effectiveOn
                ? $"背景音乐已开启（{pct}%）：{_bgm.CurrentTrackTitle} ♪（右键切歌 · 滚轮调音量）"
                : "小窝背景音乐已静音，再点一下随时恢复～",
            3.4);
    }

    private void OnBgmRightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var count = _bgm.RefreshCatalog();
        if (count == 0)
        {
            UpdateBgmButtonUi(force: true);
            ShowRoomBubble("曲库已刷新：Assets/bgm 中暂未检测到 MP3 配乐文件～", 3.4);
            return;
        }

        if (!_owner.BgmEnabledState)
            _owner.ToggleBgmEnabled();

        _bgm.SetAudioPreferences(_owner.BgmEnabledState && _owner.SoundEnabledState, _owner.BgmVolumeState);
        var next = _bgm.SkipToRandomNext(BuildCurrentBgmContext());
        UpdateBgmButtonUi(force: true);
        _owner.PlayRoomUiSfx("sfx_pet");
        ShowRoomBubble($"随机切歌（共 {count} 首）：{BgmTracks.DisplayTitle(next)} ♪", 3.0);
    }

    private void OnBgmMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        var delta = e.Delta > 0 ? 0.05 : -0.05;
        var vol = _owner.AdjustBgmVolume(delta);
        _bgm.SetAudioPreferences(_owner.BgmEnabledState && _owner.SoundEnabledState, vol);
        UpdateBgmButtonUi(force: true);
        ShowRoomBubble($"背景音乐音量：{(int)Math.Round(vol * 100)}% ♪", 1.8);
    }
}
