using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private static readonly SolidColorBrush SouvenirOwnedBg = MakeBrush("#FFFDF7");
    private static readonly SolidColorBrush SouvenirLockedBg = MakeBrush("#F2EBD8");
    private static readonly SolidColorBrush SouvenirOwnedBorder = MakeBrush("#DFC98E");
    private static readonly SolidColorBrush SouvenirLockedBorder = MakeBrush("#E3D9BE");
    private static readonly SolidColorBrush PostcardBg = MakeBrush("#FFFDF7");
    private static readonly SolidColorBrush PostcardBorder = MakeBrush("#E7DBC1");

    private DispatcherTimer _expeditionTimer = null!;
    private bool _expeditionReturning;

    internal bool IsExpeditionPopupOpen => ExpeditionPopup.IsOpen;
    internal void OpenExpeditionForTest() => OpenExpeditionPanel();
    internal void CloseExpeditionForTest() => ExpeditionPopup.IsOpen = false;

    private void InitExpeditionTimer()
    {
        _expeditionTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        _expeditionTimer.Tick += (_, _) => OnExpeditionTick();
        _expeditionTimer.Start();
    }

    private void StopExpeditionTimer() => _expeditionTimer?.Stop();

    private void OnQuickDockExpedition(object sender, RoutedEventArgs e) { HideQuickDock(); OpenExpeditionPanel(); }
    private void OnOpenExpedition(object sender, RoutedEventArgs e) { CloseMenu(); OpenExpeditionPanel(); }

    private void OpenExpeditionPanel()
    {
        CloseOtherDialogs(keepOpen: ExpeditionPopup);
        RefreshExpeditionUi();
        PositionDialogNearPet(ExpeditionPopup, 338, 536);
        ExpeditionPopup.IsOpen = true;
    }

    private void OnCloseExpedition(object sender, RoutedEventArgs e) => ExpeditionPopup.IsOpen = false;

    private async void OnStartExpedition(object sender, RoutedEventArgs e)
    {
        if (_transitionRunning || _isExiting) return;
        if (_isSleeping) { if (_isCurfewSleep || IsCurfewSleepTime(DateTime.Now)) { ShowBubble("晚上 11 点后是强制睡觉时间，明早 7 点再出门探险吧～", 3.6); return; } ExitSleepMode(false, true); }
        if (sender is not FrameworkElement el || el.Tag is not string tag || !int.TryParse(tag, out var mins)) return;

        var cozyStart = GetCurrentRoomCozy();
        if (!_stats.StartExpedition(mins, DateTime.Now, out var msg, _selectedExpeditionPack, cozyStart.ExpeditionRareBoost))
        {
            ExpeditionStatusText.Text = msg;
            ShowBubble(msg, 3.6);
            return;
        }

        if (_isWorking) StopWorking(autoStopped: true);
        if (_perchHwnd != IntPtr.Zero) LeaveWindowPerch(startFall: false);
        DismissToyBall();

        _stats.Save();
        ExpeditionPopup.IsOpen = false;
        RefreshStatsUi();
        RefreshExpeditionUi();

        if (_inOpenRoom && _roomWindow is not null) { _roomWindow.SyncVisualsFromOwner(); _roomWindow.ShowRoomBubble(msg, 4.2); }
        else await PlayExpeditionDepartAnimationAsync(msg);
    }

    private void OnRecallExpedition(object sender, RoutedEventArgs e)
    {
        if (!_stats.ExpeditionActive || _expeditionReturning) return;

        _stats.CancelExpedition();
        _stats.Save();
        ExpeditionPopup.IsOpen = false;
        RestoreFromExpeditionVisual("提前回家啦！随时可以再让我出门探险哦～");
        RefreshStatsUi();
        RefreshExpeditionUi();
    }

    private void OnExpeditionTick()
    {
        if (!_stats.ExpeditionActive || _expeditionReturning) return;

        var end = _stats.ExpeditionEndTime ?? DateTime.Now;
        var remain = end - DateTime.Now;

        if (remain <= TimeSpan.Zero) { _ = CompleteExpeditionReturnAsync(); return; }

        RefreshFocusAndWorkUi();
        if (ExpeditionPopup.IsOpen)
            ExpeditionCountdownText.Text = $"正在「{_stats.ExpeditionDestination}」 · 剩余 {FormatCountdown((int)Math.Ceiling(remain.TotalSeconds))}";
    }

    private async Task CompleteExpeditionReturnAsync()
    {
        if (_expeditionReturning || !_stats.ExpeditionActive) return;
        _expeditionReturning = true;

        try
        {
            var dest = _stats.ExpeditionDestination;
            var mins = Math.Max(15, _stats.ExpeditionDurationMinutes);
            var previewSouvenir = SouvenirCatalog.All.FirstOrDefault(s => s.Place == dest)
                                  ?? SouvenirCatalog.PickForReturn(_stats.CollectedSouvenirs);

            string? aiStory = null;
            if (_settings.HasAiConfig && !App.IsAutomatedTest)
            {
                try
                {
                    aiStory = await ChatService.GeneratePostcardAsync(
                        _settings.ChatEndpoint, _settings.ChatApiKey, _settings.ChatModel, previewSouvenir, mins);
                }
                catch { aiStory = null; }
            }

            var prevLevel = _stats.BondLevel;
            var cozyRet = GetCurrentRoomCozy();
            var (souvenir, isNew, coinsFound, bondGain, encounter) = _stats.CompleteExpedition(DateTime.Now, aiStory, cozyRet.ExpeditionBonusCoins, cozyRet.ExpeditionRareBoost);
            _stats.Save();

            var tag = isNew ? "【新图鉴】" : "【重复纪念品】";
            var greet = $"探险回来啦！带回{tag}「{souvenir.Name}」（+{coinsFound}币 · +{bondGain}亲密），路上还触发了「{encounter.Title}」，快打开探险面板做选择吧～";

            if (_inOpenRoom && _roomWindow is not null) { _roomWindow.SyncVisualsFromOwner(); _roomWindow.ShowRoomBubble(greet, 5.2); }
            else RestoreFromExpeditionVisual(greet);
            RefreshStatsUi();
            RefreshExpeditionUi();

            SpawnParticle(ParticleKind.Star, 3);
            SpawnParticle(ParticleKind.Coin, 2);
            _sfx.PlayWav("sfx_coin", _settings.SoundEnabled);

            var unlocked = _stats.GetNewlyUnlockedAccessory(prevLevel);
            if (unlocked is not null)
                ShowBubble($"亲密度升级 Lv.{_stats.BondLevel}！解锁新像素头饰「{unlocked.Label}」～", 5.0);
        }
        finally { _expeditionReturning = false; }
    }

    private void ApplyExpeditionAwayVisual()
    {
        SyncPropsVisibility();
        PetTransitionHost.Opacity = 0;

        if (_doorClosedImg is not null)
        {
            IntroDoorImage.Source = _doorClosedImg;
            IntroDoorImage.Opacity = 0.88;
            IntroDoorScale.ScaleX = 0.72;
            IntroDoorScale.ScaleY = 0.72;
            IntroDoorOffset.Y = 6;
            IntroDoorImage.Visibility = Visibility.Visible;
        }
    }

    private async Task PlayExpeditionDepartAnimationAsync(string departMessage)
    {
        if (App.IsAutomatedTest || !_settings.TransitionFxEnabled || !HasIntroAssets)
        {
            ApplyExpeditionAwayVisual();
            ShowBubble(departMessage, 4.0);
            return;
        }

        _transitionRunning = true;
        SyncPropsVisibility();

        try
        {
            _sfx.PlayWav("sfx_door", _settings.SoundEnabled);

            var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 };
            var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };
            var inEase = new CubicEase { EasingMode = EasingMode.EaseIn };

            IntroDoorImage.Source = _doorClosedImg;
            IntroDoorImage.Opacity = 0;
            IntroDoorScale.ScaleX = 0.25;
            IntroDoorScale.ScaleY = 0.25;
            IntroDoorOffset.Y = 10;
            IntroDoorImage.Visibility = Visibility.Visible;

            AnimateUiDouble(IntroDoorImage, OpacityProperty, 0.0, 1.0, 180, outEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleXProperty, 0.25, 1.0, 240, popEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleYProperty, 0.25, 1.0, 240, popEase);
            AnimateDouble(IntroDoorOffset, TranslateTransform.YProperty, 10.0, 0.0, 240, outEase);
            await Task.Delay(250);

            IntroDoorImage.Source = _doorAjarImg;
            await Task.Delay(120);

            IntroDoorImage.Source = _doorOpenImg;
            await Task.Delay(80);

            AnimateUiDouble(PetTransitionHost, OpacityProperty, 1.0, 0.0, 320, inEase);
            AnimateDouble(PetFxScale, ScaleTransform.ScaleXProperty, 1.0, 0.45, 340, inEase);
            AnimateDouble(PetFxScale, ScaleTransform.ScaleYProperty, 1.0, 0.45, 340, inEase);
            AnimateDouble(PetFxOffset, TranslateTransform.YProperty, 0.0, -14.0, 340, inEase);
            await Task.Delay(350);

            IntroDoorImage.Source = _doorAjarImg;
            await Task.Delay(110);

            IntroDoorImage.Source = _doorClosedImg;
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleXProperty, 1.0, 0.72, 200, outEase);
            AnimateDouble(IntroDoorScale, ScaleTransform.ScaleYProperty, 1.0, 0.72, 200, outEase);
            AnimateDouble(IntroDoorOffset, TranslateTransform.YProperty, 0.0, 6.0, 200, outEase);
            AnimateUiDouble(IntroDoorImage, OpacityProperty, 1.0, 0.88, 200, outEase);
            await Task.Delay(210);

            _transitionRunning = false;
            ApplyExpeditionAwayVisual();
            ShowBubble(departMessage, 4.2);
        }
        catch
        {
            _transitionRunning = false;
            ApplyExpeditionAwayVisual();
        }
    }

    private void RestoreFromExpeditionVisual(string returnMessage)
    {
        ResetDoorVisual();
        PlayIntroAnimationAsync(returnMessage);
    }

    private void RefreshExpeditionUi()
    {
        if (ExpeditionAlbumCount is null || SouvenirGrid is null || PostcardList is null) return;

        var ownedSet = new HashSet<string>(_stats.CollectedSouvenirs, StringComparer.OrdinalIgnoreCase);
        ExpeditionAlbumCount.Text = $"图鉴 {ownedSet.Count}/{SouvenirCatalog.All.Length}";

        if (_stats.ExpeditionActive)
        {
            var remain = Math.Max(0, (int)Math.Ceiling(((_stats.ExpeditionEndTime ?? DateTime.Now) - DateTime.Now).TotalSeconds));
            ExpeditionStatusText.Text = $"奶娃已穿过像素任意门前往「{_stats.ExpeditionDestination}」，回来后会带纪念品与旅行明信片！";
            ExpeditionStartPanel.Visibility = Visibility.Collapsed;
            ExpeditionActivePanel.Visibility = Visibility.Visible;
            ExpeditionCountdownText.Text = $"剩余 {FormatCountdown(remain)}";
        }
        else
        {
            ExpeditionStatusText.Text = _settings.HasAiConfig
                ? "出发消耗 10 饱食，归来必带像素纪念品、金币，并由 AI 撰写专属旅行明信片～"
                : "出发消耗 10 饱食，归来带回像素纪念品、金币与趣味旅行明信片～";
            ExpeditionStartPanel.Visibility = Visibility.Visible;
            ExpeditionActivePanel.Visibility = Visibility.Collapsed;
        }

        SyncExpeditionPackButtons();

        if (!string.IsNullOrWhiteSpace(_stats.PendingEncounterId) && ExpeditionEncounterCard is not null)
        {
            var enc = ExpeditionEncounters.Find(_stats.PendingEncounterId);
            EncounterTitleText.Text = enc.Title;
            EncounterPromptText.Text = enc.Prompt;
            EncounterChoiceABtn.Content = enc.ChoiceALabel;
            EncounterChoiceBBtn.Content = enc.ChoiceBLabel;
            ExpeditionEncounterCard.Visibility = Visibility.Visible;
        }
        else if (ExpeditionEncounterCard is not null)
        {
            ExpeditionEncounterCard.Visibility = Visibility.Collapsed;
        }

        SouvenirGrid.Children.Clear();
        var souvDir = Path.Combine(AssetsDir, "souvenirs");
        foreach (var item in SouvenirCatalog.All)
        {
            var owned = ownedSet.Contains(item.Id);
            var onDesk = owned && _stats.IsSouvenirOnDesk(item.Id);
            var cell = new Border
            {
                Width = 44, Height = 44, Margin = new Thickness(2),
                Background = onDesk ? MakeBrush("#FFF4D2") : (owned ? SouvenirOwnedBg : SouvenirLockedBg),
                BorderBrush = onDesk ? SwitchOnBrush : (owned ? SouvenirOwnedBorder : SouvenirLockedBorder),
                BorderThickness = new Thickness(onDesk ? 1.8 : 1), CornerRadius = new CornerRadius(8),
                Cursor = owned ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow,
                ToolTip = owned
                    ? $"【{item.Name}】{(onDesk ? "（已摆上工位）" : "")}\n发现地：{item.Place}\n点击可摆上或撤下打工工位桌"
                    : $"未收集 · 传闻位于「{item.Place}」"
            };

            if (owned)
            {
                var souvId = item.Id;
                cell.MouseLeftButtonUp += (_, _) =>
                {
                    if (_stats.ToggleDeskOrnament(souvId, out var ornMsg))
                    {
                        _stats.Save();
                        SyncPropsVisibility();
                        RefreshExpeditionUi();
                        _sfx.PlayWav("sfx_buy", _settings.SoundEnabled);
                        ShowBubble(ornMsg, 3.4);
                    }
                };
                var p = Path.Combine(souvDir, item.IconFile);
                if (File.Exists(p))
                {
                    var img = new Image { Source = LoadImage(p), Width = 34, Height = 34, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                    cell.Child = img;
                }
            }
            else
            {
                cell.Child = new TextBlock
                {
                    Text = "?", FontSize = 15, FontWeight = FontWeights.Bold,
                    Foreground = MakeBrush("#C0B394"),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
            }

            SouvenirGrid.Children.Add(cell);
        }

        PostcardList.Children.Clear();
        if (_stats.Postcards.Count == 0)
        {
            PostcardList.Children.Add(new TextBlock
            {
                Text = "还没有旅行明信片，快送我去像素门外探险一次吧～",
                FontSize = 11, Foreground = MakeBrush("#A89C82"), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(6, 14, 6, 14), TextAlignment = TextAlignment.Center
            });
            return;
        }

        foreach (var card in _stats.Postcards.Take(10))
        {
            var box = new Border
            {
                Background = PostcardBg, BorderBrush = PostcardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 5)
            };
            var stack = new StackPanel();
            var top = new Grid();
            top.Children.Add(new TextBlock { Text = $"{card.Place} · {card.SouvenirName}", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#4E422C"), HorizontalAlignment = HorizontalAlignment.Left });
            top.Children.Add(new TextBlock { Text = $"{card.ReturnedAt:MM/dd HH:mm} (+{card.CoinsFound}币)", FontSize = 9.5, Foreground = MakeBrush("#9C8E72"), HorizontalAlignment = HorizontalAlignment.Right });
            stack.Children.Add(top);
            stack.Children.Add(new TextBlock { Text = card.Text, FontSize = 10.5, Foreground = MakeBrush("#645842"), TextWrapping = TextWrapping.Wrap, LineHeight = 15.5, Margin = new Thickness(0, 3, 0, 0) });
            box.Child = stack;
            PostcardList.Children.Add(box);
        }
    }
}
