using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskPet;

public partial class RoomWindow
{
    private Image _visitorImg = null!;
    private readonly ScaleTransform _visitorScale = new(1, 1);
    private readonly TranslateTransform _visitorOffset = new(0, 0);
    private VisitorDef? _activeVisitor;
    private double _visitorX = 180;
    private double _visitorY = 200;
    private double _visitorTargetX = 180;
    private double _visitorTargetY = 200;
    private int _visitorFacing = 1;
    private double _visitorStayRemaining;
    private double _visitorWalkTimer = 2.5;
    private double _visitorHopPhase;
    private double _visitorCoopClock;
    private double _nextAutoVisitCooldown = 18.0;
    private DateTime _lastVisitorChatAt = DateTime.MinValue;
    private bool _socialOpen;
    private int _socialTab;

    internal bool IsSocialOpenForTest => _socialOpen;
    internal string? ActiveVisitorIdForTest => _activeVisitor?.Id;
    internal void InviteVisitorForTest(string? visitorId = null) => SpawnVisitor(visitorId);
    internal void OpenSocialForTest(int tab = 0) { _socialTab = Math.Clamp(tab, 0, 2); OpenSocialOverlay(); }
    internal void CloseSocialForTest() => CloseSocialOverlay();

    private void InitVisitorVisual()
    {
        var visTg = new TransformGroup();
        visTg.Children.Add(_visitorScale);
        visTg.Children.Add(_visitorOffset);
        _visitorImg = new Image
        {
            Width = 54, Height = 60,
            Stretch = Stretch.Uniform,
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            RenderTransformOrigin = new Point(0.5, 1.0),
            RenderTransform = visTg
        };
        RenderOptions.SetBitmapScalingMode(_visitorImg, BitmapScalingMode.NearestNeighbor);
        _visitorImg.MouseLeftButtonDown += OnActiveVisitorClick;
    }

    private void SpawnVisitor(string? forcedVisitorId = null)
    {
        var def = string.IsNullOrWhiteSpace(forcedVisitorId)
            ? VisitorCatalog.PickVisitorForRoom(_layout)
            : VisitorCatalog.Find(forcedVisitorId);
        var tier = RoomCatalog.GetTier(_layout.Tier);

        _activeVisitor = def;
        _visitorImg.Source = LoadCachedAsset(def.SpriteRelPath);
        _visitorImg.ToolTip = $"{def.Name}（{def.Species}）· 点击互动聊聊天加好感！";
        _visitorImg.Visibility = Visibility.Visible;

        var startX = Math.Clamp(tier.Width * 0.45, 36, Math.Max(40, tier.Width - 88));
        var startY = Math.Clamp(tier.Height - 72.0, tier.FloorTopY - 24, Math.Max(40, tier.Height - 66));
        _visitorX = startX;
        _visitorY = startY;
        _visitorTargetX = startX;
        _visitorTargetY = startY;
        _visitorStayRemaining = 55.0;
        _visitorWalkTimer = 2.0;
        _visitorCoopClock = 4.0;
        Canvas.SetLeft(_visitorImg, _visitorX);
        Canvas.SetTop(_visitorImg, _visitorY);
        Panel.SetZIndex(_visitorImg, 100 + (int)Math.Round(_visitorY + 58));

        _owner.Stats.RecordVisitorArrival(def.Id);
        _owner.Stats.Save();
        _owner.PlayRoomUiSfx("sfx_door");
        SpawnRoomParticle("heart.png", _visitorX + 24, _visitorY, count: 2);
        UpdateHeaderAndCozyUi();
        if (!App.IsAutomatedTest)
            ShowRoomBubble($"叮咚！邻里访客「{def.Name}（{def.Species}）」敲门来串门啦：{def.GreetingLine}", 4.6);
    }

    private void UpdateRoomVisitorTick(double dt)
    {
        if (_activeVisitor is null)
        {
            _visitorImg.Visibility = Visibility.Collapsed;
            if (!_decorateMode && !_owner.IsSleepingForTest && !_owner.Stats.ExpeditionActive && !App.IsAutomatedTest)
            {
                _nextAutoVisitCooldown -= dt;
                if (_nextAutoVisitCooldown <= 0)
                {
                    _nextAutoVisitCooldown = 75.0 + Random.Shared.NextDouble() * 45.0;
                    SpawnVisitor();
                }
            }
            return;
        }

        if (_owner.IsSleepingForTest || _owner.Stats.ExpeditionActive)
        {
            _activeVisitor = null;
            _visitorImg.Visibility = Visibility.Collapsed;
            return;
        }

        _visitorImg.Visibility = Visibility.Visible;
        _visitorStayRemaining -= dt;
        if (_visitorStayRemaining <= 0 && !App.IsAutomatedTest)
        {
            var leftName = _activeVisitor.Name;
            _activeVisitor = null;
            _visitorImg.Visibility = Visibility.Collapsed;
            UpdateHeaderAndCozyUi();
            ShowRoomBubble($"「{leftName}」开心地挥手告别回家啦，期待下次再来串门～", 3.4);
            return;
        }

        var tier = RoomCatalog.GetTier(_layout.Tier);
        var dx = _visitorTargetX - _visitorX;
        var dy = _visitorTargetY - _visitorY;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist > 2.5)
        {
            const double vSpeed = 38.0;
            _visitorX += (dx / dist) * Math.Min(dist, vSpeed * dt);
            _visitorY += (dy / dist) * Math.Min(dist, vSpeed * dt);
            if (Math.Abs(dx) > 0.6) _visitorFacing = dx >= 0 ? 1 : -1;
            _visitorHopPhase += dt * 8.5;
            _visitorOffset.Y = -Math.Abs(Math.Sin(_visitorHopPhase)) * 4.5;
        }
        else
        {
            _visitorHopPhase += dt * 3.0;
            _visitorOffset.Y = -Math.Abs(Math.Sin(_visitorHopPhase)) * 1.4;
            _visitorWalkTimer -= dt;
            if (_visitorWalkTimer <= 0)
            {
                _visitorWalkTimer = 3.2 + Random.Shared.NextDouble() * 3.8;
                var petFootX = _petRoomX + 90.0;
                var petFootY = _petRoomY + 196.0;
                if (Random.Shared.NextDouble() < 0.55)
                {
                    _visitorTargetX = Math.Clamp(petFootX + (Random.Shared.NextDouble() < 0.5 ? -56 : 24), 24, Math.Max(28, tier.Width - 78));
                    _visitorTargetY = Math.Clamp(petFootY - 58, tier.FloorTopY - 22, Math.Max(24, tier.Height - 66));
                }
                else
                {
                    _visitorTargetX = 24 + Random.Shared.NextDouble() * Math.Max(20, tier.Width - 102);
                    _visitorTargetY = Math.Max(24, tier.FloorTopY - 20) + Random.Shared.NextDouble() * Math.Max(14, tier.Height - tier.FloorTopY - 48);
                }
            }
        }

        _visitorScale.ScaleX = _visitorFacing;
        Canvas.SetLeft(_visitorImg, _visitorX);
        Canvas.SetTop(_visitorImg, _visitorY);
        Panel.SetZIndex(_visitorImg, 100 + (int)Math.Round(_visitorY + 58));

        _visitorCoopClock -= dt;
        if (_visitorCoopClock <= 0)
        {
            _visitorCoopClock = 8.5;
            var petDist = Math.Abs((_visitorX + 27) - (_petRoomX + 90));
            if (petDist < 95)
            {
                SpawnRoomParticle("heart.png", _visitorX + 22, _visitorY - 4, count: 1);
                SpawnRoomParticle("star.png", _petRoomX + 86, _petRoomY + 52, count: 1);
            }
        }
    }

    private void OnActiveVisitorClick(object sender, MouseButtonEventArgs e)
    {
        if (_decorateMode || _activeVisitor is null) return;
        e.Handled = true;
        InteractWithActiveVisitor();
    }

    private void InteractWithActiveVisitor()
    {
        if (_activeVisitor is null) return;
        var v = _activeVisitor;
        SpawnRoomParticle("heart.png", _visitorX + 24, _visitorY - 4, count: 2);
        _owner.PlayRoomUiSfx("sfx_pet");

        if ((DateTime.Now - _lastVisitorChatAt).TotalSeconds >= 8 || App.IsAutomatedTest)
        {
            _lastVisitorChatAt = DateTime.Now;
            var (lvUp, letter) = _owner.Stats.AddVisitorAffinity(v.Id, 10);
            _owner.Stats.Mood = Math.Min(100, _owner.Stats.Mood + 3);
            _owner.Stats.AddBond(2);
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            UpdateHeaderAndCozyUi();
            var suffix = lvUp ? $" · 羁绊升级 Lv.{_owner.Stats.GetVisitorLevel(v.Id)}！" : "";
            if (letter is not null) suffix += "（像素信箱收到新剧情来信！）";
            ShowRoomBubble($"{v.Name}：{v.CoopLine}（好感+10{suffix}）", 4.4);
        }
        else
        {
            ShowRoomBubble($"{v.Name}：{v.CoopLine}", 3.4);
        }
    }

    private void OnOpenSocialClick(object sender, RoutedEventArgs e)
    {
        if (_socialOpen) CloseSocialOverlay();
        else OpenSocialOverlay();
    }

    private void OnCloseSocialClick(object sender, RoutedEventArgs e) => CloseSocialOverlay();

    private void OnSwitchSocialTab(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is string tag && int.TryParse(tag, out var idx))
        {
            _socialTab = Math.Clamp(idx, 0, 2);
            RebuildSocialUi();
        }
    }

    private void OpenSocialOverlay()
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseIndoorKitchenDrawer();
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        var tier = RoomCatalog.GetTier(_layout.Tier);
        Canvas.SetLeft(SocialOverlay, Math.Max(8, (tier.Width - SocialOverlay.Width) / 2.0));
        Canvas.SetTop(SocialOverlay, Math.Max(8, (tier.Height - 252) / 2.0));
        _socialOpen = true;
        SocialOverlay.Visibility = Visibility.Visible;
        RebuildSocialUi();
    }

    private void CloseSocialOverlay()
    {
        _socialOpen = false;
        if (SocialOverlay is not null)
            SocialOverlay.Visibility = Visibility.Collapsed;
    }

    private void RebuildSocialUi()
    {
        if (SocialContentPanel is null) return;
        var unread = _owner.Stats.GetUnreadMailboxCount();
        SocialHeaderSummary.Text = _activeVisitor is not null
            ? $"· 「{_activeVisitor.Name}」正在做客 · 未读信 {unread}"
            : $"· 累计接待 {_owner.Stats.TotalVisitorVisits} 次 · 未读信 {unread}";

        SocTabVisitBtn.Background = _socialTab == 0 ? DecOnBg : DecOffBg;
        SocTabBondsBtn.Background = _socialTab == 1 ? DecOnBg : DecOffBg;
        SocTabMailBtn.Background = _socialTab == 2 ? DecOnBg : DecOffBg;
        SocTabMailBtn.Content = unread > 0 ? $"像素信箱({unread})" : "像素信箱";

        SocialContentPanel.Children.Clear();
        if (_socialTab == 0) BuildSocialCurrentVisitorTab();
        else if (_socialTab == 1) BuildSocialBondsTab();
        else BuildSocialMailboxTab();
    }

    private void BuildSocialCurrentVisitorTab()
    {
        if (_activeVisitor is null)
        {
            var box = new Border
            {
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 8, 9, 8)
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "小窝现在很安静～摆出更多家具会自动吸引邻里小动物串门，也可以现在摇响门铃邀请一位邻居来玩！",
                FontSize = 9.8, Foreground = MakeBrush("#6A5B44"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 7)
            });
            var inviteBtn = MakeCompactCardBtn("摇铃邀请邻居来串门", () =>
            {
                SpawnVisitor();
                RebuildSocialUi();
            });
            inviteBtn.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(inviteBtn);
            box.Child = sp;
            SocialContentPanel.Children.Add(box);
            return;
        }

        var v = _activeVisitor;
        var lv = _owner.Stats.GetVisitorLevel(v.Id);
        var favDish = KitchenCatalog.Find(v.FavoriteDishId);

        var card = new Border
        {
            Background = CardBg, BorderBrush = CardActiveBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 6)
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var img = new Image { Source = LoadCachedAsset(v.SpriteRelPath), Width = 42, Height = 46, Margin = new Thickness(0, 0, 8, 0) };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        Grid.SetColumn(img, 0);
        g.Children.Add(img);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock { Text = $"{v.Name}（{v.Species}）· 羁绊 Lv.{lv}", FontSize = 10.8, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#3A3428") });
        info.Children.Add(new TextBlock { Text = $"「{v.GreetingLine}」", FontSize = 9.3, Foreground = MakeBrush("#6D5D46"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) });
        info.Children.Add(new TextBlock { Text = $"最爱料理：{favDish.Name}（厨房做出成品后可在此招待暴涨好感）", FontSize = 8.6, Foreground = MakeBrush("#9A7844") });
        Grid.SetColumn(info, 1);
        g.Children.Add(info);
        card.Child = g;
        SocialContentPanel.Children.Add(card);

        var acts = new WrapPanel();
        acts.Children.Add(MakeCompactCardBtn("闲聊摸摸(+10好感)", () => { InteractWithActiveVisitor(); RebuildSocialUi(); }));
        foreach (var rec in KitchenCatalog.Recipes)
        {
            var cnt = _owner.Stats.GetDishCount(rec.Id);
            if (cnt <= 0) continue;
            var rid = rec.Id;
            var label = string.Equals(rid, v.FavoriteDishId, StringComparison.OrdinalIgnoreCase)
                ? $"★招待{rec.Name}({cnt})"
                : $"招待{rec.Name}({cnt})";
            acts.Children.Add(MakeCompactCardBtn(label, () =>
            {
                if (_owner.Stats.TryServeDishToVisitor(v.Id, rid, out var msg))
                {
                    _owner.Stats.Save();
                    _owner.PlayRoomUiSfx("sfx_coin");
                    _owner.RefreshUiFromRoom();
                    UpdateHeaderAndCozyUi();
                    RebuildSocialUi();
                    ShowRoomBubble(msg, 4.5);
                }
            }));
        }
        SocialContentPanel.Children.Add(acts);
    }

    private void BuildSocialBondsTab()
    {
        foreach (var v in VisitorCatalog.All)
        {
            var bond = _owner.Stats.GetOrCreateVisitorBond(v.Id);
            var lv = VisitorCatalog.LevelFromAffinity(bond.Affinity);
            var favDish = KitchenCatalog.Find(v.FavoriteDishId);
            var row = new Border
            {
                Background = CardBg, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 4)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var img = new Image { Source = LoadCachedAsset(v.SpriteRelPath), Width = 28, Height = 30, Margin = new Thickness(0, 0, 6, 0) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            Grid.SetColumn(img, 0);
            g.Children.Add(img);

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = $"{v.Name}（{v.Species}）· Lv.{lv}（好感 {bond.Affinity} · 串门 {bond.VisitCount} 次）", FontSize = 9.8, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428") });
            sp.Children.Add(new TextBlock { Text = $"最爱料理：{favDish.Name} · 已收来信 {bond.HighestLetterLevelSent}/{v.StoryLetters.Length}", FontSize = 8.6, Foreground = MakeBrush("#8E826A") });
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);
            row.Child = g;
            SocialContentPanel.Children.Add(row);
        }
    }

    private void BuildSocialMailboxTab()
    {
        if (_owner.Stats.MailboxLetters.Count == 0)
        {
            SocialContentPanel.Children.Add(new TextBlock
            {
                Text = "像素信箱还是空的哦～招待串门的小动物访客升到 Lv.2 后，它们会陆续寄来连环剧情书信与金币礼物！",
                FontSize = 9.5, Foreground = MakeBrush("#94876C"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 12, 4, 12)
            });
            return;
        }

        foreach (var mail in _owner.Stats.MailboxLetters.Take(16))
        {
            var mid = mail.Id;
            var hasGift = mail.GiftCoins > 0 && !mail.GiftClaimed;
            var card = new Border
            {
                Background = CardBg, BorderBrush = hasGift ? CardActiveBorder : CardBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 0, 0, 5)
            };
            var sp = new StackPanel();
            var top = new Grid();
            top.Children.Add(new TextBlock { Text = mail.Title, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428"), HorizontalAlignment = HorizontalAlignment.Left });
            var btn = MakeCompactCardBtn(hasGift ? $"领 +{mail.GiftCoins}币" : (mail.Read ? "已读" : "标记已读"), () =>
            {
                if (_owner.Stats.TryClaimMailboxLetter(mid, out var msg))
                {
                    _owner.Stats.Save();
                    _owner.PlayRoomUiSfx("sfx_coin");
                    _owner.RefreshUiFromRoom();
                    UpdateHeaderAndCozyUi();
                    RebuildSocialUi();
                    ShowRoomBubble(msg, 3.8);
                }
            }, hasGift || !mail.Read);
            btn.HorizontalAlignment = HorizontalAlignment.Right;
            top.Children.Add(btn);
            sp.Children.Add(top);
            sp.Children.Add(new TextBlock { Text = mail.Body, FontSize = 9.2, Foreground = MakeBrush("#645842"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            card.Child = sp;
            SocialContentPanel.Children.Add(card);
        }
    }
}
