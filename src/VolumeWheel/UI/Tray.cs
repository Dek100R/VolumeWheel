using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace VolumeWheel.UI
{
    /// <summary>Значок в трее: показывает уровень/без звука/выключено, точка — есть обновление.</summary>
    internal sealed class Tray : IDisposable
    {
        readonly WF.NotifyIcon ni;
        IntPtr hicon;
        string lastKey;
        static string iconFont;

        public event Action LeftClick, RightClick, MiddleClick;

        public Tray()
        {
            ni = new WF.NotifyIcon { Text = "Volume Wheel", Visible = false };
            ni.MouseClick += (s, e) =>
            {
                if (e.Button == WF.MouseButtons.Left) LeftClick?.Invoke();
                else if (e.Button == WF.MouseButtons.Right) RightClick?.Invoke();
                else if (e.Button == WF.MouseButtons.Middle) MiddleClick?.Invoke();
            };
        }

        public void Show() { ni.Visible = true; }

        public void Update(double level, bool muted, bool enabled, bool updateDot, string tip)
        {
            var t = tip.Length > 63 ? tip.Substring(0, 62) + "…" : tip;
            if (ni.Text != t) ni.Text = t;
            char g = Glyphs.Volume(level, muted);
            bool light = LightTaskbar();
            string key = $"{g}|{enabled}|{updateDot}|{light}|{WF.SystemInformation.SmallIconSize.Width}";
            if (key == lastKey) return;
            lastKey = key;
            var old = hicon;
            hicon = Draw(g, enabled, updateDot, light);
            ni.Icon = Icon.FromHandle(hicon);
            if (old != IntPtr.Zero) Core.Native.DestroyIcon(old);
        }

        public void Balloon(string title, string text) => ni.ShowBalloonTip(4000, title, text, WF.ToolTipIcon.None);

        static bool LightTaskbar()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k?.GetValue("SystemUsesLightTheme") is int v && v == 1;
            }
            catch { return false; }
        }

        static string IconFontName()
        {
            if (iconFont != null) return iconFont;
            foreach (var name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                using (var f = new Font(name, 10f))
                    if (f.Name == name) return iconFont = name;
            return iconFont = "Segoe MDL2 Assets";
        }

        static IntPtr Draw(char glyph, bool enabled, bool dot, bool light)
        {
            int size = Math.Max(16, WF.SystemInformation.SmallIconSize.Width);
            using (var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var fg = light ? Color.FromArgb(28, 28, 30) : Color.White;
                if (!enabled) fg = Color.FromArgb(150, fg);
                using (var font = new Font(IconFontName(), size * 0.78f, GraphicsUnit.Pixel))
                using (var br = new SolidBrush(fg))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(glyph.ToString(), font, br, new RectangleF(0, 0, size, size + size * 0.06f), sf);
                if (!enabled)
                    using (var pen = new Pen(Color.FromArgb(230, 232, 112, 122), Math.Max(1.5f, size / 10f)))
                        g.DrawLine(pen, size * 0.15f, size * 0.85f, size * 0.85f, size * 0.15f);
                if (dot)
                {
                    float d = size * 0.36f;
                    using (var b = new SolidBrush(Color.FromArgb(255, 222, 190, 120)))
                        g.FillEllipse(b, size - d - 0.5f, 0.5f, d, d);
                }
                return bmp.GetHicon();
            }
        }

        public void Dispose()
        {
            ni.Visible = false;
            ni.Dispose();
            if (hicon != IntPtr.Zero) Core.Native.DestroyIcon(hicon);
        }
    }
}
