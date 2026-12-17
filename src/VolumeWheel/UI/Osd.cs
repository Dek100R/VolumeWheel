using System;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using VolumeWheel.Core;

namespace VolumeWheel.UI
{
    /// <summary>Рисует индикатор громкости в выбранном скине.</summary>
    internal sealed class OsdVisual : FrameworkElement
    {
        Skin skin = Skins.All[0];
        public Skin Skin { get => skin; set { skin = value; InvalidateMeasure(); InvalidateVisual(); } }
        public double Level;
        public bool Muted;
        public string Device;
        public int? Battery;
        public bool ShowDevice = true;

        public void Refresh() => InvalidateVisual();

        Size BaseSize()
        {
            switch (skin.Layout)
            {
                case SkinLayout.Ring: return new Size(176, 176);
                case SkinLayout.Vertical: return new Size(78, 252);
                case SkinLayout.Line: return new Size(300, 46);
                default: return new Size(348, HasDeviceLine ? 88 : 72);
            }
        }

        bool HasDeviceLine => ShowDevice && !string.IsNullOrEmpty(Device);

        protected override Size MeasureOverride(Size available) => BaseSize();

        static readonly Typeface Face = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface FaceSemi = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Typeface FaceLight = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Light, FontStretches.Normal);

        double Ppd => VisualTreeHelper.GetDpi(this).PixelsPerDip;

        FormattedText T(string s, double size, Color c, Typeface f, double maxW = 0)
        {
            var ft = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, size, new SolidColorBrush(c), Ppd);
            if (maxW > 0) { ft.MaxTextWidth = Math.Max(1, maxW); ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis; }
            return ft;
        }

        static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

        protected override void OnRender(DrawingContext dc)
        {
            var sz = BaseSize();
            double W = sz.Width, H = sz.Height, R = Math.Min(skin.Radius, Math.Min(W, H) / 2);
            var rect = new Rect(0, 0, W, H);
            var bg = new LinearGradientBrush(skin.Bg1, skin.Bg2, new Point(0, 0), new Point(0, 1));
            dc.DrawRoundedRectangle(bg, new Pen(new SolidColorBrush(skin.Border), 1), new Rect(0.5, 0.5, W - 1, H - 1), R, R);
            // стеклянный блик сверху
            dc.PushClip(new RectangleGeometry(rect, R, R));
            var hl = new LinearGradientBrush(Color.FromArgb((byte)(skin.Light ? 90 : 20), 255, 255, 255), Color.FromArgb(0, 255, 255, 255), new Point(0, 0), new Point(0, 1));
            dc.DrawRectangle(hl, null, new Rect(0, 0, W, H * 0.55));
            dc.Pop();

            double level = Math.Max(0, Math.Min(1, Level));
            switch (skin.Layout)
            {
                case SkinLayout.Ring: DrawRing(dc, W, H, level); break;
                case SkinLayout.Vertical: DrawVertical(dc, W, H, level); break;
                case SkinLayout.Line: DrawLine(dc, W, H, level); break;
                default: DrawBar(dc, W, H, level); break;
            }
        }

        Brush AccentH(double x1, double x2) =>
            new LinearGradientBrush(skin.A1, skin.A2, new Point(x1, 0), new Point(x2, 0)) { MappingMode = BrushMappingMode.Absolute };

        void Icon(DrawingContext dc, char g, double size, Color c, Point center)
        {
            var ft = Glyphs.Icon(g, size, new SolidColorBrush(c), Ppd);
            dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
        }

        void Bar(DrawingContext dc, double x1, double x2, double y, double h, double level, bool knob)
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(skin.Track), null, new Rect(x1, y - h / 2, x2 - x1, h), h / 2, h / 2);
            double w = (x2 - x1) * level;
            if (w < 0.5) return;
            Brush fill = Muted ? (Brush)new SolidColorBrush(A(skin.Fg2, 110)) : AccentH(x1, x2);
            dc.DrawRoundedRectangle(fill, null, new Rect(x1, y - h / 2, Math.Max(h, w), h), h / 2, h / 2);
            if (knob && !Muted)
            {
                double r = h + 1.5;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), null, new Point(x1 + w, y + 1), r + 1.5, r + 1.5);
                dc.DrawEllipse(new SolidColorBrush(skin.Light ? Colors.White : skin.Fg), new Pen(new SolidColorBrush(A(skin.A2, 200)), 1), new Point(x1 + w, y), r, r);
            }
        }

        string Pct(double level) => Math.Round(level * 100).ToString(CultureInfo.InvariantCulture);

        void DrawBar(DrawingContext dc, double W, double H, double level)
        {
            const double pad = 22;
            Icon(dc, Glyphs.Volume(level, Muted), 22, Muted ? skin.Fg2 : skin.Fg, new Point(pad + 11, HasDeviceLine ? H - 30 : H / 2));
            double x1 = pad + 22 + 18, x2 = W - pad - 50;
            double barY = H / 2;
            if (HasDeviceLine)
            {
                barY = H - 30;
                double nameW = x2 - x1 - (Battery.HasValue ? 56 : 0);
                var name = T(Device, 12, skin.Fg2, Face, nameW);
                dc.DrawText(name, new Point(x1, 15));
                if (Battery.HasValue)
                {
                    var bt = T(Battery.Value + "%", 12, Battery.Value <= 20 ? Color.FromRgb(0xE8, 0x70, 0x7A) : skin.Fg2, Face);
                    dc.DrawText(bt, new Point(x2 - bt.Width, 15));
                    var g = Glyphs.Icon(Glyphs.Battery(Battery.Value), 14, new SolidColorBrush(skin.Fg2), Ppd);
                    dc.DrawText(g, new Point(x2 - bt.Width - g.Width - 4, 15 + (bt.Height - g.Height) / 2));
                }
            }
            Bar(dc, x1, x2, barY, 6, level, true);
            var p = T(Pct(level), 21, Muted ? skin.Fg2 : skin.Fg, FaceSemi);
            dc.DrawText(p, new Point(W - pad - p.Width, barY - p.Height / 2));
        }

        static Point OnCircle(double cx, double cy, double r, double deg)
        {
            double a = deg * Math.PI / 180;
            return new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a));
        }

        static Geometry Arc(double cx, double cy, double r, double start, double sweep)
        {
            sweep = Math.Min(sweep, 359.9);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(OnCircle(cx, cy, r, start), false, false);
                c.ArcTo(OnCircle(cx, cy, r, start + sweep), new Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        void DrawRing(DrawingContext dc, double W, double H, double level)
        {
            double cx = W / 2, cy = H / 2 - 6, r = 56, th = 8;
            var track = new Pen(new SolidColorBrush(skin.Track), th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, track, Arc(cx, cy, r, 135, 270));
            if (level > 0.003)
            {
                Brush b = Muted ? (Brush)new SolidColorBrush(A(skin.Fg2, 110))
                    : new LinearGradientBrush(skin.A1, skin.A2, new Point(0, 0), new Point(1, 1));
                dc.DrawGeometry(null, new Pen(b, th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Arc(cx, cy, r, 135, 270 * level));
            }
            var p = T(Pct(level), 36, Muted ? skin.Fg2 : skin.Fg, FaceLight);
            dc.DrawText(p, new Point(cx - p.Width / 2, cy - p.Height / 2 + 2));
            Icon(dc, Glyphs.Volume(level, Muted), 15, skin.Fg2, new Point(cx, cy - 30));
            if (HasDeviceLine)
            {
                string label = Device + (Battery.HasValue ? "  ·  " + Battery.Value + "%" : "");
                var d = T(label, 11, skin.Fg2, Face, W - 36);
                dc.DrawText(d, new Point(cx - Math.Min(d.Width, W - 36) / 2, H - 26));
            }
        }

        void DrawVertical(DrawingContext dc, double W, double H, double level)
        {
            double tw = 44, tx = (W - tw) / 2, ty = 48, tb = H - (W - tw) / 2, th = tb - ty;
            var trackRect = new Rect(tx, ty, tw, th);
            dc.DrawRoundedRectangle(new SolidColorBrush(skin.Track), null, trackRect, tw / 2, tw / 2);
            double fh = th * level;
            if (fh > 0.5)
            {
                dc.PushClip(new RectangleGeometry(trackRect, tw / 2, tw / 2));
                Brush b = Muted ? (Brush)new SolidColorBrush(A(skin.Fg2, 110))
                    : new LinearGradientBrush(skin.A1, skin.A2, new Point(0, 0), new Point(0, 1));
                dc.DrawRectangle(b, null, new Rect(tx, tb - fh, tw, fh));
                dc.Pop();
            }
            var p = T(Pct(level), 16, Muted ? skin.Fg2 : skin.Fg, FaceSemi);
            dc.DrawText(p, new Point(W / 2 - p.Width / 2, 24 - p.Height / 2 + 2));
            bool onFill = level > 0.16 && !Muted;
            Icon(dc, Glyphs.Volume(level, Muted), 17, onFill ? Color.FromRgb(0x17, 0x13, 0x0B) : skin.Fg, new Point(W / 2, tb - tw / 2));
        }

        void DrawLine(DrawingContext dc, double W, double H, double level)
        {
            Icon(dc, Glyphs.Volume(level, Muted), 15, Muted ? skin.Fg2 : skin.Fg, new Point(26, H / 2));
            double x1 = 48, x2 = W - 58;
            Bar(dc, x1, x2, H / 2, 4, level, false);
            var p = T(Pct(level), 13.5, Muted ? skin.Fg2 : skin.Fg, FaceSemi);
            dc.DrawText(p, new Point(W - 22 - p.Width, H / 2 - p.Height / 2));
        }
    }

    /// <summary>Всплывающее окно-индикатор: сквозь него проходят клики, плавно появляется и гаснет.</summary>
    internal sealed class OsdWindow : Window
    {
        const double Pad = 30;
        readonly OsdVisual vis = new OsdVisual();
        readonly DispatcherTimer hideTimer = new DispatcherTimer();
        double target;
        bool animating;
        int gen;
        IntPtr hmon;
        Native.POINT? cursor;

        public OsdWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            Content = new System.Windows.Controls.Grid { Margin = new Thickness(Pad), Children = { vis } };
            SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(Place), DispatcherPriority.Render);
            hideTimer.Tick += (s, e) => { hideTimer.Stop(); FadeOut(); };
        }

        public void ShowLevel(double level, bool muted, string device, int? battery, IntPtr monitor, Native.POINT? at)
        {
            var s = Settings.Current;
            var skin = Skins.Get(s.Skin);
            vis.Skin = skin;
            vis.Muted = muted;
            vis.Device = device;
            vis.Battery = battery;
            vis.ShowDevice = s.OsdShowDevice;
            double sc = s.OsdScale / 100.0;
            vis.LayoutTransform = Math.Abs(sc - 1) < 0.01 ? Transform.Identity : new ScaleTransform(sc, sc);
            vis.Effect = skin.Glow.HasValue
                ? new DropShadowEffect { Color = skin.Glow.Value, BlurRadius = 34, ShadowDepth = 0, Opacity = 0.55 }
                : new DropShadowEffect { Color = Colors.Black, BlurRadius = 28, ShadowDepth = 5, Direction = 270, Opacity = skin.Light ? 0.28 : 0.6 };
            hmon = monitor;
            cursor = at;
            target = level;
            gen++;

            if (!IsVisible)
            {
                vis.Level = level;
                Opacity = 0;
                Show();
            }
            StartAnimating();
            vis.Refresh();
            Place();
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(110)));
            hideTimer.Stop();
            hideTimer.Interval = TimeSpan.FromMilliseconds(s.OsdTimeoutMs);
            hideTimer.Start();
        }

        void StartAnimating()
        {
            if (animating) return;
            animating = true;
            CompositionTarget.Rendering += OnFrame;
        }

        void OnFrame(object sender, EventArgs e)
        {
            double d = target - vis.Level;
            if (Math.Abs(d) < 0.002) { vis.Level = target; animating = false; CompositionTarget.Rendering -= OnFrame; }
            else vis.Level += d * 0.32;
            vis.Refresh();
        }

        void Place()
        {
            if (!IsVisible || hmon == IntPtr.Zero) return;
            UpdateLayout();
            double sc = Native.DpiScaleOf(hmon);
            int pw = (int)Math.Ceiling(ActualWidth * sc), ph = (int)Math.Ceiling(ActualHeight * sc);
            var w = Native.MonitorInfo(hmon).rcWork;
            int inset = (int)(Pad * sc), gap = (int)(22 * sc);
            int x = w.Left + (w.Width - pw) / 2, y;
            switch (Settings.Current.OsdPosition)
            {
                case "top": y = w.Top + gap - inset; break;
                case "center": y = w.Top + (w.Height - ph) / 2; break;
                case "cursor":
                    if (cursor.HasValue)
                    {
                        x = cursor.Value.X - pw / 2;
                        y = cursor.Value.Y - ph + inset - (int)(18 * sc);
                        x = Math.Max(w.Left - inset, Math.Min(x, w.Right - pw + inset));
                        y = Math.Max(w.Top - inset, Math.Min(y, w.Bottom - ph + inset));
                    }
                    else y = w.Bottom - ph - gap + inset;
                    break;
                default: y = w.Bottom - ph - gap + inset; break;
            }
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        void FadeOut()
        {
            int g = gen;
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            a.Completed += (s, e) => { if (g == gen) Hide(); };
            BeginAnimation(OpacityProperty, a);
        }
    }
}
