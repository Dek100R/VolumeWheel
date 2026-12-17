using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace VolumeWheel.UI
{
    internal enum SkinLayout { Bar, Ring, Vertical, Line }

    internal sealed class Skin
    {
        public string Id, Name;
        public SkinLayout Layout;
        public Color Bg1, Bg2, Border, Fg, Fg2, Track, A1, A2;
        public double Radius;
        public Color? Glow;
        public bool Light;
    }

    internal static class Skins
    {
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        public static readonly Skin[] All =
        {
            new Skin { Id = "graphite", Name = "Графит", Layout = SkinLayout.Bar, Radius = 22,
                Bg1 = C("#1E2129"), Bg2 = C("#111318"), Border = C("#30343F"), Fg = C("#F3F4F6"), Fg2 = C("#8F96A3"),
                Track = C("#2B2F39"), A1 = C("#F1DDAE"), A2 = C("#B38B4A") },
            new Skin { Id = "obsidian", Name = "Обсидиан", Layout = SkinLayout.Bar, Radius = 18,
                Bg1 = C("#0B0B0D"), Bg2 = C("#000000"), Border = C("#222226"), Fg = C("#FFFFFF"), Fg2 = C("#8A8A93"),
                Track = C("#232327"), A1 = C("#FFFFFF"), A2 = C("#AEB3BC") },
            new Skin { Id = "aurora", Name = "Аврора", Layout = SkinLayout.Bar, Radius = 22,
                Bg1 = C("#171430"), Bg2 = C("#0B0A18"), Border = C("#2E2858"), Fg = C("#F4F2FF"), Fg2 = C("#9C97C4"),
                Track = C("#26224A"), A1 = C("#A78BFA"), A2 = C("#22D3EE"), Glow = C("#7C5CFF") },
            new Skin { Id = "emerald", Name = "Изумруд", Layout = SkinLayout.Bar, Radius = 22,
                Bg1 = C("#0E1A16"), Bg2 = C("#060C0A"), Border = C("#1F3B32"), Fg = C("#EEFBF5"), Fg2 = C("#86A89A"),
                Track = C("#1A2E27"), A1 = C("#6EE7B7"), A2 = C("#059669"), Glow = C("#10B981") },
            new Skin { Id = "orbit", Name = "Орбита", Layout = SkinLayout.Ring, Radius = 40,
                Bg1 = C("#1E2129"), Bg2 = C("#101217"), Border = C("#30343F"), Fg = C("#F3F4F6"), Fg2 = C("#8F96A3"),
                Track = C("#2A2E38"), A1 = C("#F1DDAE"), A2 = C("#B38B4A") },
            new Skin { Id = "nebula", Name = "Туманность", Layout = SkinLayout.Ring, Radius = 40,
                Bg1 = C("#171430"), Bg2 = C("#0A0916"), Border = C("#2E2858"), Fg = C("#F4F2FF"), Fg2 = C("#9C97C4"),
                Track = C("#25214A"), A1 = C("#F472B6"), A2 = C("#818CF8"), Glow = C("#C026D3") },
            new Skin { Id = "column", Name = "Колонна", Layout = SkinLayout.Vertical, Radius = 39,
                Bg1 = C("#1E2129"), Bg2 = C("#111318"), Border = C("#30343F"), Fg = C("#F3F4F6"), Fg2 = C("#8F96A3"),
                Track = C("#2B2F39"), A1 = C("#F1DDAE"), A2 = C("#B38B4A") },
            new Skin { Id = "line", Name = "Минимал", Layout = SkinLayout.Line, Radius = 23,
                Bg1 = C("#16181D"), Bg2 = C("#0E0F12"), Border = C("#2A2D35"), Fg = C("#F3F4F6"), Fg2 = C("#8F96A3"),
                Track = C("#2B2F39"), A1 = C("#FFFFFF"), A2 = C("#C9CDD4") },
            new Skin { Id = "pearl", Name = "Жемчуг", Layout = SkinLayout.Bar, Radius = 22, Light = true,
                Bg1 = C("#FFFFFF"), Bg2 = C("#ECEDF1"), Border = C("#D7DAE0"), Fg = C("#16181D"), Fg2 = C("#6B7280"),
                Track = C("#DCDFE5"), A1 = C("#D9B56E"), A2 = C("#9C7434") },
        };

        public static Skin Get(string id) => All.FirstOrDefault(s => s.Id == id) ?? All[0];
    }

    internal static class Glyphs
    {
        public const char Mute = '\uE74F', Speakers = '\uE7F5', Headphones = '\uE7F6', Headset = '\uE95B', Monitor = '\uE7F4',
            Bluetooth = '\uE702', Settings = '\uE713', Power = '\uE7E8', Check = '\uE73E', Close = '\uE8BB', Minimize = '\uE921',
            Mouse = '\uE962', Keyboard = '\uE92E', Gamepad = '\uE7FC', Phone = '\uE8EA', Download = '\uE896', Refresh = '\uE72C',
            Info = '\uE946', Brush = '\uE790', Wheel = '\uE8B0', Apps = '\uE71D', Folder = '\uE838', Link = '\uE8A7', Sound = '\uE995';

        public static char Volume(double level, bool muted)
        {
            if (muted) return Mute;
            if (level <= 0.001) return '\uE992';
            if (level < 0.34) return '\uE993';
            if (level < 0.67) return '\uE994';
            return '\uE995';
        }

        public static char Battery(int percent)
        {
            int i = (int)Math.Round(Math.Max(0, Math.Min(100, percent)) / 10.0);
            return i >= 10 ? '\uE83F' : (char)(0xE850 + i);
        }

        public static char ForFormFactor(int ff, bool bt)
        {
            switch (ff)
            {
                case 3: return Headphones;
                case 5: return Headset;
                case 9: return Monitor;
                default: return bt ? Headphones : Speakers;
            }
        }

        public static char ForKind(string kind)
        {
            switch (kind)
            {
                case "audio": return Headphones;
                case "mouse": return Mouse;
                case "keyboard": return Keyboard;
                case "gamepad": return Gamepad;
                default: return Bluetooth;
            }
        }

        static readonly Typeface IconFace = new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        public static FormattedText Icon(char g, double size, Brush b, double ppd) =>
            new FormattedText(g.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, IconFace, size, b, ppd);
    }
}
