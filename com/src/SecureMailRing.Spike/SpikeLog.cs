using System;
using System.IO;
using Microsoft.Win32;

namespace SecureMailRing.Spike
{
    /// <summary>Append-only text log in %LOCALAPPDATA%\SecureMailRing\spike. Counts and timings only.</summary>
    internal static class SpikeLog
    {
        private static readonly object Gate = new object();

        internal static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecureMailRing", "spike");

        internal static void Write(string evt, params string[] fields)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Folder);
                    var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "\t" + evt + "\t" + string.Join("\t", fields);
                    File.AppendAllText(Path.Combine(Folder, "spike-log.txt"), line + Environment.NewLine);
                }
            }
            catch (Exception)
            {
                // Logging must never break Outlook.
            }
        }

        internal static string NetFxRelease()
        {
            try
            {
                using (var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default)
                           .OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    return key?.GetValue("Release")?.ToString() ?? "?";
                }
            }
            catch (Exception)
            {
                return "?";
            }
        }
    }
}
