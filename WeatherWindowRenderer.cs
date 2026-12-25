using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPet;

internal sealed class WeatherWindowRenderer
{
    public const int LogicalW = 37;
    public const int LogicalH = 28;

    private const int GlassX0 = 4;
    private const int GlassX1 = 32;
    private const int GlassY0 = 3;
    private const int GlassY1 = 22;

    private struct CloudParticle
    {
        public double X, Y, Speed;
        public int HalfW, Layer;
    }

    private struct RainParticle
    {
        public double X, Y, Speed;
        public int Length;
        public bool FarLayer;
    }

    private struct SnowParticle
    {
        public double X, Y, Speed, DriftSpeed, SwayAmp, SwayFreq, Phase;
        public bool Bright;
    }

    private struct SplashParticle
    {
        public int X;
        public double Remaining;
    }

    private readonly WriteableBitmap _bitmap;
    private readonly byte[] _pixels = new byte[LogicalW * LogicalH * 4];
    private readonly CloudParticle[] _clouds;
    private readonly RainParticle[] _rain;
    private readonly SnowParticle[] _snow;
    private readonly SplashParticle[] _splashes = new SplashParticle[8];
    private int _splashCursor;
    private double _clock;

    public BitmapSource Bitmap => _bitmap;
    public bool FireworksActive { get; set; }
    public double PrimaryCloudX => _clouds[0].X;
    public double PrimaryRainY => _rain[0].Y;
    public double PrimarySnowY => _snow[0].Y;
    public int RenderCount { get; private set; }

    private static readonly (int X, int Y, double Freq, double Phase)[] Stars =
    {
        (22, 6, 2.2, 0.3), (28, 8, 2.7, 1.5), (25, 12, 1.9, 2.8),
        (16, 14, 2.5, 4.1), (7, 14, 2.1, 5.2), (29, 15, 2.9, 0.9),
        (19, 5, 1.7, 3.6)
    };

    public WeatherWindowRenderer()
    {
        _bitmap = new WriteableBitmap(LogicalW, LogicalH, 96, 96, PixelFormats.Bgra32, null);

        // Staggered clouds at varied altitudes & speeds that drift continuously left -> right & exit completely!
        _clouds = new[]
        {
            new CloudParticle { X = 10.0, Y = 8.0,  Speed = 2.8, HalfW = 5, Layer = 1 },
            new CloudParticle { X = 26.0, Y = 12.0, Speed = 1.9, HalfW = 4, Layer = 0 },
            new CloudParticle { X = -2.0, Y = 6.5,  Speed = 3.5, HalfW = 6, Layer = 1 },
            new CloudParticle { X = 18.0, Y = 10.0, Speed = 2.3, HalfW = 4, Layer = 0 }
        };

        var rng = new Random(20261217);
        _rain = new RainParticle[22];
        for (var i = 0; i < _rain.Length; i++)
        {
            var far = i % 3 == 0;
            _rain[i] = new RainParticle
            {
                X = GlassX0 + rng.NextDouble() * (GlassX1 - GlassX0 + 1),
                Y = GlassY0 + rng.NextDouble() * (GlassY1 - GlassY0 + 1),
                Speed = far ? (18.0 + rng.NextDouble() * 6.0) : (26.0 + rng.NextDouble() * 10.0),
                Length = far ? 2 : 3,
                FarLayer = far
            };
        }

        _snow = new SnowParticle[26];
        for (var i = 0; i < _snow.Length; i++)
        {
            var bright = i % 2 == 0;
            _snow[i] = new SnowParticle
            {
                X = GlassX0 + rng.NextDouble() * (GlassX1 - GlassX0 + 1),
                Y = GlassY0 + rng.NextDouble() * (GlassY1 - GlassY0 + 1),
                Speed = bright ? (5.2 + rng.NextDouble() * 3.8) : (3.2 + rng.NextDouble() * 2.4),
                DriftSpeed = bright ? (1.8 + rng.NextDouble() * 1.4) : (1.0 + rng.NextDouble() * 1.0),
                SwayAmp = 1.1 + rng.NextDouble() * 1.5,
                SwayFreq = 1.1 + rng.NextDouble() * 1.3,
                Phase = rng.NextDouble() * Math.PI * 2.0,
                Bright = bright
            };
        }

        UpdateAndRender(0, DayTimePhase.Day, WeatherKind.Clear);
    }

    public void UpdateAndRender(double dt, DayTimePhase phase, WeatherKind weather)
    {
        var step = Math.Clamp(dt, 0.0, 0.25);
        _clock += step;

        // 1. Continuous one-way cloud flow: drift steadily rightward, exit off-right, re-enter from off-left!
        for (var i = 0; i < _clouds.Length; i++)
        {
            var c = _clouds[i];
            c.X += c.Speed * step;
            if (c.X - c.HalfW > GlassX1 + 3.0)
                c.X = GlassX0 - c.HalfW - 3.5;
            _clouds[i] = c;
        }

        // 2. Continuous full-pane slanted rainfall + windowsill splashes
        for (var i = 0; i < _splashes.Length; i++)
        {
            if (_splashes[i].Remaining > 0)
                _splashes[i].Remaining = Math.Max(0, _splashes[i].Remaining - step);
        }

        if (weather == WeatherKind.Rain)
        {
            const double spanW = GlassX1 - GlassX0 + 4.0;
            for (var i = 0; i < _rain.Length; i++)
            {
                var r = _rain[i];
                r.Y += r.Speed * step;
                r.X -= r.Speed * 0.36 * step; // crisp wind-slanted rainfall angle
                if (r.X < GlassX0 - 2.0) r.X += spanW;
                if (r.Y >= GlassY1 + 0.6)
                {
                    if (!r.FarLayer)
                    {
                        var sx = Math.Clamp((int)Math.Round(r.X), GlassX0, GlassX1);
                        _splashes[_splashCursor] = new SplashParticle { X = sx, Remaining = 0.16 };
                        _splashCursor = (_splashCursor + 1) % _splashes.Length;
                    }
                    r.Y = GlassY0 + 1.5 + ((r.Y - (GlassY1 + 0.6)) % 2.5);
                    r.X = GlassX0 + ((r.X - GlassX0 + 9.3 + i * 1.7) % (GlassX1 - GlassX0 + 1));
                }
                _rain[i] = r;
            }
        }

        // 3. Continuous full-pane drifting snow (gentle fall + steady breeze + sinusoidal flutter)
        if (weather == WeatherKind.Snow)
        {
            const double spanW = GlassX1 - GlassX0 + 2.0;
            for (var i = 0; i < _snow.Length; i++)
            {
                var s = _snow[i];
                s.Y += s.Speed * step;
                s.X += s.DriftSpeed * step;
                if (s.X > GlassX1 + 1.0) s.X -= spanW;
                if (s.Y >= GlassY1 + 0.6)
                {
                    s.Y = GlassY0 + ((s.Y - (GlassY1 + 0.6)) % 1.5);
                    s.X = GlassX0 + ((s.X - GlassX0 + 4.9) % (GlassX1 - GlassX0 + 1));
                }
                _snow[i] = s;
            }
        }

        RenderPixels(phase, weather);
        _bitmap.WritePixels(new Int32Rect(0, 0, LogicalW, LogicalH), _pixels, LogicalW * 4, 0);
        RenderCount++;
    }

    private void Clear() => Array.Clear(_pixels, 0, _pixels.Length);

    private void SetPx(int x, int y, byte r, byte g, byte b, byte a = 255)
    {
        if (x < 0 || x >= LogicalW || y < 0 || y >= LogicalH) return;
        var idx = (y * LogicalW + x) * 4;
        _pixels[idx] = b;
        _pixels[idx + 1] = g;
        _pixels[idx + 2] = r;
        _pixels[idx + 3] = a;
    }

    private void SetGlassPx(int x, int y, byte r, byte g, byte b)
    {
        if (x < GlassX0 || x > GlassX1 || y < GlassY0 || y > GlassY1) return;
        SetPx(x, y, r, g, b, 255);
    }

    private static (byte R, byte G, byte B) LerpRgb((byte R, byte G, byte B) c0, (byte R, byte G, byte B) c1, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return (
            (byte)Math.Round(c0.R + (c1.R - c0.R) * t),
            (byte)Math.Round(c0.G + (c1.G - c0.G) * t),
            (byte)Math.Round(c0.B + (c1.B - c0.B) * t));
    }

    private static (byte R, byte G, byte B) DimForWeather((byte R, byte G, byte B) c, WeatherKind w) => w switch
    {
        WeatherKind.Cloudy => LerpRgb(c, (132, 146, 164), 0.30),
        WeatherKind.Rain   => LerpRgb(c, (76, 92, 118), 0.48),
        WeatherKind.Snow   => LerpRgb(c, (156, 178, 204), 0.36),
        _ => c
    };

    private void DrawCloud(double cx, double cy, int halfW, (byte R, byte G, byte B) topC, (byte R, byte G, byte B) botC)
    {
        var minX = (int)Math.Floor(cx - halfW);
        var maxX = (int)Math.Ceiling(cx + halfW);
        var minY = (int)Math.Floor(cy - 2);
        var maxY = (int)Math.Ceiling(cy + 1);

        for (var y = minY; y <= maxY; y++)
        {
            var dy = y - cy;
            for (var x = minX; x <= maxX; x++)
            {
                var dx = x - cx;
                // Natural bumpy pixel cloud silhouette (two overlapping puffs!)
                var inMain = (dx / (halfW + 0.5)) * (dx / (halfW + 0.5)) + (dy / 1.9) * (dy / 1.9) <= 1.0;
                var inPuff = ((dx + halfW * 0.25) / (halfW * 0.55 + 0.4)) * ((dx + halfW * 0.25) / (halfW * 0.55 + 0.4))
                             + ((dy + 0.8) / 1.6) * ((dy + 0.8) / 1.6) <= 1.0;
                if (inMain || inPuff)
                {
                    var col = dy <= 0 ? topC : botC;
                    SetGlassPx(x, y, col.R, col.G, col.B);
                }
            }
        }
    }

    private void RenderPixels(DayTimePhase phase, WeatherKind weather)
    {
        Clear();

        var (cTop, cMid, cBot) = phase switch
        {
            DayTimePhase.Morning => ((R: (byte)124, G: (byte)178, B: (byte)232), (R: (byte)242, G: (byte)198, B: (byte)178), (R: (byte)255, G: (byte)224, B: (byte)174)),
            DayTimePhase.Day     => ((R: (byte)82,  G: (byte)166, B: (byte)238), (R: (byte)132, G: (byte)204, B: (byte)248), (R: (byte)188, G: (byte)232, B: (byte)255)),
            DayTimePhase.Dusk    => ((R: (byte)78,  G: (byte)68,  B: (byte)134), (R: (byte)198, G: (byte)108, B: (byte)128), (R: (byte)248, G: (byte)172, B: (byte)108)),
            _                    => ((R: (byte)20,  G: (byte)28,  B: (byte)66),  (R: (byte)32,  G: (byte)46,  B: (byte)96),  (R: (byte)48,  G: (byte)68,  B: (byte)124))
        };

        // 1. Sky gradient
        for (var y = GlassY0; y <= GlassY1; y++)
        {
            var t = (y - GlassY0) / (double)(GlassY1 - GlassY0);
            var sky = t < 0.5 ? LerpRgb(cTop, cMid, t * 2.0) : LerpRgb(cMid, cBot, (t - 0.5) * 2.0);
            sky = DimForWeather(sky, weather);
            for (var x = GlassX0; x <= GlassX1; x++)
                SetPx(x, y, sky.R, sky.G, sky.B);
        }

        // 2. Distant rolling hills
        var hill = weather == WeatherKind.Snow
            ? (phase == DayTimePhase.Night ? (R: (byte)106, G: (byte)128, B: (byte)164) : (R: (byte)196, G: (byte)214, B: (byte)232))
            : phase switch
            {
                DayTimePhase.Night => (R: (byte)26,  G: (byte)36,  B: (byte)68),
                DayTimePhase.Dusk  => (R: (byte)96,  G: (byte)74,  B: (byte)96),
                _                  => (R: (byte)112, G: (byte)158, B: (byte)134)
            };
        for (var x = GlassX0; x <= GlassX1; x++)
        {
            var h = 20 + (int)Math.Round(Math.Sin(x * 0.28) * 1.4);
            for (var y = h; y <= GlassY1; y++)
                SetGlassPx(x, y, hill.R, hill.G, hill.B);
        }

        // 3. Celestial body
        if (weather is WeatherKind.Clear or WeatherKind.Cloudy)
        {
            if (phase == DayTimePhase.Night)
            {
                for (var dy = -3; dy <= 3; dy++)
                {
                    for (var dx = -3; dx <= 3; dx++)
                    {
                        if (dx * dx + dy * dy <= 9 && (dx - 2) * (dx - 2) + (dy + 1) * (dy + 1) > 6)
                        {
                            if (dx < 0) SetGlassPx(10 + dx, 8 + dy, 255, 246, 184);
                            else SetGlassPx(10 + dx, 8 + dy, 224, 214, 152);
                        }
                    }
                }
                foreach (var st in Stars)
                {
                    var bright = Math.Sin(_clock * st.Freq + st.Phase) > 0.0;
                    if (bright) SetGlassPx(st.X, st.Y, 255, 252, 214);
                    else SetGlassPx(st.X, st.Y, 162, 184, 228);
                }
            }
            else
            {
                var (scx, scy) = phase == DayTimePhase.Morning ? (26, 12) : (phase == DayTimePhase.Day ? (11, 8) : (12, 15));
                var sunC = phase == DayTimePhase.Day ? (R: (byte)255, G: (byte)246, B: (byte)168) : (R: (byte)255, G: (byte)212, B: (byte)118);
                for (var dy = -3; dy <= 3; dy++)
                    for (var dx = -3; dx <= 3; dx++)
                        if (dx * dx + dy * dy <= 7)
                            SetGlassPx(scx + dx, scy + dy, sunC.R, sunC.G, sunC.B);

                if (weather == WeatherKind.Clear)
                {
                    var rayDist = Math.Sin(_clock * 2.4) > 0 ? 4 : 3;
                    SetGlassPx(scx - rayDist, scy, 255, 234, 148);
                    SetGlassPx(scx + rayDist, scy, 255, 234, 148);
                    SetGlassPx(scx, scy - rayDist, 255, 234, 148);
                    SetGlassPx(scx, scy + rayDist, 255, 234, 148);
                }
            }
        }

        // 4. Continuously flowing clouds, diagonal rainfall, and drifting snow!
        if (weather == WeatherKind.Clear && phase is DayTimePhase.Morning or DayTimePhase.Day)
        {
            DrawCloud(_clouds[0].X, 9.0, 4, (255, 255, 255), (228, 240, 252));
            DrawCloud(_clouds[1].X, 13.5, 3, (250, 254, 255), (222, 236, 248));
        }
        else if (weather == WeatherKind.Cloudy)
        {
            var ct0 = phase != DayTimePhase.Night ? (R: (byte)222, G: (byte)230, B: (byte)240) : (R: (byte)96,  G: (byte)112, B: (byte)146);
            var cb0 = phase != DayTimePhase.Night ? (R: (byte)184, G: (byte)198, B: (byte)216) : (R: (byte)70,  G: (byte)84,  B: (byte)116);
            var ct1 = phase != DayTimePhase.Night ? (R: (byte)246, G: (byte)248, B: (byte)254) : (R: (byte)120, G: (byte)136, B: (byte)172);
            var cb1 = phase != DayTimePhase.Night ? (R: (byte)204, G: (byte)216, B: (byte)232) : (R: (byte)86,  G: (byte)100, B: (byte)136);
            for (var layer = 0; layer <= 1; layer++)
                for (var i = 0; i < _clouds.Length; i++)
                    if (_clouds[i].Layer == layer)
                        DrawCloud(_clouds[i].X, _clouds[i].Y, _clouds[i].HalfW, layer == 0 ? ct0 : ct1, layer == 0 ? cb0 : cb1);
        }
        else if (weather == WeatherKind.Rain)
        {
            var ct = phase != DayTimePhase.Night ? (R: (byte)138, G: (byte)152, B: (byte)174) : (R: (byte)72, G: (byte)84, B: (byte)114);
            var cb = phase != DayTimePhase.Night ? (R: (byte)104, G: (byte)118, B: (byte)142) : (R: (byte)52, G: (byte)62, B: (byte)88);
            for (var i = 0; i < _clouds.Length; i++)
                DrawCloud(_clouds[i].X, 5.2 + (i % 2) * 1.1, _clouds[i].HalfW + 1, ct, cb);

            foreach (var r in _rain)
            {
                var rx = (int)Math.Round(r.X);
                var ry = (int)Math.Round(r.Y);
                if (r.FarLayer)
                {
                    SetGlassPx(rx, ry, 134, 186, 224);
                    SetGlassPx(rx - 1, ry + 1, 108, 158, 198);
                }
                else
                {
                    SetGlassPx(rx, ry, 224, 246, 255);
                    SetGlassPx(rx - 1, ry + 1, 174, 226, 255);
                    if (r.Length >= 3) SetGlassPx(rx - 1, ry + 2, 132, 194, 238);
                }
            }
            foreach (var sp in _splashes)
            {
                if (sp.Remaining > 0)
                {
                    SetGlassPx(sp.X, GlassY1, 228, 248, 255);
                    SetGlassPx(sp.X - 1, GlassY1 - 1, 172, 226, 255);
                    SetGlassPx(sp.X + 1, GlassY1 - 1, 172, 226, 255);
                }
            }
        }
        else if (weather == WeatherKind.Snow)
        {
            var ct = phase != DayTimePhase.Night ? (R: (byte)218, G: (byte)228, B: (byte)242) : (R: (byte)102, G: (byte)118, B: (byte)152);
            var cb = phase != DayTimePhase.Night ? (R: (byte)186, G: (byte)202, B: (byte)222) : (R: (byte)76,  G: (byte)92,  B: (byte)124);
            for (var i = 0; i < _clouds.Length; i++)
                DrawCloud(_clouds[i].X, 5.2 + (i % 2) * 1.0, _clouds[i].HalfW + 1, ct, cb);

            const double spanW = GlassX1 - GlassX0 + 1.0;
            foreach (var s in _snow)
            {
                var rawX = s.X + Math.Sin(_clock * s.SwayFreq + s.Phase) * s.SwayAmp;
                var wrappedX = GlassX0 + (((rawX - GlassX0) % spanW) + spanW) % spanW;
                var fx = (int)Math.Round(wrappedX);
                var fy = (int)Math.Round(s.Y);
                if (s.Bright) SetGlassPx(fx, fy, 255, 255, 255);
                else SetGlassPx(fx, fy, 206, 224, 246);
            }
        }

        // 4.5 v0.90.0 Festive Pixel Fireworks bursting outside the window (New Year / Public Beta Celebration!)
        if (FireworksActive)
        {
            DrawPixelFireworkBurst(11, 8,  (_clock * 0.85) % 1.0, (255, 224, 96),  (255, 130, 86));
            DrawPixelFireworkBurst(26, 9,  (_clock * 0.85 + 0.34) % 1.0, (255, 128, 186), (255, 232, 166));
            DrawPixelFireworkBurst(18, 6,  (_clock * 0.85 + 0.67) % 1.0, (112, 236, 255), (186, 255, 160));
        }

        // 5. Foreground Wooden Window Muntins, Curtains, Frame & Chunky Sill
        const byte oR = 68, oG = 46, oB = 36;
        const byte w1R = 214, w1G = 158, w1B = 98;
        const byte w2R = 176, w2G = 120, w2B = 68;
        const byte w3R = 134, w3G = 86,  w3B = 48;

        for (var y = GlassY0; y <= GlassY1; y++)
        {
            SetPx(18, y, w2R, w2G, w2B);
            SetPx(19, y, w3R, w3G, w3B);
        }
        for (var x = GlassX0; x <= GlassX1; x++)
        {
            SetPx(x, 12, w1R, w1G, w1B);
            SetPx(x, 13, w3R, w3G, w3B);
        }

        for (var y = 3; y < 13; y++)
        {
            var cw = Math.Max(1, 4 - (y - 3) / 3);
            for (var dx = 0; dx < cw; dx++)
            {
                var light = dx < cw - 1;
                SetPx(4 + dx, y, light ? (byte)248 : (byte)224, light ? (byte)232 : (byte)198, light ? (byte)204 : (byte)164);
                SetPx(32 - dx, y, light ? (byte)248 : (byte)224, light ? (byte)232 : (byte)198, light ? (byte)204 : (byte)164);
            }
        }

        for (var x = 2; x <= 34; x++)
        {
            SetPx(x, 1, oR, oG, oB); SetPx(x, 2, w1R, w1G, w1B); SetPx(x, 3, w3R, w3G, w3B);
        }
        for (var y = 1; y <= 23; y++)
        {
            SetPx(2, y, oR, oG, oB); SetPx(3, y, w2R, w2G, w2B);
            SetPx(34, y, oR, oG, oB); SetPx(33, y, w3R, w3G, w3B);
        }

        for (var x = 1; x <= 35; x++)
        {
            SetPx(x, 23, oR, oG, oB); SetPx(x, 24, w1R, w1G, w1B);
            SetPx(x, 25, w2R, w2G, w2B); SetPx(x, 26, w3R, w3G, w3B); SetPx(x, 27, oR, oG, oB);
        }
        SetPx(1, 24, oR, oG, oB); SetPx(1, 25, oR, oG, oB); SetPx(1, 26, oR, oG, oB);
        SetPx(35, 24, oR, oG, oB); SetPx(35, 25, oR, oG, oB); SetPx(35, 26, oR, oG, oB);

        if (weather == WeatherKind.Snow)
        {
            for (var x = 3; x <= 33; x++)
            {
                if (x % 5 != 0)
                {
                    SetPx(x, 23, 248, 252, 255);
                    if (x % 3 == 0) SetPx(x, 22, 232, 244, 255);
                }
            }
        }
    }

    private void DrawPixelFireworkBurst(int cx, int cy, double phase, (byte R, byte G, byte B) coreC, (byte R, byte G, byte B) sparkC)
    {
        if (phase < 0.15)
        {
            // Rising golden spark trail
            var ry = cy + (int)Math.Round((0.15 - phase) * 52.0);
            SetGlassPx(cx, ry, 255, 244, 186);
            return;
        }
        var t = (phase - 0.15) / 0.85;
        var rad = 1.0 + t * 5.2;
        if (t < 0.72) SetGlassPx(cx, cy, coreC.R, coreC.G, coreC.B);
        var col = t < 0.45 ? coreC : sparkC;
        for (var a = 0; a < 8; a++)
        {
            var ang = a * Math.PI / 4.0;
            var px = cx + (int)Math.Round(Math.Cos(ang) * rad);
            var py = cy + (int)Math.Round(Math.Sin(ang) * rad + t * t * 1.8);
            SetGlassPx(px, py, col.R, col.G, col.B);
        }
    }
}
