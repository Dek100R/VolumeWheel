using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VolumeWheel.Core;
using VolumeWheel.UI;

namespace VolumeWheel
{
    /// <summary>
    /// Самопроверка без интерфейса: VolumeWheel.exe --selftest --out report.txt [--render папка]
    /// Код выхода = число ошибок. С --render сохраняет снимки индикатора, панели и настроек.
    /// </summary>
    internal static class SelfTest
    {
        static string Arg(string[] a, string name)
        {
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        public static int Run(string[] args)
        {
            var outFile = Arg(args, "--out") ?? Path.Combine(Path.GetTempPath(), "volumewheel-selftest.txt");
            var render = Arg(args, "--render");
            var sb = new StringBuilder();
            int fails = 0;
            void Check(string name, Func<string> f)
            {
                try { sb.AppendLine("OK   " + name + ": " + f()); }
                catch (Exception e) { fails++; sb.AppendLine("FAIL " + name + ": " + e); }
            }

            sb.AppendLine($"Volume Wheel {Updater.CurrentText} selftest {DateTime.Now:yyyy-MM-dd HH:mm:ss}, {Environment.OSVersion}, x64={Environment.Is64BitProcess}");
            if (args.Contains("--update"))
            {
                // Проверка обновления целиком: найти, скачать, сверить сумму, заменить файл (без перезапуска).
                UpdateInfo upd = null;
                Check("update check", () => { upd = Updater.CheckAsync().GetAwaiter().GetResult(); return upd == null ? "новее нет" : "найдена " + upd.Version; });
                if (upd != null)
                    Check("update apply", () =>
                    {
                        var f = Updater.DownloadAsync(upd, null).GetAwaiter().GetResult();
                        var cur = Updater.Apply(f);
                        return "файл заменён, теперь версия " + System.Diagnostics.FileVersionInfo.GetVersionInfo(cur).ProductVersion;
                    });
                sb.AppendLine(fails == 0 ? "ИТОГ: ошибок нет" : $"ИТОГ: ошибок {fails}");
                File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
                return fails;
            }
            var app = new App(false, false, false, null);
            Check("theme", () => { App.LoadTheme(app); return app.Resources.MergedDictionaries[0].Count + " ресурсов"; });
            Settings.Load();
            AudioService audio = null;
            Check("audio", () => { audio = new AudioService(Dispatcher.CurrentDispatcher); return $"по умолчанию '{audio.DefaultName}', громкость {audio.Level:0.00}, без звука {audio.Muted}"; });
            Check("outputs", () => string.Join(" | ", audio.GetOutputs().Select(d => $"{d.Name} ff={d.FormFactor} bt={d.IsBluetooth} def={d.IsDefault} cont={d.ContainerId}")));
            Check("apps", () => string.Join(" | ", audio.GetApps().Select(a => $"{a.Name} {a.Level:0.00} muted={a.Muted}")));
            Check("level roundtrip", () => { var l = audio.Level; audio.Level = l; var m = audio.Muted; audio.Muted = m; return $"{audio.Level:0.000}"; });
            Check("battery", () => { var t = DateTime.Now; var d = Battery.Dump(); return $"{(DateTime.Now - t).TotalMilliseconds:0} мс\n" + d; });
            Check("zone", () => { Native.GetCursorPos(out var p); bool hit = Zone.Hit(p, out var edge); return $"курсор {p.X},{p.Y} hit={hit} edge={edge}"; });
            Check("fullscreen", () => Native.IsFullscreenOn(Native.CursorMonitor()).ToString());
            Check("hook", () => { var h = new MouseHook(); h.Start(); Thread.Sleep(300); h.Dispose(); return "поставлен и снят"; });
            Check("autostart", () => Autostart.IsEnabled.ToString());
            Check("settings", () => $"skin={Settings.Current.Skin} step={Settings.Current.Step} taskbar={Settings.Current.ZoneTaskbar}");

            if (render != null)
            {
                Directory.CreateDirectory(render);
                app.InitForTest(audio);
                if (args.Contains("--demo"))
                {
                    var g1 = Guid.NewGuid();
                    app.DemoOutputs = () => new System.Collections.Generic.List<AudioDevice>
                    {
                        new AudioDevice { Id = "1", Name = "Sony WH-1000XM5", FormFactor = 3, IsBluetooth = true, IsDefault = true, ContainerId = g1 },
                        new AudioDevice { Id = "2", Name = "Динамики (Realtek Audio)", FormFactor = 1 },
                        new AudioDevice { Id = "3", Name = "LG UltraGear (HDMI)", FormFactor = 9 },
                    };
                    app.BtDevices = new System.Collections.Generic.List<BtDevice>
                    {
                        new BtDevice { Container = g1, Name = "Sony WH-1000XM5", Percent = 80, Kind = "audio" },
                        new BtDevice { Container = Guid.NewGuid(), Name = "MX Master 3S", Percent = 64, Kind = "mouse" },
                        new BtDevice { Container = Guid.NewGuid(), Name = "Xbox Wireless Controller", Percent = 18, Kind = "gamepad" },
                    };
                    app.DemoApps = () => new System.Collections.Generic.List<AppAudio>
                    {
                        new AppAudio { Name = "Системные звуки", IsSystem = true, Demo = 1f },
                        new AppAudio { Name = "Spotify", Demo = 0.72f },
                        new AppAudio { Name = "Google Chrome", Demo = 0.55f },
                        new AppAudio { Name = "Discord", Demo = 0.9f },
                    };
                }                Check("render skins", () => RenderSkins(Path.Combine(render, "skins.png")));
                Check("render flyout", () =>
                {
                    var f = new FlyoutWindow(app) { ShowActivated = false, Left = -30000, Top = -30000 };
                    f.Rebuild();
                    f.Show();
                    Pump(600);
                    var r = Snap(f, Path.Combine(render, "flyout.png"));
                    f.Close();
                    return r;
                });
                Check("render settings", () =>
                {
                    var w = new SettingsWindow(app) { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -30000, Top = -30000 };
                    w.Show();
                    var res = new StringBuilder();
                    foreach (var id in new[] { "general", "wheel", "osd", "devices", "updates", "about" })
                    {
                        w.Open(id);
                        Pump(500);
                        res.Append(Snap(w, Path.Combine(render, "settings-" + id + ".png")) + " ");
                    }
                    w.Close();
                    return res.ToString();
                });
                Check("render menu+toast", () =>
                {
                    var t = new Toast("Доступна версия 2.1.0", "Новая версия Volume Wheel готова к установке. Займёт пару секунд.", 0,
                        ("Обновить", true, null), ("Позже", false, null), ("Пропустить", false, null)) { ShowActivated = false, Left = -30000, Top = -30000 };
                    t.Show(); Pump(400);
                    var r1 = Snap(t, Path.Combine(render, "toast.png"));
                    t.Close();
                    var m = new MenuWindow(app) { ShowActivated = false, Left = -30000, Top = -30000 };
                    m.Show(); Pump(400);
                    var r2 = Snap(m, Path.Combine(render, "menu.png"));
                    m.Close();
                    return r1 + " " + r2;
                });
            }

            sb.AppendLine(fails == 0 ? "ИТОГ: ошибок нет" : $"ИТОГ: ошибок {fails}");
            File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
            try { audio?.Dispose(); } catch { }
            return fails;
        }

        static string RenderSkins(string path)
        {
            var wrap = new WrapPanel { Width = 1240, Margin = new Thickness(20) };
            foreach (var sk in Skins.All)
            {
                foreach (var muted in sk.Id == "graphite" ? new[] { false, true } : new[] { false })
                {
                    var v = new OsdVisual { Skin = sk, Level = muted ? 0.35 : 0.64, Muted = muted, Device = "Sony WH-1000XM5", Battery = 80, ShowDevice = true };
                    v.Effect = sk.Glow.HasValue
                        ? new System.Windows.Media.Effects.DropShadowEffect { Color = sk.Glow.Value, BlurRadius = 34, ShadowDepth = 0, Opacity = 0.55 }
                        : new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 28, ShadowDepth = 5, Direction = 270, Opacity = 0.6 };
                    var cell = new StackPanel { Margin = new Thickness(18), VerticalAlignment = VerticalAlignment.Top };
                    cell.Children.Add(v);
                    cell.Children.Add(new TextBlock { Text = sk.Name + (muted ? " (без звука)" : ""), Foreground = new SolidColorBrush(Color.FromRgb(0x8F, 0x96, 0xA3)), FontSize = 12, Margin = new Thickness(4, 10, 0, 0), FontFamily = new FontFamily("Segoe UI") });
                    wrap.Children.Add(cell);
                }
            }
            var host = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, ShowActivated = false, ShowInTaskbar = false, Left = -30000, Top = -30000, SizeToContent = SizeToContent.WidthAndHeight,
                Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x38)), Content = wrap };
            host.Show();
            Pump(400);
            var r = Snap(host, path, new SolidColorBrush(Color.FromRgb(0x3A, 0x40, 0x4E)));
            host.Close();
            return r;
        }

        static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        static string Snap(FrameworkElement el, string path, Brush bg = null)
        {
            el.UpdateLayout();
            double w = el.ActualWidth, h = el.ActualHeight;
            const double scale = 1.5;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(bg ?? new SolidColorBrush(Color.FromRgb(0x3A, 0x40, 0x4E)), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, w, h) }, null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(w * scale), (int)Math.Ceiling(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
            return $"{Path.GetFileName(path)} {rtb.PixelWidth}x{rtb.PixelHeight}";
        }
    }
}
