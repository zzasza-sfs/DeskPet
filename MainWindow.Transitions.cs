using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private BitmapImage? _doorClosedImg;
    private BitmapImage? _doorAjarImg;
    private BitmapImage? _doorOpenImg;
    private BitmapImage[]? _exitBeamFrames;

    private CancellationTokenSource? _introCts;
    private bool _transitionRunning;
    private bool _isExiting;

    internal bool HasIntroAssets => _doorClosedImg is not null && _doorAjarImg is not null && _doorOpenImg is not null;
    internal bool HasExitAssets => _exitBeamFrames is { Length: 4 };
    internal bool TransitionFxState => _settings.TransitionFxEnabled;
    internal void ToggleTransitionFxForTest() => OnToggleTransitionFx(this, new RoutedEventArgs());

    private void LoadTransitionAssets()
    {
        var fxDir = Path.Combine(AssetsDir, "fx");
        if (!Directory.Exists(fxDir)) return;

        _doorClosedImg = TryLoadFxImage(Path.Combine(fxDir, "door_closed.png"));
        _doorAjarImg = TryLoadFxImage(Path.Combine(fxDir, "door_ajar.png"));
        _doorOpenImg = TryLoadFxImage(Path.Combine(fxDir, "door_open.png"));

        var beams = new List<BitmapImage>(4);
        for (var i = 0; i < 4; i++)
        {
            var bmp = TryLoadFxImage(Path.Combine(fxDir, $"beam_{i:00}.png"));
            if (bmp is not null) beams.Add(bmp);
        }

        if (beams.Count == 4) _exitBeamFrames = beams.ToArray();
    }

    private static BitmapImage? TryLoadFxImage(string path)
    {
        if (!File.Exists(path)) return null;
        try { return LoadImage(path); } catch { return null; }
    }

    private void ApplyTransitionLayout()
    {
        PetTransitionHost.Width = _idleW;
        PetTransitionHost.Height = _idleH;

        var doorW = _idleW + 1;
        var doorH = _idleH + 10;
        IntroDoorImage.Width = doorW;
        IntroDoorImage.Height = doorH;
        Canvas.SetLeft(IntroDoorImage, (_idleW - doorW) / 2.0);
        Canvas.SetTop(IntroDoorImage, -6);

        var beamW = _idleW + 1;
        var beamH = _idleH + 30;
        ExitBeamImage.Width = beamW;
        ExitBeamImage.Height = beamH;
        Canvas.SetLeft(ExitBeamImage, (_idleW - beamW) / 2.0);
        Canvas.SetTop(ExitBeamImage, -16);
    }

    private void PrepareIntroVisualIfNeeded()
    {
        if (_stats.ExpeditionActive) { ApplyExpeditionAwayVisual(); return; }
        if (App.IsAutomatedTest || !_settings.TransitionFxEnabled || !HasIntroAssets) return;
        _transitionRunning = true;
        SyncPropsVisibility();
        PetTransitionHost.Opacity = 0;
    }

    private static void AnimateDouble(Animatable target, DependencyProperty prop, double from, double to, int ms, IEasingFunction? easing = null)
    {
        target.BeginAnimation(prop, null);
        target.BeginAnimation(prop, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = easing });
    }

    private static void AnimateUiDouble(UIElement target, DependencyProperty prop, double from, double to, int ms, IEasingFunction? easing = null)
    {
        target.BeginAnimation(prop, null);
        target.BeginAnimation(prop, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = easing });
    }

    private void ResetPetTransitionVisual()
    {
        PetTransitionHost.BeginAnimation(OpacityProperty, null);
        PetFxScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        PetFxScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        PetFxOffset.BeginAnimation(TranslateTransform.XProperty, null);
        PetFxOffset.BeginAnimation(TranslateTransform.YProperty, null);

        PetTransitionHost.Opacity = 1.0;
        PetFxScale.ScaleX = 1.0;
        PetFxScale.ScaleY = 1.0;
        PetFxOffset.X = 0;
        PetFxOffset.Y = 0;
    }

    private void ResetDoorVisual()
    {
        IntroDoorImage.BeginAnimation(OpacityProperty, null);
        IntroDoorScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        IntroDoorScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        IntroDoorOffset.BeginAnimation(TranslateTransform.YProperty, null);

        IntroDoorImage.Visibility = Visibility.Collapsed;
        IntroDoorImage.Source = null;
        IntroDoorImage.Opacity = 1.0;
        IntroDoorScale.ScaleX = 1.0;
        IntroDoorScale.ScaleY = 1.0;
        IntroDoorOffset.Y = 0;
    }

    private async void PlayIntroAnimationAsync(string greetingText)
    {
        if (_stats.ExpeditionActive) { ApplyExpeditionAwayVisual(); RefreshFocusAndWorkUi(); return; }

        if (App.IsAutomatedTest || !_settings.TransitionFxEnabled || !HasIntroAssets)
        {
            ResetPetTransitionVisual();
            SyncPropsVisibility();
            ShowBubble(greetingText, 4.0);
            return;
        }

        _introCts?.Cancel();
        _introCts?.Dispose();
        _introCts = new CancellationTokenSource();
        var ct = _introCts.Token;

        _transitionRunning = true;
        SyncPropsVisibility();

        try
        {
            PetTransitionHost.BeginAnimation(OpacityProperty, null);
            PetTransitionHost.Opacity = 0;
            PetFxScale.ScaleX = 0.50;
            PetFxScale.ScaleY = 0.50;
            PetFxOffset.X = -6;
            PetFxOffset.Y = -12;

            IntroDoorImage.Source = _doorClosedImg;
            IntroDoorImage.Opacity = 0;
            IntroDoorScale.ScaleX = 0.24;
            IntroDoorScale.ScaleY = 0.24;
            IntroDoorOffset.Y = 12;
            IntroDoorImage.Visibility = Visibility.Visible;

            var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
            var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };

            AnimateUiDouble(IntroDoorImage, OpacityProperty, 0.0, 1.0, 180, outEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleXProperty, 0.24, 1.0, 260, popEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleYProperty, 0.24, 1.0, 260, popEase);
            AnimateDouble(IntroDoorOffset, TranslateTransform.YProperty, 12.0, 0.0, 260, outEase);
            await Task.Delay(280, ct);

            _sfx.PlayWav("sfx_door", _settings.SoundEnabled);
            IntroDoorImage.Source = _doorAjarImg;
            await Task.Delay(135, ct);

            IntroDoorImage.Source = _doorOpenImg;
            await Task.Delay(85, ct);

            AnimateUiDouble(PetTransitionHost, OpacityProperty, 0.0, 1.0, 240, outEase);
            AnimateDouble(PetFxScale, ScaleTransform.ScaleXProperty, 0.50, 1.0, 440, outEase);
            AnimateDouble(PetFxScale, ScaleTransform.ScaleYProperty, 0.50, 1.0, 440, outEase);
            AnimateDouble(PetFxOffset, TranslateTransform.XProperty, -6.0, 0.0, 440, outEase);
            AnimateDouble(PetFxOffset, TranslateTransform.YProperty, -12.0, 0.0, 440, outEase);

            await Task.Delay(390, ct);
            _animator.PulseLand(0.65);
            await Task.Delay(110, ct);

            IntroDoorImage.Source = _doorAjarImg;
            await Task.Delay(120, ct);

            IntroDoorImage.Source = _doorClosedImg;
            await Task.Delay(110, ct);

            var inEase = new CubicEase { EasingMode = EasingMode.EaseIn };
            AnimateUiDouble(IntroDoorImage, OpacityProperty, 1.0, 0.0, 190, inEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleXProperty, 1.0, 0.62, 190, inEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleYProperty, 1.0, 0.62, 190, inEase);
            AnimateDouble(IntroDoorOffset, TranslateTransform.YProperty, 0.0, 10.0, 190, inEase);
            await Task.Delay(205, ct);

            ResetDoorVisual();
            ResetPetTransitionVisual();
            _transitionRunning = false;
            SyncPropsVisibility();

            if (!_isExiting && IsVisible) ShowBubble(greetingText, 4.0);
        }
        catch (OperationCanceledException)
        {
            ResetDoorVisual();
            if (!_isExiting && !_stats.ExpeditionActive) ResetPetTransitionVisual();
            _transitionRunning = false;
            SyncPropsVisibility();
        }
        catch
        {
            ResetDoorVisual();
            ResetPetTransitionVisual();
            _transitionRunning = false;
            SyncPropsVisibility();
            if (!_isExiting && IsVisible) ShowBubble(greetingText, 4.0);
        }
    }

    private async void PlayExitAnimationAndShutdown()
    {
        if (_isExiting) return;
        _isExiting = true;
        _transitionRunning = true;

        _introCts?.Cancel();
        HideAllPopups();
        DismissToyBall();
        SyncPropsVisibility();
        ResetDoorVisual();

        if (_dragging) FinishDrag(landed: false, allowFall: false);
        if (_action == PetAction.Walk) EndWalk(arrived: false);
        if (_action == PetAction.Fall) EndFall(landed: false);

        var guard = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromSeconds(3.5) };
        guard.Tick += (_, _) => { guard.Stop(); Environment.Exit(0); };
        guard.Start();

        var shouldAnimate = !App.IsAutomatedTest && IsVisible && !_stats.ExpeditionActive && _settings.TransitionFxEnabled && HasExitAssets;

        if (shouldAnimate)
        {
            try
            {
                _sfx.PlayWav("sfx_beam", _settings.SoundEnabled);

                var beams = _exitBeamFrames!;
                var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };
                var inEase = new CubicEase { EasingMode = EasingMode.EaseIn };

                ExitBeamImage.Source = beams[0];
                ExitBeamImage.Opacity = 0;
                ExitBeamScale.ScaleX = 0.35;
                ExitBeamScale.ScaleY = 1.0;
                ExitBeamOffset.Y = 0;
                ExitBeamImage.Visibility = Visibility.Visible;

                AnimateUiDouble(ExitBeamImage, OpacityProperty, 0.0, 0.96, 120, outEase);
                AnimateDouble(ExitBeamScale, ScaleTransform.ScaleXProperty, 0.35, 1.0, 120, outEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleXProperty, 1.0, 0.94, 130, outEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleYProperty, 1.0, 1.06, 130, outEase);
                await Task.Delay(130);

                ExitBeamImage.Source = beams[1];
                ExitBeamImage.BeginAnimation(OpacityProperty, null);
                ExitBeamImage.Opacity = 1.0;
                await Task.Delay(135);

                ExitBeamImage.Source = beams[2];
                AnimateDouble(ExitBeamScale, ScaleTransform.ScaleXProperty, 1.0, 1.08, 170, outEase);

                AnimateUiDouble(PetTransitionHost, OpacityProperty, 1.0, 0.0, 160, inEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleXProperty, 0.94, 0.18, 175, inEase);
                AnimateDouble(PetFxScale, ScaleTransform.ScaleYProperty, 1.06, 1.30, 175, inEase);
                AnimateDouble(PetFxOffset, TranslateTransform.YProperty, 0.0, -22.0, 175, inEase);
                await Task.Delay(190);

                ExitBeamImage.Source = beams[3];
                AnimateUiDouble(ExitBeamImage, OpacityProperty, 1.0, 0.0, 230, outEase);
                AnimateDouble(ExitBeamOffset, TranslateTransform.YProperty, 0.0, -14.0, 230, outEase);
                await Task.Delay(245);

                ExitBeamImage.Visibility = Visibility.Collapsed;
            }
            catch { }
        }

        Close();
        Application.Current.Shutdown();
    }
}
