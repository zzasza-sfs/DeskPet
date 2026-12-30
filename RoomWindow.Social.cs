using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskPet;

public partial class RoomWindow
{
    // Reduced, cozy neighbor visit cadence:
    // - First knock after entering/launching: 3~5 minutes (180~300s)
    // - Subsequent knocks after leaving or declining: 8~14 minutes (480~840s)
    private const double FirstVisitMinSec = 180.0;
    private const double FirstVisitMaxSec = 300.0;
    private const double NextVisitMinSec = 480.0;
    private const double NextVisitMaxSec = 840.0;
    private const double KnockTimeoutSec = 45.0;

    // Persist next allowed knock timestamp across RoomWindow open/close so reopening never spams visits!
    private static DateTime _nextAutoVisitAllowedAt = DateTime.MinValue;

    private Image _visitorImg = null!;
    private Border _doorKnockBadge = null!;
    private readonly ScaleTransform _visitorScale = new(1, 1);
    private readonly TranslateTransform _visitorOffset = new(0, 0);
    private VisitorDef? _activeVisitor;
    private VisitorDef? _pendingVisitor;
    private double _pendingVisitorWaitRemaining;
    private bool _visitorLeaving;
    private string _lastVisitorDepartureLine = string.Empty;
    private double _visitorX = 180;
    private double _visitorY = 200;
    private double _visitorTargetX = 180;
    private double _visitorTargetY = 200;
    private int _visitorFacing = 1;
    private double _visitorStayRemaining;
    private double _visitorWalkTimer = 2.5;
    private double _visitorHopPhase;
    private double _visitorCoopClock;
    private DateTime _lastVisitorChatAt = DateTime.MinValue;
    private bool _socialOpen;
    private int _socialTab;

    internal bool IsSocialOpenForTest => _socialOpen;
    internal string? ActiveVisitorIdForTest => _activeVisitor?.Id;
    internal string? PendingVisitorIdForTest => _pendingVisitor?.Id;
    internal bool IsVisitorLeavingForTest => _visitorLeaving;
    internal string LastVisitorFarewellForTest => _lastVisitorDepartureLine;
    internal static (double FirstMin, double FirstMax, double NextMin, double NextMax) VisitFrequencyBoundsForTest =>
        (FirstVisitMinSec, FirstVisitMaxSec, NextVisitMinSec, NextVisitMaxSec);
    internal void InviteVisitorForTest(string? visitorId = null) => SpawnVisitor(visitorId);
    internal void TriggerVisitorKnockForTest(string? visitorId = null) => RequestVisitorKnock(visitorId);
    internal bool AcceptPendingVisitorForTest() => AcceptPendingVisitor();
    internal bool DeclinePendingVisitorForTest() => DeclinePendingVisitor();
    internal void TriggerVisitorFarewellForTest(bool immediate = true) => BeginVisitorDeparture(immediate);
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

        _doorKnockBadge = new Border
        {
            Background = MakeBrush("#FFF7DC"),
            BorderBrush = MakeBrush("#D6A044"),
            BorderThickness = new Thickness(1.4),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 2, 6, 2),
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            Child = new TextBlock
            {
                Text = "叩叩! 有人来访",
                FontSize = 9.0,
                FontWeight = FontWeights.Bold,
                Foreground = MakeBrush("#6B4610")
            }
        };
        _doorKnockBadge.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (_pendingVisitor is not null) AcceptPendingVisitor();
        };

        if (_nextAutoVisitAllowedAt == DateTime.MinValue)
            ScheduleNextAutoVisit(isInitial: true);
    }

    private static void ScheduleNextAutoVisit(bool isInitial)
    {
        var minS = isInitial ? FirstVisitMinSec : NextVisitMinSec;
        var maxS = isInitial ? FirstVisitMaxSec : NextVisitMaxSec;
        var waitSec = minS + Random.Shared.NextDouble() * (maxS - minS);
        _nextAutoVisitAllowedAt = DateTime.Now.AddSeconds(waitSec);
    }

    private (double X, double Y) GetRoomDoorVisitorAnchor()
    {
        var tier = RoomCatalog.GetTier(_layout.Tier);
        var door = _layout.FindPlaced("room_door");
        if (door is not null && door.Floor == 1)
        {
            var vx = Math.Clamp(door.X + 30.0 - 27.0, 12.0, Math.Max(16.0, tier.Width - 66.0));
            var vy = Math.Clamp(door.Y + 98.0 - 54.0, tier.FloorTopY - 24.0, Math.Max(24.0, tier.Height - 66.0));
            return (vx, vy);
        }
        return (Math.Clamp(tier.Width * 0.45, 36, Math.Max(40, tier.Width - 88)),
                Math.Clamp(tier.FloorTopY - 12.0, tier.FloorTopY - 24, Math.Max(40, tier.Height - 66)));
    }

    private void SyncDoorKnockBadgePosition()
    {
        if (_doorKnockBadge is null) return;
        // Keep the room stage crisp and overlap-free: when the top VisitorKnockBanner is visible,
        // avoid stacking a second overlapping badge right behind it!
        var bannerVisible = VisitorKnockBanner is not null && VisitorKnockBanner.Visibility == Visibility.Visible;
        var showOnDoor = _pendingVisitor is not null && !bannerVisible
                         && _layout.CurrentFloor == 1 && _outdoorScene == OutdoorScene.None;
        _doorKnockBadge.Visibility = showOnDoor ? Visibility.Visible : Visibility.Collapsed;
        if (!showOnDoor) return;

        var door = _layout.FindPlaced("room_door");
        if (door is not null)
        {
            Canvas.SetLeft(_doorKnockBadge, Math.Max(6, door.X - 10));
            Canvas.SetTop(_doorKnockBadge, Math.Max(6, door.Y - 22));
            Panel.SetZIndex(_doorKnockBadge, 860);
        }
    }

    private void SyncVisitorKnockBannerUi()
    {
        if (VisitorKnockBanner is null) return;
        if (_pendingVisitor is null)
        {
            VisitorKnockBanner.Visibility = Visibility.Collapsed;
            SyncDoorKnockBadgePosition();
            return;
        }
        // Clear any lingering top-left RoomBubble so it never peeks out behind the knock request card!
        if (RoomBubble is not null && RoomBubble.Visibility == Visibility.Visible)
        {
            _bubbleTimer.Stop();
            RoomBubble.Visibility = Visibility.Collapsed;
        }
        VisitorKnockAvatar.Source = LoadCachedAsset(_pendingVisitor.SpriteRelPath);
        VisitorKnockTitle.Text = $"「{_pendingVisitor.Name}」在门外敲门拜访";
        VisitorKnockMessage.Text = _pendingVisitor.KnockLine;
        VisitorKnockBanner.Visibility = Visibility.Visible;
        SyncDoorKnockBadgePosition();
    }

    private void RequestVisitorKnock(string? forcedVisitorId = null)
    {
        if (_activeVisitor is not null || _pendingVisitor is not null) return;

        var def = string.IsNullOrWhiteSpace(forcedVisitorId)
            ? VisitorCatalog.PickVisitorForRoom(_layout)
            : VisitorCatalog.Find(forcedVisitorId);

        _pendingVisitor = def;
        _pendingVisitorWaitRemaining = KnockTimeoutSec;
        SyncVisitorKnockBannerUi();
        UpdateHeaderAndCozyUi();
        if (_socialOpen) RebuildSocialUi();
        if (!App.IsAutomatedTest)
            _owner.PlayRoomUiSfx("sfx_pet");
    }

    private bool AcceptPendingVisitor()
    {
        if (_pendingVisitor is null) return false;
        var def = _pendingVisitor;
        _pendingVisitor = null;
        _pendingVisitorWaitRemaining = 0;
        SyncVisitorKnockBannerUi();
        SpawnVisitor(def.Id);
        if (_socialOpen) RebuildSocialUi();
        return true;
    }

    private bool DeclinePendingVisitor(bool timedOut = false)
    {
        if (_pendingVisitor is null) return false;
        var def = _pendingVisitor;
        _pendingVisitor = null;
        _pendingVisitorWaitRemaining = 0;
        ScheduleNextAutoVisit(isInitial: false);
        SyncVisitorKnockBannerUi();
        UpdateHeaderAndCozyUi();
        if (_socialOpen) RebuildSocialUi();
        if (!App.IsAutomatedTest)
        {
            var line = timedOut
                ? $"门外的「{def.Name}」见屋里正忙，悄悄挥手先回家啦～"
                : $"{def.Name}：{def.DeclinedLine}";
            ShowRoomBubble(line, 4.0);
        }
        return true;
    }

    private void OnAcceptVisitorKnockClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        AcceptPendingVisitor();
    }

    private void OnDeclineVisitorKnockClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        DeclinePendingVisitor(timedOut: false);
    }

    private void SpawnVisitor(string? forcedVisitorId = null)
    {
        var def = string.IsNullOrWhiteSpace(forcedVisitorId)
            ? VisitorCatalog.PickVisitorForRoom(_layout)
            : VisitorCatalog.Find(forcedVisitorId);
        var tier = RoomCatalog.GetTier(_layout.Tier);

        _pendingVisitor = null;
        _pendingVisitorWaitRemaining = 0;
        _visitorLeaving = false;
        SyncVisitorKnockBannerUi();

        _activeVisitor = def;
        _visitorImg.Source = LoadCachedAsset(def.SpriteRelPath);
        _visitorImg.ToolTip = $"{def.Name} · 点击互动聊聊天加好感";
        _visitorImg.Visibility = _layout.CurrentFloor == 1 ? Visibility.Visible : Visibility.Collapsed;

        // Enter naturally from the 1F wooden front door threshold and step into the room!
        var (doorX, doorY) = GetRoomDoorVisitorAnchor();
        _visitorX = doorX;
        _visitorY = doorY;
        _visitorTargetX = Math.Clamp(doorX + (doorX < tier.Width * 0.5 ? 28.0 : -28.0), 28.0, Math.Max(32.0, tier.Width - 82.0));
        _visitorTargetY = Math.Clamp(doorY + 34.0, tier.FloorTopY - 12.0, Math.Max(40.0, tier.Height - 68.0));
        _visitorStayRemaining = 65.0;
        _visitorWalkTimer = 2.6;
        _visitorCoopClock = 4.0;
        Canvas.SetLeft(_visitorImg, _visitorX);
        Canvas.SetTop(_visitorImg, _visitorY);
        Panel.SetZIndex(_visitorImg, 100 + (int)Math.Round(_visitorY + 58));

        PulseRoomDoorOpen(1.6, playSfx: true);

        _owner.Stats.RecordVisitorArrival(def.Id);
        _owner.Stats.Save();
        SpawnRoomParticle("heart.png", _visitorX + 24, _visitorY, count: 2);
        UpdateHeaderAndCozyUi();
        if (!App.IsAutomatedTest)
            ShowRoomBubble($"「{def.Name}」推门进来啦：{def.GreetingLine}", 4.6);
    }

    private void BeginVisitorDeparture(bool immediate = false)
    {
        if (_activeVisitor is null) return;
        var def = _activeVisitor;
        _lastVisitorDepartureLine = def.FarewellLine;

        if (immediate || App.IsAutomatedTest || _layout.CurrentFloor != 1 || _outdoorScene != OutdoorScene.None)
        {
            FinishVisitorDeparture(def, showFarewell: true);
            return;
        }

        if (_visitorLeaving) return;
        _visitorLeaving = true;
        var (doorX, doorY) = GetRoomDoorVisitorAnchor();
        _visitorTargetX = doorX;
        _visitorTargetY = doorY;
        ShowRoomBubble($"{def.Name}：{def.FarewellLine}", 4.6);
        if (_socialOpen) RebuildSocialUi();
    }

    private void FinishVisitorDeparture(VisitorDef def, bool showFarewell)
    {
        _activeVisitor = null;
        _visitorLeaving = false;
        _visitorImg.Visibility = Visibility.Collapsed;
        ScheduleNextAutoVisit(isInitial: false);
        PulseRoomDoorOpen(1.3, playSfx: _layout.CurrentFloor == 1 && _outdoorScene == OutdoorScene.None);
        UpdateHeaderAndCozyUi();
        if (_socialOpen) RebuildSocialUi();
        if (showFarewell && !App.IsAutomatedTest)
            ShowRoomBubble($"{def.Name}：{def.FarewellLine}", 4.6);
    }

    private void UpdateRoomVisitorTick(double dt)
    {
        // 1. Pending knock request waiting outside 1F door
        if (_pendingVisitor is not null)
        {
            SyncDoorKnockBadgePosition();
            if (_owner.IsSleepingForTest || _owner.Stats.ExpeditionActive)
            {
                DeclinePendingVisitor(timedOut: true);
                return;
            }
            if (!App.IsAutomatedTest)
            {
                _pendingVisitorWaitRemaining -= dt;
                if (_pendingVisitorWaitRemaining <= 0)
                    DeclinePendingVisitor(timedOut: true);
            }
            return;
        }

        // 2. No active visitor: check infrequent auto-knock schedule (3~5m initial, 8~14m subsequent)
        if (_activeVisitor is null)
        {
            _visitorImg.Visibility = Visibility.Collapsed;
            if (!_decorateMode && !_owner.IsSleepingForTest && !_owner.Stats.ExpeditionActive && !App.IsAutomatedTest)
            {
                if (DateTime.Now >= _nextAutoVisitAllowedAt)
                    RequestVisitorKnock();
            }
            return;
        }

        // 3. If pet goes to sleep or leaves on expedition, visitor politely says farewell and leaves
        if (_owner.IsSleepingForTest || _owner.Stats.ExpeditionActive)
        {
            BeginVisitorDeparture(immediate: true);
            return;
        }

        // Visitor only physically renders on 1F
        var onFirstFloor = _layout.CurrentFloor == 1 && _outdoorScene == OutdoorScene.None;
        _visitorImg.Visibility = onFirstFloor ? Visibility.Visible : Visibility.Collapsed;

        // 4. Countdown stay duration -> trigger graceful farewell & walk back to 1F front door
        if (!_visitorLeaving)
        {
            _visitorStayRemaining -= dt;
            if (_visitorStayRemaining <= 0 && !App.IsAutomatedTest)
            {
                BeginVisitorDeparture(immediate: false);
                if (_activeVisitor is null) return;
            }
        }

        var tier = RoomCatalog.GetTier(_layout.Tier);
        var dx = _visitorTargetX - _visitorX;
        var dy = _visitorTargetY - _visitorY;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist > 3.0)
        {
            var vSpeed = _visitorLeaving ? 48.0 : 38.0;
            _visitorX += (dx / dist) * Math.Min(dist, vSpeed * dt);
            _visitorY += (dy / dist) * Math.Min(dist, vSpeed * dt);
            if (Math.Abs(dx) > 0.6) _visitorFacing = dx >= 0 ? 1 : -1;
            _visitorHopPhase += dt * 8.5;
            _visitorOffset.Y = -Math.Abs(Math.Sin(_visitorHopPhase)) * 4.5;
        }
        else if (_visitorLeaving)
        {
            // Arrived back at the 1F front door -> open door and depart!
            FinishVisitorDeparture(_activeVisitor, showFarewell: false);
            return;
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

        if (!_visitorLeaving)
        {
            _visitorCoopClock -= dt;
            if (_visitorCoopClock <= 0)
            {
                _visitorCoopClock = 8.5;
                var petDist = Math.Abs((_visitorX + 27) - (_petRoomX + 90));
                if (petDist < 95 && onFirstFloor)
                {
                    SpawnRoomParticle("heart.png", _visitorX + 22, _visitorY - 4, count: 1);
                    SpawnRoomParticle("star.png", _petRoomX + 86, _petRoomY + 52, count: 1);
                }
            }
        }
    }

    private void OnActiveVisitorClick(object sender, MouseButtonEventArgs e)
    {
        if (_decorateMode || _activeVisitor is null || _visitorLeaving) return;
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
            if (letter is not null) suffix += " · 像素信箱收到新来信！";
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
        SocialHeaderSummary.Text = _pendingVisitor is not null
            ? $"· 「{_pendingVisitor.Name}」在门外敲门 · 未读信 {unread}"
            : (_activeVisitor is not null
                ? $"· 「{_activeVisitor.Name}」正在做客 · 未读信 {unread}"
                : $"· 累计接待 {_owner.Stats.TotalVisitorVisits} 次 · 未读信 {unread}");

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
        if (_pendingVisitor is not null)
        {
            var pv = _pendingVisitor;
            var cardP = new Border
            {
                Background = CardBg, BorderBrush = CardActiveBorder, BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 7, 8, 7), Margin = new Thickness(0, 0, 0, 6)
            };
            var gp = new Grid();
            gp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            gp.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var imgP = new Image { Source = LoadCachedAsset(pv.SpriteRelPath), Width = 40, Height = 44, Margin = new Thickness(0, 0, 8, 0) };
            RenderOptions.SetBitmapScalingMode(imgP, BitmapScalingMode.NearestNeighbor);
            Grid.SetColumn(imgP, 0);
            gp.Children.Add(imgP);

            var spP = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            spP.Children.Add(new TextBlock { Text = $"「{pv.Name}」正在 1F 门外敲门申请拜访", FontSize = 10.4, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#4A3418") });
            spP.Children.Add(new TextBlock { Text = $"「{pv.KnockLine}」", FontSize = 9.2, Foreground = MakeBrush("#6D5D46"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 5) });
            var rowBtns = new WrapPanel();
            rowBtns.Children.Add(MakeCompactCardBtn("开门迎接", () => { AcceptPendingVisitor(); RebuildSocialUi(); }));
            rowBtns.Children.Add(MakeCompactCardBtn("婉拒", () => { DeclinePendingVisitor(false); RebuildSocialUi(); }));
            spP.Children.Add(rowBtns);
            Grid.SetColumn(spP, 1);
            gp.Children.Add(spP);
            cardP.Child = gp;
            SocialContentPanel.Children.Add(cardP);
            return;
        }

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
                Text = "小窝现在很安静～邻居偶尔会来门外敲门申请串门，你也可以随时摇响门铃主动邀请一位邻居来玩！",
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
        info.Children.Add(new TextBlock { Text = $"最爱料理：{favDish.Name}", FontSize = 8.6, Foreground = MakeBrush("#9A7844") });
        Grid.SetColumn(info, 1);
        g.Children.Add(info);
        card.Child = g;
        SocialContentPanel.Children.Add(card);

        var acts = new WrapPanel();
        acts.Children.Add(MakeCompactCardBtn("闲聊摸摸(+10好感)", () => { InteractWithActiveVisitor(); RebuildSocialUi(); }));
        if (!_visitorLeaving)
            acts.Children.Add(MakeCompactCardBtn("礼貌送客", () => { BeginVisitorDeparture(immediate: false); CloseSocialOverlay(); }));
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
