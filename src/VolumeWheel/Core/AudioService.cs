using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace VolumeWheel.Core
{
    internal sealed class AudioDevice
    {
        public string Id, Name;
        public int FormFactor = 10;      // 1 колонки, 3 наушники, 5 гарнитура, 9 HDMI...
        public bool IsDefault, IsBluetooth;
        public Guid ContainerId;
        public int? Battery;
    }

    /// <summary>Звук одной программы (все её сессии вместе).</summary>
    internal sealed class AppAudio
    {
        public string Key, Name, ExePath;
        public bool IsSystem;
        public readonly List<ISimpleAudioVolume> Volumes = new List<ISimpleAudioVolume>();
        public float? Demo;

        public float Level
        {
            get { if (Demo.HasValue) return Demo.Value; foreach (var v in Volumes) if (v.GetMasterVolume(out var l) == 0) return l; return 0; }
            set { if (Demo.HasValue) { Demo = value; return; } var g = AudioService.Context; foreach (var v in Volumes) v.SetMasterVolume(Math.Max(0, Math.Min(1, value)), ref g); }
        }

        public bool Muted
        {
            get { foreach (var v in Volumes) if (v.GetMute(out var m) == 0) return m; return false; }
            set { var g = AudioService.Context; foreach (var v in Volumes) v.SetMute(value, ref g); }
        }
    }

    /// <summary>Громкость устройства по умолчанию, список устройств, переключение, микшер программ.</summary>
    internal sealed class AudioService : IDisposable
    {
        public static Guid Context = new Guid("6f1c8c43-1f7e-4c8e-9f54-5b0d7a1e2d11");
        const uint CLSCTX_ALL = 23, DEVICE_STATE_ACTIVE = 1;
        static Guid IID_EndpointVolume = typeof(IAudioEndpointVolume).GUID;
        static Guid IID_SessionManager2 = typeof(IAudioSessionManager2).GUID;

        readonly Dispatcher ui;
        readonly IMMDeviceEnumerator en;
        readonly DeviceNotifier notifier;
        readonly VolumeNotifier volNotifier;
        IMMDevice device;
        IAudioEndpointVolume vol;
        DispatcherTimer debounce;

        public string DefaultId { get; private set; }
        public string DefaultName { get; private set; } = "";
        public event Action DevicesChanged;
        /// <summary>уровень, без звука, изменено не нами.</summary>
        public event Action<float, bool, bool> VolumeChanged;

        public AudioService(Dispatcher ui)
        {
            this.ui = ui;
            en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            notifier = new DeviceNotifier(this);
            volNotifier = new VolumeNotifier(this);
            en.RegisterEndpointNotificationCallback(notifier);
            Bind();
        }

        public bool HasDevice => vol != null;

        void Bind()
        {
            try
            {
                if (vol != null) { try { vol.UnregisterControlChangeNotify(volNotifier); } catch { } }
                vol = null; device = null; DefaultId = null; DefaultName = "";
                if (en.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var d) != 0 || d == null) return;
                device = d;
                d.GetId(out var id);
                DefaultId = id;
                d.OpenPropertyStore(0, out var store);
                DefaultName = PropVariant.GetString(store, PropKeys.FriendlyName) ?? "";
                var iid = IID_EndpointVolume;
                if (d.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out var o) == 0)
                {
                    vol = (IAudioEndpointVolume)o;
                    vol.RegisterControlChangeNotify(volNotifier);
                }
            }
            catch (Exception e) { Log.Error("audio bind", e); }
        }

        public float Level
        {
            get { try { if (vol != null && vol.GetMasterVolumeLevelScalar(out var l) == 0) return l; } catch { } return 0; }
            set { try { var g = Context; vol?.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, value)), ref g); } catch (Exception e) { Log.Error("set level", e); } }
        }

        public bool Muted
        {
            get { try { if (vol != null && vol.GetMute(out var m) == 0) return m; } catch { } return false; }
            set { try { var g = Context; vol?.SetMute(value, ref g); } catch (Exception e) { Log.Error("set mute", e); } }
        }

        public List<AudioDevice> GetOutputs()
        {
            var list = new List<AudioDevice>();
            try
            {
                if (en.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out var col) != 0) return list;
                col.GetCount(out var n);
                for (uint i = 0; i < n; i++)
                {
                    if (col.Item(i, out var d) != 0) continue;
                    d.GetId(out var id);
                    d.OpenPropertyStore(0, out var store);
                    var enumName = PropVariant.GetString(store, PropKeys.EnumeratorName) ?? "";
                    list.Add(new AudioDevice
                    {
                        Id = id,
                        Name = PropVariant.GetString(store, PropKeys.FriendlyName) ?? id,
                        FormFactor = PropVariant.GetUInt(store, PropKeys.FormFactor, 10),
                        ContainerId = PropVariant.GetGuid(store, PropKeys.ContainerId),
                        IsBluetooth = enumName.StartsWith("BTH", StringComparison.OrdinalIgnoreCase),
                        IsDefault = id == DefaultId,
                    });
                }
            }
            catch (Exception e) { Log.Error("enum outputs", e); }
            return list.OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name).ToList();
        }

        public void SetDefault(string id)
        {
            try
            {
                var pc = (IPolicyConfig)new PolicyConfigClientCom();
                pc.SetDefaultEndpoint(id, ERole.Console);
                pc.SetDefaultEndpoint(id, ERole.Multimedia);
                pc.SetDefaultEndpoint(id, ERole.Communications);
                Marshal.ReleaseComObject(pc);
            }
            catch (Exception e) { Log.Error("set default", e); }
        }

        public List<AppAudio> GetApps()
        {
            var map = new Dictionary<string, AppAudio>();
            try
            {
                if (device == null) return new List<AppAudio>();
                var iid = IID_SessionManager2;
                if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out var o) != 0) return new List<AppAudio>();
                var mgr = (IAudioSessionManager2)o;
                if (mgr.GetSessionEnumerator(out var e) != 0) return new List<AppAudio>();
                e.GetCount(out var n);
                for (int i = 0; i < n; i++)
                {
                    if (e.GetSession(i, out var s) != 0 || s == null) continue;
                    s.GetState(out var state);
                    if (state == 2) continue; // expired
                    s.GetProcessId(out var pid);
                    bool system = s.IsSystemSoundsSession() == 0;
                    string path = system ? null : Native.ProcessPath(pid);
                    if (!system && path == null) continue;
                    string key = system ? "#system" : path.ToLowerInvariant();
                    if (!map.TryGetValue(key, out var app))
                    {
                        app = new AppAudio { Key = key, ExePath = path, IsSystem = system, Name = system ? "Системные звуки" : AppName(path, s) };
                        map[key] = app;
                    }
                    app.Volumes.Add((ISimpleAudioVolume)s);
                }
            }
            catch (Exception ex) { Log.Error("enum apps", ex); }
            return map.Values.OrderBy(a => a.IsSystem ? 0 : 1).ThenBy(a => a.Name).ToList();
        }

        static string AppName(string path, IAudioSessionControl2 s)
        {
            try
            {
                if (s.GetDisplayName(out var dn) == 0 && !string.IsNullOrWhiteSpace(dn) && !dn.StartsWith("@")) return dn;
                var desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
                if (!string.IsNullOrWhiteSpace(desc)) return desc.Trim();
            }
            catch { }
            return Path.GetFileNameWithoutExtension(path);
        }

        void Changed()
        {
            ui.BeginInvoke(new Action(() =>
            {
                if (debounce == null)
                {
                    debounce = new DispatcherTimer(DispatcherPriority.Normal, ui) { Interval = TimeSpan.FromMilliseconds(250) };
                    debounce.Tick += (s, e) => { debounce.Stop(); DevicesChanged?.Invoke(); };
                }
                debounce.Stop(); debounce.Start();
            }));
        }

        void DefaultChanged()
        {
            ui.BeginInvoke(new Action(() => { Bind(); Changed(); }));
        }

        /// <summary>Переподключиться (после сна, смены устройств).</summary>
        public void Rebind() { Bind(); Changed(); }

        public void Dispose()
        {
            try { if (vol != null) vol.UnregisterControlChangeNotify(volNotifier); } catch { }
            try { en.UnregisterEndpointNotificationCallback(notifier); } catch { }
        }

        [ComVisible(true)]
        sealed class DeviceNotifier : IMMNotificationClient
        {
            readonly AudioService a;
            public DeviceNotifier(AudioService a) { this.a = a; }
            public void OnDeviceStateChanged(string id, uint state) => a.Changed();
            public void OnDeviceAdded(string id) => a.Changed();
            public void OnDeviceRemoved(string id) => a.Changed();
            public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, string id)
            {
                if (flow == EDataFlow.Render && role == ERole.Multimedia) a.DefaultChanged();
            }
            public void OnPropertyValueChanged(string id, PROPERTYKEY key) { }
        }

        [ComVisible(true)]
        sealed class VolumeNotifier : IAudioEndpointVolumeCallback
        {
            readonly AudioService a;
            public VolumeNotifier(AudioService a) { this.a = a; }
            public int OnNotify(IntPtr data)
            {
                try
                {
                    var ctx = (Guid)Marshal.PtrToStructure(data, typeof(Guid));
                    bool muted = Marshal.ReadInt32(data, 16) != 0;
                    float level = BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(data, 20)), 0);
                    bool external = ctx != Context;
                    a.ui.BeginInvoke(new Action(() => a.VolumeChanged?.Invoke(level, muted, external)));
                }
                catch { }
                return 0;
            }
        }
    }
}
