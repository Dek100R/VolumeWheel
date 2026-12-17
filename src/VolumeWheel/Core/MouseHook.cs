using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace VolumeWheel.Core
{
    /// <summary>
    /// Глобальный перехват колеса в своём потоке. Сторож: если курсор двигается, а перехват молчит
    /// (Windows снимает «медленные» перехваты после сна/нагрузки), перехват ставится заново.
    /// </summary>
    internal sealed class MouseHook : IDisposable
    {
        const uint WM_REHOOK = Native.WM_APP + 1, WM_STOP = Native.WM_APP + 2;

        /// <summary>Вызывается в потоке перехвата: шаги колеса (±1 = один щелчок), точный режим, точка.</summary>
        public event Action<double, bool, Native.POINT> Wheel;
        public event Action<Native.POINT> MiddleClick;

        Thread thread;
        uint tid;
        IntPtr hook;
        readonly Native.LowLevelMouseProc proc;
        readonly ManualResetEventSlim ready = new ManualResetEventSlim();
        uint lastEvent;
        Native.POINT lastPt;
        bool middleEaten;
        uint lastRehookLog;
        int silentTicks;

        public MouseHook() { proc = Callback; }

        public void Start()
        {
            thread = new Thread(Run) { IsBackground = true, Name = "mouse-hook", Priority = ThreadPriority.Highest };
            thread.Start();
            ready.Wait(3000);
        }

        public void Rehook() { if (tid != 0) Native.PostThreadMessage(tid, WM_REHOOK, IntPtr.Zero, IntPtr.Zero); }

        void Run()
        {
            tid = Native.GetCurrentThreadId();
            Install();
            ready.Set();
            Native.SetTimer(IntPtr.Zero, UIntPtr.Zero, 1500, IntPtr.Zero);
            while (Native.GetMessage(out var m, IntPtr.Zero, 0, 0) > 0)
            {
                if (m.message == WM_STOP) break;
                if (m.message == WM_REHOOK) Install();
                else if (m.message == Native.WM_TIMER) Watchdog();
                Native.TranslateMessage(ref m);
                Native.DispatchMessage(ref m);
            }
            Uninstall();
        }

        void Install()
        {
            Uninstall();
            hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Log.Info("hook install failed: " + Marshal.GetLastWin32Error());
            lastEvent = Native.GetTickCount();
            Native.GetCursorPos(out lastPt);
        }

        void Uninstall()
        {
            if (hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        }

        void Watchdog()
        {
            // Курсор сдвинулся, а перехват молчит. Один раз — это может быть программный перенос курсора,
            // два раза подряд — перехват снят Windows, ставим заново.
            Native.GetCursorPos(out var p);
            uint now = Native.GetTickCount();
            if ((p.X != lastPt.X || p.Y != lastPt.Y) && now - lastEvent > 1200)
            {
                lastPt = p;
                if (++silentTicks < 2) return;
                silentTicks = 0;
                if (now - lastRehookLog > 60000) { Log.Info("hook was silent, reinstalling"); lastRehookLog = now; }
                Install();
            }
            else silentTicks = 0;
        }

        IntPtr Callback(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0)
            {
                uint msg = (uint)w.ToInt64();
                var d = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.MSLLHOOKSTRUCT));
                lastEvent = Native.GetTickCount();
                lastPt = d.pt;
                try
                {
                    if (msg == Native.WM_MOUSEWHEEL)
                    {
                        if (Zone.Hit(d.pt, out _))
                        {
                            short delta = unchecked((short)(d.mouseData >> 16));
                            bool fine = (Native.GetAsyncKeyState(0x11) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x10) & 0x8000) != 0;
                            Wheel?.Invoke(delta / 120.0, fine, d.pt);
                            return new IntPtr(1);
                        }
                    }
                    else if (msg == Native.WM_MBUTTONDOWN)
                    {
                        if (Settings.Current.MiddleClickMute && Zone.Hit(d.pt, out bool byEdge) && byEdge)
                        {
                            middleEaten = true;
                            MiddleClick?.Invoke(d.pt);
                            return new IntPtr(1);
                        }
                    }
                    else if (msg == Native.WM_MBUTTONUP && middleEaten)
                    {
                        middleEaten = false;
                        return new IntPtr(1);
                    }
                }
                catch { }
            }
            return Native.CallNextHookEx(hook, n, w, l);
        }

        public void Dispose()
        {
            if (tid != 0) Native.PostThreadMessage(tid, WM_STOP, IntPtr.Zero, IntPtr.Zero);
            thread?.Join(1000);
        }
    }

    /// <summary>Где колесо управляет громкостью: над панелью задач и/или у выбранных краёв экрана.</summary>
    internal static class Zone
    {
        public static bool Hit(Native.POINT pt, out bool byEdge)
        {
            byEdge = false;
            var s = Settings.Current;
            if (!s.Enabled) return false;
            var hmon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);

            bool overTaskbar = false;
            if (s.ZoneTaskbar)
            {
                var root = Native.GetAncestor(Native.WindowFromPoint(pt), Native.GA_ROOT);
                var cls = Native.ClassOf(root);
                overTaskbar = cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";
            }

            var m = Native.MonitorInfo(hmon).rcMonitor;
            int e = Math.Max(1, (int)Math.Round(s.EdgeSize * Native.DpiScaleOf(hmon)));
            byEdge = (s.ZoneBottom && pt.Y >= m.Bottom - e) || (s.ZoneTop && pt.Y < m.Top + e)
                  || (s.ZoneLeft && pt.X < m.Left + e) || (s.ZoneRight && pt.X >= m.Right - e);

            if (!overTaskbar && !byEdge) return false;
            if (s.IgnoreFullscreen && !overTaskbar && Native.IsFullscreenOn(hmon)) return false;
            return true;
        }
    }
}
