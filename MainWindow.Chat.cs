using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskPet;

public partial class MainWindow
{
    private const int MaxChatHistory = 30;
    private sealed record ChatEntry(bool IsUser, string Text, DateTime Time);

    private static readonly SolidColorBrush UserBubbleBg = MakeBrush("#544028");
    private static readonly SolidColorBrush PetBubbleBg = MakeBrush("#2B231C");
    private static readonly SolidColorBrush PetBubbleBorder = MakeBrush("#6E583A");
    private static readonly SolidColorBrush ChatInkBrush = MakeBrush("#FFF6E5");
    private static readonly SolidColorBrush ChatMutedBrush = MakeBrush("#BBA88A");

    private readonly List<ChatEntry> _chatHistory = new();
    private DispatcherTimer _reminderTimer = null!;
    private DispatcherTimer? _galTypeTimer;
    private string _galFullText = string.Empty;
    private int _galCharIndex;
    private bool _galLogOpen;
    private bool _chatBusy;
    private bool _showInlineApiKey;
    private bool _chatModelPanelOpen;
    private bool _chatApiFormForceVisible;
    private string _lastDialogPetLine = string.Empty;
    private DateTime _lastDialogPetLineAt = DateTime.MinValue;

    private static readonly SolidColorBrush ModeBtnActiveBg = MakeBrush("#E6B84C");
    private static readonly SolidColorBrush ModeBtnActiveFg = MakeBrush("#2B1D0E");
    private static readonly SolidColorBrush ModeBtnInactiveBg = MakeBrush("#3D3126");
    private static readonly SolidColorBrush ModeBtnInactiveFg = MakeBrush("#E2D3B8");

    internal bool IsChatModelSettingsOpenForTest => _chatModelPanelOpen && ChatModelSettingsPanel.Visibility == Visibility.Visible;
    internal bool IsApiChatModeActiveForTest => _settings.HasAiConfig;
    internal bool IsGalLogOpenForTest => _galLogOpen && GalBacklogPanel.Visibility == Visibility.Visible;
    internal string GalDialogueTextForTest => _galFullText;
    internal void ToggleChatModelSettingsForTest() => SetChatModelSettingsOpen(!_chatModelPanelOpen);
    internal void ToggleGalLogForTest() => SetGalLogOpen(!_galLogOpen);
    internal void OpenDialogWithPetLineForTest(string line) => OpenDialogWithPetLine(line, focusInput: false);

    internal void SelectChatModelModeForTest(bool useApi, string? endpoint = null, string? apiKey = null, string? model = null)
    {
        if (!useApi)
        {
            OnSelectOfflineChatMode(this, new RoutedEventArgs());
            return;
        }
        SetChatModelSettingsOpen(true);
        if (endpoint is not null) ChatInlineEndpointInput.Text = endpoint;
        if (model is not null) ChatInlineModelInput.Text = model;
        if (apiKey is not null)
        {
            ChatInlineKeyInput.Text = apiKey;
            ChatInlineKeyPassword.Password = apiKey;
        }
        OnChatInlineSaveApi(this, new RoutedEventArgs());
    }

    private void InitReminderTimer()
    {
        var cutoff = DateTime.Now.AddMinutes(-10);
        _stats.Reminders.RemoveAll(r => r.TriggerAt < cutoff);
        _reminderTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        _reminderTimer.Tick += (_, _) => OnReminderTick();
        _reminderTimer.Start();
    }

    private void StopReminderTimer() => _reminderTimer?.Stop();

    private void OnReminderTick()
    {
        if (_stats.Reminders.Count == 0) return;

        var now = DateTime.Now;
        var fired = _stats.Reminders.Where(r => r.TriggerAt <= now).ToList();
        if (fired.Count == 0) return;

        var habitBonus = 0;
        foreach (var rem in fired)
        {
            _stats.Reminders.Remove(rem);
            if (rem.IsDailyRecurring)
            {
                var nextAt = rem.TriggerAt;
                while (nextAt <= now) nextAt = nextAt.AddDays(1);
                _stats.Reminders.Add(rem with { TriggerAt = nextAt });
                _stats.HabitRemindersCompleted++;
                _stats.EarnCoins(6);
                _stats.AddBond(2);
                habitBonus += 6;
            }
        }
        _stats.Save();
        RefreshReminderBadge();
        if (habitBonus > 0) RefreshStatsUi();

        var summary = string.Join("；", fired.Select(r => r.IsDailyRecurring ? $"[每日习惯]{r.Message}" : r.Message));
        var bonusSuffix = habitBonus > 0 ? $"（每日习惯打卡 +{habitBonus} 币！）" : "";
        _sfx.PlayWav("sfx_alarm", _settings.SoundEnabled);
        TriggerAlarmBellVisual(5.5);
        SpawnParticle(ParticleKind.Star, 3);
        _animator.PulseFeed();
        PlayEmote();
        ShowBubble($"闹钟响啦！时间到：{summary}{bonusSuffix}", 8.0);
        AppendChatEntry(isUser: false, $"【像素闹钟提醒】时间到啦：{summary}{bonusSuffix}");
    }

    private void RefreshReminderBadge()
    {
        if (ChatReminderBadge is null) return;
        ChatReminderBadge.Text = _stats.Reminders.Count > 0 ? $"待提醒 {_stats.Reminders.Count}" : string.Empty;
    }

    private void OnOpenChat(object sender, RoutedEventArgs e) => OpenChatPanel();

    private void OpenChatPanel(string? prefillText = null, bool autoSend = false, bool focusInput = true, bool fromHover = false)
    {
        if (_isSleeping)
        {
            CancelHoverDialogShow();
            if (!fromHover)
            {
                SpawnParticle(ParticleKind.Zzz, 1);
                ShowBubble(_isCurfewSleep
                    ? "呼噜呼噜……现在是夜间熟睡时段（23:00–07:00），明天醒了再聊吧～"
                    : "呼噜呼噜……我正在睡觉恢复健康呢，先叫醒我再聊天吧～", 3.4);
            }
            return;
        }

        CancelHoverDialogShow();
        // 聊天期间立即停止桌面移动，但不停止呼吸/打工/蹦迪等原地活动
        if (_action == PetAction.Walk) EndWalk(arrived: false);
        CloseOtherDialogs(keepOpen: ChatPopup);
        BubblePopup.IsOpen = false;
        UpdateHints();
        SyncChatModelSettingsUi();
        SyncGalgameHeaderAndPortrait();
        RefreshReminderBadge();
        ChatInput.Height = 34;
        if (prefillText is not null) { ChatInput.Text = prefillText; ChatInput.CaretIndex = prefillText.Length; }

        if (string.IsNullOrWhiteSpace(_galFullText))
        {
            var lastPet = _chatHistory.LastOrDefault(x => !x.IsUser);
            SetGalDialogueText(lastPet?.Text ?? PickContextualClickLine(), animate: !App.IsAutomatedTest);
        }

        RefreshEmptyChatHint();
        PositionChatBelowPet();
        ChatPopup.IsOpen = true;

        if (!fromHover)
        {
            if (_inOpenRoom && _roomWindow is not null) _roomWindow.Activate();
            else if (IsVisible) Activate();
        }

        Dispatcher.BeginInvoke(() =>
        {
            ChatScrollViewer.ScrollToEnd();
            if (focusInput && !fromHover) ChatInput.Focus();
            if (autoSend && !string.IsNullOrWhiteSpace(prefillText)) SendChat(prefillText);
        }, DispatcherPriority.Input);
    }

    internal void OpenDialogWithPetLine(string petLine, bool focusInput = true)
    {
        if (_isSleeping)
        {
            ShowBubble(petLine, 3.4);
            return;
        }
        var trimmed = (petLine ?? string.Empty).Trim();
        if (trimmed.Length > 0)
        {
            var isImmediateDup = string.Equals(trimmed, _lastDialogPetLine, StringComparison.Ordinal)
                                 && (DateTime.Now - _lastDialogPetLineAt).TotalSeconds < 1.2;
            if (!isImmediateDup)
            {
                _lastDialogPetLine = trimmed;
                _lastDialogPetLineAt = DateTime.Now;
                AppendChatEntry(isUser: false, trimmed);
            }
            SetGalDialogueText(trimmed, animate: !App.IsAutomatedTest);
        }

        SyncGalgameHeaderAndPortrait();
        if (ChatPopup.IsOpen)
        {
            UpdateHints();
            SyncChatModelSettingsUi();
            ChatScrollViewer.ScrollToEnd();
            return;
        }

        OpenChatPanel(focusInput: focusInput, fromHover: false);
    }

    private void SyncGalgameHeaderAndPortrait()
    {
        if (GalPortraitImg is not null)
        {
            GalPortraitImg.Source = PetImage.Source ?? _idleSet?.Frames.FirstOrDefault();
            RenderOptions.SetBitmapScalingMode(
                GalPortraitImg,
                IsPixelSkinActive ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        }

        if (GalSpeakerMoodText is not null)
        {
            var moodTag = _stats.ExpeditionActive ? "探险中"
                : _isSleeping ? (_isCurfewSleep ? "夜间熟睡" : "小憩中")
                : _isMusicDancing ? "听歌蹦迪"
                : _isWorking ? "努力打工"
                : _focusPhase == FocusPhase.Work ? "专注陪伴"
                : _stats.ConditionLabel;
            GalSpeakerMoodText.Text = $"· {moodTag}";
        }
    }

    private void SetGalDialogueText(string text, bool animate = true)
    {
        _galTypeTimer?.Stop();
        var clean = (text ?? string.Empty).Trim();
        _galFullText = clean;
        var display = clean.Length > 0 ? $"「{clean}」" : "「……」";

        if (GalDialogueText is null) return;
        if (!animate || App.IsAutomatedTest || display.Length <= 3)
        {
            GalDialogueText.Text = display;
            if (GalContinueArrow is not null) GalContinueArrow.Opacity = 1.0;
            return;
        }

        _galCharIndex = 2;
        GalDialogueText.Text = display[.._galCharIndex];
        if (GalContinueArrow is not null) GalContinueArrow.Opacity = 0.25;

        var ms = Math.Clamp(1200 / Math.Max(1, display.Length), 16, 32);
        if (_galTypeTimer is null)
        {
            _galTypeTimer = new DispatcherTimer(DispatcherPriority.Normal);
            _galTypeTimer.Tick += (_, _) =>
            {
                var target = _galFullText.Length > 0 ? $"「{_galFullText}」" : "「……」";
                if (_galCharIndex >= target.Length)
                {
                    _galTypeTimer!.Stop();
                    if (GalContinueArrow is not null) GalContinueArrow.Opacity = 1.0;
                    return;
                }
                _galCharIndex = Math.Min(target.Length, _galCharIndex + 1);
                GalDialogueText.Text = target[.._galCharIndex];
            };
        }
        _galTypeTimer.Interval = TimeSpan.FromMilliseconds(ms);
        _galTypeTimer.Start();
    }

    private void OnGalDialogueClick(object sender, MouseButtonEventArgs e)
    {
        if (_galTypeTimer is not null && _galTypeTimer.IsEnabled)
        {
            _galTypeTimer.Stop();
            GalDialogueText.Text = _galFullText.Length > 0 ? $"「{_galFullText}」" : "「……」";
            if (GalContinueArrow is not null) GalContinueArrow.Opacity = 1.0;
            e.Handled = true;
        }
    }

    private void OnGalCopyCurrent(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (string.IsNullOrWhiteSpace(_galFullText)) return;
        try
        {
            Clipboard.SetText(_galFullText);
            GalCopyCurrentBtn.Content = "已复制";
            var reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.3) };
            reset.Tick += (_, _) => { reset.Stop(); GalCopyCurrentBtn.Content = "复制"; };
            reset.Start();
        }
        catch { }
    }

    private void SetGalLogOpen(bool open)
    {
        _galLogOpen = open;
        if (GalBacklogPanel is null) return;
        GalBacklogPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (GalLogToggleBtn is not null)
        {
            GalLogToggleBtn.Background = open ? ModeBtnActiveBg : ModeBtnInactiveBg;
            GalLogToggleBtn.Foreground = open ? ModeBtnActiveFg : ModeBtnInactiveFg;
        }
        if (ChatPopup.IsOpen) PositionChatBelowPet();
        if (open) ChatScrollViewer.ScrollToEnd();
    }

    private void OnToggleGalLog(object sender, RoutedEventArgs e) => SetGalLogOpen(!_galLogOpen);

    private string PickContextualClickLine()
    {
        if (_stats.IsSadStatus) return PetLines.Pick(PetLines.Sad);
        if (_stats.Hunger < 20) return PetLines.Pick(PetLines.Hungry);
        if (_isWorking) return "我正在努力打工攒金币呢，有什么想聊的直接发给我就好～";
        return PetLines.Pick(PetLines.Click);
    }

    private void OnChatPopupMouseEnter(object sender, MouseEventArgs e) => CancelHoverDialogShow();

    private void OnChatClose(object sender, RoutedEventArgs e)
    {
        _galTypeTimer?.Stop();
        ChatPopup.IsOpen = false;
        SetChatModelSettingsOpen(false);
        SetGalLogOpen(false);
        _hoverDialogSuppressedUntilLeave = true;
    }

    private void CloseChatOnSleep()
    {
        _galTypeTimer?.Stop();
        if (ChatPopup.IsOpen) ChatPopup.IsOpen = false;
        SetChatModelSettingsOpen(false);
        SetGalLogOpen(false);
    }

    private void OnChatClear(object sender, RoutedEventArgs e) => ClearChatHistory();

    private void SetChatModelSettingsOpen(bool open)
    {
        _chatModelPanelOpen = open;
        if (ChatModelSettingsPanel is null) return;
        ChatModelSettingsPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open)
        {
            _chatApiFormForceVisible = _settings.UseAiChat;
            LoadInlineApiInputsFromSettings();
        }
        SyncChatModelSettingsUi();
        if (ChatPopup.IsOpen) PositionChatBelowPet();
    }

    private void LoadInlineApiInputsFromSettings()
    {
        if (ChatInlineEndpointInput is null) return;
        ChatInlineEndpointInput.Text = _settings.ChatEndpoint;
        ChatInlineModelInput.Text = _settings.ChatModel;
        ChatInlineKeyPassword.Password = _settings.ChatApiKey;
        ChatInlineKeyInput.Text = _settings.ChatApiKey;
        SetInlineApiKeyVisibility(false);
    }

    private void SetInlineApiKeyVisibility(bool show)
    {
        if (ChatInlineKeyInput is null || ChatInlineKeyPassword is null) return;
        if (show) ChatInlineKeyInput.Text = ChatInlineKeyPassword.Password;
        else ChatInlineKeyPassword.Password = ChatInlineKeyInput.Text;
        _showInlineApiKey = show;
        ChatInlineKeyInput.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ChatInlineKeyPassword.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        if (ChatInlineKeyToggleBtn is not null) ChatInlineKeyToggleBtn.Content = show ? "隐藏" : "显示";
    }

    private void SyncChatModelSettingsUi()
    {
        if (ChatModeOfflineBtn is null || ChatModeApiBtn is null) return;
        var apiActive = _settings.HasAiConfig;
        var showApiTabSelected = apiActive || _chatApiFormForceVisible;

        ChatModeOfflineBtn.Background = !showApiTabSelected ? ModeBtnActiveBg : ModeBtnInactiveBg;
        ChatModeOfflineBtn.Foreground = !showApiTabSelected ? ModeBtnActiveFg : ModeBtnInactiveFg;
        ChatModeApiBtn.Background = showApiTabSelected ? ModeBtnActiveBg : ModeBtnInactiveBg;
        ChatModeApiBtn.Foreground = showApiTabSelected ? ModeBtnActiveFg : ModeBtnInactiveFg;

        if (ChatModelSettingsBtn is not null)
        {
            ChatModelSettingsBtn.Background = _chatModelPanelOpen ? ModeBtnActiveBg : ModeBtnInactiveBg;
            ChatModelSettingsBtn.Foreground = _chatModelPanelOpen ? ModeBtnActiveFg : ModeBtnInactiveFg;
        }

        if (ChatInlineApiForm is not null)
            ChatInlineApiForm.Visibility = showApiTabSelected ? Visibility.Visible : Visibility.Collapsed;

        if (ChatModelPanelStatus is not null)
        {
            ChatModelPanelStatus.Text = apiActive
                ? $"当前：API 模型对话（{(string.IsNullOrWhiteSpace(_settings.ChatModel) ? "默认模型" : _settings.ChatModel)}）"
                : (_chatApiFormForceVisible
                    ? "请填写 API 接口地址、模型名与 API Key，点「保存并启用」生效"
                    : "当前：无模型对话（本地离线规则，无需 API Key）");
        }
        SyncPersonaAndProfileUi();
    }

    private void OnToggleChatModelSettings(object sender, RoutedEventArgs e)
    {
        SetChatModelSettingsOpen(!_chatModelPanelOpen);
    }

    private void OnSelectOfflineChatMode(object sender, RoutedEventArgs e)
    {
        _chatApiFormForceVisible = false;
        _settings.UseAiChat = false;
        _settings.Save();
        UpdateHints();
        SyncChatModelSettingsUi();
        if (ChatStatusHint is not null) ChatStatusHint.Text = "已切换为无模型对话（本地离线）";
    }

    private void OnSelectApiChatMode(object sender, RoutedEventArgs e)
    {
        _chatApiFormForceVisible = true;
        LoadInlineApiInputsFromSettings();
        if (!string.IsNullOrWhiteSpace(_settings.ChatEndpoint) && !string.IsNullOrWhiteSpace(_settings.ChatApiKey))
        {
            _settings.UseAiChat = true;
            _settings.Save();
            UpdateHints();
            if (ChatStatusHint is not null) ChatStatusHint.Text = $"已启用 API 模型：{_settings.ChatModel}";
        }
        SyncChatModelSettingsUi();
        if (ChatPopup.IsOpen) PositionChatBelowPet();
    }

    private void OnChatInlinePresetClick(object sender, RoutedEventArgs e)
    {
        var tag = (sender as FrameworkElement)?.Tag as string;
        if (tag == "openai")
        {
            ChatInlineEndpointInput.Text = "https://api.openai.com/v1/chat/completions";
            ChatInlineModelInput.Text = "gpt-4o-mini";
        }
        else if (tag == "kimi")
        {
            ChatInlineEndpointInput.Text = "https://api.moonshot.cn/v1/chat/completions";
            ChatInlineModelInput.Text = "moonshot-v1-8k";
        }
        else if (tag == "ollama")
        {
            ChatInlineEndpointInput.Text = "http://localhost:11434/v1/chat/completions";
            ChatInlineModelInput.Text = "qwen2.5:7b";
        }
        else
        {
            ChatInlineEndpointInput.Text = "https://api.deepseek.com/chat/completions";
            ChatInlineModelInput.Text = "deepseek-chat";
        }
        if (ChatModelPanelStatus is not null)
            ChatModelPanelStatus.Text = "已填入预设参数，补充 API Key 后点击「保存并启用」";
    }

    private void OnChatInlineToggleKey(object sender, RoutedEventArgs e) =>
        SetInlineApiKeyVisibility(!_showInlineApiKey);

    private void OnChatInlineSaveApi(object sender, RoutedEventArgs e)
    {
        var endpoint = ChatInlineEndpointInput.Text.Trim();
        var model = ChatInlineModelInput.Text.Trim();
        var key = (_showInlineApiKey ? ChatInlineKeyInput.Text : ChatInlineKeyPassword.Password).Trim();
        ChatInlineKeyInput.Text = key;
        ChatInlineKeyPassword.Password = key;

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key))
        {
            if (ChatModelPanelStatus is not null)
                ChatModelPanelStatus.Text = "接口地址和 API Key 不能为空（也可切换回「无模型对话」）";
            return;
        }

        _settings.ChatEndpoint = endpoint;
        _settings.ChatModel = string.IsNullOrWhiteSpace(model) ? "deepseek-chat" : model;
        _settings.ChatApiKey = key;
        _settings.UseAiChat = true;
        _settings.Save();

        // Keep SettingsPopup fields synchronized if already loaded
        if (AiEndpointInput is not null) AiEndpointInput.Text = _settings.ChatEndpoint;
        if (AiModelInput is not null) AiModelInput.Text = _settings.ChatModel;
        if (AiKeyInput is not null) AiKeyInput.Text = _settings.ChatApiKey;
        if (AiKeyPassword is not null) AiKeyPassword.Password = _settings.ChatApiKey;
        if (AiStatus is not null) AiStatus.Text = "已启用 AI";

        _chatApiFormForceVisible = true;
        UpdateHints();
        SyncChatModelSettingsUi();
        SetChatModelSettingsOpen(false);
        if (ChatStatusHint is not null) ChatStatusHint.Text = $"API 模型已就绪（{_settings.ChatModel}）";
    }

    private void ClearChatHistory()
    {
        _chatHistory.Clear();
        ChatHistoryPanel.Children.Clear();
        RefreshEmptyChatHint();
    }

    private void RefreshEmptyChatHint() => ChatEmptyHint.Visibility = _chatHistory.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    private void OnChatSend(object sender, RoutedEventArgs e) => SendChat();

    private void OnChatKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || (Keyboard.Modifiers & ModifierKeys.Shift) != 0) return;
        e.Handled = true;
        SendChat();
    }

    private void OnChatResize(object sender, DragDeltaEventArgs e) =>
        ChatInput.Height = Math.Clamp(ChatInput.ActualHeight + e.VerticalChange, ChatInput.MinHeight, ChatInput.MaxHeight);

    private void OnChatQuickChip(object sender, RoutedEventArgs e)
    {
        if (_chatBusy) return;
        if (sender is FrameworkElement el && el.Tag is string prompt && !string.IsNullOrWhiteSpace(prompt))
            SendChat(prompt);
    }

    private void OnChatClipboardAction(object sender, RoutedEventArgs e)
    {
        if (_chatBusy) return;
        RunClipboardAssist((sender as FrameworkElement)?.Tag as string ?? "auto");
    }

    private void RunClipboardAssist(string mode)
    {
        var clip = TryReadClipboardText();
        if (string.IsNullOrWhiteSpace(clip))
        {
            if (ChatPopup.IsOpen) ChatStatusHint.Text = "剪贴板里没有检测到文字";
            else OpenChatPanel();
            ShowBubble("剪贴板里现在没有文字哦", 2.8);
            return;
        }

        var clipped = clip.Length > 700 ? clip[..700] + "…" : clip;
        var prompt = mode switch
        {
            "translate" => $"请把下面这段剪贴板内容自然准确地翻译成中文（如果本来就是中文则翻译成地道英文）：\n{clipped}",
            "explain" => $"请帮我简明分析下面这段报错或代码问题，直接给出原因和修复建议：\n{clipped}",
            _ => $"请帮我快速解读、翻译或提炼下面这段剪贴板内容的要点：\n{clipped}"
        };

        if (ChatPopup.IsOpen)
        {
            if (_settings.HasAiConfig) SendChat(prompt);
            else { ChatInput.Text = prompt; ChatInput.CaretIndex = prompt.Length; ChatStatusHint.Text = "离线模式已填入内容，配置 AI 后可一键解读"; }
        }
        else OpenChatPanel(prompt, autoSend: _settings.HasAiConfig);
    }

    private static string TryReadClipboardText()
    {
        try { if (Clipboard.ContainsText()) return Clipboard.GetText().Trim(); } catch { }
        return string.Empty;
    }

    private void AppendChatEntry(bool isUser, string text)
    {
        var entry = new ChatEntry(isUser, text, DateTime.Now);
        _chatHistory.Add(entry);
        while (_chatHistory.Count > MaxChatHistory)
        {
            _chatHistory.RemoveAt(0);
            if (ChatHistoryPanel.Children.Count > 0) ChatHistoryPanel.Children.RemoveAt(0);
        }
        ChatHistoryPanel.Children.Add(BuildChatRow(entry));
        RefreshEmptyChatHint();
        ChatScrollViewer.ScrollToEnd();

        if (isUser && GalUserEchoText is not null)
            GalUserEchoText.Text = $"你：{text}";
        else if (!isUser)
            SetGalDialogueText(text, animate: !App.IsAutomatedTest);
    }

    private UIElement BuildChatRow(ChatEntry entry)
    {
        var container = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 7),
            HorizontalAlignment = entry.IsUser ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            MaxWidth = 236
        };

        var bubble = new Border
        {
            Background = entry.IsUser ? UserBubbleBg : PetBubbleBg,
            BorderBrush = entry.IsUser ? Brushes.Transparent : PetBubbleBorder,
            BorderThickness = entry.IsUser ? new Thickness(0) : new Thickness(1),
            CornerRadius = entry.IsUser ? new CornerRadius(10, 10, 3, 10) : new CornerRadius(10, 10, 10, 3),
            Padding = new Thickness(9, 6, 9, 6),
            Child = new TextBlock { Text = entry.Text, FontSize = 11.5, Foreground = ChatInkBrush, TextWrapping = TextWrapping.Wrap, LineHeight = 16.5 }
        };
        container.Children.Add(bubble);

        var metaRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(2, 2, 2, 0),
            HorizontalAlignment = entry.IsUser ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        metaRow.Children.Add(new TextBlock { Text = entry.Time.ToString("HH:mm"), FontSize = 9.5, Foreground = ChatMutedBrush, VerticalAlignment = VerticalAlignment.Center });

        if (!entry.IsUser)
        {
            var copyBtn = new Button
            {
                Content = "复制", Style = (Style)FindResource("FlatButton"), FontSize = 9.5,
                Foreground = ChatMutedBrush, Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(4, 0, 0, 0)
            };
            copyBtn.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(entry.Text);
                    copyBtn.Content = "已复制";
                    var reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.4) };
                    reset.Tick += (_, _) => { reset.Stop(); copyBtn.Content = "复制"; };
                    reset.Start();
                }
                catch { }
            };
            metaRow.Children.Add(copyBtn);
        }

        container.Children.Add(metaRow);
        return container;
    }

    private PetChatContext BuildPetChatContext()
    {
        var ps = PersonalityEngine.Evaluate(_stats, _roomLayout);
        var clim = GetCurrentRoomClimate();
        var visId = _roomWindow?.ActiveVisitorIdForTest;
        var visName = string.IsNullOrEmpty(visId) ? null : VisitorCatalog.Find(visId).Name;
        return new PetChatContext(
            _stats.Hunger, _stats.Mood, _stats.Health, _stats.ConditionLabel,
            _stats.BondLevel, _stats.BondTitle, _stats.Coins,
            _focusPhase == FocusPhase.Work, _isWorking, DetectActiveAppCategory(), DateTime.Now,
            _stats.UserNickname, _stats.ActivePersona, ps.ArchetypeTitle,
            $"{clim.TemperatureC}°C {clim.StatusLabel}", visName, _stats.MemoryFacts);
    }

    private List<ChatTurn> SnapshotRecentTurns()
    {
        var turns = new List<ChatTurn>(12);
        var skip = Math.Max(0, _chatHistory.Count - 12);
        for (var i = skip; i < _chatHistory.Count; i++)
            turns.Add(new ChatTurn(_chatHistory[i].IsUser ? "user" : "assistant", _chatHistory[i].Text));
        return turns;
    }

    private async void SendChat(string? overrideText = null)
    {
        if (_chatBusy) return;
        var text = (overrideText ?? ChatInput.Text).Trim();
        if (text.Length == 0) return;
        if (overrideText is null) ChatInput.Text = string.Empty;

        if (text.StartsWith("便签：", StringComparison.OrdinalIgnoreCase) || text.StartsWith("便签:", StringComparison.OrdinalIgnoreCase))
        {
            AppendChatEntry(isUser: true, text);
            var note = text[3..].Trim();
            SetDesktopStickyNote(note);
            var noteReply = string.IsNullOrWhiteSpace(note)
                ? "已收起桌面举牌便签啦～"
                : $"好哒！我帮你举起桌面便签「{note}」，完成后直接点我头顶便签即可打卡领金币！";
            AppendChatEntry(isUser: false, noteReply);
            _sfx.PlayWav("sfx_pet", _settings.SoundEnabled);
            return;
        }

        if (ReminderParser.TryParse(text, DateTime.Now, out var reminder) && reminder is not null)
        {
            AppendChatEntry(isUser: true, text);
            _stats.Reminders.Add(reminder);
            _stats.Save();
            RefreshReminderBadge();

            var recurTag = reminder.IsDailyRecurring ? "（每天循环习惯打卡）" : "";
            var confirm = $"记下啦！我会在 {reminder.TriggerAt:HH:mm:ss} 摇小闹钟提醒你：{reminder.Message}{recurTag}";
            AppendChatEntry(isUser: false, confirm);
            _sfx.PlayWav("sfx_buy", _settings.SoundEnabled);
            SpawnParticle(ParticleKind.Star, 1);
            return;
        }

        if (text.Contains("取消闹钟", StringComparison.OrdinalIgnoreCase) || text.Contains("清空提醒", StringComparison.OrdinalIgnoreCase))
        {
            AppendChatEntry(isUser: true, text);
            var n = _stats.Reminders.Count;
            _stats.Reminders.Clear();
            _stats.Save();
            RefreshReminderBadge();
            var clearMsg = n > 0 ? $"已帮你取消全部 {n} 个待提醒闹钟啦。" : "当前没有待提醒的闹钟哦。";
            AppendChatEntry(isUser: false, clearMsg);
            return;
        }

        var memNote = MemoryFactExtractor.TryExtractFromChat(text, _stats);
        if (memNote is not null)
        {
            _stats.Save();
            SyncPersonaAndProfileUi();
        }

        _chatBusy = true;
        ChatSendBtn.IsEnabled = false;
        ChatStatusHint.Text = memNote ?? (_settings.HasAiConfig ? "API 模型思考中…" : "思考中…");

        var priorTurns = SnapshotRecentTurns();
        var ctx = BuildPetChatContext();
        AppendChatEntry(isUser: true, text);
        SetGalDialogueText("……", animate: false);

        string reply;
        try
        {
            reply = _settings.HasAiConfig
                ? await ChatService.AskWithContextAsync(_settings.ChatEndpoint, _settings.ChatApiKey, _settings.ChatModel, ctx, priorTurns, text)
                : LocalChat.ReplyWithContext(text, ctx);
        }
        catch (Exception ex) { reply = $"{LocalChat.ReplyWithContext(text, ctx)}（AI 未响应：{ex.Message}）"; }
        finally { _chatBusy = false; ChatSendBtn.IsEnabled = true; ChatStatusHint.Text = "Enter 发送 · 悬停2秒弹出"; }

        AppendChatEntry(isUser: false, reply);
        SyncGalgameHeaderAndPortrait();
        _stats.RegisterInteraction(false);
        _stats.Mood = Math.Min(100, _stats.Mood + 1.0);
        _stats.AddBond(1);
        _stats.Save();
        RefreshStatsUi();
    }
}
