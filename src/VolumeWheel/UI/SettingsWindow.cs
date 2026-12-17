using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VolumeWheel.Core;

namespace VolumeWheel.UI
{
    /// <summary>Настройки: Основное / Колесо и зоны / Индикатор / Устройства / Обновления / О программе.</summary>
    internal sealed class SettingsWindow : PremiumWindow
    {
        readonly App app;
        readonly ContentControl page = new ContentControl();
        readonly TextBlock pageTitle = Ui.Text("", 22, "Text", FontWeights.SemiBold);
        string current = "general";
        TextBlock updStatus;
        Button updInstall;

        public SettingsWindow(App app) : base(toolWindow: false)
        {
            this.app = app;
            Title = "Volume Wheel — настройки";
            Width = 900 + 2 * ShadowPad;
            Height = 620 + 2 * ShadowPad;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/app.ico")); } catch { }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            // левая колонка
            var side = new Border { Background = new SolidColorBrush(Color.FromArgb(120, 10, 11, 14)), CornerRadius = new CornerRadius(18, 0, 0, 18), BorderBrush = Ui.B("Stroke"), BorderThickness = new Thickness(0, 0, 1, 0) };
            var nav = new StackPanel { Margin = new Thickness(18, 22, 14, 18) };
            var brand = new Grid { Margin = new Thickness(4, 0, 0, 26) };
            brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            brand.ColumnDefinitions.Add(new ColumnDefinition());
            var logo = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(11), Background = Ui.B("GoldGrad"), Margin = new Thickness(0, 0, 12, 0) };
            logo.Child = new TextBlock { Text = Glyphs.Sound.ToString(), FontFamily = Ui.IconFont, FontSize = 18, Foreground = new SolidColorBrush(Color.FromRgb(0x17, 0x13, 0x0B)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(logo);
            var bt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bt.Children.Add(Ui.Text("Volume Wheel", 15, "Text", FontWeights.SemiBold));
            bt.Children.Add(Ui.Text("Версия " + Updater.CurrentText, 11.5, "Text3"));
            Grid.SetColumn(bt, 1); brand.Children.Add(bt);
            DragBy(brand);
            nav.Children.Add(brand);
            foreach (var (id, glyph, name) in new[]
            {
                ("general", Glyphs.Settings, "Основное"), ("wheel", Glyphs.Wheel, "Колесо и зоны"), ("osd", Glyphs.Brush, "Индикатор"),
                ("devices", Glyphs.Headphones, "Устройства"), ("updates", Glyphs.Download, "Обновления"), ("about", Glyphs.Info, "О программе"),
            })
            {
                var gl = Ui.Glyph(glyph, 15, "Text2"); gl.Margin = new Thickness(0, 0, 12, 0);
                gl.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(RadioButton), 1) });
                var tx = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center };
                var rb = new RadioButton { Style = Ui.Res<Style>("NavItem"), GroupName = "nav", Content = Ui.HStack(gl, tx), Tag = id, IsChecked = id == current };
                rb.Checked += (s, e) => Open((string)((RadioButton)s).Tag);
                nav.Children.Add(rb);
            }
            side.Child = nav;
            grid.Children.Add(side);

            // правая часть
            var right = new Grid { Margin = new Thickness(30, 18, 14, 18) };
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.RowDefinitions.Add(new RowDefinition());
            var head = new Grid { Background = Brushes.Transparent, Margin = new Thickness(0, 4, 0, 14) };
            head.Children.Add(pageTitle);
            var winBtns = Ui.HStack(Ui.IconButton(Glyphs.Minimize, "Свернуть", () => WindowState = WindowState.Minimized, 11));
            var close = new Button { Content = Glyphs.Close.ToString(), Style = Ui.Res<Style>("CloseBtn"), ToolTip = "Закрыть" };
            close.Click += (s, e) => Close();
            winBtns.Children.Add(close);
            winBtns.HorizontalAlignment = HorizontalAlignment.Right;
            winBtns.VerticalAlignment = VerticalAlignment.Top;
            head.Children.Add(winBtns);
            DragBy(head);
            right.Children.Add(head);
            var sv = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 16, 0) };
            Grid.SetRow(sv, 1);
            right.Children.Add(sv);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            Body = grid;
            SourceInitialized += (s, e) => Native.DarkFrame(Handle);
            Open(current);
        }

        public void Open(string id)
        {
            current = id;
            foreach (var rb in FindNav()) if ((string)rb.Tag == id && rb.IsChecked != true) rb.IsChecked = true;
            var s = Settings.Current;
            var p = new StackPanel();
            switch (id)
            {
                case "general":
                    pageTitle.Text = "Основное";
                    p.Children.Add(Ui.Card(Stack(
                        Ui.Row("Громкость колесом мыши", "Крутите колесо над панелью задач или у края экрана", Ui.Toggle(s.Enabled, v => app.SetEnabled(v))),
                        Ui.Divider(),
                        Ui.Row("Запуск вместе с Windows", "Программа тихо стартует в трее после входа", Ui.Toggle(Autostart.IsEnabled, v => { try { Autostart.Set(v); } catch (Exception e) { Log.Error("autostart", e); } })),
                        Ui.Divider(),
                        Ui.Row("Средняя кнопка — без звука", "Нажатие колёсиком у края экрана включает и выключает звук", Ui.Toggle(s.MiddleClickMute, v => Set(() => s.MiddleClickMute = v))),
                        Ui.Divider(),
                        Ui.Row("Не мешать играм и видео", "В полноэкранных программах край экрана не перехватывается", Ui.Toggle(s.IgnoreFullscreen, v => Set(() => s.IgnoreFullscreen = v))),
                        Ui.Divider(),
                        Ui.Row("Индикатор при любой смене громкости", "Показывать и при изменении клавишами или другими программами", Ui.Toggle(s.OsdOnExternalChange, v => Set(() => s.OsdOnExternalChange = v))))));
                    p.Children.Add(Ui.Card(Stack(
                        Ui.Row("Ярлык на рабочем столе", "Значок Volume Wheel для быстрого запуска", Ui.Button("Создать", () => app.CreateShortcut())))));
                    break;

                case "wheel":
                    pageTitle.Text = "Колесо и зоны";
                    p.Children.Add(Ui.Card(Stack(
                        Ui.Row("Шаг громкости", "Насколько меняется громкость за один щелчок колеса",
                            Ui.Segments(new[] { 1, 2, 3, 5, 10 }.Select(v => (v, v + "%")), s.Step, v => Set(() => s.Step = v)), true),
                        Ui.Divider(),
                        Ui.Row("Точный шаг", "Когда зажат Ctrl или Shift",
                            Ui.Segments(new[] { 1, 2 }.Select(v => (v, v + "%")), s.FineStep, v => Set(() => s.FineStep = v))),
                        Ui.Divider(),
                        Ui.Row("Ускорение", "Быстрая прокрутка меняет громкость сильнее", Ui.Toggle(s.Acceleration, v => Set(() => s.Acceleration = v))))));
                    p.Children.Add(Ui.Caps("Где работает колесо"));
                    p.Children.Add(Ui.Card(Stack(
                        Ui.Row("Над панелью задач", "Самый удобный вариант — как в Volume2", Ui.Toggle(s.ZoneTaskbar, v => Set(() => s.ZoneTaskbar = v))),
                        Ui.Divider(),
                        Ui.Row("Нижний край экрана", "", Ui.Toggle(s.ZoneBottom, v => Set(() => s.ZoneBottom = v))),
                        Ui.Row("Верхний край экрана", "", Ui.Toggle(s.ZoneTop, v => Set(() => s.ZoneTop = v))),
                        Ui.Row("Левый край экрана", "", Ui.Toggle(s.ZoneLeft, v => Set(() => s.ZoneLeft = v))),
                        Ui.Row("Правый край экрана", "", Ui.Toggle(s.ZoneRight, v => Set(() => s.ZoneRight = v))),
                        Ui.Divider(),
                        Ui.Row("Ширина края", "Полоса у края экрана, где работает колесо",
                            Ui.Segments(new[] { 2, 4, 8, 16, 32 }.Select(v => (v, v + " px")), s.EdgeSize, v => Set(() => s.EdgeSize = v)), true))));
                    break;

                case "osd":
                    pageTitle.Text = "Индикатор";
                    p.Children.Add(Ui.Caps("Скин"));
                    var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
                    foreach (var sk in Skins.All) wrap.Children.Add(SkinCard(sk));
                    p.Children.Add(wrap);
                    p.Children.Add(Ui.Card(Stack(
                        Ui.Row("Положение", "", Ui.Segments(new[] { ("bottom", "Снизу"), ("top", "Сверху"), ("center", "По центру"), ("cursor", "У курсора") }, s.OsdPosition, v => { Set(() => s.OsdPosition = v); app.PreviewOsd(); }), true),
                        Ui.Divider(),
                        Ui.Row("Размер", "", Ui.Segments(new[] { 80, 100, 120, 150 }.Select(v => (v, v + "%")), s.OsdScale, v => { Set(() => s.OsdScale = v); app.PreviewOsd(); })),
                        Ui.Divider(),
                        Ui.Row("Время показа", "", Ui.Segments(new[] { (900, "0,9 с"), (1400, "1,4 с"), (2500, "2,5 с"), (4000, "4 с") }, s.OsdTimeoutMs, v => { Set(() => s.OsdTimeoutMs = v); app.PreviewOsd(); })),
                        Ui.Divider(),
                        Ui.Row("Устройство и заряд", "Название устройства и заряд Bluetooth на индикаторе", Ui.Toggle(s.OsdShowDevice, v => { Set(() => s.OsdShowDevice = v); app.PreviewOsd(); })),
                        Ui.Divider(),
                        Ui.Row("Пример", "Показать индикатор сейчас", Ui.Button("Показать", () => app.PreviewOsd())))));
                    break;

                case "devices":
                    pageTitle.Text = "Устройства";
                    var outs = app.Outputs();
                    var ol = new StackPanel();
                    if (outs.Count == 0) ol.Children.Add(Ui.Wrap("Нет подключённых устройств вывода звука."));
                    foreach (var d in outs) ol.Children.Add(DeviceRow(d));
                    p.Children.Add(Ui.Caps("Устройства вывода — нажмите, чтобы выбрать"));
                    p.Children.Add(Ui.Card(ol, 8));
                    var bl = new StackPanel();
                    if (app.BtDevices.Count == 0) bl.Children.Add(Ui.Wrap("Нет подключённых Bluetooth-устройств, которые сообщают заряд.", 12.5, "Text3"));
                    foreach (var b in app.BtDevices)
                    {
                        var g = new Grid { Margin = new Thickness(6, 8, 6, 8) };
                        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
                        g.ColumnDefinitions.Add(new ColumnDefinition());
                        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        var gl = Ui.Glyph(Glyphs.ForKind(b.Kind), 16); gl.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(gl);
                        var t = Ui.Text(b.Name, 13.5); Grid.SetColumn(t, 1); g.Children.Add(t);
                        var bb = Ui.BatteryBadge(b.Percent, 13); Grid.SetColumn(bb, 2); g.Children.Add(bb);
                        bl.Children.Add(g);
                    }
                    p.Children.Add(Ui.Caps("Bluetooth — заряд"));
                    p.Children.Add(Ui.Card(bl, 10));
                    p.Children.Add(Ui.HStack(Ui.Button("Обновить", () => { app.RescanBattery(() => Dispatcher.BeginInvoke(new Action(() => Open("devices")))); }),
                        Ui.Button("Параметры звука Windows", () => Run("ms-settings:sound"))));
                    break;

                case "updates":
                    pageTitle.Text = "Обновления";
                    var st = new StackPanel();
                    st.Children.Add(Ui.Text("Установлена версия " + Updater.CurrentText, 16, "Text", FontWeights.SemiBold));
                    updStatus = Ui.Wrap(UpdateText(), 13, "Text2");
                    updStatus.Margin = new Thickness(0, 6, 0, 14);
                    st.Children.Add(updStatus);
                    updInstall = Ui.Button("Установить", () => app.InstallUpdate(), true);
                    updInstall.Margin = new Thickness(0, 0, 8, 0);
                    updInstall.Visibility = app.Update != null ? Visibility.Visible : Visibility.Collapsed;
                    st.Children.Add(Ui.HStack(updInstall, Ui.Button("Проверить сейчас", () => app.CheckUpdates(true))));
                    p.Children.Add(Ui.Card(st, 20));
                    p.Children.Add(Ui.Card(Stack(
                        Ui.Row("Проверять автоматически", "При запуске и каждые 6 часов", Ui.Toggle(s.AutoCheckUpdates, v => Set(() => s.AutoCheckUpdates = v))),
                        Ui.Divider(),
                        Ui.Row("Устанавливать без вопросов", "Скачать, проверить контрольную сумму и перезапуститься", Ui.Toggle(s.AutoInstallUpdates, v => Set(() => s.AutoInstallUpdates = v))),
                        Ui.Divider(),
                        Ui.Row("Все выпуски", "Список изменений на GitHub", Ui.Button("Открыть", () => Run(Updater.ReleasesPage))))));
                    break;

                case "about":
                    pageTitle.Text = "О программе";
                    var ab = new StackPanel();
                    var big = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(18), Background = Ui.B("GoldGrad"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
                    big.Child = new TextBlock { Text = Glyphs.Sound.ToString(), FontFamily = Ui.IconFont, FontSize = 30, Foreground = new SolidColorBrush(Color.FromRgb(0x17, 0x13, 0x0B)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    ab.Children.Add(big);
                    ab.Children.Add(Ui.Text("Volume Wheel " + Updater.CurrentText, 20, "Text", FontWeights.SemiBold));
                    var desc = Ui.Wrap("Громкость колесом мыши над панелью задач и у краёв экрана. Скины индикатора, выбор устройства вывода, заряд Bluetooth-наушников, громкость отдельных программ, автообновление.", 13, "Text2");
                    desc.Margin = new Thickness(0, 8, 0, 16);
                    ab.Children.Add(desc);
                    var b1 = Ui.Button("Папка настроек и журнала", () => Run(Settings.Dir)); b1.Margin = new Thickness(0, 0, 8, 0);
                    ab.Children.Add(Ui.HStack(b1, Ui.Button("Страница на GitHub", () => Run("https://github.com/" + Updater.Repo))));
                    p.Children.Add(Ui.Card(ab, 24));
                    break;
            }
            page.Content = p;
            Ui.FadeIn(p, 180);
        }

        RadioButton[] FindNav()
        {
            var side = (Border)((Grid)Body).Children[0];
            return ((StackPanel)side.Child).Children.OfType<RadioButton>().ToArray();
        }

        static StackPanel Stack(params UIElement[] items)
        {
            var p = new StackPanel();
            foreach (var i in items) p.Children.Add(i);
            return p;
        }

        static void Set(Action change) { change(); Settings.Save(); }

        static void Run(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch (Exception e) { Log.Error("open " + target, e); }
        }

        UIElement SkinCard(Skin sk)
        {
            bool sel = Settings.Current.Skin == sk.Id;
            var vis = new OsdVisual { Skin = sk, Level = 0.62, Device = "Наушники", Battery = 80, ShowDevice = true };
            var box = new Viewbox { Child = vis, Height = 74, Margin = new Thickness(8, 12, 8, 6), StretchDirection = StretchDirection.DownOnly };
            var st = new StackPanel();
            st.Children.Add(new Border { Height = 92, Child = box });
            var name = Ui.Text(sk.Name, 12.5, sel ? "GoldLight" : "Text2", sel ? FontWeights.SemiBold : FontWeights.Normal);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 0, 0, 10);
            st.Children.Add(name);
            var card = new Border
            {
                Width = 186, Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(14), Child = st, Cursor = System.Windows.Input.Cursors.Hand,
                Background = new SolidColorBrush(sk.Light ? Color.FromRgb(0x2A, 0x2D, 0x35) : Color.FromRgb(0x18, 0x1A, 0x20)),
                BorderBrush = sel ? Ui.B("Gold") : Ui.B("Stroke"), BorderThickness = new Thickness(sel ? 1.5 : 1),
            };
            card.MouseLeftButtonUp += (s, e) => { Set(() => Settings.Current.Skin = sk.Id); app.PreviewOsd(); Open("osd"); };
            return card;
        }

        UIElement DeviceRow(AudioDevice d)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            var gl = Ui.Glyph(Glyphs.ForFormFactor(d.FormFactor, d.IsBluetooth), 16, d.IsDefault ? "Gold" : "Text2"); gl.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(gl);
            var t = Ui.Text(d.Name, 13.5, d.IsDefault ? "Text" : "Text2", d.IsDefault ? FontWeights.Medium : FontWeights.Normal); Grid.SetColumn(t, 1); g.Children.Add(t);
            if (d.Battery.HasValue) { var b = Ui.BatteryBadge(d.Battery.Value, 13); b.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(b, 2); g.Children.Add(b); }
            if (d.IsDefault) { var c = Ui.Glyph(Glyphs.Check, 14, "Gold"); c.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(c, 3); g.Children.Add(c); }
            var btn = new Button { Content = g, Style = Ui.Res<Style>("RowBtn"), Padding = new Thickness(10, 10, 10, 10) };
            btn.Click += (s, e) => { if (!d.IsDefault) app.Audio.SetDefault(d.Id); };
            return btn;
        }

        string UpdateText()
        {
            if (app.UpdateBusy != null) return app.UpdateBusy;
            if (app.Update != null) return $"Доступна версия {app.Update.Version}. " + Short(app.Update.Notes);
            if (app.UpdateError != null) return "Не удалось проверить: " + app.UpdateError;
            var last = Settings.Current.LastUpdateCheck;
            return last == DateTime.MinValue ? "Проверка ещё не выполнялась." : $"Установлена последняя версия. Проверено {last.ToLocalTime():dd.MM.yyyy HH:mm}.";
        }

        static string Short(string notes)
        {
            notes = (notes ?? "").Trim();
            return notes.Length > 400 ? notes.Substring(0, 400) + "…" : notes;
        }

        /// <summary>Обновить экран «Обновления», если он открыт.</summary>
        public void UpdateChanged()
        {
            if (current == "updates" && updStatus != null)
            {
                updStatus.Text = UpdateText();
                updInstall.Visibility = app.Update != null && app.UpdateBusy == null ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public void DevicesChanged() { if (current == "devices") Open("devices"); }
    }
}
