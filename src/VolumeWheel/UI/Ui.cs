using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using VolumeWheel.Core;

namespace VolumeWheel.UI
{
    /// <summary>Небольшие фабрики элементов интерфейса в едином стиле.</summary>
    internal static class Ui
    {
        public static T Res<T>(string key) where T : class => (T)Application.Current.FindResource(key);
        public static Brush B(string key) => Res<Brush>(key);
        public static FontFamily IconFont => Res<FontFamily>("IconFont");
        public static FontFamily Font => Res<FontFamily>("UiFont");

        public static TextBlock Text(string s, double size = 13, string brush = "Text", FontWeight? weight = null)
        {
            return new TextBlock
            {
                Text = s, FontSize = size, Foreground = B(brush), FontWeight = weight ?? FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static TextBlock Wrap(string s, double size = 12.5, string brush = "Text2")
        {
            var t = Text(s, size, brush);
            t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
            return t;
        }

        public static TextBlock Caps(string s) => new TextBlock
        {
            Text = s.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = B("Text3"),
            Margin = new Thickness(4, 14, 0, 6),
        };

        public static TextBlock Glyph(char g, double size = 16, string brush = "Text2") => new TextBlock
        {
            Text = g.ToString(), FontFamily = IconFont, FontSize = size, Foreground = B(brush),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
        };

        public static Button Button(string text, Action click, bool primary = false)
        {
            var b = new Button { Content = text, Style = Res<Style>(primary ? "BtnPrimary" : "Btn") };
            b.Click += (s, e) => click();
            return b;
        }

        public static Button IconButton(char g, string tip, Action click, double size = 15)
        {
            var b = new Button { Content = g.ToString(), Style = Res<Style>("IconBtn"), ToolTip = tip, FontSize = size };
            b.Click += (s, e) => click();
            return b;
        }

        public static CheckBox Toggle(bool value, Action<bool> changed)
        {
            var c = new CheckBox { IsChecked = value, Style = Res<Style>("Toggle") };
            c.Checked += (s, e) => changed(true);
            c.Unchecked += (s, e) => changed(false);
            return c;
        }

        public static Slider Slider(double value, Action<double> changed)
        {
            var s = new Slider { Style = Res<Style>("Slider"), Value = value };
            s.ValueChanged += (o, e) => changed(e.NewValue);
            return s;
        }

        /// <summary>Выбор одного варианта из нескольких «таблетками».</summary>
        public static WrapPanel Segments<T>(IEnumerable<(T value, string label)> items, T selected, Action<T> pick)
        {
            var panel = new WrapPanel();
            var group = Guid.NewGuid().ToString();
            foreach (var (v, label) in items)
            {
                var r = new RadioButton { Content = label, GroupName = group, Style = Res<Style>("Segment"), IsChecked = Equals(v, selected) };
                var val = v;
                r.Checked += (s, e) => pick(val);
                panel.Children.Add(r);
            }
            return panel;
        }

        public static Border Card(UIElement child, double pad = 16) => new Border
        {
            Background = B("CardGrad"), BorderBrush = B("Stroke"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(pad), Child = child, Margin = new Thickness(0, 0, 0, 10),
        };

        /// <summary>Строка настройки: заголовок, пояснение, элемент справа.</summary>
        public static Grid Row(string title, string desc, UIElement control, bool controlBelow = false)
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            left.Children.Add(Text(title, 13.5, "Text", FontWeights.Medium));
            if (!string.IsNullOrEmpty(desc)) { var d = Wrap(desc, 12, "Text3"); d.Margin = new Thickness(0, 2, 0, 0); left.Children.Add(d); }
            g.Children.Add(left);
            if (controlBelow)
            {
                g.RowDefinitions.Add(new RowDefinition());
                g.RowDefinitions.Add(new RowDefinition());
                Grid.SetColumnSpan(left, 2);
                var fe = (FrameworkElement)control;
                fe.Margin = new Thickness(0, 10, 0, 0);
                Grid.SetRow(fe, 1); Grid.SetColumnSpan(fe, 2);
                g.Children.Add(fe);
            }
            else
            {
                Grid.SetColumn(control, 1);
                g.Children.Add(control);
            }
            return g;
        }

        public static Border Divider() => new Border { Height = 1, Background = B("Stroke"), Margin = new Thickness(0, 6, 0, 6) };

        public static StackPanel HStack(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) p.Children.Add(i);
            return p;
        }

        /// <summary>Значок заряда: «▮ 80%», красный при низком заряде.</summary>
        public static StackPanel BatteryBadge(int percent, double size = 12)
        {
            string brush = percent <= 20 ? "Danger" : "Text2";
            var g = Glyph(Glyphs.Battery(percent), size + 2, brush);
            g.Margin = new Thickness(0, 0, 4, 0);
            var t = Text(percent + "%", size, brush);
            var p = HStack(g, t);
            p.VerticalAlignment = VerticalAlignment.Center;
            p.ToolTip = "Заряд: " + percent + "%";
            return p;
        }

        public static void FadeIn(UIElement e, double ms = 160)
        {
            e.Opacity = 0;
            e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase() });
        }
    }

    /// <summary>Окно без рамки: тёмная подложка со скруглением и мягкой тенью.</summary>
    internal class PremiumWindow : Window
    {
        protected const double ShadowPad = 22;
        protected readonly Border Frame;
        public IntPtr Handle => new WindowInteropHelper(this).Handle;

        public PremiumWindow(bool toolWindow = true)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = !toolWindow;
            FontFamily = Ui.Font;
            Foreground = Ui.B("Text");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            UseLayoutRounding = true;
            Frame = new Border
            {
                Background = Ui.B("WindowGrad"), BorderBrush = new SolidColorBrush(Color.FromRgb(0x2C, 0x30, 0x3B)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Margin = new Thickness(ShadowPad),
                Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 6, Direction = 270, Opacity = 0.55, Color = Colors.Black },
            };
            Content = Frame;
            SourceInitialized += (s, e) => { if (toolWindow) Native.MakeToolWindow(Handle); };
        }

        protected UIElement Body { get => Frame.Child; set => Frame.Child = value; }

        /// <summary>Поставить окно в физических пикселях монитора (с учётом его масштаба).</summary>
        protected void PlacePhysical(IntPtr hmon, Func<Native.RECT, int, int, double, (int x, int y)> calc)
        {
            UpdateLayout();
            double sc = Native.DpiScaleOf(hmon);
            int pw = (int)Math.Ceiling(ActualWidth * sc), ph = (int)Math.Ceiling(ActualHeight * sc);
            var work = Native.MonitorInfo(hmon).rcWork;
            var (x, y) = calc(work, pw, ph, sc);
            x = Math.Max(work.Left - (int)(ShadowPad * sc), Math.Min(x, work.Right - pw + (int)(ShadowPad * sc)));
            y = Math.Max(work.Top - (int)(ShadowPad * sc), Math.Min(y, work.Bottom - ph + (int)(ShadowPad * sc)));
            Native.SetWindowPos(Handle, Topmost ? Native.HWND_TOPMOST : IntPtr.Zero, x, y, 0, 0,
                Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | (Topmost ? 0 : Native.SWP_NOZORDER));
        }

        /// <summary>Перетаскивание окна за указанный элемент.</summary>
        protected void DragBy(UIElement e)
        {
            e.MouseLeftButtonDown += (s, a) => { if (a.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
        }
    }
}
