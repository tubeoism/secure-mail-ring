// Local diagnostics log for the add-in: event names, counts, timings and error types only.
// It never records an address, a display name, a subject or a file name.
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SecureMailRing.AddIn
{
    internal static class Log
    {
        private const long MaxBytes = 1024 * 1024;
        private static readonly object Gate = new object();

        internal static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecureMailRing");

        internal static string FilePath => Path.Combine(Folder, "addin-log.txt");

        internal static void Write(string evt, params string[] fields)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Folder);
                    var file = new FileInfo(FilePath);
                    if (file.Exists && file.Length > MaxBytes)
                    {
                        var old = FilePath + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    var line = new StringBuilder()
                        .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
                        .Append('\t').Append(evt);
                    foreach (var f in fields) line.Append('\t').Append(f);
                    File.AppendAllText(FilePath, line.AppendLine().ToString(), Encoding.UTF8);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void Error(string where, Exception ex) =>
            Write(where + "-error", ex.GetType().Name, "hresult=0x" + ex.HResult.ToString("X8", CultureInfo.InvariantCulture));
    }
}
