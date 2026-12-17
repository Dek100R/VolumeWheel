using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace VolumeWheel.Core
{
    internal sealed class UpdateInfo
    {
        public Version Version;
        public string Tag, Notes, ExeUrl, ShaUrl, PageUrl;
    }

    /// <summary>Обновления из GitHub Releases: VolumeWheel.exe + VolumeWheel.exe.sha256.</summary>
    internal static class Updater
    {
        public const string Repo = "Dek100R/VolumeWheel";
        public static string ReleasesPage => $"https://github.com/{Repo}/releases";
        const string ExeAsset = "VolumeWheel.exe";

        public static Version Current
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        }

        public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

        [DataContract] sealed class GhAsset { [DataMember(Name = "name")] public string Name; [DataMember(Name = "browser_download_url")] public string Url; }
        [DataContract]
        sealed class GhRelease
        {
            [DataMember(Name = "tag_name")] public string Tag;
            [DataMember(Name = "body")] public string Body;
            [DataMember(Name = "html_url")] public string Page;
            [DataMember(Name = "draft")] public bool Draft;
            [DataMember(Name = "prerelease")] public bool Pre;
            [DataMember(Name = "assets")] public GhAsset[] Assets;
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient { Encoding = Encoding.UTF8 };
            wc.Headers[HttpRequestHeader.UserAgent] = "VolumeWheel-Updater/" + CurrentText;
            return wc;
        }

        /// <summary>Новая версия или null.</summary>
        public static Task<UpdateInfo> CheckAsync() => Task.Run(() =>
        {
            using (var wc = Client())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                var json = wc.DownloadString($"https://api.github.com/repos/{Repo}/releases/latest");
                GhRelease r;
                using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    r = (GhRelease)new DataContractJsonSerializer(typeof(GhRelease)).ReadObject(ms);
                Settings.Current.LastUpdateCheck = DateTime.UtcNow;
                if (r == null || r.Draft || r.Pre || string.IsNullOrEmpty(r.Tag)) return null;
                if (!Version.TryParse(r.Tag.TrimStart('v', 'V'), out var v)) return null;
                v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
                if (v <= Current) return null;
                var exe = r.Assets?.FirstOrDefault(a => string.Equals(a.Name, ExeAsset, StringComparison.OrdinalIgnoreCase));
                var sha = r.Assets?.FirstOrDefault(a => string.Equals(a.Name, ExeAsset + ".sha256", StringComparison.OrdinalIgnoreCase));
                if (exe == null || sha == null) return null;
                return new UpdateInfo { Version = v, Tag = r.Tag, Notes = r.Body ?? "", ExeUrl = exe.Url, ShaUrl = sha.Url, PageUrl = r.Page };
            }
        });

        /// <summary>Скачать и проверить контрольную сумму. Возвращает путь к новому exe.</summary>
        public static Task<string> DownloadAsync(UpdateInfo u, Action<int> progress) => Task.Run(() =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "VolumeWheel-update");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, ExeAsset);
            if (File.Exists(file)) File.Delete(file);
            string expected;
            using (var wc = Client())
            {
                expected = wc.DownloadString(u.ShaUrl).Trim().Split(' ', '\t', '\r', '\n')[0].ToLowerInvariant();
                wc.DownloadProgressChanged += (s, e) => progress?.Invoke(e.ProgressPercentage);
                wc.DownloadFileTaskAsync(new Uri(u.ExeUrl), file).GetAwaiter().GetResult();
            }
            string actual;
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(file))
                actual = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            if (actual != expected)
            {
                File.Delete(file);
                throw new InvalidDataException("Контрольная сумма не совпала — файл повреждён или подменён.");
            }
            return file;
        });

        /// <summary>Подменить свой exe новым и перезапуститься.</summary>
        public static void ApplyAndRestart(string newExe)
        {
            var cur = Apply(newExe);
            Log.Info($"updated {CurrentText} -> new file, restarting");
            Process.Start(new ProcessStartInfo(cur, "--updated") { UseShellExecute = false });
        }

        /// <summary>Положить новый exe на место текущего (старый — рядом с расширением .old).</summary>
        public static string Apply(string newExe)
        {
            var cur = Autostart.ExePath;
            var old = cur + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(cur, old);          // работающий exe можно переименовать
            try { File.Copy(newExe, cur); }
            catch { File.Move(old, cur); throw; }
            return cur;
        }

        public static void CleanupOld()
        {
            try { var old = Autostart.ExePath + ".old"; if (File.Exists(old)) File.Delete(old); } catch { }
        }
    }
}
