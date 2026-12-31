using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace DeskPet;

internal sealed class AppSettings
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "DeskPet";

    private static string Folder => App.DataFolder;

    private static string FilePath => Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public double? Left { get; set; }
    public double? Top { get; set; }

    public int AnimationFps { get; set; } = 60;
    public int FocusDurationMinutes { get; set; } = 25;
    public bool GravityDropEnabled { get; set; } = true;
    public bool QuickDockEnabled { get; set; } = true;
    public bool WindowAwarenessEnabled { get; set; } = true;
    public bool WindowPerchEnabled { get; set; } = true;
    public bool CareReminderEnabled { get; set; } = true;
    public bool SoundEnabled { get; set; } = true;
    public bool TransitionFxEnabled { get; set; } = true;
    public bool MusicDanceEnabled { get; set; } = true;
    public bool PixelSkinEnabled { get; set; } = true;
    public bool HideOnFullscreen { get; set; } = true;
    public bool TypingSyncEnabled { get; set; } = true;
    public bool FocusPlantVisible { get; set; } = true;
    public string WeatherCity { get; set; } = string.Empty;
    public string WeatherMode { get; set; } = "auto";

    public bool UseAiChat { get; set; }
    public string ChatEndpoint { get; set; } = "https://api.deepseek.com/chat/completions";
    public string ChatApiKey { get; set; } = string.Empty;
    public string ChatModel { get; set; } = "deepseek-chat";

    // v0.80.0: 多套 API 模型配置方案 + 多轨白噪音主音量
    public List<SavedApiProfile> ApiProfiles { get; set; } = new();
    public double AmbientNoiseVolume { get; set; } = 0.45;

    // 背景音乐（小窝/菜园/钓鱼/商店/昼夜时段纯音乐）开关与主音量
    public bool BgmEnabled { get; set; } = true;
    public double BgmVolume { get; set; } = 0.42;

    public bool HasPosition => Left.HasValue && Top.HasValue;

    public void SetFps(int fps) => AnimationFps = Math.Clamp(fps, 0, 120);

    public void SetFocusMinutes(int minutes) => FocusDurationMinutes = Math.Clamp(minutes, 1, 1440);

    public bool HasAiConfig =>
        UseAiChat
        && !string.IsNullOrWhiteSpace(ChatEndpoint)
        && !string.IsNullOrWhiteSpace(ChatApiKey);

    public static string ExecutablePath =>
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DeskPet.exe");

    public void Save()
    {
        try
        {
            SaveBackupManager.WriteAtomicWithRollingBackup(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
        }
    }

    public static AppSettings Load()
    {
        try
        {
            var cfg = SaveBackupManager.LoadJsonWithBackupFallback<AppSettings>(FilePath, JsonOptions, out _)
                      ?? new AppSettings();
            cfg.SetFps(cfg.AnimationFps);
            cfg.SetFocusMinutes(cfg.FocusDurationMinutes);
            cfg.ApiProfiles ??= new List<SavedApiProfile>();
            cfg.AmbientNoiseVolume = Math.Clamp(cfg.AmbientNoiseVolume <= 0 ? 0.45 : cfg.AmbientNoiseVolume, 0.1, 1.0);
            cfg.BgmVolume = Math.Clamp(cfg.BgmVolume <= 0 ? 0.42 : cfg.BgmVolume, 0.05, 1.0);
            return cfg;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            if (key?.GetValue(RunValueName) is string value)
                return value.Contains("DeskPet", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
        }

        return false;
    }

    public static bool SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null) return false;

            if (enabled)
                key.SetValue(RunValueName, $"\"{ExecutablePath}\"");
            else
                key.DeleteValue(RunValueName, throwOnMissingValue: false);

            return true;
        }
        catch
        {
            return false;
        }
    }
}
