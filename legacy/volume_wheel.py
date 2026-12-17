"""
VolumeWheel — громкость колесом мыши у нижнего края экрана (как Volume2).

Возможности:
  * колесо у нижнего края экрана -> громкость, средняя кнопка -> Mute
  * иконка в трее с меню (темы, позиция, шаг, зона, автозапуск, ярлык)
  * автозапуск с Windows (реестр HKCU\\...\\Run)
  * ярлык на рабочем столе
  * темы всплывающего индикатора
  * один экземпляр программы, настройки в %APPDATA%\\VolumeWheel\\config.json

Запуск из исходников:  pythonw volume_wheel.py
Сборка в exe:          build.bat
"""
# Восстановлено из VolumeWheel.exe (байткод Python 3.14) 2026-12-17. Логика 1:1 с exe.

import ctypes
import json
import os
import queue
import subprocess
import sys
import tkinter as tk
import winreg
from ctypes import POINTER, cast, wintypes

APP_NAME = "VolumeWheel"
CONFIG_DIR = os.path.join(os.environ.get("APPDATA", os.path.expanduser("~")), APP_NAME)
CONFIG_PATH = os.path.join(CONFIG_DIR, "config.json")
ICON_PATH = os.path.join(CONFIG_DIR, "icon.ico")
RUN_KEY = r"Software\Microsoft\Windows\CurrentVersion\Run"


# ---------- иконка ----------
def make_icon(size=256, disabled=False):
    from PIL import Image, ImageDraw

    S = size * 4  # рисуем крупно, потом уменьшаем (сглаживание)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    bg = (120, 120, 120, 255) if disabled else (43, 140, 255, 255)
    d.rounded_rectangle((0, 0, S - 1, S - 1), radius=int(S * 0.22), fill=bg)

    k = S * 0.6 / 24
    ox = oy = S * 0.2
    P = lambda x, y: (ox + x * k, oy + y * k)
    white = (255, 255, 255, 255)

    d.polygon([P(*p) for p in ((2, 9), (6, 9), (11, 4.5), (11, 19.5), (6, 15), (2, 15))], fill=white)
    cx, cy = P(12, 12)
    w = max(2, int(k * 1.8))
    if disabled:
        d.line([P(15, 9), P(21, 15)], fill=white, width=w)
        d.line([P(21, 9), P(15, 15)], fill=white, width=w)
    else:
        for r in (4, 7.5):
            d.arc((cx - r * k, cy - r * k, cx + r * k, cy + r * k), -45, 45, fill=white, width=w)
    return img.resize((size, size), Image.LANCZOS)


def save_ico(path):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    make_icon(256).save(
        path, format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )


if len(sys.argv) >= 2 and sys.argv[1] == "--make-icon":
    save_ico(sys.argv[2] if len(sys.argv) > 2 else "icon.ico")
    sys.exit(0)


import pystray  # noqa: E402
from comtypes import CLSCTX_ALL  # noqa: E402
from pycaw.pycaw import AudioUtilities, IAudioEndpointVolume  # noqa: E402
from pynput import mouse  # noqa: E402

# ---------- настройки ----------
DEFAULTS = {
    "enabled": True,
    "theme": "Тёмная",
    "position": "bottom",
    "step": 2,
    "edge": 8,
}
cfg = dict(DEFAULTS)


def load_config():
    try:
        with open(CONFIG_PATH, "r", encoding="utf-8") as f:
            cfg.update({k: v for k, v in json.load(f).items() if k in DEFAULTS})
    except Exception:
        pass


def save_config():
    try:
        os.makedirs(CONFIG_DIR, exist_ok=True)
        with open(CONFIG_PATH, "w", encoding="utf-8") as f:
            json.dump(cfg, f, ensure_ascii=False, indent=2)
    except Exception:
        pass


# ---------- темы индикатора ----------
THEMES = {
    "Тёмная": dict(bg="#202020", fg="#ffffff", accent="#4cc2ff", track="#4a4a4a",
                   border="#333333", r=16, alpha=0.95, w=320, h=72, bar=8),
    "Светлая": dict(bg="#f3f3f3", fg="#1b1b1b", accent="#0067c0", track="#cfcfcf",
                    border="#d0d0d0", r=16, alpha=0.97, w=320, h=72, bar=8),
    "Неон": dict(bg="#0b0b1a", fg="#e8e8ff", accent="#00ffa3", track="#26264a",
                 border="#00ffa3", r=10, alpha=0.95, w=340, h=72, bar=8),
    "Закат": dict(bg="#2b1b2e", fg="#ffe9d6", accent="#ff7a59", track="#4d3350",
                  border="#5a3a5e", r=24, alpha=0.95, w=320, h=72, bar=10),
    "Минимал": dict(bg="#000000", fg="#ffffff", accent="#ffffff", track="#3a3a3a",
                    border="#000000", r=6, alpha=0.85, w=260, h=44, bar=4),
}

POSITIONS = {"bottom": "Снизу", "top": "Сверху", "center": "По центру"}
STEPS = [1, 2, 5, 10]
EDGES = {4: "Тонкая (4 px)", 8: "Обычная (8 px)", 20: "Широкая (20 px)"}

# ---------- WinAPI ----------
user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)  # per-monitor DPI aware
except Exception:
    user32.SetProcessDPIAware()

WM_MOUSEWHEEL = 0x020A
WM_MBUTTONDOWN = 0x0207
WM_MBUTTONUP = 0x0208


class MONITORINFO(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("rcMonitor", wintypes.RECT),
                ("rcWork", wintypes.RECT), ("dwFlags", wintypes.DWORD)]


user32.MonitorFromPoint.argtypes = [wintypes.POINT, wintypes.DWORD]
user32.MonitorFromPoint.restype = wintypes.HANDLE
user32.GetMonitorInfoW.argtypes = [wintypes.HANDLE, POINTER(MONITORINFO)]
user32.GetMonitorInfoW.restype = wintypes.BOOL
user32.GetAncestor.argtypes = [wintypes.HWND, wintypes.UINT]
user32.GetAncestor.restype = wintypes.HWND
user32.GetWindowLongW.argtypes = [wintypes.HWND, ctypes.c_int]
user32.GetWindowLongW.restype = ctypes.c_long
user32.SetWindowLongW.argtypes = [wintypes.HWND, ctypes.c_int, ctypes.c_long]
user32.SetWindowLongW.restype = ctypes.c_long


def bottom_zone_hit(x, y):
    """Если курсор в полосе у нижнего края своего монитора — рабочая область этого монитора, иначе None."""
    hmon = user32.MonitorFromPoint(wintypes.POINT(x, y), 2)  # MONITOR_DEFAULTTONEAREST
    info = MONITORINFO()
    info.cbSize = ctypes.sizeof(MONITORINFO)
    if not user32.GetMonitorInfoW(hmon, ctypes.byref(info)):
        return None
    if y >= info.rcMonitor.bottom - int(cfg["edge"]):
        w = info.rcWork
        return (w.left, w.top, w.right, w.bottom)
    return None


def primary_work_area():
    r = wintypes.RECT()
    user32.SystemParametersInfoW(48, 0, ctypes.byref(r), 0)  # SPI_GETWORKAREA
    return (r.left, r.top, r.right, r.bottom)


def dpi_scale():
    try:
        return user32.GetDpiForSystem() / 96.0
    except Exception:
        return 1.0


def get_endpoint_volume():
    speakers = AudioUtilities.GetSpeakers()
    if hasattr(speakers, "EndpointVolume"):  # новый pycaw
        return speakers.EndpointVolume
    iface = speakers.Activate(IAudioEndpointVolume._iid_, CLSCTX_ALL, None)
    return cast(iface, POINTER(IAudioEndpointVolume))


# ---------- автозапуск и ярлык ----------
def _script_path():
    return os.path.abspath(sys.argv[0])


def _pythonw():
    pw = os.path.join(os.path.dirname(sys.executable), "pythonw.exe")
    return pw if os.path.exists(pw) else sys.executable


def launch_parts():
    """(exe, аргументы) для запуска программы."""
    if getattr(sys, "frozen", False):
        return sys.executable, ""
    return _pythonw(), f'"{_script_path()}"'


def launch_command():
    exe, args = launch_parts()
    return f'"{exe}" {args}'.strip()


def is_autostart():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY) as k:
            return winreg.QueryValueEx(k, APP_NAME)[0] == launch_command()
    except OSError:
        return False


def set_autostart(enable):
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY, 0, winreg.KEY_SET_VALUE) as k:
        if enable:
            winreg.SetValueEx(k, APP_NAME, 0, winreg.REG_SZ, launch_command())
        else:
            try:
                winreg.DeleteValue(k, APP_NAME)
            except FileNotFoundError:
                pass


def create_desktop_shortcut():
    save_ico(ICON_PATH)
    exe, args = launch_parts()
    q = lambda s: s.replace("'", "''")
    ps = (
        "$d=[Environment]::GetFolderPath('Desktop');"
        "$s=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $d 'Volume Wheel.lnk'));"
        f"$s.TargetPath='{q(exe)}';$s.Arguments='{q(args)}';"
        f"$s.WorkingDirectory='{q(os.path.dirname(exe))}';"
        f"$s.IconLocation='{q(ICON_PATH)}';$s.Description='Volume Wheel';$s.Save()"
    )
    subprocess.run(
        ["powershell", "-NoProfile", "-WindowStyle", "Hidden", "-Command", ps],
        creationflags=0x08000000, check=True,  # CREATE_NO_WINDOW
    )


# ---------- всплывающий индикатор (OSD) ----------
KEY = "#010101"  # цвет-ключ прозрачности окна


def rrect(c, x1, y1, x2, y2, r, **kw):
    pts = [x1 + r, y1, x2 - r, y1, x2, y1, x2, y1 + r, x2, y2 - r, x2, y2,
           x2 - r, y2, x1 + r, y2, x1, y2, x1, y2 - r, x1, y1 + r, x1, y1]
    return c.create_polygon(pts, smooth=True, **kw)


class OSD:
    def __init__(self, root):
        self.root = root
        self.scale = dpi_scale()
        self.win = tk.Toplevel(root)
        self.win.withdraw()
        self.win.overrideredirect(True)
        self.win.configure(bg=KEY)
        self.win.attributes("-topmost", True)
        self.win.attributes("-transparentcolor", KEY)
        self.canvas = tk.Canvas(self.win, bg=KEY, highlightthickness=0, bd=0)
        self.canvas.pack()
        self.job = None
        self.alpha = 0.95
        self.styled = False

    def S(self, v):
        return int(round(v * self.scale))

    def _speaker(self, c, x, y, size, level, muted, color):
        k = size / 24.0
        P = lambda px, py: (x + px * k, y + py * k)
        pts = [P(*p) for p in ((2, 9), (6, 9), (11, 4.5), (11, 19.5), (6, 15), (2, 15))]
        c.create_polygon([v for p in pts for v in p], fill=color, outline=color)
        w = max(2, int(k * 1.8))
        cx, cy = P(12, 12)
        if muted or level <= 0:
            a, b, c2, d2 = P(15, 9), P(21, 15), P(21, 9), P(15, 15)
            c.create_line(*a, *b, fill=color, width=w, capstyle="round")
            c.create_line(*c2, *d2, fill=color, width=w, capstyle="round")
            return
        for r, thr in ((3.5, 0.0), (6.5, 0.34), (9.5, 0.67)):
            if level > thr:
                c.create_arc(cx - r * k, cy - r * k, cx + r * k, cy + r * k,
                             start=-45, extent=90, style="arc", outline=color, width=w)

    def show(self, level, muted, work):
        th = THEMES.get(cfg["theme"], THEMES["Тёмная"])
        S = self.S
        W, H = S(th["w"]), S(th["h"])
        c = self.canvas
        c.config(width=W, height=H)
        c.delete("all")

        rrect(c, 1, 1, W - 2, H - 2, S(th["r"]), fill=th["bg"], outline=th["border"], width=2)

        pad = S(20)
        isz = S(30 if th["h"] >= 60 else 22)
        self._speaker(c, pad, (H - isz) / 2, isz, level, muted, th["fg"])

        pct_font = ("Segoe UI", -S(18 if th["h"] >= 60 else 14), "bold")
        c.create_text(W - pad, H / 2, text="Mute" if muted else f"{round(level * 100)}",
                      anchor="e", fill=th["fg"], font=pct_font)

        x1 = pad + isz + S(16)
        x2 = W - pad - S(46 if th["h"] >= 60 else 40)
        bh = S(th["bar"])
        y = H / 2
        inset = bh / 2
        c.create_line(x1 + inset, y, x2 - inset, y, width=bh, capstyle="round", fill=th["track"])
        if not muted and level > 0:
            xe = x1 + inset + (x2 - x1 - bh) * level
            c.create_line(x1 + inset, y, xe, y, width=bh, capstyle="round", fill=th["accent"])

        l, t, r, b = work
        x = l + (r - l - W) // 2
        pos = cfg["position"]
        if pos == "top":
            yy = t + S(24)
        elif pos == "center":
            yy = t + (b - t - H) // 2
        else:
            yy = b - H - S(24)
        self.win.geometry(f"{W}x{H}+{x}+{yy}")

        if self.job:
            self.root.after_cancel(self.job)
        self.alpha = th["alpha"]
        self.win.attributes("-alpha", self.alpha)
        self.win.attributes("-topmost", True)
        self.win.deiconify()
        self.win.lift()
        if not self.styled:
            self._click_through()
        self.job = self.root.after(900, lambda: self._fade(1.0))

    def _click_through(self):
        """Окно не ловит клики и не появляется на панели задач."""
        try:
            self.win.update_idletasks()
            hwnd = user32.GetAncestor(self.win.winfo_id(), 2)  # GA_ROOT
            ex = user32.GetWindowLongW(hwnd, -20)  # GWL_EXSTYLE
            # WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
            user32.SetWindowLongW(hwnd, -20, ex | 0x80000 | 0x20 | 0x80 | 0x08000000)
            self.styled = True
        except Exception:
            pass

    def _fade(self, a):
        if a <= 0.1:
            self.win.withdraw()
            self.job = None
            return
        self.win.attributes("-alpha", a * self.alpha)
        self.job = self.root.after(20, lambda: self._fade(a - 0.15))


# ---------- главный цикл ----------
def main():
    if sys.platform != "win32":
        sys.exit("Приложение работает только в Windows.")

    mutex = kernel32.CreateMutexW(None, False, "VolumeWheel_SingleInstance")  # noqa: F841 (держим до выхода)
    if kernel32.GetLastError() == 183:  # ERROR_ALREADY_EXISTS
        return

    load_config()
    first_run = not os.path.exists(CONFIG_PATH)
    if cfg["theme"] not in THEMES:
        cfg["theme"] = DEFAULTS["theme"]

    events = queue.Queue()
    root = tk.Tk()
    root.withdraw()
    osd = OSD(root)
    listener = None

    # хук мыши (поток pynput): только кладёт события в очередь
    def win32_filter(msg, data):
        if not cfg["enabled"]:
            return False
        if msg == WM_MOUSEWHEEL:
            work = bottom_zone_hit(data.pt.x, data.pt.y)
            if work:
                events.put(("wheel", ctypes.c_short(data.mouseData >> 16).value, work))
                listener.suppress_event()
        elif msg in (WM_MBUTTONDOWN, WM_MBUTTONUP):
            work = bottom_zone_hit(data.pt.x, data.pt.y)
            if work:
                if msg == WM_MBUTTONDOWN:
                    events.put(("mute", 0, work))
                listener.suppress_event()
        return False

    listener = mouse.Listener(win32_event_filter=win32_filter)
    listener.start()

    icon = None

    def refresh_icon():
        if icon:
            icon.icon = make_icon(64, disabled=not cfg["enabled"])
            icon.update_menu()

    def toggle_enabled(i, item):
        cfg["enabled"] = not cfg["enabled"]
        save_config()
        refresh_icon()

    def set_theme(name):
        def act(i, item):
            cfg["theme"] = name
            save_config()
            events.put(("preview", 0, None))
        return act

    def set_pos(key):
        def act(i, item):
            cfg["position"] = key
            save_config()
            events.put(("preview", 0, None))
        return act

    def set_step(v):
        def act(i, item):
            cfg["step"] = v
            save_config()
        return act

    def set_edge(v):
        def act(i, item):
            cfg["edge"] = v
            save_config()
        return act

    def toggle_autostart(i, item):
        try:
            set_autostart(not is_autostart())
        except Exception as e:
            i.notify(f"Не удалось изменить автозапуск: {e}", "Volume Wheel")

    def make_shortcut(i, item):
        try:
            create_desktop_shortcut()
            i.notify("Ярлык создан на рабочем столе.", "Volume Wheel")
        except Exception as e:
            i.notify(f"Не удалось создать ярлык: {e}", "Volume Wheel")

    def quit_app(i, item):
        events.put(("quit", 0, None))

    Item, Menu = pystray.MenuItem, pystray.Menu
    menu = Menu(
        Item("Показать громкость", lambda i, it: events.put(("preview", 0, None)),
             default=True, visible=False),
        Item("Включено", toggle_enabled, checked=lambda it: cfg["enabled"]),
        Menu.SEPARATOR,
        Item("Тема индикатора", Menu(*[
            Item(n, set_theme(n), checked=lambda it, n=n: cfg["theme"] == n, radio=True)
            for n in THEMES])),
        Item("Позиция индикатора", Menu(*[
            Item(t, set_pos(k), checked=lambda it, k=k: cfg["position"] == k, radio=True)
            for k, t in POSITIONS.items()])),
        Item("Шаг громкости", Menu(*[
            Item(f"{v}%", set_step(v), checked=lambda it, v=v: cfg["step"] == v, radio=True)
            for v in STEPS])),
        Item("Зона у нижнего края", Menu(*[
            Item(t, set_edge(v), checked=lambda it, v=v: cfg["edge"] == v, radio=True)
            for v, t in EDGES.items()])),
        Menu.SEPARATOR,
        Item("Запускать вместе с Windows", toggle_autostart, checked=lambda it: is_autostart()),
        Item("Создать ярлык на рабочем столе", make_shortcut),
        Menu.SEPARATOR,
        Item("Выход", quit_app),
    )

    icon = pystray.Icon(APP_NAME, make_icon(64, disabled=not cfg["enabled"]), "Volume Wheel", menu)
    icon.run_detached()
    if first_run:
        save_config()
        try:
            icon.notify("Работает в трее. Крутите колесо у нижнего края экрана.", "Volume Wheel")
        except Exception:
            pass

    # очередь событий обрабатывается в потоке tkinter
    def poll():
        try:
            while True:
                kind, delta, work = events.get_nowait()
                if kind == "quit":
                    root.quit()
                    return
                try:
                    vol = get_endpoint_volume()
                    if kind == "wheel":
                        level = vol.GetMasterVolumeLevelScalar() + delta / 120.0 * cfg["step"] / 100.0
                        level = min(1.0, max(0.0, level))
                        vol.SetMasterVolumeLevelScalar(level, None)
                        if level > 0 and vol.GetMute():
                            vol.SetMute(0, None)
                    elif kind == "mute":
                        vol.SetMute(0 if vol.GetMute() else 1, None)
                    osd.show(vol.GetMasterVolumeLevelScalar(), bool(vol.GetMute()),
                             work or primary_work_area())
                except Exception:
                    pass
        except queue.Empty:
            pass
        root.after(15, poll)

    poll()
    try:
        root.mainloop()
    except KeyboardInterrupt:
        pass
    finally:
        listener.stop()
        try:
            icon.stop()
        except Exception:
            pass


if __name__ == "__main__":
    main()
