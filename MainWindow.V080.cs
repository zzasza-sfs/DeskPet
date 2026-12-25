using System.Windows;
using System.Windows.Controls;

namespace DeskPet;

public partial class MainWindow
{
    private readonly AmbientNoiseEngine _ambientNoise = new();

    internal AmbientNoiseEngine AmbientNoiseForTest => _ambientNoise;
    internal PersonalitySnapshot GetPersonalitySnapshotForTest() => PersonalityEngine.Evaluate(_stats, _roomLayout);

    private void InitV080Systems()
    {
        _ambientNoise.Init(App.DataFolder);
        SyncWhiteNoiseUiFromSettings();
    }

    private void DisposeV080Systems()
    {
        _ambientNoise.Dispose();
    }

    private void SyncPersonaAndProfileUi()
    {
        if (PersonaEnergeticBtn is not null)
        {
            SetModeBtnState(PersonaEnergeticBtn, _stats.ActivePersona == PetPersonaPreset.Energetic);
            SetModeBtnState(PersonaTsundereBtn, _stats.ActivePersona == PetPersonaPreset.Tsundere);
            SetModeBtnState(PersonaGentleBtn, _stats.ActivePersona == PetPersonaPreset.Gentle);
            SetModeBtnState(PersonaChillBtn, _stats.ActivePersona == PetPersonaPreset.Chill);
        }

        if (ChatNicknameInput is not null)
            ChatNicknameInput.Text = _stats.UserNickname;

        if (ChatPersonalitySummary is not null)
        {
            var ps = PersonalityEngine.Evaluate(_stats, _roomLayout);
            ChatPersonalitySummary.Text = $"人格：{ps.ArchetypeTitle}（专{ps.FocusScore}/玩{ps.PlayScore}/居{ps.HomeScore}/探{ps.ExploreScore}）· 记忆 {_stats.MemoryFacts.Count} 条";
        }

        if (ChatSavedProfilesWrap is not null)
        {
            ChatSavedProfilesWrap.Children.Clear();
            _settings.ApiProfiles ??= new List<SavedApiProfile>();
            foreach (var prof in _settings.ApiProfiles)
            {
                var captured = prof;
                var isCur = _settings.HasAiConfig
                            && string.Equals(_settings.ChatEndpoint, prof.Endpoint, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(_settings.ChatModel, prof.Model, StringComparison.OrdinalIgnoreCase);
                var btn = new Button
                {
                    Content = isCur ? $"★ {prof.Name}" : prof.Name,
                    Style = (Style)FindResource("ChipButton"),
                    Margin = new Thickness(0, 0, 4, 3),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    FontSize = 9.2,
                    Background = isCur ? ModeBtnActiveBg : ModeBtnInactiveBg,
                    Foreground = isCur ? ModeBtnActiveFg : ModeBtnInactiveFg
                };
                btn.Click += (_, _) => ApplySavedApiProfile(captured);
                ChatSavedProfilesWrap.Children.Add(btn);
            }
        }
    }

    private static void SetModeBtnState(Button? btn, bool active)
    {
        if (btn is null) return;
        btn.Background = active ? ModeBtnActiveBg : ModeBtnInactiveBg;
        btn.Foreground = active ? ModeBtnActiveFg : ModeBtnInactiveFg;
    }

    private void OnSelectPersonaPreset(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        _stats.ActivePersona = tag switch
        {
            "tsundere" => PetPersonaPreset.Tsundere,
            "gentle"   => PetPersonaPreset.Gentle,
            "chill"    => PetPersonaPreset.Chill,
            _          => PetPersonaPreset.Energetic
        };
        _stats.Save();
        SyncPersonaAndProfileUi();
        SyncGalgameHeaderAndPortrait();
        if (ChatStatusHint is not null)
            ChatStatusHint.Text = $"已切换人格：{PersonaCatalog.GetLabel(_stats.ActivePersona)}";
    }

    private void OnSaveNicknameClick(object sender, RoutedEventArgs e)
    {
        if (ChatNicknameInput is null) return;
        _stats.UserNickname = ChatNicknameInput.Text.Trim();
        _stats.Save();
        SyncPersonaAndProfileUi();
        if (ChatStatusHint is not null)
            ChatStatusHint.Text = string.IsNullOrEmpty(_stats.UserNickname) ? "已清空称呼" : $"以后就叫你「{_stats.UserNickname}」啦！";
    }

    private void OnSaveCurrentApiProfileClick(object sender, RoutedEventArgs e)
    {
        var ep = ChatInlineEndpointInput.Text.Trim();
        var model = ChatInlineModelInput.Text.Trim();
        var key = (_showInlineApiKey ? ChatInlineKeyInput.Text : ChatInlineKeyPassword.Password).Trim();
        if (string.IsNullOrWhiteSpace(ep) || string.IsNullOrWhiteSpace(key))
        {
            if (ChatModelPanelStatus is not null) ChatModelPanelStatus.Text = "填写接口与 API Key 后才能存为快捷配置哦";
            return;
        }
        var label = string.IsNullOrWhiteSpace(model) ? "自定义API" : (model.Length > 14 ? model[..14] : model);
        SaveOrUpdateApiProfile(label, ep, string.IsNullOrWhiteSpace(model) ? "deepseek-chat" : model, key);
        SyncPersonaAndProfileUi();
        if (ChatModelPanelStatus is not null) ChatModelPanelStatus.Text = $"已保存模型配置「{label}」，下次可一键切换！";
    }

    internal void SaveOrUpdateApiProfile(string name, string endpoint, string model, string apiKey)
    {
        _settings.ApiProfiles ??= new List<SavedApiProfile>();
        var existing = _settings.ApiProfiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Endpoint = endpoint;
            existing.Model = model;
            existing.ApiKey = apiKey;
        }
        else
        {
            _settings.ApiProfiles.Add(new SavedApiProfile { Name = name, Endpoint = endpoint, Model = model, ApiKey = apiKey });
            if (_settings.ApiProfiles.Count > 6) _settings.ApiProfiles.RemoveAt(0);
        }
        _settings.Save();
    }

    internal void ApplySavedApiProfile(SavedApiProfile prof)
    {
        _settings.ChatEndpoint = prof.Endpoint;
        _settings.ChatModel = prof.Model;
        _settings.ChatApiKey = prof.ApiKey;
        _settings.UseAiChat = !string.IsNullOrWhiteSpace(prof.ApiKey);
        _settings.Save();

        LoadInlineApiInputsFromSettings();
        _chatApiFormForceVisible = true;
        UpdateHints();
        SyncChatModelSettingsUi();
        if (ChatStatusHint is not null) ChatStatusHint.Text = $"已一键切换模型：{prof.Name}";
    }

    // ==================== v0.80.0 Multi-Track White Noise Mixer UI ====================

    private void SyncWhiteNoiseUiFromSettings()
    {
        if (NoiseRainBtn is null) return;
        UpdateNoiseTrackButton(NoiseRainBtn, "rain", "雨声");
        UpdateNoiseTrackButton(NoiseFireBtn, "fireplace", "壁炉");
        UpdateNoiseTrackButton(NoiseCafeBtn, "cafe", "咖啡馆");
        UpdateNoiseTrackButton(NoiseNightBtn, "night", "虫鸣");
        if (NoiseMasterSlider is not null)
            NoiseMasterSlider.Value = Math.Clamp(_settings.AmbientNoiseVolume, 0.1, 1.0);
    }

    private void UpdateNoiseTrackButton(Button? btn, string trackId, string label)
    {
        if (btn is null) return;
        var on = _ambientNoise.IsTrackEnabled(trackId);
        btn.Content = on ? $"🔊 {label}" : label;
        btn.Background = on ? MakeBrush("#DFAA3B") : MakeBrush("#F6EFE0");
        btn.Foreground = on ? MakeBrush("#FFFDF7") : MakeBrush("#6F634C");
    }

    private void OnToggleWhiteNoiseTrack(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string trackId) return;
        var next = !_ambientNoise.IsTrackEnabled(trackId);
        _ambientNoise.SetTrack(trackId, next, _settings.AmbientNoiseVolume);
        SyncWhiteNoiseUiFromSettings();
    }

    private void OnWhiteNoiseVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsInitialized || _settings is null) return;
        _settings.AmbientNoiseVolume = Math.Clamp(e.NewValue, 0.1, 1.0);
        foreach (var (id, _) in AmbientNoiseEngine.Tracks)
        {
            if (_ambientNoise.IsTrackEnabled(id))
                _ambientNoise.SetTrack(id, true, _settings.AmbientNoiseVolume);
        }
    }
}
