using System;
using System.IO;
using System.Text;

namespace VolumeWheel.Core
{
    /// <summary>Журнал ошибок: %APPDATA%\VolumeWheel\log.txt (не больше ~512 КБ).</summary>
    internal static class Log
    {
        static readonly object Lock = new object();
        public static readonly string FilePath = Path.Combine(Settings.Dir, "log.txt");
        public static bool ToConsole;

        public static void Info(string msg) => Write("INFO", msg);
        public static void Error(string where, Exception e) => Write("ERR ", where + ": " + e);

        static void Write(string level, string msg)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {msg}";
            if (ToConsole) Console.WriteLine(line);
            lock (Lock)
            {
                try
                {
                    Directory.CreateDirectory(Settings.Dir);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        var old = FilePath + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, line + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }
    }
}
