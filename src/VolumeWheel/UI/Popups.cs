using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VolumeWheel.Core;

namespace VolumeWheel.UI
{
    /// <summary>Меню по правой кнопке на значке в трее.</summary>
    internal sealed class MenuWindow : PremiumWindow
    {
        public MenuWindow(App app)
        {
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            var list = new StackPanel { Margin = new Thickness(8), Width = 250 };
            list.Children.Add(Item(Glyphs.Sound, "Открыть панель", () => app.ShowFlyout()));
            list.Children.Add(Item(Glyphs.Settings, "Настройки", () => app.ShowSettings()));
            var toggle = Ui.Toggle(Settings.Current.Enabled, on => app.SetEnabled(on));
            var row = new Grid { Margin = new Thickness(10, 6, 8, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var g = Ui.Glyph(Glyphs.Wheel, 15); g.HorizontalAlignment = HorizontalAlignment.Left;
            row.Children.Add(g);
            var t = Ui.Text("Колесо мыши", 13); Grid.SetColumn(t, 1); row.Children.Add(t);
            Grid.SetColumn(toggle, 2); row.Children.Add(toggle);
            list.Children.Add(row);
            list.Children.Add(Item(Glyphs.Refresh, app.Update != null ? $"Обновить до {app.Update.Version}" : "Проверить обновления", () => app.CheckUpdates(true)));
            list.Children.Add(Ui.Divider());
            list.Children.Add(Item(Glyphs.Power, "Выход", () => app.Quit()));
            Body = list;
            Deactivated += (s, e) => Close();
        }

        Button Item(char glyph, string text, Action act)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var gl = Ui.Glyph(glyph, 15); gl.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(gl);
            var t = Ui.Text(text, 13); Grid.SetColumn(t, 1); g.Children.Add(t);
            var b = new Button { Content = g, Style = Ui.Res<Style>("RowBtn") };
            b.Click += (s, e) => { Close(); act(); };
            return b;
        }

        public void ShowAtCursor()
        {
            Opacity = 0;
            Show();
            Native.GetCursorPos(out var p);
            var hmon = Native.MonitorFromPoint(p, Native.MONITOR_DEFAULTTONEAREST);
            PlacePhysical(hmon, (w, pw, ph, sc) =>
            {
                int pad = (int)(ShadowPad * sc);
                int x = p.X - pad, y = p.Y - ph + pad;
                if (x + pw - pad > w.Right) x = p.X - pw + pad;
                if (y < w.Top) y = p.Y - pad;
                return (x, y);
            });
            Activate();
            Native.SetForegroundWindow(Handle);
            Ui.FadeIn(this, 120);
        }
    }

    /// <summary>Уведомление в правом нижнем углу (обновление, первый запуск).</summary>
    internal sealed class Toast : PremiumWindow
    {
        readonly DispatcherTimer timer = new DispatcherTimer();

        public Toast(string title, string text, int seconds, params (string label, bool primary, Action act)[] buttons)
        {
            Topmost = true;
            ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            var grid = new Grid { Margin = new Thickness(18), Width = 340 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var logo = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(11), Background = Ui.B("GoldGrad"), VerticalAlignment = VerticalAlignment.Top };
            logo.Child = new TextBlock { Text = Glyphs.Sound.ToString(), FontFamily = Ui.IconFont, FontSize = 17, Foreground = new SolidColorBrush(Color.FromRgb(0x17, 0x13, 0x0B)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(logo);
            var right = new StackPanel();
            Grid.SetColumn(right, 1);
            var head = new Grid();
            head.Children.Add(Ui.Text(title, 14, "Text", FontWeights.SemiBold));
            var close = new Button { Content = Glyphs.Close.ToString(), Style = Ui.Res<Style>("IconBtn"), Width = 26, Height = 26, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, -4, -6, 0) };
            close.Click += (s, e) => Close();
            head.Children.Add(close);
            right.Children.Add(head);
            var body = Ui.Wrap(text, 12.5, "Text2");
            body.Margin = new Thickness(0, 4, 0, 0);
            right.Children.Add(body);
            if (buttons.Length > 0)
            {
                var bp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
                foreach (var (label, primary, act) in buttons)
                {
                    var a = act;
                    var b = Ui.Button(label, () => { Close(); a?.Invoke(); }, primary);
                    b.Margin = new Thickness(0, 0, 8, 0);
                    b.Padding = new Thickness(14, 7, 14, 7);
                    bp.Children.Add(b);
                }
                right.Children.Add(bp);
            }
            grid.Children.Add(right);
            Body = grid;
            if (seconds > 0)
            {
                timer.Interval = TimeSpan.FromSeconds(seconds);
                timer.Tick += (s, e) => { if (!IsMouseOver) { timer.Stop(); Close(); } };
                timer.Start();
            }
            Closed += (s, e) => timer.Stop();
        }

        public void Pop()
        {
            Opacity = 0;
            Show();
            var hmon = Native.MonitorFromPoint(new Native.POINT(0, 0), 1 /* PRIMARY */);
            PlacePhysical(hmon, (w, pw, ph, sc) => (w.Right - pw + (int)((ShadowPad - 14) * sc), w.Bottom - ph + (int)((ShadowPad - 14) * sc)));
            Ui.FadeIn(this, 200);
        }
    }
}
