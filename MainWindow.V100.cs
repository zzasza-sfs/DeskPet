using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace DeskPet;

public partial class MainWindow
{
    public const string AppVersionDisplay = "v1.0.0 Public Beta";

    internal bool IsOnboardingCompletedForTest => _stats.OnboardingCompleted;
    internal bool IsPioneerBadgeUnlockedForTest => _stats.PioneerBadgeUnlocked;

    internal string TriggerPublicBetaOnboardingIfNeeded()
    {
        if (_stats.OnboardingCompleted)
        {
            if (_stats.PioneerBadgeUnlocked && !_stats.PioneerWelcomeShown)
            {
                _stats.PioneerWelcomeShown = true;
                _stats.EarnCoins(88);
                _stats.Save();
                return "欢迎回来，「内测先驱」！感谢你一路陪伴 DeskPet 迈入 v1.0.0 正式公测版（老玩家致谢礼 +88 金币已到账）！";
            }
            return string.Empty;
        }

        _stats.OnboardingStep = Math.Max(1, _stats.OnboardingStep);
        _stats.Save();
        return "欢迎来到 DeskPet v1.0.0 公测版！✨ 1) 悬停我 2 秒或点击我开启 Galgame 对话；2) 拖入废旧文件投喂赚金币；3) 点「进小窝」畅玩自由装修、温室、厨房、街机扭蛋与邻里串门！";
    }

    internal void CompleteOnboarding(bool grantStarterGift = true)
    {
        if (_stats.OnboardingCompleted) return;
        _stats.OnboardingCompleted = true;
        _stats.OnboardingStep = 3;
        if (grantStarterGift)
        {
            _stats.EarnCoins(60);
            _stats.AddBond(10);
        }
        _stats.Save();
        RefreshStatsUi();
    }

    private void OnExportSaveZipClick(object sender, RoutedEventArgs e)
    {
        _stats.Save();
        _settings.Save();
        _roomLayout.Save();

        var dlg = new SaveFileDialog
        {
            Title = "导出 DeskPet 完整存档包",
            Filter = "DeskPet 存档包 (*.zip)|*.zip",
            FileName = $"DeskPet-存档备份-{DateTime.Now:yyyyMMdd-HHmm}.zip"
        };
        if (dlg.ShowDialog() == true)
        {
            SaveBackupManager.ExportSaveZip(dlg.FileName, out var msg);
            if (AiStatus is not null) AiStatus.Text = "存档包已导出";
            ShowBubble(msg, 4.5);
        }
    }

    private void OnImportSaveZipClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "导入 DeskPet 存档包 (.zip)",
            Filter = "DeskPet 存档包 (*.zip)|*.zip"
        };
        if (dlg.ShowDialog() == true)
        {
            SaveBackupManager.ImportSaveZip(dlg.FileName, out var msg);
            ShowBubble(msg, 5.2);
        }
    }

    private void OnOpenDataFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(App.DataFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", App.DataFolder) { UseShellExecute = true });
        }
        catch { }
    }

    private void OnShowPublicBetaGuideClick(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        var pioneerTag = _stats.PioneerBadgeUnlocked ? "【内测先驱】" : "【公测玩家】";
        var line =
            $"DeskPet {AppVersionDisplay} {pioneerTag} 快捷指南：" +
            "① 悬停 2 秒 / 点击开 Galgame 对话（支持「便签：xxx」「每天 10:30 提醒我喝水」「叫我xx」）；" +
            "② 进小窝装修支持 Ctrl+Z/Y 撤销重做、R 翻转、[/] 调层；" +
            "③ 街机支持方向键与 A/S/D 打节拍，奖券抽扭蛋盲盒；" +
            "④ 设置内支持 .zip 一键备份/迁移存档，底层自动保留 3 份防损坏备份！";
        OpenDialogWithPetLine(line, focusInput: false);
    }
}
