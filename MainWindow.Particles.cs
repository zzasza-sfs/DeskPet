using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPet;

internal enum ParticleKind { Heart, Coin, Anger, Sweat, Star, Zzz, Note }

public partial class MainWindow
{
    private sealed class ActiveParticle
    {
        public required Image Visual { get; init; }
        public double X, Y, Vx, Vy, Age, Life, SwayAmp, SwayFreq, Phase;
    }

    private readonly Dictionary<ParticleKind, BitmapImage> _particleSprites = new();
    private readonly List<ActiveParticle> _particles = new();

    private BitmapImage? _blinkSprite3d;
    private BitmapImage? _blinkSpritePixel;
    private BitmapImage? _blinkSprite;
    private BitmapImage? _workChairBackSprite;
    private BitmapImage? _workChairArmSprite;
    private BitmapImage? _workDesk0;
    private BitmapImage? _workDesk1;
    private BitmapImage? _focusLampSprite;
    private BitmapImage? _alarmBellSprite;

    private double _blinkCountdown = 3.2;
    private double _blinkOpenRemaining;
    private bool _blinkPendingDouble;

    private double _deskFlickerClock;
    private bool _deskFrameAlt;
    private double _alarmShakeRemaining;
    private double _ambientParticleClock;

    internal int LoadedParticleCount => _particleSprites.Count;
    internal bool HasBlinkAsset => _blinkSprite3d is not null;
    internal bool HasPixelBlinkAsset => _blinkSpritePixel is not null;
    internal bool HasPropAssets => _workChairBackSprite is not null && _workDesk0 is not null && _workDesk1 is not null && _focusLampSprite is not null && _alarmBellSprite is not null;

    private void LoadParticleAndPropAssets()
    {
        var pDir = Path.Combine(AssetsDir, "particles");
        TryLoadParticle(ParticleKind.Heart, Path.Combine(pDir, "heart.png"));
        TryLoadParticle(ParticleKind.Coin, Path.Combine(pDir, "coin.png"));
        TryLoadParticle(ParticleKind.Anger, Path.Combine(pDir, "anger.png"));
        TryLoadParticle(ParticleKind.Sweat, Path.Combine(pDir, "sweat.png"));
        TryLoadParticle(ParticleKind.Star, Path.Combine(pDir, "star.png"));
        TryLoadParticle(ParticleKind.Zzz, Path.Combine(pDir, "zzz.png"));
        TryLoadParticle(ParticleKind.Note, Path.Combine(pDir, "note.png"));

        var blinkPath = Path.Combine(AssetsDir, "character_blink.png");
        if (File.Exists(blinkPath))
            _blinkSprite3d = TryLoadFxImage(blinkPath);

        var pxBlinkPath = Path.Combine(AssetsDir, "pixel", "character_blink.png");
        if (File.Exists(pxBlinkPath))
            _blinkSpritePixel = TryLoadFxImage(pxBlinkPath);

        _blinkSprite = _blinkSprite3d;
        PetBlinkOverlay.Source = _blinkSprite;

        var propDir = Path.Combine(AssetsDir, "props");
        _workChairBackSprite = TryLoadFxImage(Path.Combine(propDir, "work_chair_back.png"));
        _workChairArmSprite = TryLoadFxImage(Path.Combine(propDir, "work_chair_arm.png"));
        _workDesk0 = TryLoadFxImage(Path.Combine(propDir, "work_desk_0.png"));
        _workDesk1 = TryLoadFxImage(Path.Combine(propDir, "work_desk_1.png"));
        _focusLampSprite = TryLoadFxImage(Path.Combine(propDir, "focus_lamp.png"));
        _alarmBellSprite = TryLoadFxImage(Path.Combine(propDir, "alarm_bell.png"));

        if (_workChairBackSprite is not null) WorkChairBackProp.Source = _workChairBackSprite;
        if (_workChairArmSprite is not null) WorkChairArmProp.Source = _workChairArmSprite;
        if (_workDesk0 is not null) WorkDeskProp.Source = _workDesk0;
        if (_focusLampSprite is not null) FocusLampProp.Source = _focusLampSprite;
        if (_alarmBellSprite is not null) AlarmBellProp.Source = _alarmBellSprite;
    }

    private void TryLoadParticle(ParticleKind kind, string path)
    {
        var img = TryLoadFxImage(path);
        if (img is not null) _particleSprites[kind] = img;
    }

    private void ApplyParticleAndPropLayout()
    {
        ParticleLayer.Width = _idleW;
        ParticleLayer.Height = _idleH;
        PetBlinkOverlay.Width = _idleW;
        PetBlinkOverlay.Height = _idleH;
    }

    private void SyncSkinBlinkAndProps(bool usePixel)
    {
        _blinkSprite = usePixel && _blinkSpritePixel is not null ? _blinkSpritePixel : _blinkSprite3d;
        PetBlinkOverlay.Source = _blinkSprite;
        PetBlinkOverlay.Visibility = Visibility.Collapsed;
        _blinkOpenRemaining = 0;

        if (usePixel)
        {
            Canvas.SetLeft(WorkChairBackProp, 8);
            Canvas.SetTop(WorkChairBackProp, 56);
            Canvas.SetLeft(WorkChairArmProp, 8);
            Canvas.SetTop(WorkChairArmProp, 56);
            Canvas.SetLeft(WorkDeskProp, 2);
            Canvas.SetTop(WorkDeskProp, 92);
        }
        else
        {
            Canvas.SetLeft(WorkChairBackProp, 4);
            Canvas.SetTop(WorkChairBackProp, 56);
            Canvas.SetLeft(WorkChairArmProp, 4);
            Canvas.SetTop(WorkChairArmProp, 56);
            Canvas.SetLeft(WorkDeskProp, 2);
            Canvas.SetTop(WorkDeskProp, 98);
        }
    }

    internal void SpawnParticle(ParticleKind kind, int count = 1)
    {
        if (App.IsAutomatedTest || !IsVisible || _stats.ExpeditionActive) return;
        if (!_particleSprites.TryGetValue(kind, out var bmp)) return;

        for (var i = 0; i < count; i++)
        {
            if (_particles.Count >= 18) break;

            var size = kind is ParticleKind.Zzz or ParticleKind.Note ? 22.0 : 20.0;
            var img = new Image { Source = bmp, Width = size, Height = size, Stretch = Stretch.Uniform, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);

            var startX = kind switch
            {
                ParticleKind.Sweat => 92.0 + Random.Shared.NextDouble() * 14.0,
                ParticleKind.Anger => 82.0 + Random.Shared.NextDouble() * 24.0,
                ParticleKind.Zzz => 86.0 + Random.Shared.NextDouble() * 16.0,
                _ => 50.0 + Random.Shared.NextDouble() * 68.0
            };

            var startY = kind switch
            {
                ParticleKind.Sweat => 22.0 + Random.Shared.NextDouble() * 10.0,
                ParticleKind.Coin => 6.0 + Random.Shared.NextDouble() * 12.0,
                _ => 8.0 + Random.Shared.NextDouble() * 24.0
            };

            var vx = kind == ParticleKind.Sweat ? 4.0 + Random.Shared.NextDouble() * 6.0 : (Random.Shared.NextDouble() - 0.5) * 28.0;
            var vy = kind == ParticleKind.Sweat ? 24.0 + Random.Shared.NextDouble() * 12.0 : -(28.0 + Random.Shared.NextDouble() * 24.0);

            var p = new ActiveParticle
            {
                Visual = img, X = startX, Y = startY, Vx = vx, Vy = vy, Age = 0,
                Life = kind == ParticleKind.Zzz ? 1.55 : 1.05 + Random.Shared.NextDouble() * 0.35,
                SwayAmp = kind is ParticleKind.Heart or ParticleKind.Note or ParticleKind.Zzz ? 10.0 : 4.0,
                SwayFreq = 4.2 + Random.Shared.NextDouble() * 2.0,
                Phase = Random.Shared.NextDouble() * Math.PI * 2.0
            };

            Canvas.SetLeft(img, p.X);
            Canvas.SetTop(img, p.Y);
            ParticleLayer.Children.Add(img);
            _particles.Add(p);
        }
    }

    private void TriggerAlarmBellVisual(double seconds = 4.5)
    {
        _alarmShakeRemaining = Math.Max(_alarmShakeRemaining, seconds);
        if (_alarmBellSprite is not null) AlarmBellProp.Visibility = Visibility.Visible;
    }

    private void SyncPropsVisibility()
    {
        SyncSleepPropsVisibility();
        SyncDeskOrnamentsAndPlantProps();
        SyncDesktopStickyNoteVisual();
        var showDesk = _isWorking && !_inOpenRoom && !_stats.ExpeditionActive && !_transitionRunning && _workDesk0 is not null;
        // v0.23.1: 番茄钟种花与聚光灯仅保留在房间内，桌面端不再出现（桌面番茄钟收益与浇水成长仍完全享有）
        WorkChairBackProp.Visibility = showDesk && _workChairBackSprite is not null ? Visibility.Visible : Visibility.Collapsed;
        WorkChairArmProp.Visibility = showDesk && _workChairArmSprite is not null ? Visibility.Visible : Visibility.Collapsed;
        WorkDeskProp.Visibility = showDesk ? Visibility.Visible : Visibility.Collapsed;
        FocusLampProp.Visibility = Visibility.Collapsed;
        SyncStandaloneTransitionSprite();
    }

    private void UpdateParticlesBlinkAndProps(double dt)
    {
        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;
            if (p.Age >= p.Life) { ParticleLayer.Children.Remove(p.Visual); _particles.RemoveAt(i); continue; }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            var sway = Math.Sin(p.Age * p.SwayFreq + p.Phase) * p.SwayAmp;
            var progress = p.Age / p.Life;
            var alpha = progress < 0.2 ? progress / 0.2 : (progress > 0.65 ? (1.0 - progress) / 0.35 : 1.0);
            Canvas.SetLeft(p.Visual, p.X + sway);
            Canvas.SetTop(p.Visual, p.Y);
            p.Visual.Opacity = Math.Clamp(alpha, 0.0, 1.0);
        }

        if (!_isSleeping && _blinkSprite is not null && (ReferenceEquals(_currentSet, _idleSet) || ReferenceEquals(_currentSet, _workSet)) && IsStaticOpenEyeFrameForBlink() && !_transitionRunning && !_stats.ExpeditionActive)
        {
            if (_blinkOpenRemaining > 0)
            {
                _blinkOpenRemaining -= dt;
                if (_blinkOpenRemaining <= 0)
                {
                    PetBlinkOverlay.Visibility = Visibility.Collapsed;
                    if (_blinkPendingDouble) { _blinkPendingDouble = false; _blinkCountdown = 0.14; }
                    else _blinkCountdown = 3.2 + Random.Shared.NextDouble() * 3.4;
                }
            }
            else
            {
                _blinkCountdown -= dt;
                if (_blinkCountdown <= 0)
                {
                    PetBlinkOverlay.Visibility = Visibility.Visible;
                    _blinkOpenRemaining = 0.125;
                    _blinkPendingDouble = Random.Shared.NextDouble() < 0.22;
                }
            }
        }
        else if (PetBlinkOverlay.Visibility == Visibility.Visible)
        {
            PetBlinkOverlay.Visibility = Visibility.Collapsed;
        }

        if (WorkDeskProp.Visibility == Visibility.Visible && _workDesk0 is not null && _workDesk1 is not null)
        {
            _deskFlickerClock += dt;
            if (_deskFlickerClock >= 0.75)
            {
                _deskFlickerClock = 0;
                _deskFrameAlt = !_deskFrameAlt;
                ApplyActiveDeskThemeSprites();
            }
        }

        if (_alarmShakeRemaining > 0)
        {
            _alarmShakeRemaining -= dt;
            if (_alarmShakeRemaining <= 0) { AlarmBellProp.Visibility = Visibility.Collapsed; AlarmBellRotate.Angle = 0; }
            else AlarmBellRotate.Angle = Math.Sin(_alarmShakeRemaining * 32.0) * 16.0;
        }

        if (!_transitionRunning && !_stats.ExpeditionActive && IsVisible)
        {
            _ambientParticleClock += dt;
            if (_ambientParticleClock >= 2.2)
            {
                _ambientParticleClock = 0;
                if (_isSleeping) SpawnParticle(ParticleKind.Zzz, 1);
                else if (_isMusicDancing) SpawnParticle(ParticleKind.Note, 1);
                else if (_isWorking)
                {
                    var stage = PetStats.GetWorkFatigueStage(_workElapsedSeconds);
                    if (stage == WorkFatigueStage.HealthDrain) SpawnParticle(ParticleKind.Star, 1);
                    else if (stage == WorkFatigueStage.RestRecommended) SpawnParticle(ParticleKind.Sweat, 1);
                }
                else if (_animator.MoodMotion == PetMoodMotion.Sleepy) SpawnParticle(ParticleKind.Zzz, 1);
            }
        }
    }
}
