// Settings file in %APPDATA%\SecureMailRing\config.json. Reloaded when the file changes, so an edit
// in Notepad takes effect at the next send without restarting Outlook.
using System;
using System.IO;
using System.Linq;
using System.Text;
using SecureMailRing.Core;

namespace SecureMailRing.AddIn
{
    internal sealed class ConfigStore
    {
        private DateTime _stamp = DateTime.MinValue;
        private long _length = -1;

        internal static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SecureMailRing");

        internal static string FilePath => Path.Combine(Folder, "config.json");

        internal LoadedConfig Current { get; private set; } = new LoadedConfig();

        /// <summary>True when this load created the file from the sample.</summary>
        internal bool CreatedSample { get; private set; }

        internal string Language => Current.Settings.Language;

        /// <summary>Loads the file if it changed since the last load. Never throws.</summary>
        internal void Refresh(bool force = false)
        {
            try
            {
                if (!File.Exists(FilePath)) WriteSample();
                var info = new FileInfo(FilePath);
                if (!force && info.LastWriteTimeUtc == _stamp && info.Length == _length) return;
                var text = File.ReadAllText(FilePath, Encoding.UTF8);
                Current = ConfigLoader.Load(text);
                _stamp = info.LastWriteTimeUtc;
                _length = info.Length;
                Log.Write("config-loaded", "rings=" + Current.Rings.Count, "errors=" + Current.Errors.Count);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Keep the last good settings; report the read problem as an error.
                var kept = new LoadedConfig { Settings = Current.Settings };
                kept.Rings.AddRange(Current.Rings);
                kept.Errors.Add("Không đọc được tệp cấu hình: " + ex.GetType().Name);
                Current = kept;
                Log.Error("config", ex);
            }
        }

        private void WriteSample()
        {
            Directory.CreateDirectory(Folder);
            using (var stream = typeof(ConfigStore).Assembly.GetManifestResourceStream("SecureMailRing.AddIn.config.sample.json"))
            using (var reader = new StreamReader(stream ?? throw new IOException("sample missing"), Encoding.UTF8))
            {
                File.WriteAllText(FilePath, reader.ReadToEnd(), new UTF8Encoding(false));
            }
            CreatedSample = true;
            Log.Write("config-sample-created");
        }

        internal string StatusText()
        {
            var lang = Language;
            var sb = new StringBuilder();
            if (CreatedSample) sb.AppendLine(Messages.Get(lang, "status.missing", Params("path", FilePath))).AppendLine();
            sb.AppendLine(Messages.Get(lang, "status.ok", Params("rings", Current.Rings.Count.ToString(), "path", FilePath)));
            var active = Current.Rings.Where(r => !Expiry.IsRingExpired(r, DateTimeOffset.UtcNow)).ToList();
            foreach (var ring in Current.Rings)
            {
                var expired = active.Contains(ring) ? "" : (lang == "en" ? " (expired)" : " (đã hết hạn)");
                sb.Append("  • ").Append(ring.Name).Append(ring.SubjectTag.Length > 0 ? "  " + ring.SubjectTag : "")
                  .Append(": ").Append(ring.Members.Count).Append(lang == "en" ? " members" : " thành viên").AppendLine(expired);
            }
            if (Current.Errors.Count > 0)
            {
                sb.AppendLine().AppendLine(Messages.Get(lang, "status.errors", Params("count", Current.Errors.Count.ToString())));
                foreach (var e in Current.Errors.Take(20)) sb.Append("  – ").AppendLine(e);
                if (Current.Errors.Count > 20) sb.AppendLine("  …");
            }
            return sb.ToString();
        }

        internal static System.Collections.Generic.Dictionary<string, string> Params(params string[] pairs)
        {
            var d = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return d;
        }
    }
}
