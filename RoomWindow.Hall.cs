using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DeskPet;

public partial class RoomWindow
{
    private bool _hallOpen;
    private int _hallTab; // 0=Achievements, 1=Festival & DIY/Card, 2=Room Share Code

    internal bool IsHallOpenForTest => _hallOpen;
    internal void OpenHallForTest(int tab = 0) { _hallTab = Math.Clamp(tab, 0, 2); OpenHallOverlay(); }
    internal void CloseHallForTest() => CloseHallOverlay();

    private void OnOpenHallClick(object sender, RoutedEventArgs e)
    {
        if (_hallOpen) CloseHallOverlay();
        else OpenHallOverlay();
    }

    private void OnCloseHallClick(object sender, RoutedEventArgs e) => CloseHallOverlay();

    private void OnSwitchHallTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _hallTab = Math.Clamp(idx, 0, 2);
            RebuildHallUi();
        }
    }

    private void OpenHallOverlay()
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseIndoorKitchenDrawer();
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        var tier = RoomCatalog.GetTier(_layout.Tier);
        Canvas.SetLeft(HallOverlay, Math.Max(8, (tier.Width - HallOverlay.Width) / 2.0));
        Canvas.SetTop(HallOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        _hallOpen = true;
        HallOverlay.Visibility = Visibility.Visible;
        RebuildHallUi();
    }

    private void CloseHallOverlay()
    {
        _hallOpen = false;
        if (HallOverlay is not null)
            HallOverlay.Visibility = Visibility.Collapsed;
    }

    private BitmapSource? LoadCustomPaintingOrDefault()
    {
        var customPath = CustomPaintingImporter.CustomPaintingPath;
        if (File.Exists(customPath))
        {
            if (_customPaintingCache is not null) return _customPaintingCache;
            try
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.UriSource = new Uri(customPath, UriKind.Absolute);
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.EndInit();
                img.Freeze();
                _customPaintingCache = img;
                return img;
            }
            catch { }
        }
        return LoadCachedAsset("room/extra/furn_diy_frame.png");
    }

    private void RebuildHallUi()
    {
        if (HallContentPanel is null) return;
        HallTabAchBtn.Background = _hallTab == 0 ? DecOnBg : DecOffBg;
        HallTabFestBtn.Background = _hallTab == 1 ? DecOnBg : DecOffBg;
        HallTabShareBtn.Background = _hallTab == 2 ? DecOnBg : DecOffBg;

        var unlocked = AchievementCatalog.CountUnlocked(_owner.Stats, _layout);
        var claimable = AchievementCatalog.CountClaimable(_owner.Stats, _layout);
        HallHeaderSummary.Text = $"· 成就 {unlocked}/{AchievementCatalog.All.Length}" + (claimable > 0 ? $"（{claimable} 可领!）" : "");
        HallContentPanel.Children.Clear();

        if (_hallTab == 0) BuildHallAchievementsTab();
        else if (_hallTab == 1) BuildHallFestivalAndDiyTab();
        else BuildHallShareCodeTab();
    }

    private void BuildHallAchievementsTab()
    {
        var claimable = AchievementCatalog.CountClaimable(_owner.Stats, _layout);
        if (claimable > 0)
        {
            var topBar = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            topBar.Children.Add(new TextBlock
            {
                Text = $"有 {claimable} 项里程碑达成可领取金币与亲密奖励！",
                FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#8A5C14"), VerticalAlignment = VerticalAlignment.Center
            });
            var claimAll = MakeCompactCardBtn("一键领取全部", () =>
            {
                var n = _owner.Stats.ClaimAllUnlockedAchievements(_layout, out var totalCoins);
                if (n > 0)
                {
                    _owner.Stats.Save();
                    _owner.PlayRoomUiSfx("sfx_coin");
                    _owner.RefreshUiFromRoom();
                    UpdateHeaderAndCozyUi();
                    RebuildHallUi();
                    ShowRoomBubble($"一键领取 {n} 项成就奖励，共获得 +{totalCoins} 金币！", 4.0);
                }
            });
            claimAll.HorizontalAlignment = HorizontalAlignment.Right;
            topBar.Children.Add(claimAll);
            HallContentPanel.Children.Add(topBar);
        }

        _owner.Stats.ClaimedAchievements ??= new List<string>();
        foreach (var ach in AchievementCatalog.All)
        {
            var done = ach.IsUnlocked(_owner.Stats, _layout);
            var claimed = _owner.Stats.ClaimedAchievements.Contains(ach.Id, StringComparer.OrdinalIgnoreCase);

            var card = new Border
            {
                Background = CardBg, BorderBrush = (done && !claimed) ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 0, 4)
            };
            var g = new Grid();
            var info = new StackPanel();
            info.Children.Add(new TextBlock
            {
                Text = $"[{ach.Category}] {ach.Title}" + (claimed ? " ✓" : ""),
                FontSize = 9.8, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush(done ? "#3A3428" : "#8E826A")
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{ach.Description} · 奖励 +{ach.CoinReward}币 / +{ach.BondReward}亲密",
                FontSize = 8.4, Foreground = MakeBrush("#7D735D")
            });
            g.Children.Add(info);

            var capturedId = ach.Id;
            var btn = MakeCompactCardBtn(claimed ? "已领" : (done ? "领取" : "未达成"), () =>
            {
                if (_owner.Stats.TryClaimAchievement(capturedId, _layout, out var msg))
                {
                    _owner.Stats.Save();
                    _owner.PlayRoomUiSfx("sfx_coin");
                    _owner.RefreshUiFromRoom();
                    UpdateHeaderAndCozyUi();
                    RebuildHallUi();
                    ShowRoomBubble(msg, 3.8);
                }
            }, enabled: done && !claimed);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            btn.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(btn);

            card.Child = g;
            HallContentPanel.Children.Add(card);
        }
    }

    private void BuildHallFestivalAndDiyTab()
    {
        var fest = FestivalEngine.GetActiveFestival(DateTime.Now, forceNewYearPreview: true)!;
        var giftClaimed = _owner.Stats.ClaimedFestivalGifts.Contains(fest.Id, StringComparer.OrdinalIgnoreCase);

        // 1. New Year Public Beta Celebration Card
        var festCard = new Border
        {
            Background = MakeBrush("#FFF4EE"), BorderBrush = MakeBrush("#E6A398"),
            BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 6)
        };
        var fStack = new StackPanel();
        fStack.Children.Add(new TextBlock { Text = $"🎆 {fest.Name}", FontSize = 10.6, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#9E2F24") });
        fStack.Children.Add(new TextBlock { Text = fest.BannerText, FontSize = 8.8, Foreground = MakeBrush("#7A463E"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 5) });
        var fRow = new WrapPanel();
        fRow.Children.Add(MakeCompactCardBtn(giftClaimed ? "已领元旦礼盒" : $"领限定礼盒 (+{fest.GiftCoins}币/+30奖券)", () =>
        {
            if (_owner.Stats.TryClaimFestivalGift(fest, _layout, out var msg))
            {
                _owner.Stats.Save();
                _layout.Save();
                _owner.PlayRoomUiSfx("sfx_coin");
                _owner.RefreshUiFromRoom();
                UpdateHeaderAndCozyUi();
                RebuildHallUi();
                SpawnRoomParticle("star.png", RoomStage.Width * 0.5, RoomStage.Height * 0.35, count: 4);
                ShowRoomBubble(msg, 4.6);
            }
        }, enabled: !giftClaimed));
        fRow.Children.Add(MakeCompactCardBtn(_owner.IsFireworksPreviewEnabled ? "关闭窗外烟花" : "燃放窗外像素烟花", () =>
        {
            _owner.ToggleFireworksPreview();
            RebuildHallUi();
            ShowRoomBubble(_owner.IsFireworksPreviewEnabled ? "咻啪——窗外绽放元旦像素烟花啦！" : "已恢复默认窗外天气视图", 3.2);
        }));
        fStack.Children.Add(fRow);
        festCard.Child = fStack;
        HallContentPanel.Children.Add(festCard);

        // 2. DIY Custom Pixel Painting Importer + Pet Card PNG Exporter
        var diyCard = new Border
        {
            Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 6, 8, 6)
        };
        var dStack = new StackPanel();
        dStack.Children.Add(new TextBlock { Text = "创作工坊 · DIY 像素挂画 & 宠物名片卡", FontSize = 10.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428") });
        dStack.Children.Add(new TextBlock { Text = "上传任意本地图片自动像素化装裱挂在小窝墙上，或一键导出高清像素宠物名片图分享给好友！", FontSize = 8.6, Foreground = MakeBrush("#7D735D"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 5) });
        var dRow = new WrapPanel();
        dRow.Children.Add(MakeCompactCardBtn("导入 DIY 像素画", () =>
        {
            var dlg = new OpenFileDialog { Title = "选择要像素化挂进小窝的图片", Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
            if (dlg.ShowDialog() == true && CustomPaintingImporter.TryImportAndPixelize(dlg.FileName, out var msg))
            {
                _customPaintingCache = null;
                if (!_layout.OwnedFurniture.Contains("diy_frame", StringComparer.OrdinalIgnoreCase))
                    _layout.OwnedFurniture.Add("diy_frame");
                _layout.Save();
                RebuildPlacedItemsCanvas();
                ShowRoomBubble(msg, 4.2);
            }
        }));
        dRow.Children.Add(MakeCompactCardBtn("导出宠物名片 (.png)", () =>
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var outPath = Path.Combine(desktop, $"DeskPet-名片-{DateTime.Now:yyyyMMdd-HHmm}.png");
            if (PetCardExporter.TryExportCardPng(outPath, _owner.Stats, _layout, _owner.GetCurrentPetImageSource(), MainWindow.AppVersionDisplay, out var msg))
            {
                _owner.PlayRoomUiSfx("sfx_coin");
                ShowRoomBubble(msg, 4.5);
            }
            else ShowRoomBubble(msg, 3.6);
        }));
        dStack.Children.Add(dRow);
        diyCard.Child = dStack;
        HallContentPanel.Children.Add(diyCard);
    }

    private void BuildHallShareCodeTab()
    {
        var code = RoomShareCodec.Encode(_layout);
        var expCard = new Border
        {
            Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 6)
        };
        var eStack = new StackPanel();
        eStack.Children.Add(new TextBlock { Text = "导出当前小窝装修分享码", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428") });
        var outBox = new TextBox { Text = code, IsReadOnly = true, FontSize = 8.8, Margin = new Thickness(0, 3, 0, 4), Padding = new Thickness(4, 2, 4, 2) };
        eStack.Children.Add(outBox);
        eStack.Children.Add(MakeCompactCardBtn("复制分享码", () =>
        {
            try { Clipboard.SetText(code); ShowRoomBubble("小窝分享码已复制到剪贴板，快发给公测好友抄作业吧！", 3.4); } catch { }
        }));
        expCard.Child = eStack;
        HallContentPanel.Children.Add(expCard);

        var impCard = new Border
        {
            Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 6, 8, 6)
        };
        var iStack = new StackPanel();
        iStack.Children.Add(new TextBlock { Text = "粘贴导入好友的小窝分享码", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428") });
        var inBox = new TextBox { FontSize = 8.8, Margin = new Thickness(0, 3, 0, 4), Padding = new Thickness(4, 2, 4, 2) };
        iStack.Children.Add(inBox);
        iStack.Children.Add(MakeCompactCardBtn("一键导入布局", () =>
        {
            var snap = _layout.CaptureSnapshot();
            if (RoomShareCodec.TryDecodeAndApply(inBox.Text, _layout, _owner.Stats, out var msg))
            {
                PushUndoSnapshot(snap);
                _layout.Save();
                RebuildPlacedItemsCanvas();
                UpdateBackdropAndGlow();
                UpdateHeaderAndCozyUi();
                ShowRoomBubble(msg, 4.2);
            }
            else ShowRoomBubble(msg, 3.4);
        }));
        impCard.Child = iStack;
        HallContentPanel.Children.Add(impCard);
    }
}
