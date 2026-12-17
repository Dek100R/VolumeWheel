using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace VolumeWheel.Core
{
    internal sealed class BtDevice
    {
        public Guid Container;
        public string Name;
        public int Percent;
        public string Kind; // audio / mouse / keyboard / gamepad / phone / other
    }

    /// <summary>Заряд подключённых Bluetooth-устройств (то же, что показывает «Параметры → Bluetooth»).</summary>
    internal static class Battery
    {
        [StructLayout(LayoutKind.Sequential)]
        struct DEVPROPKEY { public Guid fmtid; public uint pid; public DEVPROPKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevs(IntPtr classGuid, string enumerator, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA data, ref DEVPROPKEY key, out uint type, byte[] buf, uint size, out uint required, uint flags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInstanceId(IntPtr set, ref SP_DEVINFO_DATA data, StringBuilder id, int size, out int required);

        const uint DIGCF_PRESENT = 2, DIGCF_ALLCLASSES = 4;
        static readonly IntPtr INVALID = new IntPtr(-1);

        static DEVPROPKEY KeyBattery = new DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
        static DEVPROPKEY KeyContainer = new DEVPROPKEY("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);
        static DEVPROPKEY KeyFriendly = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        static DEVPROPKEY KeyDesc = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        static DEVPROPKEY KeyClass = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 9);
        static DEVPROPKEY KeyConnected = new DEVPROPKEY("83DA6326-97A6-4088-9453-A1923F573B29", 15);
        static DEVPROPKEY KeyBatteryTime = new DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 7);

        sealed class Node { public string Id, Name, Cls; public Guid Container; public int Battery = -1; public bool? Connected; public DateTime? BatteryTime; }

        public static List<BtDevice> Scan()
        {
            var nodes = new List<Node>();
            var set = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (set == INVALID || set == IntPtr.Zero) return new List<BtDevice>();
            try
            {
                var data = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                var buf = new byte[1024];
                for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
                {
                    var sb = new StringBuilder(512);
                    if (!SetupDiGetDeviceInstanceId(set, ref data, sb, sb.Capacity, out _)) continue;
                    var id = sb.ToString();
                    int bat = -1;
                    if (SetupDiGetDevicePropertyW(set, ref data, ref KeyBattery, out var t, buf, (uint)buf.Length, out var req, 0) && t == 3 && req >= 1)
                        bat = buf[0];
                    bool bth = id.StartsWith("BTH", StringComparison.OrdinalIgnoreCase);
                    if (!bth && bat < 0) continue;
                    var n = new Node { Id = id, Battery = bat };
                    if (SetupDiGetDevicePropertyW(set, ref data, ref KeyContainer, out t, buf, (uint)buf.Length, out req, 0) && t == 0xD && req >= 16)
                    {
                        var g = new byte[16]; Array.Copy(buf, g, 16); n.Container = new Guid(g);
                    }
                    if (SetupDiGetDevicePropertyW(set, ref data, ref KeyConnected, out t, buf, (uint)buf.Length, out req, 0) && t == 0x11 && req >= 1)
                        n.Connected = buf[0] != 0;
                    if (bat >= 0 && SetupDiGetDevicePropertyW(set, ref data, ref KeyBatteryTime, out t, buf, (uint)buf.Length, out req, 0) && t == 0x10 && req >= 8)
                        n.BatteryTime = DateTime.FromFileTimeUtc(BitConverter.ToInt64(buf, 0));
                    n.Name = Str(set, ref data, KeyFriendly, buf) ?? Str(set, ref data, KeyDesc, buf);
                    n.Cls = Str(set, ref data, KeyClass, buf);
                    nodes.Add(n);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }

            var result = new List<BtDevice>();
            foreach (var grp in nodes.Where(n => n.Container != Guid.Empty).GroupBy(n => n.Container))
            {
                var withBat = grp.Where(n => n.Battery >= 0 && n.Battery <= 100).ToList();
                if (withBat.Count == 0) continue;
                // Только подключённые: признак подключения есть — по нему; нет — по свежести данных о заряде.
                if (grp.Any(n => n.Connected.HasValue))
                {
                    if (!grp.Any(n => n.Connected == true)) continue;
                }
                else if (!withBat.Any(n => n.BatteryTime.HasValue && DateTime.UtcNow - n.BatteryTime.Value < TimeSpan.FromHours(6))) continue;
                // Имя устройства — у основного узла BTHENUM\DEV_… / BTHLE\DEV_…, иначе самое короткое.
                var main = grp.FirstOrDefault(n => n.Name != null && n.Id.IndexOf("\\DEV_", StringComparison.OrdinalIgnoreCase) > 0);
                var name = main?.Name ?? grp.Where(n => n.Name != null).OrderBy(n => n.Name.Length).Select(n => n.Name).FirstOrDefault() ?? "Bluetooth";
                result.Add(new BtDevice { Container = grp.Key, Name = name, Percent = withBat.Max(n => n.Battery), Kind = KindOf(grp) });
            }
            return result.OrderBy(d => d.Name).ToList();
        }

        static string KindOf(IEnumerable<Node> grp)
        {
            var classes = string.Join(" ", grp.Select(n => n.Cls ?? "")).ToLowerInvariant();
            var names = string.Join(" ", grp.Select(n => n.Name ?? "")).ToLowerInvariant();
            if (classes.Contains("audioendpoint") || classes.Contains("media") || names.Contains("hands-free") || names.Contains("a2dp")) return "audio";
            if (classes.Contains("mouse") || names.Contains("mouse") || names.Contains("мышь")) return "mouse";
            if (classes.Contains("keyboard") || names.Contains("keyboard") || names.Contains("клавиатур")) return "keyboard";
            if (names.Contains("controller") || names.Contains("gamepad") || names.Contains("xbox")) return "gamepad";
            return "other";
        }

        static string Str(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key, byte[] buf)
        {
            if (SetupDiGetDevicePropertyW(set, ref data, ref key, out var t, buf, (uint)buf.Length, out var req, 0) && t == 0x12 && req >= 2)
                return Encoding.Unicode.GetString(buf, 0, (int)req).TrimEnd('\0');
            return null;
        }

        /// <summary>Подробности для самопроверки.</summary>
        public static string Dump()
        {
            var sb = new StringBuilder();
            foreach (var d in Scan()) sb.AppendLine($"  {d.Name} [{d.Kind}] {d.Percent}% container={d.Container}");
            return sb.Length == 0 ? "  (нет устройств с зарядом)\n" : sb.ToString();
        }
    }
}
