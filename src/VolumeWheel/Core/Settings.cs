using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace VolumeWheel.Core
{
    [DataContract]
    internal sealed class Settings
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VolumeWheel");
        static readonly string FilePath = Path.Combine(Dir, "settings.json");
        static readonly string LegacyPath = Path.Combine(Dir, "config.json");

        public static Settings Current { get; private set; } = new Settings();
        public static event Action Changed;

        // Основное
        [DataMember] public bool Enabled;
        [DataMember] public bool MiddleClickMute;
        [DataMember] public bool IgnoreFullscreen;
        [DataMember] public bool OsdOnExternalChange;
        // Колесо
        [DataMember] public int Step;            // %
        [DataMember] public int FineStep;        // % при зажатом Ctrl/Shift
        [DataMember] public bool Acceleration;
        // Зоны
        [DataMember] public bool ZoneTaskbar;
        [DataMember] public bool ZoneBottom;
        [DataMember] public bool ZoneTop;
        [DataMember] public bool ZoneLeft;
        [DataMember] public bool ZoneRight;
        [DataMember] public int EdgeSize;        // px при 100% масштабе
        // Индикатор
        [DataMember] public string Skin;
        [DataMember] public string OsdPosition;  // bottom / top / center / cursor
        [DataMember] public int OsdScale;        // %
        [DataMember] public int OsdTimeoutMs;
        [DataMember] public bool OsdShowDevice;
        // Обновления
        [DataMember] public bool AutoCheckUpdates;
        [DataMember] public bool AutoInstallUpdates;
        [DataMember] public string SkippedVersion;
        [DataMember] public DateTime LastUpdateCheck;
        [DataMember] public bool WelcomeShown;

        public Settings() { Defaults(); }

        [OnDeserializing] void OnDeserializing(StreamingContext c) => Defaults();

        void Defaults()
        {
            Enabled = true; MiddleClickMute = true; IgnoreFullscreen = true; OsdOnExternalChange = false;
            Step = 2; FineStep = 1; Acceleration = true;
            ZoneTaskbar = true; ZoneBottom = true; ZoneTop = false; ZoneLeft = false; ZoneRight = false; EdgeSize = 8;
            Skin = "graphite"; OsdPosition = "bottom"; OsdScale = 100; OsdTimeoutMs = 1400; OsdShowDevice = true;
            AutoCheckUpdates = true; AutoInstallUpdates = false; SkippedVersion = ""; LastUpdateCheck = DateTime.MinValue;
        }

        void Clamp()
        {
            Step = Math.Max(1, Math.Min(25, Step));
            FineStep = Math.Max(1, Math.Min(Step, FineStep));
            EdgeSize = Math.Max(1, Math.Min(64, EdgeSize));
            OsdScale = Math.Max(60, Math.Min(200, OsdScale));
            OsdTimeoutMs = Math.Max(400, Math.Min(10000, OsdTimeoutMs));
            if (OsdPosition != "top" && OsdPosition != "center" && OsdPosition != "cursor") OsdPosition = "bottom";
            if (string.IsNullOrEmpty(Skin)) Skin = "graphite";
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    using (var fs = File.OpenRead(FilePath))
                        Current = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(fs) ?? new Settings();
                }
                else if (File.Exists(LegacyPath))
                {
                    ImportLegacy(File.ReadAllText(LegacyPath, Encoding.UTF8));
                }
            }
            catch (Exception e) { Log.Error("settings load", e); Current = new Settings(); }
            Current.Clamp();
        }

        /// <summary>Перенос настроек старой версии на Python.</summary>
        static void ImportLegacy(string json)
        {
            var s = new Settings();
            var m = Regex.Match(json, "\"step\"\\s*:\\s*(\\d+)"); if (m.Success) s.Step = int.Parse(m.Groups[1].Value);
            m = Regex.Match(json, "\"edge\"\\s*:\\s*(\\d+)"); if (m.Success) s.EdgeSize = int.Parse(m.Groups[1].Value);
            m = Regex.Match(json, "\"enabled\"\\s*:\\s*(true|false)"); if (m.Success) s.Enabled = m.Groups[1].Value == "true";
            m = Regex.Match(json, "\"position\"\\s*:\\s*\"(\\w+)\""); if (m.Success) s.OsdPosition = m.Groups[1].Value;
            s.WelcomeShown = true;
            Current = s;
            Log.Info("imported legacy config");
        }

        public static void Save()
        {
            try
            {
                Current.Clamp();
                Directory.CreateDirectory(Dir);
                var tmp = FilePath + ".tmp";
                using (var fs = File.Create(tmp))
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(fs, Encoding.UTF8, false, true))
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(w, Current);
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch (Exception e) { Log.Error("settings save", e); }
            Changed?.Invoke();
        }
    }
}
