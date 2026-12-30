using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPet;

public partial class RoomWindow
{
    private enum PierFishingPhase { None, Casting, Waiting, Biting, Fighting, Leaping, Result }

    private sealed class WaterRippleFx
    {
        public required Ellipse Visual { get; init; }
        public double Cx, Cy, Age, Life, MaxRadius;
    }

    private sealed class LakeFishShadow
    {
        public required Ellipse Visual { get; init; }
        public double X, Y, Vx, Phase;
    }

    private sealed class LakeFxParticle
    {
        public required UIElement Visual { get; init; }
        public double X, Y, Vx, Vy, Gravity, Age, Life;
    }

    private bool _fishingEquipOpen;
    private PierFishingPhase _fishingPhase = PierFishingPhase.None;
    private string? _coopFishingVisitorId;
    private string _appliedLakeBgKey = string.Empty;
    private double _fishingAnimClock;
    private double _fishingFrameClock;
    private int _fishingFrameIdx;
    private double _fishingStateTimer;
    private double _fishingWaitTarget;
    private bool _fishingNibbleDone;

    // Casting / bobber / Bezier fishing line coordinates on dedicated LakeStage (760x340)
    // Wide perspective pier spans x=108..304, y=204..240; open shimmering freshwater lake spans x=280..735, y=170..324!
    private double _bobStartX, _bobStartY, _bobTargetX, _bobTargetY, _bobX, _bobY;
    private double _rodAngleDeg;
    private double _lineSagPx = 24.0;

    // Interactive Tension & Green-Zone Fighting Mini-Game state
    private RiverFishDef? _hookedFish;
    private double _fishPos = 0.35;
    private double _fishTarget = 0.55;
    private double _fishDecisionTimer;
    private double _barPos = 0.25;
    private double _barVel;
    private double _barWidth = 0.28;
    private double _catchProgress = 0.28;
    private bool _fishingHoldInput;
    private double _fightSplashClock;

    // Celebratory leaping river fish arc state
    private FishingCatchResult? _lastCatchResult;
    private double _leapStartX, _leapStartY, _leapEndX, _leapEndY;

    // Dedicated LakeStage actors & ambience
    private bool _lakeVisualsBuilt;
    private readonly List<LakeFishShadow> _lakeShadows = new();
    private readonly List<(Ellipse Dot, double BaseX, double BaseY, double Phase)> _lakeFireflies = new();
    private readonly List<WaterRippleFx> _waterRipples = new();
    private readonly List<LakeFxParticle> _lakeParticles = new();

    private Canvas? _lakePetHost;
    private Image? _lakePetImg;
    private Image? _lakePetWearImg;
    private Ellipse? _lakePetLanternHalo;
    private ScaleTransform _lakePetScale = new(1, 1);
    private RotateTransform _lakePetRot = new(0);
    private TranslateTransform _lakePetOffset = new(0, 0);

    private Image? _pierNeighborImg;
    private Image? _pierNeighborRodImg;
    private Path? _neighborLinePath;
    private PathFigure? _neighborLineFig;
    private QuadraticBezierSegment? _neighborLineSeg;
    private Ellipse? _neighborBobberRing;
    private Ellipse? _neighborBobberDot;
    private int _neighborAnimFrame;
    private double _neighborAnimClock;

    private Ellipse? _lakePetSeatShadow;
    private Image? _pierPetRodImg;
    private RotateTransform _pierRodRot = new(0);
    private Path? _fishingLinePath;
    private PathFigure? _fishingLineFig;
    private QuadraticBezierSegment? _fishingLineSeg;
    private Ellipse? _bobberGlowEllipse;
    private Ellipse? _bobberWaterRing;
    private Border? _bobberClipHost;
    private Image? _bobberImg;
    private Image? _leapingFishImg;
    private RotateTransform _leapingFishRot = new(0);
    private Border? _biteCueBadge;

    // Living 4-season lake ambient layers (shimmering waves, drifting clouds, dock lantern glow, seasonal particles!)
    private Image? _lakeWaterShimmerImg;
    private int _lakeShimmerFrame;
    private double _lakeShimmerClock;
    private Ellipse? _lakeDockLanternHalo;
    private readonly List<(Image Img, double X, double Y, double Speed)> _lakeClouds = new();
    private readonly List<LivingParticle> _lakeSeasonParticles = new();
    private SeasonKind _lakeBuiltParticleSeason = (SeasonKind)(-1);

    internal bool IsFishingEquipOpenForTest => _fishingEquipOpen;
    internal string FishingPhaseForTest => _fishingPhase.ToString();
    internal string AppliedLakeBgKeyForTest => _appliedLakeBgKey;
    internal bool IsTacklePreviewWearVisibleForTest => McPreviewWearImg is not null && McPreviewWearImg.Visibility == Visibility.Visible;
    internal double TacklePreviewWearTopForTest => McPreviewWearImg is not null ? Canvas.GetTop(McPreviewWearImg) : 0;

    internal void OpenFishingEquipForTest() => OpenFishingEquipOverlay();
    internal void CloseFishingEquipForTest() => CloseFishingEquipOverlay();
    internal void SetCoopPartnerForTest(string? visitorId)
    {
        _coopFishingVisitorId = visitorId;
        if (_fishingEquipOpen) RebuildMcFishingEquipUi();
        if (_inLakeMode) SyncLakeVisuals(forceBackdrop: false);
    }
    internal void StartPierFishingForTest()
    {
        CloseFishingEquipOverlay();
        if (!_inLakeMode) SetOutdoorScene(OutdoorScene.Lake);
        if (_inLakeMode) StartPierFishingSession();
    }
    internal void StopPierFishingForTest() => StopPierFishing();

    /// <summary>Called by RoomWindow.OnRoomRightClick so right-clicking during fishing ONLY reels in cleanly and NEVER opens desktop menu!</summary>
    internal bool TryHandleFishingRightClick()
    {
        if (_inLakeMode && _fishingPhase != PierFishingPhase.None)
        {
            StopPierFishing();
            ShowRoomBubble("已安全收竿！可以随时点「垂钓行囊」换渔具或再次抛竿～", 2.4);
            return true;
        }
        return _outdoorScene != OutdoorScene.None; // Never leak outdoor right-clicks into desktop MenuPopup!
    }

    // ==================== 1. Dedicated Hill Lake Scene Setup & Ambience ====================

    private void EnsureLakeVisualsBuilt()
    {
        if (_lakeVisualsBuilt || LakeFishingCanvas is null) return;
        _lakeVisualsBuilt = true;
        LakeAmbientCanvas.Children.Clear();
        LakeFishingCanvas.Children.Clear();
        _lakeShadows.Clear();
        _lakeFireflies.Clear();
        _lakeClouds.Clear();

        // 2 softly drifting mountain sky clouds
        for (var i = 0; i < 2; i++)
        {
            var cl = new Image
            {
                Width = 104 + i * 28, Height = 30, Stretch = Stretch.Uniform,
                Source = LoadCachedAsset("lake/cloud_puff.png"), Opacity = 0.46,
                IsHitTestVisible = false
            };
            var cx = 90.0 + i * 380.0;
            var cy = 12.0 + i * 16.0;
            Canvas.SetLeft(cl, cx);
            Canvas.SetTop(cl, cy);
            LakeAmbientCanvas.Children.Add(cl);
            _lakeClouds.Add((cl, cx, cy, 4.2 + i * 2.0));
        }

        // Animated 4-frame lake surface horizontal wave shimmer overlay (makes water genuinely live & glistening!)
        _lakeWaterShimmerImg = new Image
        {
            Width = 390, Height = 162, Stretch = Stretch.Fill, Opacity = 0.56,
            Source = LoadCachedAsset("lake/water_shimmer_0.png"), IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_lakeWaterShimmerImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_lakeWaterShimmerImg, 362);
        Canvas.SetTop(_lakeWaterShimmerImg, 146);
        LakeAmbientCanvas.Children.Add(_lakeWaterShimmerImg);

        // Breathing warm dock lantern glow halo at (352, 158)
        _lakeDockLanternHalo = new Ellipse
        {
            Width = 62, Height = 62, IsHitTestVisible = false, Opacity = 0.40,
            Fill = new RadialGradientBrush(Color.FromArgb(148, 255, 222, 118), Color.FromArgb(0, 255, 194, 82))
        };
        Canvas.SetLeft(_lakeDockLanternHalo, 352 - 31);
        Canvas.SetTop(_lakeDockLanternHalo, 158 - 31);
        LakeAmbientCanvas.Children.Add(_lakeDockLanternHalo);

        // 7 serene freshwater river fish shadows cruising across the wide open right lake (x=438..710, y=166..308)
        for (var i = 0; i < 7; i++)
        {
            var isGiant = i == 6;
            var sh = new Ellipse
            {
                Width = isGiant ? 28 : (12 + (i % 3) * 4),
                Height = isGiant ? 10 : (5 + (i % 2) * 2),
                Fill = MakeBrush(isGiant ? "#66122A3E" : "#4D16344C"),
                IsHitTestVisible = false
            };
            var sx = 452 + (i * 42.0) % 240.0;
            var sy = 178 + (i * 21.0) % 124.0;
            Canvas.SetLeft(sh, sx);
            Canvas.SetTop(sh, sy);
            LakeAmbientCanvas.Children.Add(sh);
            _lakeShadows.Add(new LakeFishShadow
            {
                Visual = sh, X = sx, Y = sy,
                Vx = (i % 2 == 0 ? 1 : -1) * (11 + i * 2.2),
                Phase = i * 1.15
            });
        }

        // Dusk/Night lakeside fireflies drifting softly around cattails & pier!
        for (var i = 0; i < 10; i++)
        {
            var dot = new Ellipse
            {
                Width = 5, Height = 5, Fill = MakeBrush("#FFF28C"),
                IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            var bx = 46 + (i * 72.0) % 680.0;
            var by = 114 + (i * 29.0) % 185.0;
            Canvas.SetLeft(dot, bx);
            Canvas.SetTop(dot, by);
            LakeAmbientCanvas.Children.Add(dot);
            _lakeFireflies.Add((dot, bx, by, i * 0.9));
        }

        // Co-op Neighbor in dedicated unified-art seated fishing pose (74x70, holding own bamboo rod with real live line & mini-bobber!)
        _pierNeighborImg = new Image
        {
            Width = 74, Height = 70, Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_pierNeighborImg, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(_pierNeighborImg, 222);
        Canvas.SetTop(_pierNeighborImg, 166);
        LakeFishingCanvas.Children.Add(_pierNeighborImg);

        // Keep legacy detached neighbor rod hidden (new seated neighbor sprites physically hold their own bamboo rods!)
        _pierNeighborRodImg = new Image { Width = 1, Height = 1, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        LakeFishingCanvas.Children.Add(_pierNeighborRodImg);

        // Neighbor's own delicate curved fishing line + personal water-plane mini-bobber!
        _neighborLineSeg = new QuadraticBezierSegment(new Point(356, 228), new Point(448, 272), true);
        _neighborLineFig = new PathFigure(new Point(292, 182), new PathSegment[] { _neighborLineSeg }, false);
        _neighborLinePath = new Path
        {
            Data = new PathGeometry(new[] { _neighborLineFig }),
            Stroke = MakeBrush("#88F4E2C6"),
            StrokeThickness = 0.9,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_neighborLinePath);

        _neighborBobberRing = new Ellipse
        {
            Width = 14, Height = 4.5, Stroke = MakeBrush("#88DDF4FA"), StrokeThickness = 1.0,
            Fill = MakeBrush("#44143242"), Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_neighborBobberRing);

        _neighborBobberDot = new Ellipse
        {
            Width = 6, Height = 6, Fill = MakeBrush("#E6E85A42"), Stroke = MakeBrush("#F2FFF6E4"), StrokeThickness = 1.0,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_neighborBobberDot);

        // Grounding pier plank shadow right under Nailong's wide webbed frog-dino stance so BOTH feet stand IN the pier plane!
        _lakePetSeatShadow = new Ellipse
        {
            Width = 72, Height = 12,
            Fill = new RadialGradientBrush(Color.FromArgb(136, 26, 16, 8), Color.FromArgb(0, 26, 16, 8)),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_lakePetSeatShadow, 342);
        Canvas.SetTop(_lakePetSeatShadow, 221);
        LakeFishingCanvas.Children.Add(_lakePetSeatShadow);

        // Live Angler Pet Actor using 100% ON-MODEL proportional 179x200 Nailong poses inside exact 94x105 (0.0px letterbox!) Viewbox!
        var ptg = new TransformGroup();
        ptg.Children.Add(_lakePetScale);
        ptg.Children.Add(_lakePetRot);
        ptg.Children.Add(_lakePetOffset);
        (_lakePetHost, _lakePetImg, _lakePetWearImg, _lakePetLanternHalo) = BuildAlignedOutdoorPet(94, 105, ptg);
        Canvas.SetLeft(_lakePetHost, 330);
        Canvas.SetTop(_lakePetHost, 123);
        LakeFishingCanvas.Children.Add(_lakePetHost);

        // Keep legacy detached rod hidden because on-model fishing sprites physically grip the bamboo rod in both paws!
        _pierPetRodImg = new Image
        {
            Width = 64, Height = 50, Stretch = Stretch.Uniform,
            RenderTransformOrigin = new Point(0.14, 0.82),
            RenderTransform = _pierRodRot,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_pierPetRodImg);

        // Delicate atmosphere-tinted 1.0px Quadratic Bezier Fishing Line (welded 0.0px to Nailong's rod tip!)
        _fishingLineSeg = new QuadraticBezierSegment(new Point(460, 195), new Point(520, 224), true);
        _fishingLineFig = new PathFigure(new Point(433, 170), new PathSegment[] { _fishingLineSeg }, false);
        _fishingLinePath = new Path
        {
            Data = new PathGeometry(new[] { _fishingLineFig }),
            Stroke = MakeBrush("#9EF4F8FC"),
            StrokeThickness = 1.0,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_fishingLinePath);

        // Water-plane elliptical contact shadow & waterline ring directly beneath bobber (unifies bobber with lake surface!)
        _bobberWaterRing = new Ellipse
        {
            Width = 18, Height = 5.5,
            Fill = MakeBrush("#58102A38"),
            Stroke = MakeBrush("#90DDF4FA"),
            StrokeThickness = 1.0,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_bobberWaterRing);

        // Night / Dusk glowing bobber reflection aura (perspective-foreshortened flat oval on lake surface!)
        _bobberGlowEllipse = new Ellipse
        {
            Width = 30, Height = 12,
            Fill = MakeBrush("#667BFF9E"),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        LakeFishingCanvas.Children.Add(_bobberGlowEllipse);

        // Waterline-clipped Bobber sprite (bottom cleanly submerged in lake water plane!)
        _bobberImg = new Image
        {
            Width = 14, Height = 18, Stretch = Stretch.Uniform,
            IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_bobberImg, BitmapScalingMode.NearestNeighbor);
        _bobberClipHost = new Border
        {
            Width = 14, Height = 13, ClipToBounds = true,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false,
            Child = _bobberImg
        };
        LakeFishingCanvas.Children.Add(_bobberClipHost);

        // Celebratory leaping river fish sprite!
        _leapingFishImg = new Image
        {
            Width = 68, Height = 40, Stretch = Stretch.Uniform,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = _leapingFishRot,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(_leapingFishImg, BitmapScalingMode.NearestNeighbor);
        LakeFishingCanvas.Children.Add(_leapingFishImg);

        // Crisp "❗ 咬钩了!" floating alert badge
        _biteCueBadge = new Border
        {
            Background = MakeBrush("#EED93B2B"),
            BorderBrush = MakeBrush("#FFF6B8"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 2.5, 7, 2.5),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = "咬钩了！点湖面或按空格提竿！",
                FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White
            }
        };
        LakeFishingCanvas.Children.Add(_biteCueBadge);
    }

    private void RebuildLakeSeasonParticles(SeasonKind season)
    {
        if (LakeAmbientCanvas is null || _lakeBuiltParticleSeason == season) return;
        _lakeBuiltParticleSeason = season;
        foreach (var old in _lakeSeasonParticles) LakeAmbientCanvas.Children.Remove(old.Visual);
        _lakeSeasonParticles.Clear();

        var spriteRel = season switch
        {
            SeasonKind.Spring => "yard/petal_pink.png",
            SeasonKind.Autumn => "yard/leaf_autumn.png",
            SeasonKind.Winter => "yard/snowflake.png",
            _ => null
        };
        if (spriteRel is null) return; // Summer uses fireflies at dusk/night!

        var count = season == SeasonKind.Winter ? 22 : 12;
        for (var i = 0; i < count; i++)
        {
            var rot = new RotateTransform(i * 28);
            var img = new Image
            {
                Width = season == SeasonKind.Autumn ? 11 : 9,
                Height = season == SeasonKind.Autumn ? 11 : 9,
                Stretch = Stretch.Uniform,
                Source = LoadCachedAsset(spriteRel),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = rot,
                Opacity = 0.85,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            var px = (i * 67.0) % 750.0;
            var py = (i * 41.0) % 320.0;
            Canvas.SetLeft(img, px);
            Canvas.SetTop(img, py);
            LakeAmbientCanvas.Children.Add(img);
            _lakeSeasonParticles.Add(new LivingParticle
            {
                Visual = img, X = px, Y = py,
                Vx = -11 - (i % 4) * 3.5,
                Vy = 13 + (i % 5) * 4.0,
                Phase = i * 0.85, Amp = 9 + (i % 3) * 4,
                RotSpeed = season == SeasonKind.Winter ? 26 : 52, Rot = rot
            });
        }
    }

    private static (double Rx, double Ry) GetNeighborRodTip88x84(string visitorId) => visitorId.ToLowerInvariant() switch
    {
        "cat"      => (84.0, 20.0),
        "pigeon"   => (84.0, 19.0),
        "snowman"  => (85.0, 20.0),
        "fox"      => (83.0, 15.0),
        "shiba"    => (84.0, 19.0),
        "hedgehog" => (84.0, 19.0),
        _          => (84.0, 19.0)
    };

    private Brush GetTimeMatchedFishingLineBrush(DayTimePhase phase, SeasonKind season) => (season, phase) switch
    {
        (_, DayTimePhase.Dusk)  => MakeBrush("#A8FFE2B8"),
        (_, DayTimePhase.Night) => MakeBrush("#8AB8D6F0"),
        (SeasonKind.Winter, _)  => MakeBrush("#A4DCEEFF"),
        _                       => MakeBrush("#9CE8F6FC")
    };

    private void SyncLakeVisuals(bool forceBackdrop = false)
    {
        if (!_inLakeMode) return;
        EnsureLakeVisualsBuilt();

        var season = GetActiveOutdoorSeason();
        var phase = _owner.GetCurrentDayTimePhase();
        var seasonKey = WeatherService.SeasonKey(season);
        var phaseKey = WeatherService.TimePhaseKey(phase);
        var compositeKey = $"{seasonKey}_{phaseKey}";
        if (forceBackdrop || !string.Equals(_appliedLakeBgKey, compositeKey, StringComparison.Ordinal))
        {
            _appliedLakeBgKey = compositeKey;
            var bg = LoadCachedAsset($"lake/lake_bg_{compositeKey}.png")
                     ?? LoadCachedAsset($"lake/lake_bg_{phaseKey}.png");
            if (bg is not null && LakeBgImage is not null) LakeBgImage.Source = bg;
            var nightGlow = phase is DayTimePhase.Dusk or DayTimePhase.Night;
            var showFireflies = nightGlow && season != SeasonKind.Winter;
            foreach (var (dot, _, _, _) in _lakeFireflies)
                dot.Visibility = showFireflies ? Visibility.Visible : Visibility.Collapsed;
            if (_lakePetLanternHalo is not null)
                _lakePetLanternHalo.Visibility = nightGlow ? Visibility.Visible : Visibility.Collapsed;
            var lineBrush = GetTimeMatchedFishingLineBrush(phase, season);
            if (_fishingLinePath is not null) _fishingLinePath.Stroke = lineBrush;
            if (_neighborLinePath is not null) _neighborLinePath.Stroke = lineBrush;
            RebuildLakeSeasonParticles(season);
            UpdateOutdoorNavHighlights();
        }

        // Legacy detached rods stay hidden — on-model Nailong & seated neighbors physically hold their rods!
        if (_pierPetRodImg is not null) _pierPetRodImg.Visibility = Visibility.Collapsed;
        if (_pierNeighborRodImg is not null) _pierNeighborRodImg.Visibility = Visibility.Collapsed;

        // Keep Nailong's headwear 0.0px aligned on the pier (since fish_* uses exact character.png 179x200 head!)
        SyncAlignedPetWear(_lakePetWearImg, "idle");

        var coop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        if (_pierNeighborImg is not null)
        {
            if (coop is not null)
            {
                var nf = LoadCachedAsset($"fishing/nb_fish_{coop.VisitorId}_{_neighborAnimFrame}.png")
                         ?? LoadCachedAsset(coop.SpriteRelPath);
                _pierNeighborImg.Source = nf;
                _pierNeighborImg.Visibility = Visibility.Visible;
                if (_neighborLinePath is not null) _neighborLinePath.Visibility = Visibility.Visible;
                if (_neighborBobberRing is not null) _neighborBobberRing.Visibility = Visibility.Visible;
                if (_neighborBobberDot is not null) _neighborBobberDot.Visibility = Visibility.Visible;
                UpdateNeighborFishingLine(coop.VisitorId);
            }
            else
            {
                _pierNeighborImg.Visibility = Visibility.Collapsed;
                if (_neighborLinePath is not null) _neighborLinePath.Visibility = Visibility.Collapsed;
                if (_neighborBobberRing is not null) _neighborBobberRing.Visibility = Visibility.Collapsed;
                if (_neighborBobberDot is not null) _neighborBobberDot.Visibility = Visibility.Collapsed;
            }
        }

        UpdateLakePetActionSprite();
        UpdateLakeActionBarUi();
    }

    private void UpdateNeighborFishingLine(string visitorId)
    {
        if (_neighborLineFig is null || _neighborLineSeg is null || _pierNeighborImg is null) return;
        const double nbLeft = 222.0, nbTop = 166.0;
        var (rx, ry) = GetNeighborRodTip88x84(visitorId);
        var tipX = nbLeft + rx * (74.0 / 88.0);
        var tipY = nbTop + ry * (70.0 / 84.0) - (_neighborAnimFrame == 1 ? 1.8 : 0.0);

        // Neighbor casts cleanly into the open foreground water right in front of the pier (never crossing Nailong's legs!)
        var nbBobX = 328.0 + Math.Sin(_fishingAnimClock * 1.6 + 0.8) * 1.6;
        var nbBobY = 278.0 + Math.Sin(_fishingAnimClock * 2.8 + 0.5) * 1.5;

        _neighborLineFig.StartPoint = new Point(tipX, tipY);
        _neighborLineSeg.Point1 = new Point((tipX + nbBobX) * 0.5, (tipY + nbBobY) * 0.5 + 16.0);
        _neighborLineSeg.Point2 = new Point(nbBobX, nbBobY - 2.0);
        if (_neighborBobberRing is not null)
        {
            Canvas.SetLeft(_neighborBobberRing, nbBobX - 7.0);
            Canvas.SetTop(_neighborBobberRing, nbBobY - 2.0);
        }
        if (_neighborBobberDot is not null)
        {
            Canvas.SetLeft(_neighborBobberDot, nbBobX - 3.0);
            Canvas.SetTop(_neighborBobberDot, nbBobY - 5.0);
        }
    }

    private void UpdateLakePetActionSprite()
    {
        if (_lakePetImg is null) return;
        var rel = _fishingPhase switch
        {
            PierFishingPhase.Casting => $"pet_actions/fish_cast_{_fishingFrameIdx}.png",
            PierFishingPhase.Fighting => $"pet_actions/fish_fight_{_fishingFrameIdx}.png",
            PierFishingPhase.Leaping or PierFishingPhase.Result => $"pet_actions/fish_cheer_{_fishingFrameIdx}.png",
            _ => $"pet_actions/fish_idle_{_fishingFrameIdx}.png"
        };
        _lakePetImg.Source = LoadCachedAsset(rel) ?? _owner.GetCurrentPetImageSource();

        // Keep headwear locked with exact 0.0px precision onto Nailong's on-model head across all fishing frames!
        if (_lakePetWearImg is not null && _lakePetWearImg.Visibility == Visibility.Visible)
        {
            var (wx, wy) = _fishingPhase switch
            {
                PierFishingPhase.Fighting => ((new[] { -4.0, -6.0, -2.0, -6.0 })[_fishingFrameIdx], 0.0),
                PierFishingPhase.Leaping or PierFishingPhase.Result => (0.0, (new[] { 0.0, -6.0, -10.0, -4.0 })[_fishingFrameIdx]),
                PierFishingPhase.Casting => (0.0, 0.0),
                _ => (0.0, (new[] { 0.0, 0.0, 2.0, 0.0 })[_fishingFrameIdx])
            };
            Canvas.SetLeft(_lakePetWearImg, wx);
            Canvas.SetTop(_lakePetWearImg, -20.0 + wy);
        }
    }

    private void UpdateLakeActionBarUi()
    {
        if (LakeLoadoutSummaryText is null) return;
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        var rod = VillageStoreCatalog.FindGear(farm.EquippedFishingRod) ?? VillageStoreCatalog.FishingGear[0];
        var bait = VillageStoreCatalog.FindBait(farm.EquippedFishingBait);
        var baitQty = FarmState.GetCount(farm.BaitInventory, bait.Id);
        var coop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        var coopTag = coop is not null ? $" · 同钓：{coop.Name}" : " · 独自垂钓";
        LakeLoadoutSummaryText.Text = $"山丘清溪湖 · {rod.Name} + {bait.Name}(×{baitQty}){coopTag} · 已钓河鱼图鉴 {farm.FishMaxWeightRecords.Count}/{RiverFishCatalog.All.Length} 种";
        if (LakeCastBtn is not null)
            LakeCastBtn.Content = _fishingPhase == PierFishingPhase.None || _fishingPhase == PierFishingPhase.Result ? "抛竿垂钓" : "垂钓中...";
        if (LakeReelBtn is not null)
            LakeReelBtn.IsEnabled = _fishingPhase != PierFishingPhase.None;
    }

    // ==================== 2. Original DeskPet Warm Cedar Lakeside Tackle Box ====================

    private void OnOpenFishingEquipClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("整理垂钓行囊")) return;
        if (_fishingEquipOpen) CloseFishingEquipOverlay();
        else OpenFishingEquipOverlay();
    }

    private void OnCloseFishingEquipClick(object sender, RoutedEventArgs e) => CloseFishingEquipOverlay();

    private void OpenFishingEquipOverlay()
    {
        if (IsBlockedBySleep("打开垂钓行囊")) return;
        CloseArcadeOverlay();
        CloseGreenhouseOverlay();
        CloseKitchenOverlay();
        CloseSocialOverlay();
        CloseGachaOverlay();
        CloseHallOverlay();
        CloseStorageOverlay();
        _bubbleTimer.Stop();
        RoomBubble.Visibility = Visibility.Collapsed;

        _fishingEquipOpen = true;
        if (FishingEquipOverlay is not null)
        {
            FishingEquipOverlay.Visibility = Visibility.Visible;
            RebuildMcFishingEquipUi();
        }
    }

    private void CloseFishingEquipOverlay()
    {
        _fishingEquipOpen = false;
        if (FishingEquipOverlay is not null)
            FishingEquipOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnStartFishingFromEquipClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("去湖畔垂钓")) return;
        CloseFishingEquipOverlay();
        if (!_inLakeMode) SetOutdoorScene(OutdoorScene.Lake);
        if (_inLakeMode) StartPierFishingSession();
    }

    private void OnGoStoreForGearClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("去村口杂货铺")) return;
        CloseFishingEquipOverlay();
        StopPierFishing();
        _storeSellMode = false;
        _storeSubTab = 1;
        SetOutdoorScene(OutdoorScene.Store);
    }

    private void OnMcSlotClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (IsBlockedBySleep("更换垂钓装备")) return;
        if (sender is not FrameworkElement el || el.Tag is not string slotTag) return;
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();

        if (slotTag == "head")
        {
            var hats = _owner.Stats.OwnedAccessories.Where(a => a != "none").ToList();
            if (hats.Count == 0) { ShowRoomBubble("行囊里还没有头饰，去村口老林叔杂货铺服饰区逛逛吧～", 2.6); return; }
            var cur = _owner.Stats.ActiveAccessory;
            var idx = string.IsNullOrEmpty(cur) || cur == "none" ? -1 : hats.FindIndex(h => string.Equals(h, cur, StringComparison.OrdinalIgnoreCase));
            var next = idx + 1 >= hats.Count ? "none" : hats[idx + 1];
            _owner.Stats.ActiveAccessory = next;
            _owner.Stats.Save();
            _owner.RefreshUiFromRoom();
            _owner.PlayRoomUiSfx("sfx_pet");
        }
        else if (slotTag == "line" && !string.IsNullOrEmpty(farm.EquippedFishingLine))
        {
            farm.EquippedFishingLine = string.Empty;
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_pet");
        }
        else if (slotTag == "aux" && !string.IsNullOrEmpty(farm.EquippedFishingAux))
        {
            farm.EquippedFishingAux = string.Empty;
            _owner.Stats.Save();
            _owner.PlayRoomUiSfx("sfx_pet");
        }
        else if (slotTag == "rod")
        {
            var rods = farm.OwnedFishingGear
                .Select(VillageStoreCatalog.FindGear)
                .Where(g => g is not null && g.Slot == FishingGearSlot.Rod)
                .ToList();
            if (rods.Count > 1)
            {
                var idx = rods.FindIndex(g => string.Equals(g!.Id, farm.EquippedFishingRod, StringComparison.OrdinalIgnoreCase));
                farm.EquippedFishingRod = rods[(idx + 1) % rods.Count]!.Id;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
            }
        }
        else if (slotTag == "bait")
        {
            var baits = VillageStoreCatalog.Baits
                .Where(b => FarmState.GetCount(farm.BaitInventory, b.Id) > 0)
                .ToList();
            if (baits.Count > 1)
            {
                var idx = baits.FindIndex(b => string.Equals(b.Id, farm.EquippedFishingBait, StringComparison.OrdinalIgnoreCase));
                farm.EquippedFishingBait = baits[(idx + 1) % baits.Count].Id;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
            }
        }
        RebuildMcFishingEquipUi();
        if (_inLakeMode) SyncLakeVisuals(forceBackdrop: false);
    }

    private void RebuildMcFishingEquipUi()
    {
        if (McBagWrap is null) return;
        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        var phase = _owner.GetCurrentDayTimePhase();
        var phaseKey = WeatherService.TimePhaseKey(phase);

        // 1. Live real-time 4-season lakeside background inside Preview Frame + PIXEL-EXACT 179x200 Headwear Alignment!
        var seasonKey = WeatherService.SeasonKey(GetActiveOutdoorSeason());
        if (TacklePreviewLakeBg is not null)
            TacklePreviewLakeBg.Source = LoadCachedAsset($"lake/lake_bg_{seasonKey}_{phaseKey}.png")
                                         ?? LoadCachedAsset($"lake/lake_bg_{phaseKey}.png");
        if (McPreviewPetImg is not null)
            McPreviewPetImg.Source = _owner.GetCurrentPetImageSource();
        SyncAlignedPetWear(McPreviewWearImg, "idle");

        var eqRod = VillageStoreCatalog.FindGear(farm.EquippedFishingRod) ?? VillageStoreCatalog.FishingGear[0];
        if (McPreviewRodImg is not null)
        {
            var heldRel = eqRod.Id switch
            {
                "rod_master" => "fishing/held_rod_master.png",
                "rod_carbon" => "fishing/held_rod_carbon.png",
                _ => "fishing/held_rod_bamboo.png"
            };
            McPreviewRodImg.Source = LoadCachedAsset(heldRel);
        }
        if (TacklePreviewTitle is not null)
            TacklePreviewTitle.Text = eqRod.Name;

        // 2. Populate the 4 left warm-cedar equipment slots + bottom-right bait pouch slot (with original cedar watermarks!)
        var hatId = _owner.Stats.ActiveAccessory;
        var hatDef = string.IsNullOrEmpty(hatId) || string.Equals(hatId, "none", StringComparison.OrdinalIgnoreCase)
            ? null
            : Accessories.All.FirstOrDefault(x => string.Equals(x.Id, hatId, StringComparison.OrdinalIgnoreCase));
        if (McSlotHeadImg is not null)
        {
            var hasHat = hatDef is not null;
            McSlotHeadImg.Source = LoadCachedAsset(hasHat ? $"shop/{hatDef!.IconFile}" : "fishing/tackle_slot_head.png");
            McSlotHeadImg.Opacity = hasHat ? 1.0 : 0.78;
            McSlotHeadBorder.ToolTip = hasHat ? $"头部穿戴：{hatDef!.Label}（点击切换/摘下）" : "头饰穿搭槽（空 · 点下方行囊里的头饰立即戴上）";
        }

        if (McSlotRodImg is not null)
        {
            McSlotRodImg.Source = LoadCachedAsset(eqRod.IconRelPath);
            McSlotRodImg.Opacity = 1.0;
            McSlotRodBorder.ToolTip = $"主手鱼竿：{eqRod.Name}\n{eqRod.Description}（点击轮换）";
        }

        var eqLine = VillageStoreCatalog.FindGear(farm.EquippedFishingLine);
        if (McSlotLineImg is not null)
        {
            McSlotLineImg.Source = LoadCachedAsset(eqLine is not null ? eqLine.IconRelPath : "fishing/tackle_slot_line.png");
            McSlotLineImg.Opacity = eqLine is not null ? 1.0 : 0.78;
            McSlotLineBorder.ToolTip = eqLine is not null ? $"浮漂线组：{eqLine.Name}\n{eqLine.Description}（点击卸下）" : "浮漂线组槽（空 · 可在行囊装备或去村口杂货铺购买）";
        }

        var eqAux = VillageStoreCatalog.FindGear(farm.EquippedFishingAux);
        if (McSlotAuxImg is not null)
        {
            McSlotAuxImg.Source = LoadCachedAsset(eqAux is not null ? eqAux.IconRelPath : "fishing/tackle_slot_aux.png");
            McSlotAuxImg.Opacity = eqAux is not null ? 1.0 : 0.78;
            McSlotAuxBorder.ToolTip = eqAux is not null ? $"鱼护/抄网：{eqAux.Name}\n{eqAux.Description}（点击卸下）" : "鱼护/抄网槽（空 · 可在行囊装备或去村口杂货铺购买）";
        }

        var eqBait = VillageStoreCatalog.FindBait(farm.EquippedFishingBait);
        var baitQty = FarmState.GetCount(farm.BaitInventory, eqBait.Id);
        if (McSlotBaitImg is not null)
        {
            var hasBait = baitQty > 0;
            McSlotBaitImg.Source = LoadCachedAsset(hasBait ? eqBait.IconRelPath : "fishing/tackle_slot_bait.png");
            McSlotBaitImg.Opacity = hasBait ? 1.0 : 0.78;
            McSlotBaitCount.Text = hasBait ? baitQty.ToString() : "0";
            McSlotBaitBorder.ToolTip = hasBait
                ? $"随身饵盒：{eqBait.Name} ×{baitQty}\n主攻：{eqBait.TargetHint}（点击轮换）"
                : "随身饵盒（空 · 去村口老林叔杂货铺可免费补面团饵）";
        }

        // 3. Loadout stats & encyclopedia progress
        var weather = _owner.GetCurrentWeatherKind();
        var stats = RiverFishCatalog.ComputeLoadoutStats(farm, phase, weather, _coopFishingVisitorId);
        if (McStatsSummaryText is not null)
        {
            var phaseName = phase switch
            {
                DayTimePhase.Morning => "清晨",
                DayTimePhase.Dusk => "黄昏",
                DayTimePhase.Night => "夜晚",
                _ => "白天"
            };
            McStatsSummaryText.Text = $"{stats.SummaryText}\n实景时段：{phaseName} · 已解锁纯河鱼图鉴 {farm.FishMaxWeightRecords.Count}/{RiverFishCatalog.All.Length} 种";
        }

        // 4. Co-op Neighbor Picker (Pure gameplay perks!)
        if (McCoopWrap is not null)
        {
            McCoopWrap.Children.Clear();
            McCoopWrap.Children.Add(BuildTackleCoopChip(null, "独自垂钓", "安静独享清溪湖光山色"));
            foreach (var c in RiverFishCatalog.CoopPartners)
                McCoopWrap.Children.Add(BuildTackleCoopChip(c.VisitorId, c.Name, $"{c.Name}同钓：{c.PerkTitle}"));
        }

        // 5. Warm Cedar Compartment Tray (all owned gear, baits & headwear!)
        McBagWrap.Children.Clear();
        var slotsAdded = 0;

        foreach (var gearId in farm.OwnedFishingGear)
        {
            var g = VillageStoreCatalog.FindGear(gearId);
            if (g is null) continue;
            var equipped = string.Equals(farm.EquippedFishingRod, g.Id, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(farm.EquippedFishingLine, g.Id, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(farm.EquippedFishingAux, g.Id, StringComparison.OrdinalIgnoreCase);
            var captured = g;
            McBagWrap.Children.Add(BuildTackleBagSlot(g.IconRelPath, "", equipped, $"{g.Name}\n{g.Description}\n（点击立即装备）", () =>
            {
                if (captured.Slot == FishingGearSlot.Rod) farm.EquippedFishingRod = captured.Id;
                else if (captured.Slot == FishingGearSlot.Line) farm.EquippedFishingLine = captured.Id;
                else farm.EquippedFishingAux = captured.Id;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                RebuildMcFishingEquipUi();
                if (_inLakeMode) SyncLakeVisuals(forceBackdrop: false);
            }));
            slotsAdded++;
        }

        foreach (var b in VillageStoreCatalog.Baits)
        {
            var cnt = FarmState.GetCount(farm.BaitInventory, b.Id);
            if (cnt <= 0) continue;
            var equipped = string.Equals(farm.EquippedFishingBait, b.Id, StringComparison.OrdinalIgnoreCase);
            var capturedId = b.Id;
            McBagWrap.Children.Add(BuildTackleBagSlot(b.IconRelPath, cnt.ToString(), equipped, $"{b.Name} ×{cnt}\n主攻：{b.TargetHint}\n（点击装入随身饵盒）", () =>
            {
                farm.EquippedFishingBait = capturedId;
                _owner.Stats.Save();
                _owner.PlayRoomUiSfx("sfx_pet");
                RebuildMcFishingEquipUi();
                if (_inLakeMode) SyncLakeVisuals(forceBackdrop: false);
            }));
            slotsAdded++;
        }

        foreach (var accId in _owner.Stats.OwnedAccessories)
        {
            var item = Accessories.All.FirstOrDefault(x => string.Equals(x.Id, accId, StringComparison.OrdinalIgnoreCase) && x.Id != "none");
            if (item is null) continue;
            var equipped = string.Equals(_owner.Stats.ActiveAccessory, accId, StringComparison.OrdinalIgnoreCase);
            var capAcc = accId;
            McBagWrap.Children.Add(BuildTackleBagSlot($"shop/{item.IconFile}", "", equipped, $"头饰穿搭：{item.Label}（点击戴上/摘下）", () =>
            {
                _owner.Stats.ActiveAccessory = equipped ? "none" : capAcc;
                _owner.Stats.Save();
                _owner.RefreshUiFromRoom();
                _owner.PlayRoomUiSfx("sfx_pet");
                RebuildMcFishingEquipUi();
                if (_inLakeMode) SyncLakeVisuals(forceBackdrop: false);
            }));
            slotsAdded++;
        }

        var totalGridSlots = Math.Max(22, ((slotsAdded + 10) / 11) * 11);
        for (var i = slotsAdded; i < totalGridSlots; i++)
            McBagWrap.Children.Add(BuildTackleBagSlot(null, "", false, "空收纳格（可在村口老林叔杂货铺购入更多渔具、饵料与头饰）", null));
    }

    private Border BuildTackleCoopChip(string? visitorId, string label, string tip)
    {
        var active = string.Equals(_coopFishingVisitorId ?? "", visitorId ?? "", StringComparison.OrdinalIgnoreCase);
        var b = new Border
        {
            Background = MakeBrush(active ? "#4F8A6E" : "#EFE5D0"),
            BorderBrush = MakeBrush(active ? "#34634C" : "#D1BC94"),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(7, 2.5, 7, 2.5),
            Margin = new Thickness(0, 0, 4, 4),
            Cursor = Cursors.Hand,
            ToolTip = tip
        };
        b.Child = new TextBlock
        {
            Text = label,
            FontSize = 9.2,
            FontWeight = active ? FontWeights.Bold : FontWeights.Normal,
            Foreground = MakeBrush(active ? "#FFFFFF" : "#4A3A22")
        };
        b.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            _coopFishingVisitorId = visitorId;
            _owner.PlayRoomUiSfx("sfx_pet");
            RebuildMcFishingEquipUi();
            if (_inLakeMode) SyncLakeVisuals(forceBackdrop: false);
        };
        return b;
    }

    private Border BuildTackleBagSlot(string? iconRel, string countText, bool equipped, string tip, Action? onClick)
    {
        var cell = new Border
        {
            Width = 42, Height = 42,
            Margin = new Thickness(2),
            CornerRadius = new CornerRadius(7),
            Background = MakeBrush(equipped ? "#FFF3CC" : "#E4D6BA"),
            BorderThickness = new Thickness(equipped ? 1.8 : 1.2),
            BorderBrush = MakeBrush(equipped ? "#D99E2B" : "#C2AC84"),
            ToolTip = tip,
            Cursor = onClick is not null ? Cursors.Hand : Cursors.Arrow
        };
        var g = new Grid();
        if (!string.IsNullOrEmpty(iconRel))
        {
            var img = new Image
            {
                Source = LoadCachedAsset(iconRel),
                Width = 28, Height = 28, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            g.Children.Add(img);
        }
        if (!string.IsNullOrEmpty(countText))
        {
            var badge = new Border
            {
                Background = MakeBrush("#CC4A3214"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(3, 0, 3, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 2, 2),
                Child = new TextBlock { Text = countText, FontSize = 8.4, FontWeight = FontWeights.Bold, Foreground = MakeBrush("#FFF8E4") }
            };
            g.Children.Add(badge);
        }
        cell.Child = g;
        if (onClick is not null)
            cell.MouseLeftButtonDown += (_, e) => { e.Handled = true; onClick(); };
        return cell;
    }

    // ==================== 3. Smooth 60fps Animated Pier Fishing State Machine ====================

    private void OnLakeCastQuickClick(object sender, RoutedEventArgs e)
    {
        if (IsBlockedBySleep("在清溪湖垂钓")) return;
        if (_fishingPhase == PierFishingPhase.None || _fishingPhase == PierFishingPhase.Result)
            StartPierFishingSession();
    }

    private void StartPierFishingSession()
    {
        if (IsBlockedBySleep("抛竿垂钓")) return;
        if (!_inLakeMode) SetOutdoorScene(OutdoorScene.Lake);
        if (!_inLakeMode) return;

        EnsureLakeVisualsBuilt();
        SyncLakeVisuals(forceBackdrop: false);

        var farm = _owner.Stats.Farm;
        farm.EnsureInitialized();
        var phase = _owner.GetCurrentDayTimePhase();
        var useGlow = string.Equals(farm.EquippedFishingLine, "line_glow", StringComparison.OrdinalIgnoreCase);

        if (_bobberImg is not null)
            _bobberImg.Source = LoadCachedAsset(useGlow ? "fishing/bobber_glow.png" : "fishing/bobber_red.png");
        if (_bobberGlowEllipse is not null)
            _bobberGlowEllipse.Fill = MakeBrush(useGlow ? "#8868FFA0" : "#66FFE28A");

        HideFishingOverlays();
        _fishingPhase = PierFishingPhase.Casting;
        _fishingStateTimer = 0;
        _fishingNibbleDone = false;
        _fishingHoldInput = false;

        // Cast from exact welded rod tip out across open shimmering water (staying cleanly clear of foreground lily pads!)
        _bobStartX = 433.4; _bobStartY = 169.6;
        _bobTargetX = 486 + Random.Shared.NextDouble() * 164.0;
        _bobTargetY = 190 + Random.Shared.NextDouble() * 54.0;
        _bobX = _bobStartX; _bobY = _bobStartY;

        if (_bobberClipHost is not null)
        {
            Canvas.SetLeft(_bobberClipHost, _bobX - 7);
            Canvas.SetTop(_bobberClipHost, _bobY - 11);
            _bobberClipHost.Visibility = Visibility.Visible;
        }
        if (_bobberWaterRing is not null) _bobberWaterRing.Visibility = Visibility.Collapsed;
        if (_fishingLinePath is not null)
        {
            _fishingLinePath.Visibility = Visibility.Visible;
            UpdatePierLineAndBobberVisuals(phase is DayTimePhase.Dusk or DayTimePhase.Night || useGlow);
        }
        if (_leapingFishImg is not null) _leapingFishImg.Visibility = Visibility.Collapsed;
        if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;

        var loadout = RiverFishCatalog.ComputeLoadoutStats(farm, phase, _owner.GetCurrentWeatherKind(), _coopFishingVisitorId);
        _fishingWaitTarget = Math.Clamp((3.0 + Random.Shared.NextDouble() * 2.8) / (1.0 + loadout.BiteSpeedBonus), 1.3, 5.2);

        UpdateLakePetActionSprite();
        UpdateLakeActionBarUi();
        _owner.PlayRoomUiSfx("sfx_pet");
        var coop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        var partnerMsg = coop is not null ? $"和{coop.Name}并肩坐在清溪湖木栈桥抛出一竿！" : "站在清溪湖木栈桥稳稳抛出一竿！";
        ShowRoomBubble($"{partnerMsg} 静待浮漂沉水后点击湖面或按空格提竿～（右键或点「安全收竿」即可收竿）", 3.2);
    }

    private void StopPierFishing()
    {
        _fishingPhase = PierFishingPhase.None;
        _fishingHoldInput = false;
        _hookedFish = null;
        _rodAngleDeg = 0;
        _pierRodRot.Angle = 0;
        HideFishingOverlays();
        if (_fishingLinePath is not null) _fishingLinePath.Visibility = Visibility.Collapsed;
        if (_bobberClipHost is not null) _bobberClipHost.Visibility = Visibility.Collapsed;
        if (_bobberWaterRing is not null) _bobberWaterRing.Visibility = Visibility.Collapsed;
        if (_bobberGlowEllipse is not null) _bobberGlowEllipse.Visibility = Visibility.Collapsed;
        if (_leapingFishImg is not null) _leapingFishImg.Visibility = Visibility.Collapsed;
        if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;
        UpdateLakePetActionSprite();
        UpdateLakeActionBarUi();
    }

    private void HideFishingOverlays()
    {
        if (FishingFightHud is not null) FishingFightHud.Visibility = Visibility.Collapsed;
        if (FishingResultCard is not null) FishingResultCard.Visibility = Visibility.Collapsed;
    }

    private void SpawnWaterRipple(double cx, double cy, double maxR = 30, double life = 0.78)
    {
        if (LakeFishingCanvas is null) return;
        var phase = _owner.GetCurrentDayTimePhase();
        var stroke = phase switch
        {
            DayTimePhase.Dusk => "#CCFFD8A8",
            DayTimePhase.Night => "#AAB8E6FF",
            _ => "#DDF0FCFF"
        };
        var el = new Ellipse
        {
            Width = 6, Height = 3,
            Stroke = MakeBrush(stroke),
            StrokeThickness = 1.5,
            Fill = Brushes.Transparent,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(el, cx - 3);
        Canvas.SetTop(el, cy - 1.5);
        LakeFishingCanvas.Children.Add(el);
        _waterRipples.Add(new WaterRippleFx { Visual = el, Cx = cx, Cy = cy, Life = life, MaxRadius = maxR });
    }

    private void SpawnLakeParticles(double cx, double cy, Color col, int count = 9, double gravity = 220, double upVy = -90)
    {
        if (LakeFxCanvas is null) return;
        for (var i = 0; i < count; i++)
        {
            var rect = new Rectangle { Width = 5, Height = 5, Fill = new SolidColorBrush(col), IsHitTestVisible = false };
            Canvas.SetLeft(rect, cx);
            Canvas.SetTop(rect, cy);
            LakeFxCanvas.Children.Add(rect);
            _lakeParticles.Add(new LakeFxParticle
            {
                Visual = rect, X = cx, Y = cy,
                Vx = (Random.Shared.NextDouble() * 2 - 1) * 76,
                Vy = upVy - Random.Shared.NextDouble() * 48,
                Gravity = gravity, Life = 0.52 + Random.Shared.NextDouble() * 0.34
            });
        }
    }

    private void OnYardLakeMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (IsBlockedBySleep("在湖边钓鱼")) return;
        if (_fishingPhase == PierFishingPhase.None || _fishingPhase == PierFishingPhase.Result)
        {
            StartPierFishingSession();
            return;
        }
        if (_fishingPhase == PierFishingPhase.Biting)
        {
            BeginFishTensionFight();
            return;
        }
        if (_fishingPhase == PierFishingPhase.Fighting)
        {
            _fishingHoldInput = true;
            return;
        }
        if (_fishingPhase == PierFishingPhase.Waiting)
        {
            ShowRoomBubble("浮漂还在水面上轻轻晃动，再等鱼儿咬钩哦～（右键湖面或点下方「安全收竿」可收竿）", 2.2);
        }
    }

    private void OnYardLakeMouseUp(object sender, MouseButtonEventArgs e)
    {
        _fishingHoldInput = false;
    }

    private void OnFishingContinueClick(object sender, RoutedEventArgs e) => StartPierFishingSession();
    private void OnFishingSwapEquipClick(object sender, RoutedEventArgs e)
    {
        HideFishingOverlays();
        OpenFishingEquipOverlay();
    }
    private void OnFishingExitClick(object sender, RoutedEventArgs e)
    {
        StopPierFishing();
        ShowRoomBubble("已安全收竿，在湖畔吹吹山风歇会儿吧～", 2.4);
    }

    private void BeginFishTensionFight()
    {
        var farm = _owner.Stats.Farm;
        var phase = _owner.GetCurrentDayTimePhase();
        var weather = _owner.GetCurrentWeatherKind();
        var loadout = RiverFishCatalog.ComputeLoadoutStats(farm, phase, weather, _coopFishingVisitorId);

        _hookedFish = RiverFishCatalog.RollRiverFishSpecies(farm, phase, weather, _coopFishingVisitorId);
        _fishingPhase = PierFishingPhase.Fighting;
        _fishingStateTimer = 0;
        _barWidth = loadout.GreenZoneRatio;
        _barPos = Math.Clamp(0.45 - _barWidth * 0.5, 0, 1.0 - _barWidth);
        _barVel = 0;
        _fishPos = 0.45;
        _fishTarget = 0.65;
        _fishDecisionTimer = 0.35;
        _catchProgress = 0.30;
        _fishingHoldInput = false;
        UpdateLakePetActionSprite();

        if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;
        if (FishingFightHud is not null)
        {
            FishingFightHud.Visibility = Visibility.Visible;
            FishingFightTitle.Text = _hookedFish.Rarity switch
            {
                FishRarity.Legendary => "传说河鱼王爆发拉扯！咬牙稳住控线！",
                FishRarity.Scarce => "稀缺大鱼中钩！紧跟绿区节奏！",
                FishRarity.Classic => "有力道的经典河鲜上钩啦！",
                _ => "河鱼上钩了！按住鼠标左键或空格控鱼！"
            };
            FishingFightFishImg.Source = LoadCachedAsset(_hookedFish.IconRelPath);
        }

        SpawnWaterRipple(_bobX, _bobY, 38, 0.78);
        SpawnLakeParticles(_bobX, _bobY, Color.FromRgb(220, 246, 255), 11, gravity: 215, upVy: -98);
        _owner.PlayRoomUiSfx("sfx_pet");

        var coop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        if (coop is not null) ShowRoomBubble($"{coop.Name}：{coop.CheerLine}", 2.6);
    }

    private void CompleteFishCatch()
    {
        if (_hookedFish is null) { StopPierFishing(); return; }
        var phase = _owner.GetCurrentDayTimePhase();
        var weather = _owner.GetCurrentWeatherKind();
        _lastCatchResult = RiverFishCatalog.CommitCatch(_hookedFish, _owner.Stats, phase, weather, _coopFishingVisitorId);
        _owner.Stats.Save();
        _owner.RefreshUiFromRoom();
        UpdateHeaderAndCozyUi();

        if (FishingFightHud is not null) FishingFightHud.Visibility = Visibility.Collapsed;
        if (_bobberClipHost is not null) _bobberClipHost.Visibility = Visibility.Collapsed;
        if (_bobberWaterRing is not null) _bobberWaterRing.Visibility = Visibility.Collapsed;
        if (_bobberGlowEllipse is not null) _bobberGlowEllipse.Visibility = Visibility.Collapsed;
        if (_fishingLinePath is not null) _fishingLinePath.Visibility = Visibility.Collapsed;

        _fishingPhase = PierFishingPhase.Leaping;
        _fishingStateTimer = 0;
        _leapStartX = _bobX;
        _leapStartY = _bobY;
        _leapEndX = 408;
        _leapEndY = 176;
        UpdateLakePetActionSprite();
        if (_leapingFishImg is not null)
        {
            _leapingFishImg.Source = LoadCachedAsset(_lastCatchResult.Def.IconRelPath);
            _leapingFishImg.Visibility = Visibility.Visible;
        }
        SpawnWaterRipple(_bobX, _bobY, 46, 0.88);
        SpawnLakeParticles(_bobX, _bobY, Color.FromRgb(255, 232, 118), 14, gravity: 150, upVy: -125);
        _owner.PlayRoomUiSfx("sfx_coin");
    }

    private void ShowFishingResultBanner()
    {
        _fishingPhase = PierFishingPhase.Result;
        UpdateLakePetActionSprite();
        UpdateLakeActionBarUi();
        if (_leapingFishImg is not null) _leapingFishImg.Visibility = Visibility.Collapsed;
        if (_lastCatchResult is null || FishingResultCard is null) return;

        var res = _lastCatchResult;
        FishingResultImg.Source = LoadCachedAsset(res.Def.IconRelPath);
        var crown = res.Entry.IsRecord ? "👑 新纪录! " : "";
        var newTag = res.IsNewSpecies ? " [图鉴+1]" : "";
        FishingResultName.Text = $"{crown}{res.Def.Name}{newTag}";
        FishingResultRarity.Text = RiverFishCatalog.RarityLabel(res.Def.Rarity);
        FishingResultRarityBadge.Background = MakeBrush(RiverFishCatalog.RarityColorHex(res.Def.Rarity));

        var jin = res.Entry.WeightGrams / 500.0;
        var extra = res.BonusSecondEntry is not null
            ? $"\n大号抄网触发一竿双鱼！额外捞起「{res.BonusSecondEntry.Name}」({res.BonusSecondEntry.WeightGrams / 500.0:F2}斤)！"
            : "";
        FishingResultStats.Text = $"重量：{jin:F2} 斤（{res.Entry.WeightGrams}g）· 体长：{res.Entry.LengthCm:F1} cm\n{res.Def.HabitatNote}（已入联动仓库活鱼鱼护）{extra}";
        FishingResultCard.Visibility = Visibility.Visible;
    }

    private void TickFishingAnimations(double dt)
    {
        _fishingAnimClock += dt;
        _fishingFrameClock += dt;
        var frameRate = _fishingPhase is PierFishingPhase.Casting or PierFishingPhase.Fighting ? 0.11 : 0.22;
        if (_fishingFrameClock >= frameRate)
        {
            _fishingFrameClock = 0;
            _fishingFrameIdx = (_fishingFrameIdx + 1) % 4;
            if (_inLakeMode) UpdateLakePetActionSprite();
        }

        // Gentle breathing on Tackle Box preview pet
        if (_fishingEquipOpen && McPreviewPetScale is not null)
        {
            var breath = 1.0 + Math.Sin(_fishingAnimClock * 3.0) * 0.022;
            McPreviewPetScale.ScaleX = 2.0 - breath;
            McPreviewPetScale.ScaleY = breath;
        }

        if (!_inLakeMode) return;

        // Living Lake Animations: 4-frame shimmering wave overlay, clouds, dock lantern breath & seasonal drifting particles!
        _lakeShimmerClock += dt;
        if (_lakeShimmerClock >= 0.24)
        {
            _lakeShimmerClock = 0;
            _lakeShimmerFrame = (_lakeShimmerFrame + 1) % 4;
            if (_lakeWaterShimmerImg is not null)
                _lakeWaterShimmerImg.Source = LoadCachedAsset($"lake/water_shimmer_{_lakeShimmerFrame}.png");
        }
        for (var i = 0; i < _lakeClouds.Count; i++)
        {
            var (img, x, y, spd) = _lakeClouds[i];
            x += spd * dt;
            if (x > 780) x = -124;
            _lakeClouds[i] = (img, x, y, spd);
            Canvas.SetLeft(img, x);
        }
        if (_lakeDockLanternHalo is not null)
        {
            var lp = _owner.GetCurrentDayTimePhase();
            var lBase = lp == DayTimePhase.Night ? 0.88 : (lp == DayTimePhase.Dusk ? 0.68 : (GetActiveOutdoorSeason() == SeasonKind.Winter ? 0.36 : 0.14));
            _lakeDockLanternHalo.Opacity = Math.Clamp(lBase + Math.Sin(_fishingAnimClock * 2.5) * 0.12, 0.04, 0.96);
        }
        foreach (var pt in _lakeSeasonParticles)
        {
            pt.X += (pt.Vx + Math.Sin(_fishingAnimClock * 1.7 + pt.Phase) * pt.Amp) * dt;
            pt.Y += pt.Vy * dt;
            if (pt.Y > 336) { pt.Y = -10; pt.X = (pt.X + 210) % 760; }
            if (pt.X < -14) pt.X = 768;
            Canvas.SetLeft(pt.Visual, pt.X);
            Canvas.SetTop(pt.Visual, pt.Y);
            if (pt.Rot is not null) pt.Rot.Angle = (pt.Rot.Angle + pt.RotSpeed * dt) % 360.0;
        }

        // Ambient lake shadows & dusk/night fireflies
        foreach (var sh in _lakeShadows)
        {
            sh.X += sh.Vx * dt;
            if (sh.X < 438) { sh.X = 438; sh.Vx = Math.Abs(sh.Vx); }
            else if (sh.X > 710) { sh.X = 710; sh.Vx = -Math.Abs(sh.Vx); }
            Canvas.SetLeft(sh.Visual, sh.X);
            Canvas.SetTop(sh.Visual, sh.Y + Math.Sin(_fishingAnimClock * 1.7 + sh.Phase) * 3.5);
        }
        foreach (var (dot, bx, by, phase) in _lakeFireflies)
        {
            if (dot.Visibility != Visibility.Visible) continue;
            Canvas.SetLeft(dot, bx + Math.Sin(_fishingAnimClock * 1.1 + phase) * 16.0);
            Canvas.SetTop(dot, by + Math.Cos(_fishingAnimClock * 1.4 + phase) * 9.0);
            dot.Opacity = 0.35 + 0.65 * Math.Abs(Math.Sin(_fishingAnimClock * 2.2 + phase));
        }

        // True 2.5D perspective flat elliptical ripples (3.4:1 foreshortening matching lake plane!)
        for (var i = _waterRipples.Count - 1; i >= 0; i--)
        {
            var rp = _waterRipples[i];
            rp.Age += dt;
            if (rp.Age >= rp.Life)
            {
                LakeFishingCanvas?.Children.Remove(rp.Visual);
                _waterRipples.RemoveAt(i);
                continue;
            }
            var t = rp.Age / rp.Life;
            var r = 4.0 + rp.MaxRadius * t;
            rp.Visual.Width = r * 2.0;
            rp.Visual.Height = r * 0.56;
            rp.Visual.Opacity = Math.Max(0, (1.0 - t) * 0.82);
            Canvas.SetLeft(rp.Visual, rp.Cx - r);
            Canvas.SetTop(rp.Visual, rp.Cy - r * 0.28);
        }
        for (var i = _lakeParticles.Count - 1; i >= 0; i--)
        {
            var pt = _lakeParticles[i];
            pt.Age += dt;
            if (pt.Age >= pt.Life)
            {
                LakeFxCanvas?.Children.Remove(pt.Visual);
                _lakeParticles.RemoveAt(i);
                continue;
            }
            pt.Vy += pt.Gravity * dt;
            pt.X += pt.Vx * dt;
            pt.Y += pt.Vy * dt;
            Canvas.SetLeft(pt.Visual, pt.X);
            Canvas.SetTop(pt.Visual, pt.Y);
            pt.Visual.Opacity = Math.Max(0, 1.0 - pt.Age / pt.Life);
        }

        // Sync backdrop if time phase or season shifts while fishing
        SyncLakeVisuals(forceBackdrop: false);

        // Animate seated co-op fishing neighbor (synchronized bob + live curved fishing line & floating mini-bobber!)
        var activeCoop = RiverFishCatalog.FindCoop(_coopFishingVisitorId);
        if (activeCoop is not null && _pierNeighborImg is not null && _pierNeighborImg.Visibility == Visibility.Visible)
        {
            _neighborAnimClock += dt;
            var nbPeriod = _fishingPhase is PierFishingPhase.Biting or PierFishingPhase.Fighting or PierFishingPhase.Leaping ? 0.24 : 0.72;
            if (_neighborAnimClock >= nbPeriod)
            {
                _neighborAnimClock = 0;
                _neighborAnimFrame = 1 - _neighborAnimFrame;
                var nf = LoadCachedAsset($"fishing/nb_fish_{activeCoop.VisitorId}_{_neighborAnimFrame}.png");
                if (nf is not null) _pierNeighborImg.Source = nf;
            }
            UpdateNeighborFishingLine(activeCoop.VisitorId);
        }

        if (_fishingPhase == PierFishingPhase.None) return;

        _fishingStateTimer += dt;
        var dayPhase = _owner.GetCurrentDayTimePhase();
        var showNightGlow = dayPhase is DayTimePhase.Dusk or DayTimePhase.Night
                            || string.Equals(_owner.Stats.Farm.EquippedFishingLine, "line_glow", StringComparison.OrdinalIgnoreCase);

        if (_fishingPhase == PierFishingPhase.Casting)
        {
            const double castDur = 0.64;
            var t = Math.Clamp(_fishingStateTimer / castDur, 0, 1);
            var ease = 1.0 - Math.Pow(1.0 - t, 2.2);
            _rodAngleDeg = t < 0.35 ? -30.0 * (t / 0.35) : (-30.0 + 40.0 * ((t - 0.35) / 0.65));
            _bobX = _bobStartX + (_bobTargetX - _bobStartX) * ease;
            _bobY = _bobStartY + (_bobTargetY - _bobStartY) * ease - Math.Sin(t * Math.PI) * 66.0;
            _lineSagPx = 12.0 + Math.Sin(t * Math.PI) * 26.0;

            if (t >= 1.0)
            {
                _fishingPhase = PierFishingPhase.Waiting;
                _fishingStateTimer = 0;
                _rodAngleDeg = 4.0;
                UpdateLakePetActionSprite();
                SpawnWaterRipple(_bobX, _bobY, 30, 0.78);
                SpawnLakeParticles(_bobX, _bobY, Color.FromRgb(186, 232, 255), 8, gravity: 210, upVy: -72);
            }
        }
        else if (_fishingPhase == PierFishingPhase.Waiting)
        {
            _rodAngleDeg = 4.0 + Math.Sin(_fishingAnimClock * 1.8) * 1.8;
            _bobX = _bobTargetX + Math.Sin(_fishingAnimClock * 1.4) * 1.8;
            _bobY = _bobTargetY + Math.Sin(_fishingAnimClock * 3.1) * 2.4;
            _lineSagPx = 24.0 + Math.Sin(_fishingAnimClock * 2.0) * 3.2;

            if (!_fishingNibbleDone && _fishingStateTimer >= _fishingWaitTarget * 0.68)
            {
                _fishingNibbleDone = true;
                SpawnWaterRipple(_bobX, _bobY, 22, 0.62);
                _bobY += 5.0;
            }
            if (_fishingStateTimer >= _fishingWaitTarget)
            {
                _fishingPhase = PierFishingPhase.Biting;
                _fishingStateTimer = 0;
                SpawnWaterRipple(_bobX, _bobY, 36, 0.80);
                SpawnLakeParticles(_bobX, _bobY, Color.FromRgb(210, 244, 255), 11, gravity: 220, upVy: -90);
                _owner.PlayRoomUiSfx("sfx_pet");
                if (_biteCueBadge is not null)
                {
                    Canvas.SetLeft(_biteCueBadge, Math.Clamp(_bobX - 96, 360, 560));
                    Canvas.SetTop(_biteCueBadge, Math.Max(14, _bobY - 48));
                    _biteCueBadge.Visibility = Visibility.Visible;
                }
            }
        }
        else if (_fishingPhase == PierFishingPhase.Biting)
        {
            _rodAngleDeg = 16.0 + Math.Sin(_fishingAnimClock * 36.0) * 4.5;
            _bobX = _bobTargetX + Math.Sin(_fishingAnimClock * 42.0) * 3.2;
            _bobY = _bobTargetY + 9.0 + Math.Cos(_fishingAnimClock * 32.0) * 2.5;
            _lineSagPx = 4.0;

            if (_fishingStateTimer >= 2.0)
            {
                _fishingPhase = PierFishingPhase.Waiting;
                _fishingStateTimer = 0;
                _fishingNibbleDone = false;
                _fishingWaitTarget = 2.6 + Random.Shared.NextDouble() * 2.0;
                if (_biteCueBadge is not null) _biteCueBadge.Visibility = Visibility.Collapsed;
                ShowRoomBubble("鱼儿轻啄一口游开啦，浮漂仍在湖中，静候下一口！", 2.4);
            }
        }
        else if (_fishingPhase == PierFishingPhase.Fighting && _hookedFish is not null)
        {
            _fishDecisionTimer -= dt;
            if (_fishDecisionTimer <= 0)
            {
                (_fishDecisionTimer, var maxJump) = _hookedFish.FightStyle switch
                {
                    FishFightStyle.FrenziedKing => (0.34 + Random.Shared.NextDouble() * 0.42, 0.72),
                    FishFightStyle.Darter       => (0.45 + Random.Shared.NextDouble() * 0.50, 0.58),
                    FishFightStyle.HeavyPull    => (0.72 + Random.Shared.NextDouble() * 0.65, 0.46),
                    _                           => (0.85 + Random.Shared.NextDouble() * 0.70, 0.34)
                };
                _fishTarget = Math.Clamp(_fishPos + (Random.Shared.NextDouble() * 2.0 - 1.0) * maxJump, 0.06, 0.94);
            }
            var fishSpeed = _hookedFish.FightStyle switch
            {
                FishFightStyle.FrenziedKing => 1.55,
                FishFightStyle.Darter       => 1.25,
                FishFightStyle.HeavyPull    => 0.92,
                _                           => 0.68
            };
            _fishPos += (_fishTarget - _fishPos) * Math.Min(1.0, dt * fishSpeed * 3.4);

            var accel = _fishingHoldInput ? 2.65 : -2.25;
            _barVel = Math.Clamp(_barVel + accel * dt, -1.35, 1.35);
            _barPos += _barVel * dt;
            var maxBar = Math.Max(0.05, 1.0 - _barWidth);
            if (_barPos <= 0) { _barPos = 0; if (_barVel < 0) _barVel = -_barVel * 0.25; }
            else if (_barPos >= maxBar) { _barPos = maxBar; if (_barVel > 0) _barVel = -_barVel * 0.25; }

            var inGreen = _fishPos >= _barPos - 0.02 && _fishPos <= _barPos + _barWidth + 0.02;
            var gainRate = _hookedFish.Rarity switch
            {
                FishRarity.Legendary => 0.22,
                FishRarity.Scarce    => 0.26,
                FishRarity.Classic   => 0.30,
                _                    => 0.35
            };
            var drainRate = _hookedFish.Rarity == FishRarity.Legendary ? 0.16 : 0.12;
            _catchProgress = Math.Clamp(_catchProgress + (inGreen ? gainRate : -drainRate) * dt, 0.0, 1.0);

            _rodAngleDeg = -20.0 + (_fishingHoldInput ? -10.0 : 4.0) + Math.Sin(_fishingAnimClock * 26.0) * 3.8;
            _bobX = _bobTargetX + (_fishPos - 0.5) * 90.0;
            _bobY = _bobTargetY + Math.Sin(_fishingAnimClock * 18.0) * 6.0;
            _lineSagPx = inGreen ? -5.0 : 4.0;

            _fightSplashClock += dt;
            if (_fightSplashClock >= 0.20)
            {
                _fightSplashClock = 0;
                SpawnWaterRipple(_bobX, _bobY, 28, 0.58);
                SpawnLakeParticles(_bobX, _bobY, Color.FromRgb(226, 248, 255), 6, gravity: 215, upVy: -85);
            }

            const double trackW = 266.0;
            if (FishingGreenZone is not null && FishingFishMarker is not null && FishingProgressFill is not null)
            {
                FishingGreenZone.Width = Math.Max(34, trackW * _barWidth);
                Canvas.SetLeft(FishingGreenZone, _barPos * trackW);
                FishingGreenZone.Background = MakeBrush(inGreen ? "#CC5ED96A" : "#99D99B4E");
                Canvas.SetLeft(FishingFishMarker, Math.Clamp(_fishPos * trackW - 14, 0, trackW - 28));
                FishingProgressFill.Width = trackW * _catchProgress;
            }

            if (_catchProgress >= 1.0) { CompleteFishCatch(); return; }
            if (_catchProgress <= 0.0)
            {
                if (FishingFightHud is not null) FishingFightHud.Visibility = Visibility.Collapsed;
                _fishingPhase = PierFishingPhase.Waiting;
                _fishingStateTimer = 0;
                _fishingNibbleDone = false;
                _fishingWaitTarget = 2.8;
                UpdateLakePetActionSprite();
                ShowRoomBubble($"哎呀，力气好大的「{_hookedFish.Name}」挣脱跑掉啦！升级鱼竿/PE线组能扩大控鱼绿区哦～", 3.4);
                _hookedFish = null;
                return;
            }
        }
        else if (_fishingPhase == PierFishingPhase.Leaping)
        {
            const double leapDur = 0.88;
            var t = Math.Clamp(_fishingStateTimer / leapDur, 0, 1);
            var fx = _leapStartX + (_leapEndX - _leapStartX) * t;
            var fy = _leapStartY + (_leapEndY - _leapStartY) * t - Math.Sin(t * Math.PI) * 108.0;
            if (_leapingFishImg is not null)
            {
                Canvas.SetLeft(_leapingFishImg, fx - 34);
                Canvas.SetTop(_leapingFishImg, fy - 20);
                _leapingFishRot.Angle = -35.0 + t * 70.0;
            }
            _rodAngleDeg = -22.0 * (1.0 - t);
            if (t >= 1.0) { ShowFishingResultBanner(); return; }
        }

        UpdatePierLineAndBobberVisuals(showNightGlow);
    }

    internal void AdvanceFishingForRenderTest(double seconds)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(seconds / 0.05));
        var dt = seconds / steps;
        for (var i = 0; i < steps; i++) TickFishingAnimations(dt);
    }

    private void UpdatePierLineAndBobberVisuals(bool showNightGlow)
    {
        _pierRodRot.Angle = _rodAngleDeg;
        var inWater = _fishingPhase is PierFishingPhase.Waiting or PierFishingPhase.Biting or PierFishingPhase.Fighting;
        if (_bobberClipHost is not null && _bobberClipHost.Visibility == Visibility.Visible)
        {
            Canvas.SetLeft(_bobberClipHost, _bobX - 7.0);
            Canvas.SetTop(_bobberClipHost, _bobY - 10.5);
            if (_bobberWaterRing is not null)
            {
                _bobberWaterRing.Visibility = inWater ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(_bobberWaterRing, _bobX - 9.0);
                Canvas.SetTop(_bobberWaterRing, _bobY - 1.5);
            }
            if (_bobberGlowEllipse is not null)
            {
                _bobberGlowEllipse.Visibility = showNightGlow && inWater ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(_bobberGlowEllipse, _bobX - 15.0);
                Canvas.SetTop(_bobberGlowEllipse, _bobY - 4.5);
                _bobberGlowEllipse.Opacity = 0.40 + 0.30 * Math.Abs(Math.Sin(_fishingAnimClock * 3.5));
            }
        }
        if (_fishingLineFig is not null && _fishingLineSeg is not null && _fishingLinePath is not null && _fishingLinePath.Visibility == Visibility.Visible)
        {
            // SUB-PIXEL EXACT 0.0px ROD-TIP WELDING!
            // _lakePetHost is 94x105 wrapping 179x200 (zero letterbox margin: scaleX = 94/179, scaleY = 105/200) at (330, 123)!
            const double petLeft = 330.0, petTop = 123.0;
            const double scX = 94.0 / 179.0, scY = 105.0 / 200.0;
            var (localTipX, localTipY) = _fishingPhase switch
            {
                PierFishingPhase.Casting  => (new[] { (126.0, 26.0), (148.0, 24.0), (166.0, 36.0), (174.0, 58.0) })[_fishingFrameIdx],
                PierFishingPhase.Fighting => (168.0, 48.0 + (new[] { 0.0, 4.0, -2.0, 6.0 })[_fishingFrameIdx]),
                _                         => (174.0, 62.0 + (new[] { 0.0, 0.0, -2.0, 0.0 })[_fishingFrameIdx])
            };
            var tipX = petLeft + localTipX * scX;
            var tipY = petTop + localTipY * scY;

            _fishingLineFig.StartPoint = new Point(tipX, tipY);
            _fishingLineSeg.Point1 = new Point((tipX + _bobX) * 0.5, (tipY + _bobY) * 0.5 + _lineSagPx);
            _fishingLineSeg.Point2 = new Point(_bobX, _bobY - 8.5);
        }
    }
}
