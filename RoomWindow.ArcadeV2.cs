using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private sealed class BreakoutBrick
    {
        public required Rectangle Visual { get; init; }
        public double X, Y, W, H;
        public int Points;
        public bool Alive = true;
    }

    private sealed class BeatNote
    {
        public required Border Visual { get; init; }
        public int Lane; // 0, 1, 2
        public double Y;
        public bool Hit;
    }

    private ArcadeCartridge _activeCartridge = ArcadeCartridge.StarCatchPro;
    private int _arcadeCombo;

    // Cartridge 2: Pixel Breakout state
    private Rectangle? _boPaddle;
    private Ellipse? _boBall;
    private double _boBallX, _boBallY, _boBallVx, _boBallVy;
    private readonly List<BreakoutBrick> _boBricks = new();

    // Cartridge 3: 8-bit Beat Tap state
    private readonly List<BeatNote> _beatNotes = new();
    private readonly List<UIElement> _beatStaticVisuals = new();
    private double _beatSpawnClock;

    // Gacha Machine Overlay state
    private bool _gachaOpen;

    internal bool IsGachaOpenForTest => _gachaOpen;
    internal ArcadeCartridge ActiveCartridgeForTest => _activeCartridge;
    internal void SelectArcadeCartridgeForTest(ArcadeCartridge cart)
    {
        _activeCartridge = cart;
        if (_arcadeOpen) StartNewArcadeRoundV2();
    }
    internal void OpenGachaForTest() => OpenGachaOverlay();
    internal void CloseGachaForTest() => CloseGachaOverlay();

    private void OnSwitchArcadeCartridge(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        _activeCartridge = tag switch
        {
            "breakout" => ArcadeCartridge.PixelBreakout,
            "beattap" => ArcadeCartridge.BeatTap8Bit,
            _ => ArcadeCartridge.StarCatchPro
        };
        StartNewArcadeRoundV2();
    }

    private void ClearArcadeV2Elements()
    {
        ClearArcadeDrops();
        if (_boPaddle is not null) { ArcadeCanvas.Children.Remove(_boPaddle); _boPaddle = null; }
        if (_boBall is not null) { ArcadeCanvas.Children.Remove(_boBall); _boBall = null; }
        foreach (var b in _boBricks) ArcadeCanvas.Children.Remove(b.Visual);
        _boBricks.Clear();
        foreach (var n in _beatNotes) ArcadeCanvas.Children.Remove(n.Visual);
        _beatNotes.Clear();
        foreach (var s in _beatStaticVisuals) ArcadeCanvas.Children.Remove(s);
        _beatStaticVisuals.Clear();
    }

    private void StartNewArcadeRoundV2()
    {
        ClearArcadeV2Elements();
        ArcadeEndBanner.Visibility = Visibility.Collapsed;
        _arcadeScore = 0;
        _arcadeCombo = 0;
        _arcadeTimeLeft = 22.0;
        _arcadeSpawnClock = 0.25;
        _beatSpawnClock = 0.2;
        _arcadeRunning = true;

        var def = ArcadeAndGachaCatalog.FindCartridge(_activeCartridge);
        if (ArcadeHelpText is not null) ArcadeHelpText.Text = def.ControlsHint;
        if (CartStarBtn is not null) CartStarBtn.Background = _activeCartridge == ArcadeCartridge.StarCatchPro ? DecOnBg : DecOffBg;
        if (CartBreakBtn is not null) CartBreakBtn.Background = _activeCartridge == ArcadeCartridge.PixelBreakout ? DecOnBg : DecOffBg;
        if (CartBeatBtn is not null) CartBeatBtn.Background = _activeCartridge == ArcadeCartridge.BeatTap8Bit ? DecOnBg : DecOffBg;

        if (_arcadePlayerImg is not null)
            _arcadePlayerImg.Visibility = _activeCartridge == ArcadeCartridge.StarCatchPro ? Visibility.Visible : Visibility.Collapsed;

        if (_activeCartridge == ArcadeCartridge.StarCatchPro)
        {
            if (_arcadePlayerImg is null)
            {
                _arcadePlayerImg = new Image
                {
                    Source = LoadCachedAsset("pixel/character.png") ?? _owner.GetCurrentPetImageSource(),
                    Width = 30, Height = 32, Stretch = Stretch.Uniform, IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(_arcadePlayerImg, BitmapScalingMode.NearestNeighbor);
                Panel.SetZIndex(_arcadePlayerImg, 20);
                ArcadeCanvas.Children.Add(_arcadePlayerImg);
            }
            _arcadePlayerImg.Visibility = Visibility.Visible;
            _arcadePlayerX = (ArcadeCanvas.Width - _arcadePlayerImg.Width) / 2.0;
            Canvas.SetLeft(_arcadePlayerImg, _arcadePlayerX);
            Canvas.SetTop(_arcadePlayerImg, ArcadeCanvas.Height - _arcadePlayerImg.Height - 2);
        }
        else if (_activeCartridge == ArcadeCartridge.PixelBreakout)
        {
            _arcadePlayerX = (ArcadeCanvas.Width - 52) / 2.0;
            _boPaddle = new Rectangle { Width = 52, Height = 7, RadiusX = 3, RadiusY = 3, Fill = MakeBrush("#6EE7FF"), IsHitTestVisible = false };
            Canvas.SetLeft(_boPaddle, _arcadePlayerX);
            Canvas.SetTop(_boPaddle, ArcadeCanvas.Height - 14);
            ArcadeCanvas.Children.Add(_boPaddle);

            _boBall = new Ellipse { Width = 9, Height = 9, Fill = MakeBrush("#FFE27A"), IsHitTestVisible = false };
            _boBallX = ArcadeCanvas.Width / 2.0 - 4.5;
            _boBallY = ArcadeCanvas.Height - 28;
            _boBallVx = 118.0;
            _boBallVy = -132.0;
            Canvas.SetLeft(_boBall, _boBallX);
            Canvas.SetTop(_boBall, _boBallY);
            ArcadeCanvas.Children.Add(_boBall);

            // Build 3 colorful rows of 6 bricks
            string[] rowColors = { "#FF7B9C", "#FFB86C", "#7FE3A1" };
            for (var r = 0; r < 3; r++)
            {
                for (var c = 0; c < 6; c++)
                {
                    var bx = 10 + c * 36.5;
                    var by = 8 + r * 14.0;
                    var rect = new Rectangle { Width = 32, Height = 10, RadiusX = 2, RadiusY = 2, Fill = MakeBrush(rowColors[r]), IsHitTestVisible = false };
                    Canvas.SetLeft(rect, bx);
                    Canvas.SetTop(rect, by);
                    ArcadeCanvas.Children.Add(rect);
                    _boBricks.Add(new BreakoutBrick { Visual = rect, X = bx, Y = by, W = 32, H = 10, Points = (3 - r) * 15 });
                }
            }
        }
        else // BeatTap8Bit
        {
            string[] labels = { "A / ←", "S / ↓", "D / →" };
            for (var lane = 0; lane < 3; lane++)
            {
                var lx = 26 + lane * 68;
                var track = new Border
                {
                    Width = 52, Height = ArcadeCanvas.Height - 6,
                    Background = MakeBrush("#19203B"), BorderBrush = MakeBrush("#2E3B68"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5), IsHitTestVisible = false
                };
                Canvas.SetLeft(track, lx);
                Canvas.SetTop(track, 3);
                ArcadeCanvas.Children.Add(track);
                _beatStaticVisuals.Add(track);

                var capturedLane = lane;
                var zone = new Border
                {
                    Width = 48, Height = 18, Background = MakeBrush("#36467A"), BorderBrush = MakeBrush("#FFE27A"),
                    BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(4), Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = labels[lane], FontSize = 8.8, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#FFE27A"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                zone.MouseLeftButtonDown += (_, args) => { args.Handled = true; HitBeatLane(capturedLane); };
                Canvas.SetLeft(zone, lx + 2);
                Canvas.SetTop(zone, ArcadeCanvas.Height - 24);
                Panel.SetZIndex(zone, 15);
                ArcadeCanvas.Children.Add(zone);
                _beatStaticVisuals.Add(zone);
            }
        }

        UpdateArcadeHud();
    }

    private void UpdateArcadeMiniGameV2(double dt)
    {
        _arcadeTimeLeft -= dt;
        if (_arcadeTimeLeft <= 0)
        {
            FinishArcadeRoundV2();
            return;
        }

        if (_activeCartridge == ArcadeCartridge.StarCatchPro)
        {
            UpdateArcadeStarCatchPro(dt);
        }
        else if (_activeCartridge == ArcadeCartridge.PixelBreakout)
        {
            UpdateArcadeBreakout(dt);
        }
        else
        {
            UpdateArcadeBeatTap(dt);
        }

        UpdateArcadeHud();
    }

    private void UpdateArcadeStarCatchPro(double dt)
    {
        _arcadeSpawnClock -= dt;
        if (_arcadeSpawnClock <= 0)
        {
            _arcadeSpawnClock = 0.38 + Random.Shared.NextDouble() * 0.25;
            SpawnArcadeDrop();
        }

        var playerW = _arcadePlayerImg?.Width ?? 30.0;
        var playerTop = ArcadeCanvas.Height - (_arcadePlayerImg?.Height ?? 32.0) - 2;

        for (var i = _arcadeDrops.Count - 1; i >= 0; i--)
        {
            var d = _arcadeDrops[i];
            d.Y += d.Speed * dt;
            Canvas.SetTop(d.Visual, d.Y);

            var hitX = d.X + 16 >= _arcadePlayerX + 3 && d.X <= _arcadePlayerX + playerW - 3;
            var hitY = d.Y + 16 >= playerTop + 4 && d.Y <= ArcadeCanvas.Height;
            if (hitX && hitY)
            {
                if (d.Points > 0)
                {
                    _arcadeCombo++;
                    var mult = _arcadeCombo >= 6 ? 2 : 1;
                    _arcadeScore += d.Points * mult;
                    _owner.PlayRoomUiSfx(d.Points >= 20 ? "sfx_coin" : "sfx_pet");
                }
                else
                {
                    _arcadeCombo = 0;
                    _arcadeScore = Math.Max(0, _arcadeScore + d.Points);
                    _owner.PlayRoomUiSfx("sfx_dizzy");
                }
                ArcadeCanvas.Children.Remove(d.Visual);
                _arcadeDrops.RemoveAt(i);
                continue;
            }
            if (d.Y > ArcadeCanvas.Height + 6)
            {
                ArcadeCanvas.Children.Remove(d.Visual);
                _arcadeDrops.RemoveAt(i);
            }
        }
    }

    private void UpdateArcadeBreakout(double dt)
    {
        if (_boBall is null || _boPaddle is null) return;
        _boBallX += _boBallVx * dt;
        _boBallY += _boBallVy * dt;

        if (_boBallX <= 2) { _boBallX = 2; _boBallVx = Math.Abs(_boBallVx); }
        else if (_boBallX >= ArcadeCanvas.Width - 11) { _boBallX = ArcadeCanvas.Width - 11; _boBallVx = -Math.Abs(_boBallVx); }
        if (_boBallY <= 2) { _boBallY = 2; _boBallVy = Math.Abs(_boBallVy); }

        var paddleY = ArcadeCanvas.Height - 14;
        if (_boBallVy > 0 && _boBallY + 9 >= paddleY && _boBallY <= paddleY + 8
            && _boBallX + 9 >= _arcadePlayerX && _boBallX <= _arcadePlayerX + _boPaddle.Width)
        {
            _boBallVy = -Math.Abs(_boBallVy);
            var rel = ((_boBallX + 4.5) - (_arcadePlayerX + _boPaddle.Width / 2.0)) / (_boPaddle.Width / 2.0);
            _boBallVx = Math.Clamp(rel * 155.0, -165.0, 165.0);
            _owner.PlayRoomUiSfx("sfx_boing");
        }
        else if (_boBallY > ArcadeCanvas.Height)
        {
            // Respawn ball cleanly instead of frustrating instant game over
            _boBallX = _arcadePlayerX + _boPaddle.Width / 2.0 - 4.5;
            _boBallY = paddleY - 12;
            _boBallVy = -128.0;
        }

        foreach (var b in _boBricks)
        {
            if (!b.Alive) continue;
            if (_boBallX + 9 >= b.X && _boBallX <= b.X + b.W && _boBallY + 9 >= b.Y && _boBallY <= b.Y + b.H)
            {
                b.Alive = false;
                b.Visual.Visibility = Visibility.Collapsed;
                _boBallVy = -_boBallVy;
                _arcadeScore += b.Points;
                _owner.PlayRoomUiSfx("sfx_coin");
                break;
            }
        }

        if (_boBricks.All(b => !b.Alive))
        {
            _arcadeScore += 80;
            foreach (var b in _boBricks) { b.Alive = true; b.Visual.Visibility = Visibility.Visible; }
        }

        Canvas.SetLeft(_boBall, _boBallX);
        Canvas.SetTop(_boBall, _boBallY);
    }

    private void UpdateArcadeBeatTap(double dt)
    {
        _beatSpawnClock -= dt;
        if (_beatSpawnClock <= 0)
        {
            _beatSpawnClock = 0.52 + Random.Shared.NextDouble() * 0.25;
            var lane = Random.Shared.Next(3);
            var lx = 26 + lane * 68 + 10;
            var noteVisual = new Border
            {
                Width = 32, Height = 12, CornerRadius = new CornerRadius(5),
                Background = MakeBrush(lane == 0 ? "#FF7B9C" : (lane == 1 ? "#6EE7FF" : "#A7F3A0")),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(noteVisual, lx);
            Canvas.SetTop(noteVisual, -12);
            Panel.SetZIndex(noteVisual, 20);
            ArcadeCanvas.Children.Add(noteVisual);
            _beatNotes.Add(new BeatNote { Visual = noteVisual, Lane = lane, Y = -12 });
        }

        for (var i = _beatNotes.Count - 1; i >= 0; i--)
        {
            var n = _beatNotes[i];
            n.Y += 96.0 * dt;
            Canvas.SetTop(n.Visual, n.Y);
            if (n.Y > ArcadeCanvas.Height + 4)
            {
                ArcadeCanvas.Children.Remove(n.Visual);
                _beatNotes.RemoveAt(i);
                _arcadeCombo = 0;
            }
        }
    }

    private void HitBeatLane(int lane)
    {
        if (!_arcadeOpen || !_arcadeRunning || _activeCartridge != ArcadeCartridge.BeatTap8Bit) return;
        var hitY = ArcadeCanvas.Height - 24;
        var match = _beatNotes
            .Where(n => !n.Hit && n.Lane == lane && Math.Abs(n.Y - hitY) <= 22)
            .OrderBy(n => Math.Abs(n.Y - hitY))
            .FirstOrDefault();

        if (match is not null)
        {
            match.Hit = true;
            ArcadeCanvas.Children.Remove(match.Visual);
            _beatNotes.Remove(match);
            _arcadeCombo++;
            var perfect = Math.Abs(match.Y - hitY) <= 10;
            _arcadeScore += (perfect ? 20 : 12) + Math.Min(10, _arcadeCombo * 2);
            _owner.PlayRoomUiSfx(perfect ? "sfx_coin" : "sfx_pet");
            UpdateArcadeHud();
        }
    }

    private void FinishArcadeRoundV2()
    {
        _arcadeRunning = false;
        _arcadeTimeLeft = 0;
        ClearArcadeV2Elements();
        UpdateArcadeHud();

        var cartId = ArcadeAndGachaCatalog.FindCartridge(_activeCartridge).Id;
        var isNewHigh = _owner.Stats.RecordArcadeScore(cartId, _arcadeScore);
        var tickets = Math.Clamp(6 + _arcadeScore / 15, 6, 32);
        var moodGain = _arcadeScore >= 120 ? 6 : (_arcadeScore >= 60 ? 4 : 3);
        var bondGain = _arcadeScore >= 100 ? 2 : 1;
        var coinGain = Math.Clamp(_arcadeScore / 25, 0, 8);

        string rewardSummary;
        if ((DateTime.Now - _lastArcadeRewardAt).TotalSeconds >= 15 || App.IsAutomatedTest)
        {
            _lastArcadeRewardAt = DateTime.Now;
            _owner.Stats.ArcadeTickets += tickets;
            _owner.Stats.Mood = Math.Min(100, _owner.Stats.Mood + moodGain);
            _owner.Stats.AddBond(bondGain);
            if (coinGain > 0) _owner.Stats.EarnCoins(coinGain);
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            _owner.PlayRoomUiSfx("sfx_coin");
            rewardSummary = $"奖券 +{tickets}（现有 {_owner.Stats.ArcadeTickets} 张）· 心情+{moodGain}" + (coinGain > 0 ? $" · +{coinGain}币" : "");
        }
        else
        {
            rewardSummary = "热身成功！稍等片刻再玩可继续拿街机奖券～";
        }

        ArcadeEndTitle.Text = $"本局得分：{_arcadeScore}" + (isNewHigh ? " 【新纪录!】" : "");
        ArcadeEndSub.Text = rewardSummary;
        ArcadeEndBanner.Visibility = Visibility.Visible;
        ShowRoomBubble($"街机结算 {_arcadeScore} 分！{rewardSummary}", 4.2);
    }

    // ==================== v0.70.0 Pixel Gacha Machine Overlay ====================

    private void OpenGachaOverlay()
    {
        if (_outdoorScene != OutdoorScene.None) SetOutdoorScene(OutdoorScene.None);
        CloseIndoorKitchenDrawer();
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        CloseFishingEquipOverlay();
        var tier = RoomCatalog.GetTier(_layout.Tier);
        Canvas.SetLeft(GachaOverlay, Math.Max(8, (tier.Width - GachaOverlay.Width) / 2.0));
        Canvas.SetTop(GachaOverlay, Math.Max(8, (tier.Height - 246) / 2.0));
        _gachaOpen = true;
        GachaOverlay.Visibility = Visibility.Visible;
        RebuildGachaUi();
    }

    private void CloseGachaOverlay()
    {
        _gachaOpen = false;
        if (GachaOverlay is not null)
            GachaOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnCloseGachaClick(object sender, RoutedEventArgs e) => CloseGachaOverlay();

    private void RebuildGachaUi()
    {
        if (GachaPrizesWrap is null || GachaTicketsText is null) return;
        GachaTicketsText.Text = $"街机奖券：{_owner.Stats.ArcadeTickets} 张 · 已收集 {_owner.Stats.UnlockedGachaPrizes.Count}/{ArcadeAndGachaCatalog.GachaPrizes.Length}";
        GachaPullBtn.IsEnabled = _owner.Stats.ArcadeTickets >= ArcadeAndGachaCatalog.GachaTicketCost;
        GachaPullBtn.Content = $"扭蛋一次 ({ArcadeAndGachaCatalog.GachaTicketCost}奖券)";

        GachaPrizesWrap.Children.Clear();
        foreach (var p in ArcadeAndGachaCatalog.GachaPrizes)
        {
            var owned = _owner.Stats.UnlockedGachaPrizes.Contains(p.ItemId, StringComparer.OrdinalIgnoreCase);
            var cell = new Border
            {
                Width = 114, Background = CardBg, BorderBrush = owned ? CardActiveBorder : CardBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(5, 4, 5, 4), Margin = new Thickness(0, 0, 5, 5)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var img = new Image
            {
                Source = LoadCachedAsset(p.AssetRelPath), Width = 22, Height = 22,
                Opacity = owned ? 1.0 : 0.25, Margin = new Thickness(0, 0, 5, 0)
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            sp.Children.Add(img);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = owned ? p.Name : "？？？", FontSize = 9.2, FontWeight = FontWeights.SemiBold, Foreground = MakeBrush("#3A3428") });
            txt.Children.Add(new TextBlock { Text = owned ? $"[{p.Rarity}] 仓库可摆" : $"[{p.Rarity}] 未解锁", FontSize = 8.2, Foreground = MakeBrush("#8E826A") });
            sp.Children.Add(txt);
            cell.Child = sp;
            GachaPrizesWrap.Children.Add(cell);
        }
    }

    private void OnGachaPullClick(object sender, RoutedEventArgs e)
    {
        if (_owner.Stats.TryPullGacha(out var prize, out var isNew, out var msg))
        {
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_coin");
            _owner.RefreshUiFromRoom();
            RebuildGachaUi();
            if (DrawerPanel.Visibility == Visibility.Visible) RebuildDrawerUi();
            if (prize is not null && isNew)
                SpawnRoomParticle("star.png", RoomStage.Width * 0.5, RoomStage.Height * 0.4, count: 3);
            ShowRoomBubble(msg, 4.4);
        }
        else
        {
            ShowRoomBubble(msg, 3.2);
        }
    }
}
