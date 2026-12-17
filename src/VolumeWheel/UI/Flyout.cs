using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VolumeWheel.Core;

namespace VolumeWheel.UI
{
    /// <summary>Панель у трея: громкость, устройства (с зарядом), громкость программ.</summary>
    internal sealed class FlyoutWindow : PremiumWindow
    {
        readonly App app;
        readonly DispatcherTimer live = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        Slider master;
        TextBlock pct, muteGlyph;
        Button muteBtn;
        bool syncing;
        public DateTime HiddenAt = DateTime.MinValue;
        static readonly Dictionary<string, ImageSource> IconCache = new Dictionary<string, ImageSource>();

        public FlyoutWindow(App app)
        {
            this.app = app;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            live.Tick += (s, e) => SyncMaster();
            Deactivated += (s, e) => { HiddenAt = DateTime.Now; live.Stop(); Hide(); };
        }

        public void Rebuild()
        {
            var root = new StackPanel { Width = 360, Margin = new Thickness(16, 16, 16, 12) };
            root.Children.Add(Header());
            root.Children.Add(Hero());

            var scroll = new StackPanel();
            var outs = app.Outputs();
            if (outs.Count > 0)
            {
                scroll.Children.Add(Ui.Caps("Устройства вывода"));
                foreach (var d in outs) scroll.Children.Add(DeviceRow(d));
            }
            var others = app.BtDevices.Where(b => !outs.Any(o => o.ContainerId == b.Container)).ToList();
            if (others.Count > 0)
            {
                scroll.Children.Add(Ui.Caps("Bluetooth"));
                foreach (var b in others) scroll.Children.Add(BtRow(b));
            }
            var apps = app.Apps();
            if (apps.Count > 0)
            {
                scroll.Children.Add(Ui.Caps("Программы"));
                foreach (var a in apps) scroll.Children.Add(AppRow(a));
            }
            var hmon = Native.CursorMonitor();
            double maxH = Native.MonitorInfo(hmon).rcWork.Height / Native.DpiScaleOf(hmon) - 330;
            root.Children.Add(new ScrollViewer
            {
                Content = scroll, MaxHeight = Math.Max(160, maxH), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(-4, 0, -8, 0), Padding = new Thickness(4, 0, 8, 0),
            });
            root.Children.Add(Footer());
            Body = root;
            SyncMaster();
        }

        UIElement Header()
        {
            var g = new Grid { Margin = new Thickness(2, 0, 0, 12) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var logo = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = Ui.B("GoldGrad"), Margin = new Thickness(0, 0, 10, 0) };
            logo.Child = new TextBlock { Text = Glyphs.Sound.ToString(), FontFamily = Ui.IconFont, FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(0x17, 0x13, 0x0B)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(logo);
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(Ui.Text("Volume Wheel", 13.5, "Text", FontWeights.SemiBold));
            titles.Children.Add(Ui.Text(Settings.Current.Enabled ? "Колесо мыши управляет громкостью" : "Колесо мыши выключено", 11.5, "Text3"));
            Grid.SetColumn(titles, 1); g.Children.Add(titles);
            var tg = Ui.Toggle(Settings.Current.Enabled, on => { app.SetEnabled(on); ((TextBlock)titles.Children[1]).Text = on ? "Колесо мыши управляет громкостью" : "Колесо мыши выключено"; });
            tg.ToolTip = "Колесо мыши вкл/выкл";
            Grid.SetColumn(tg, 2); g.Children.Add(tg);
            return g;
        }

        UIElement Hero()
        {
            var st = new StackPanel();
            var top = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var def = app.DefaultDevice;
            var dg = Ui.Glyph(def != null ? Glyphs.ForFormFactor(def.FormFactor, def.IsBluetooth) : Glyphs.Speakers, 17, "Gold");
            dg.Margin = new Thickness(0, 0, 10, 0);
            top.Children.Add(dg);
            var name = Ui.Text(def?.Name ?? "Нет устройства вывода", 13.5, "Text", FontWeights.Medium);
            Grid.SetColumn(name, 1); top.Children.Add(name);
            if (def?.Battery != null) { var bb = Ui.BatteryBadge(def.Battery.Value); bb.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(bb, 2); top.Children.Add(bb); }
            st.Children.Add(top);

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            muteGlyph = new TextBlock { FontFamily = Ui.IconFont, FontSize = 16 };
            muteBtn = new Button { Style = Ui.Res<Style>("IconBtn"), Content = muteGlyph, Margin = new Thickness(-8, 0, 6, 0), ToolTip = "Без звука" };
            muteBtn.Click += (s, e) => { app.Audio.Muted = !app.Audio.Muted; SyncMaster(); };
            row.Children.Add(muteBtn);
            master = Ui.Slider(0, v => { if (!syncing) { app.Audio.Level = (float)(v / 100); if (v > 0 && app.Audio.Muted) app.Audio.Muted = false; UpdatePct(); } });
            Grid.SetColumn(master, 1); row.Children.Add(master);
            pct = Ui.Text("0", 22, "Text", FontWeights.SemiBold);
            pct.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(pct, 2); row.Children.Add(pct);
            st.Children.Add(row);
            return Ui.Card(st, 16);
        }

        void UpdatePct()
        {
            bool m = app.Audio.Muted;
            double v = master.Value;
            pct.Text = Math.Round(v).ToString();
            pct.Foreground = Ui.B(m ? "Text3" : "Text");
            muteGlyph.Text = Glyphs.Volume(v / 100, m).ToString();
            muteGlyph.Foreground = Ui.B(m ? "Danger" : "Text");
        }

        void SyncMaster()
        {
            if (master == null) return;
            if (!master.IsMouseCaptureWithin)
            {
                syncing = true;
                master.Value = Math.Round(app.Audio.Level * 100, 1);
                syncing = false;
            }
            UpdatePct();
        }

        UIElement DeviceRow(AudioDevice d)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            var gl = Ui.Glyph(Glyphs.ForFormFactor(d.FormFactor, d.IsBluetooth), 15, d.IsDefault ? "Gold" : "Text2");
            gl.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(gl);
            var t = Ui.Text(d.Name, 13, d.IsDefault ? "Text" : "Text2", d.IsDefault ? FontWeights.Medium : FontWeights.Normal);
            Grid.SetColumn(t, 1); g.Children.Add(t);
            if (d.Battery.HasValue) { var b = Ui.BatteryBadge(d.Battery.Value); b.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(b, 2); g.Children.Add(b); }
            if (d.IsDefault) { var c = Ui.Glyph(Glyphs.Check, 13, "Gold"); Grid.SetColumn(c, 3); c.HorizontalAlignment = HorizontalAlignment.Right; g.Children.Add(c); }
            var btn = new Button { Content = g, Style = Ui.Res<Style>("RowBtn"), ToolTip = d.IsDefault ? "Устройство по умолчанию" : "Сделать устройством по умолчанию" };
            var id = d.Id;
            btn.Click += (s, e) => { if (!d.IsDefault) { app.Audio.SetDefault(id); } };
            return btn;
        }

        UIElement BtRow(BtDevice b)
        {
            var g = new Grid { Margin = new Thickness(10, 7, 10, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var gl = Ui.Glyph(Glyphs.ForKind(b.Kind), 15); gl.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(gl);
            var t = Ui.Text(b.Name, 13, "Text2"); Grid.SetColumn(t, 1); g.Children.Add(t);
            var bb = Ui.BatteryBadge(b.Percent); Grid.SetColumn(bb, 2); g.Children.Add(bb);
            return g;
        }

        UIElement AppRow(AppAudio a)
        {
            var g = new Grid { Margin = new Thickness(10, 4, 4, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            var icon = AppIcon(a.ExePath);
            UIElement ic = icon != null ? (UIElement)new Image { Source = icon, Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Left }
                                        : Ui.Glyph(a.IsSystem ? Glyphs.Sound : Glyphs.Apps, 14);
            if (ic is TextBlock tb) tb.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(ic);
            var name = Ui.Text(a.Name, 12.5, "Text2"); name.Margin = new Thickness(0, 0, 8, 0); name.ToolTip = a.Name;
            Grid.SetColumn(name, 1); g.Children.Add(name);
            var p = Ui.Text("", 11.5, "Text3"); p.HorizontalAlignment = HorizontalAlignment.Right;
            var mg = new TextBlock { FontFamily = Ui.IconFont, FontSize = 13 };
            Action sync = () =>
            {
                bool m = a.Muted;
                mg.Text = Glyphs.Volume(a.Level, m).ToString();
                mg.Foreground = Ui.B(m ? "Danger" : "Text2");
            };
            var s = Ui.Slider(Math.Round(a.Level * 100), v => { a.Level = (float)(v / 100); p.Text = Math.Round(v).ToString(); if (a.Muted && v > 0) a.Muted = false; sync(); });
            p.Text = Math.Round(a.Level * 100).ToString();
            Grid.SetColumn(s, 2); g.Children.Add(s);
            Grid.SetColumn(p, 3); g.Children.Add(p);
            var mb = new Button { Style = Ui.Res<Style>("IconBtn"), Content = mg, Width = 28, Height = 28, ToolTip = "Без звука" };
            mb.Click += (o, e) => { a.Muted = !a.Muted; sync(); };
            sync();
            Grid.SetColumn(mb, 4); g.Children.Add(mb);
            return g;
        }

        static ImageSource AppIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (IconCache.TryGetValue(path, out var src)) return src;
            try
            {
                using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(path))
                {
                    var bs = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    bs.Freeze();
                    src = bs;
                }
            }
            catch { src = null; }
            IconCache[path] = src;
            return src;
        }

        UIElement Footer()
        {
            var g = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var settings = new Button { Style = Ui.Res<Style>("RowBtn"), Padding = new Thickness(8, 6, 12, 6), HorizontalAlignment = HorizontalAlignment.Left };
            var sg = Ui.Glyph(Glyphs.Settings, 14); sg.Margin = new Thickness(0, 0, 8, 0);
            settings.Content = Ui.HStack(sg, Ui.Text("Настройки", 12.5, "Text2"));
            settings.Click += (s, e) => { Hide(); app.ShowSettings(); };
            g.Children.Add(settings);
            if (app.Update != null)
            {
                var up = new Button { Style = Ui.Res<Style>("BtnPrimary"), Padding = new Thickness(12, 5, 12, 5), HorizontalAlignment = HorizontalAlignment.Center, Content = $"Обновить до {app.Update.Version}", FontSize = 12 };
                up.Click += (s, e) => { Hide(); app.InstallUpdate(); };
                Grid.SetColumn(up, 1); g.Children.Add(up);
            }
            var exit = Ui.IconButton(Glyphs.Power, "Выход", () => app.Quit(), 14);
            Grid.SetColumn(exit, 2); g.Children.Add(exit);
            var wrap = new StackPanel();
            wrap.Children.Add(Ui.Divider());
            wrap.Children.Add(g);
            return wrap;
        }

        public void Toggle()
        {
            if (IsVisible) { Hide(); return; }
            if ((DateTime.Now - HiddenAt).TotalMilliseconds < 300) return; // клик по значку закрыл панель
            Rebuild();
            Opacity = 0;
            Show();
            var hmon = Native.CursorMonitor();
            PlacePhysical(hmon, (w, pw, ph, sc) =>
            {
                var m = Native.MonitorInfo(hmon).rcMonitor;
                int pad = (int)(ShadowPad * sc), gap = (int)(10 * sc);
                int x = w.Right - pw + pad - gap, y = w.Bottom - ph + pad - gap;
                if (w.Top > m.Top) y = w.Top - pad + gap;          // панель задач сверху
                if (w.Left > m.Left) x = w.Left - pad + gap;       // панель задач слева
                return (x, y);
            });
            Activate();
            Native.SetForegroundWindow(Handle);
            Ui.FadeIn(this, 140);
            live.Start();
        }

        public void RefreshIfOpen() { if (IsVisible) Rebuild(); }
        public void SyncIfOpen() { if (IsVisible) SyncMaster(); }
    }
}
