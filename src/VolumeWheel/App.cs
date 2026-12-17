using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using VolumeWheel.Core;
using VolumeWheel.UI;

namespace VolumeWheel
{
    internal static class Program
    {
        const string MutexName = "VolumeWheel_SingleInstance";
        const string ShowEventName = "VolumeWheel_Show";

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--selftest")) return SelfTest.Run(args);

            bool updated = args.Contains("--updated");
            var mutex = new Mutex(true, MutexName, out bool created);
            if (!created)
            {
                bool takeOver = updated || (!args.Contains("--smoke") && StopLegacy());
                if (!takeOver)
                {
                    try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                    return 0;
                }
                try { if (!mutex.WaitOne(TimeSpan.FromSeconds(20))) return 0; }
                catch (AbandonedMutexException) { }
            }

            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            var app = new App(args.Contains("--autostart"), updated, args.Contains("--smoke"), showEvent);
            app.Run();
            try { mutex.ReleaseMutex(); } catch { }
            return 0;
        }

        /// <summary>Работает старая версия на Python (у неё нет события «показать») — закрыть её.</summary>
        static bool StopLegacy()
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Dispose(); return false; }
            catch (WaitHandleCannotBeOpenedException) { }
            catch { return false; }
            bool any = false;
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName("VolumeWheel"))
            {
                try
                {
                    if (p.Id == me) continue;
                    var product = p.MainModule.FileVersionInfo.ProductName;
                    if (product == "Volume Wheel") continue;
                    p.Kill(); any = true;
                    Log.Info("stopped legacy instance pid " + p.Id);
                }
                catch { }
            }
            return any;
        }
    }

    internal sealed class App : Application
    {
        readonly bool autostart, updated, smoke;
        readonly EventWaitHandle showEvent;
        public AudioService Audio { get; private set; }
        public List<BtDevice> BtDevices { get; set; } = new List<BtDevice>();
        public UpdateInfo Update { get; private set; }
        public string UpdateError { get; private set; }
        public string UpdateBusy { get; private set; }

        MouseHook hook;
        Tray tray;
        OsdWindow osd;
        FlyoutWindow flyout;
        SettingsWindow settingsWin;
        DispatcherTimer batteryTimer, updateTimer;
        uint lastWheel;
        int streak;
        double wheelRemainder;
        bool scanning;

        public App(bool autostart, bool updated, bool smoke, EventWaitHandle showEvent)
        {
            this.autostart = autostart; this.updated = updated; this.smoke = smoke; this.showEvent = showEvent;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }

        public static void LoadTheme(Application app)
        {
            app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(ThemeXaml.Xaml));
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += (s, a) => { Log.Error("ui", a.Exception); a.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, a) => Log.Error("fatal", a.ExceptionObject as Exception ?? new Exception("?"));
            TaskScheduler.UnobservedTaskException += (s, a) => { Log.Error("task", a.Exception); a.SetObserved(); };

            Log.Info($"start {Updater.CurrentText} autostart={autostart} updated={updated}");
            LoadTheme(this);
            Settings.Load();
            Updater.CleanupOld();
            if (!smoke) Autostart.Repair();

            Audio = new AudioService(Dispatcher);
            Audio.VolumeChanged += OnVolumeChanged;
            Audio.DevicesChanged += OnDevicesChanged;

            osd = new OsdWindow();
            flyout = new FlyoutWindow(this);

            tray = new Tray();
            tray.LeftClick += () => ShowFlyout();
            tray.RightClick += () => new MenuWindow(this).ShowAtCursor();
            tray.MiddleClick += () => { Audio.Muted = !Audio.Muted; ShowOsd(Native.CursorMonitor(), null); };
            RefreshTray();
            tray.Show();

            hook = new MouseHook();
            hook.Wheel += (notches, fine, pt) => Dispatcher.BeginInvoke(new Action(() => OnWheel(notches, fine, pt)));
            hook.MiddleClick += pt => Dispatcher.BeginInvoke(new Action(() => { Audio.Muted = !Audio.Muted; ShowOsd(Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST), pt); }));
            hook.Start();

            SystemEvents.PowerModeChanged += (s, a) => { if (a.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(new Action(AfterWake)); };
            SystemEvents.SessionSwitch += (s, a) => { if (a.Reason == SessionSwitchReason.SessionUnlock) Dispatcher.BeginInvoke(new Action(AfterWake)); };
            SystemEvents.UserPreferenceChanged += (s, a) => Dispatcher.BeginInvoke(new Action(RefreshTray));

            ThreadPool.RegisterWaitForSingleObject(showEvent, (st, to) => Dispatcher.BeginInvoke(new Action(() => ShowSettings())), null, -1, false);

            batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            batteryTimer.Tick += (s, a) => RescanBattery(null);
            batteryTimer.Start();
            RescanBattery(null);

            updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(updated ? 5 : 20) };
            updateTimer.Tick += (s, a) => { updateTimer.Interval = TimeSpan.FromHours(6); if (Settings.Current.AutoCheckUpdates && !smoke) CheckUpdates(false); };
            updateTimer.Start();

            if (updated)
                new Toast("Volume Wheel обновлён", $"Установлена версия {Updater.CurrentText}.", 6).Pop();
            else if (!Settings.Current.WelcomeShown && !smoke)
            {
                Settings.Current.WelcomeShown = true;
                Settings.Save();
                new Toast("Volume Wheel работает", "Крутите колесо мыши над панелью задач — изменится громкость. Нажмите на значок в трее, чтобы открыть панель.", 12,
                    ("Настройки", false, () => ShowSettings())).Pop();
            }

            if (smoke && Environment.GetCommandLineArgs().Contains("--wheeltest"))
            {
                var w = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                w.Tick += (s, a) => { w.Stop(); WheelTest(); };
                w.Start();
            }
            if (smoke)
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                t.Tick += (s, a) => { t.Stop(); PreviewOsd(); };
                t.Start();
                var q = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
                q.Tick += (s, a) => { q.Stop(); Log.Info("smoke ok"); Quit(); };
                q.Start();
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct INPUT { public uint type; public MOUSEINPUT mi; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);

        /// <summary>Проверка всей цепочки: настоящий щелчок колеса у нижнего края -> громкость. Всё возвращается как было.</summary>
        async void WheelTest()
        {
            Native.GetCursorPos(out var old);
            float v0 = Audio.Level;
            bool m0 = Audio.Muted;
            try
            {
                var mon = Native.MonitorInfo(Native.MonitorFromPoint(new Native.POINT(0, 0), 1)).rcMonitor;
                SetCursorPos((mon.Left + mon.Right) / 2, mon.Bottom - 2);
                await Task.Delay(150);
                void Wheel(int d) => SendInput(1, new[] { new INPUT { type = 0, mi = new MOUSEINPUT { mouseData = unchecked((uint)d), dwFlags = 0x0800 } } }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(INPUT)));
                Wheel(120); await Task.Delay(400);
                float v1 = Audio.Level;
                Wheel(-120); await Task.Delay(400);
                float v2 = Audio.Level;
                Log.Info($"wheeltest step={Settings.Current.Step} {v0:0.000} -> up {v1:0.000} -> down {v2:0.000} : {(v1 > v0 + 0.005 && v2 < v1 - 0.005 ? "PASS" : "FAIL")}");
            }
            catch (Exception e) { Log.Error("wheeltest", e); }
            finally
            {
                SetCursorPos(old.X, old.Y);
                Audio.Level = v0;
                Audio.Muted = m0;
            }
        }

        /// <summary>Для самопроверки: службы без значка в трее и перехвата.</summary>
        public void InitForTest(AudioService audio)
        {
            Audio = audio;
            try { BtDevices = Battery.Scan(); } catch { }
            osd = new OsdWindow();
            flyout = new FlyoutWindow(this);
        }

        void AfterWake()
        {
            Log.Info("wake/unlock: rehook");
            hook.Rehook();
            Audio.Rebind();
        }

        // ---------- громкость ----------

        void OnWheel(double notches, bool fine, Native.POINT pt)
        {
            var s = Settings.Current;
            if (!Audio.HasDevice) return;
            uint now = Native.GetTickCount();
            double accel = 1;
            if (s.Acceleration && !fine)
            {
                streak = now - lastWheel < 90 ? Math.Min(streak + 1, 10) : 0;
                accel = 1 + streak * 0.2;
            }
            lastWheel = now;
            double step = fine ? s.FineStep : s.Step;
            double cur = Audio.Level * 100;
            double delta = notches * step * accel + wheelRemainder;
            double next = cur + delta;
            if (accel == 1 && Math.Abs(notches) >= 1)
                next = Math.Round(next / step) * step;      // ровные значения: 40, 42, 44…
            wheelRemainder = 0;
            next = Math.Max(0, Math.Min(100, next));
            Audio.Level = (float)(next / 100);
            if (next > 0 && Audio.Muted) Audio.Muted = false;
            ShowOsd(Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST), pt);
        }

        void OnVolumeChanged(float level, bool muted, bool external)
        {
            RefreshTray();
            flyout.SyncIfOpen();
            if (external && Settings.Current.OsdOnExternalChange)
                ShowOsd(Native.CursorMonitor(), null, level, muted);
        }

        public void ShowOsd(IntPtr hmon, Native.POINT? pt, float? level = null, bool? muted = null)
        {
            try
            {
                var def = DefaultDevice;
                osd.ShowLevel(level ?? Audio.Level, muted ?? Audio.Muted, def?.Name ?? Audio.DefaultName, def?.Battery, hmon, pt);
            }
            catch (Exception e) { Log.Error("osd", e); }
            RefreshTray();
        }

        public void PreviewOsd() => ShowOsd(Native.CursorMonitor(), null);

        public void SetEnabled(bool on)
        {
            Settings.Current.Enabled = on;
            Settings.Save();
            RefreshTray();
        }

        void RefreshTray()
        {
            if (tray == null || Audio == null) return;
            var lv = Audio.Level; var m = Audio.Muted;
            var name = Audio.DefaultName;
            var def = DefaultDevice;
            string tip = m ? "Без звука" : $"Громкость {Math.Round(lv * 100)}%";
            if (!Settings.Current.Enabled) tip += " · колесо выкл.";
            if (!string.IsNullOrEmpty(name)) tip += " — " + name;
            if (def?.Battery != null) tip += $" ({def.Battery}%)";
            tray.Update(lv, m, Settings.Current.Enabled, Update != null, tip);
        }

        // ---------- устройства и заряд ----------

        AudioDevice defaultDevice;
        bool defaultDirty = true;

        /// <summary>Устройство по умолчанию с зарядом (кэш, обновляется при смене устройств и заряда).</summary>
        public AudioDevice DefaultDevice
        {
            get
            {
                if (defaultDirty || defaultDevice?.Id != Audio.DefaultId)
                {
                    defaultDevice = Outputs().FirstOrDefault(d => d.IsDefault);
                    defaultDirty = false;
                }
                return defaultDevice;
            }
        }

        void OnDevicesChanged()
        {
            defaultDirty = true;
            RescanBattery(null);
            RefreshTray();
            flyout.RefreshIfOpen();
            settingsWin?.DevicesChanged();
        }

        public void RescanBattery(Action done)
        {
            if (scanning) return;
            scanning = true;
            Task.Run(() => { try { return Battery.Scan(); } catch (Exception e) { Log.Error("battery", e); return new List<BtDevice>(); } })
                .ContinueWith(t =>
                {
                    scanning = false;
                    BtDevices = t.Result;
                    defaultDirty = true;
                    RefreshTray();
                    done?.Invoke();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Подмена данных для снимков экрана (самопроверка с --demo).</summary>
        public Func<List<AudioDevice>> DemoOutputs;
        public Func<List<AppAudio>> DemoApps;

        public List<AudioDevice> Outputs()
        {
            var l = DemoOutputs?.Invoke() ?? Audio.GetOutputs();
            AttachBattery(l);
            return l;
        }

        public List<AppAudio> Apps() => DemoApps?.Invoke() ?? Audio.GetApps();

        public void AttachBattery(List<AudioDevice> devices)
        {
            foreach (var d in devices)
            {
                var bt = BtDevices.FirstOrDefault(b => b.Container == d.ContainerId && d.ContainerId != Guid.Empty);
                d.Battery = bt?.Percent;
            }
        }

        // ---------- окна ----------

        public void ShowFlyout()
        {
            try { flyout.Toggle(); } catch (Exception e) { Log.Error("flyout", e); }
        }

        public void ShowSettings(string page = null)
        {
            if (settingsWin == null)
            {
                settingsWin = new SettingsWindow(this);
                settingsWin.Closed += (s, e) => settingsWin = null;
                settingsWin.Show();
            }
            if (page != null) settingsWin.Open(page);
            if (settingsWin.WindowState == WindowState.Minimized) settingsWin.WindowState = WindowState.Normal;
            settingsWin.Activate();
            Native.SetForegroundWindow(settingsWin.Handle);
        }

        public void CreateShortcut()
        {
            try
            {
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                var lnk = Path.Combine(desktop, "Volume Wheel.lnk");
                var t = Type.GetTypeFromProgID("WScript.Shell");
                var shell = Activator.CreateInstance(t);
                var sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                var st = sc.GetType();
                st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Autostart.ExePath });
                st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Autostart.ExePath) });
                st.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "Volume Wheel" });
                st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
                new Toast("Ярлык создан", "Значок Volume Wheel появился на рабочем столе.", 5).Pop();
            }
            catch (Exception e)
            {
                Log.Error("shortcut", e);
                new Toast("Не удалось создать ярлык", e.Message, 8).Pop();
            }
        }

        // ---------- обновления ----------

        public async void CheckUpdates(bool manual)
        {
            if (UpdateBusy != null) return;
            if (manual && Update != null) { InstallUpdate(); return; }
            UpdateBusy = "Проверяю…";
            settingsWin?.UpdateChanged();
            try
            {
                Update = await Updater.CheckAsync();
                UpdateError = null;
                Settings.Save();
            }
            catch (Exception e)
            {
                UpdateError = e.Message;
                Log.Error("update check", e);
            }
            UpdateBusy = null;
            RefreshTray();
            settingsWin?.UpdateChanged();
            flyout.RefreshIfOpen();

            if (Update != null)
            {
                var ver = Update.Version.ToString();
                if (Settings.Current.AutoInstallUpdates && !manual) { InstallUpdate(); return; }
                if (manual || Settings.Current.SkippedVersion != ver)
                    new Toast($"Доступна версия {ver}", "Новая версия Volume Wheel готова к установке. Займёт пару секунд.", 0,
                        ("Обновить", true, () => InstallUpdate()),
                        ("Позже", false, null),
                        ("Пропустить", false, () => { Settings.Current.SkippedVersion = ver; Settings.Save(); })).Pop();
            }
            else if (manual)
            {
                new Toast(UpdateError == null ? "Обновлений нет" : "Не удалось проверить",
                    UpdateError == null ? $"Установлена последняя версия {Updater.CurrentText}." : UpdateError, 6).Pop();
            }
        }

        public async void InstallUpdate()
        {
            if (Update == null || UpdateBusy != null) return;
            try
            {
                UpdateBusy = "Скачиваю обновление…";
                settingsWin?.UpdateChanged();
                var file = await Updater.DownloadAsync(Update, p => Dispatcher.BeginInvoke(new Action(() =>
                {
                    UpdateBusy = $"Скачиваю обновление… {p}%";
                    settingsWin?.UpdateChanged();
                })));
                UpdateBusy = "Устанавливаю…";
                settingsWin?.UpdateChanged();
                Updater.ApplyAndRestart(file);
                Quit();
            }
            catch (Exception e)
            {
                Log.Error("update install", e);
                UpdateBusy = null;
                UpdateError = e.Message;
                settingsWin?.UpdateChanged();
                new Toast("Обновление не установлено", e.Message, 0,
                    ("Открыть страницу", false, () => { try { Process.Start(Update?.PageUrl ?? Updater.ReleasesPage); } catch { } })).Pop();
            }
        }

        public void Quit()
        {
            try { hook?.Dispose(); } catch { }
            try { tray?.Dispose(); } catch { }
            try { Audio?.Dispose(); } catch { }
            Shutdown();
        }
    }
}
