// Secure Mail Ring COM add-in for classic Outlook (MVP for one user). Checks each outgoing mail
// against the rings in %APPDATA%\SecureMailRing\config.json: recipients outside the ring (F1),
// attachments without the ring's token or with another ring's token (F4), look-alike domains (F6).
// Nothing leaves the machine: there is no network code in this add-in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using SecureMailRing.Core;
using SecureMailRing.Interop;
using Outlook = Microsoft.Office.Interop.Outlook;

namespace SecureMailRing.AddIn
{
    [ComVisible(true)]
    [Guid("FD2298D9-8D5B-483A-92AB-C05E92538ECC")]
    [ProgId("SecureMailRing.AddIn")]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class Connect : IDTExtensibility2, IRibbonExtensibility
    {
        private const string Title = "Secure Mail Ring";
        private readonly ConfigStore _config = new ConfigStore();
        private Outlook.Application? _app;
        private IRibbonUI? _ribbon;

        private string Lang => _config.Language;

        // ---- IDTExtensibility2 -------------------------------------------------------------

        public void OnConnection(object application, ExtConnectMode connectMode, object addInInst, ref Array custom)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                _app = (Outlook.Application)application;
                _app.ItemSend += OnItemSend;
                _config.Refresh(force: true);
                Log.Write("connect", "mode=" + connectMode, "process64=" + Environment.Is64BitProcess,
                    "elapsedMs=" + watch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                Log.Error("connect", ex);
            }
        }

        public void OnDisconnection(ExtDisconnectMode removeMode, ref Array custom)
        {
            try
            {
                if (_app != null) _app.ItemSend -= OnItemSend;
            }
            catch (Exception ex)
            {
                Log.Error("disconnect", ex);
            }
            _app = null;
            _ribbon = null;
            Log.Write("disconnect", "mode=" + removeMode);
        }

        public void OnAddInsUpdate(ref Array custom) { }

        public void OnStartupComplete(ref Array custom) { }

        public void OnBeginShutdown(ref Array custom) { }

        // ---- Send check --------------------------------------------------------------------

        private void OnItemSend(object item, ref bool cancel)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                if (!(item is Outlook.MailItem mail)) return;
                var result = Evaluate(mail);
                Log.Write("send", "verdict=" + result.Verdict, "findings=" + result.Findings.Count,
                    "ring=" + (result.Ring != null), "readMs=" + watch.ElapsedMilliseconds);
                if (result.Verdict == Verdict.Allow) return;
                var send = SendDialog.Ask(result, _config.Current.Rings, Lang, preview: false);
                cancel = !send;
                Log.Write("send-decision", "verdict=" + result.Verdict, "sent=" + send);
            }
            catch (Exception ex)
            {
                // Fail open: a fault in the add-in never stops a mail (plan NFR-2).
                Log.Error("send", ex);
            }
        }

        private EvaluationResult Evaluate(Outlook.MailItem mail)
        {
            _config.Refresh();
            var config = _config.Current;
            var now = DateTimeOffset.UtcNow;
            var snapshot = OutlookReader.Read(mail);
            var ring = RingBinding.Resolve(OutlookReader.StoredRingId(mail), snapshot.Subject, config.Rings, now);
            return Evaluator.Evaluate(ring, config.Rings, config.Settings, snapshot, now);
        }

        // ---- Ribbon ------------------------------------------------------------------------

        public string GetCustomUI(string ribbonId)
        {
            var ns = "http://schemas.microsoft.com/office/2009/07/customui";
            switch (ribbonId)
            {
                case "Microsoft.Outlook.Mail.Compose":
                    return $"<customUI xmlns=\"{ns}\" onLoad=\"OnRibbonLoad\"><ribbon><tabs><tab idMso=\"TabNewMailMessage\">" +
                           ComposeGroup("smrCompose") + "</tab></tabs></ribbon></customUI>";
                case "Microsoft.Outlook.Explorer":
                    return $"<customUI xmlns=\"{ns}\" onLoad=\"OnRibbonLoad\"><ribbon>" +
                           "<tabs><tab idMso=\"TabMail\">" + SettingsGroup() + "</tab></tabs>" +
                           "<contextualTabs><tabSet idMso=\"TabComposeTools\"><tab idMso=\"TabMessage\">" +
                           ComposeGroup("smrInline") + "</tab></tabSet></contextualTabs></ribbon></customUI>";
                default:
                    return string.Empty;
            }
        }

        private string ComposeGroup(string id) =>
            $"<group id=\"{id}Group\" label=\"{X(Messages.Get(Lang, "ribbon.group"))}\">" +
            $"<dropDown id=\"{id}Ring\" label=\"{X(Messages.Get(Lang, "ribbon.ring"))}\" sizeString=\"WWWWWWWWWWWWWWWWWW\" " +
            "getItemCount=\"GetRingCount\" getItemLabel=\"GetRingLabel\" getItemID=\"GetRingItemId\" " +
            "getSelectedItemIndex=\"GetSelectedRing\" onAction=\"OnRingSelected\" />" +
            $"<button id=\"{id}Check\" label=\"{X(Lang == "en" ? "Check now" : "Kiểm tra ngay")}\" imageMso=\"FileDocumentEncrypt\" " +
            "size=\"large\" onAction=\"OnCheckNow\" /></group>";

        private string SettingsGroup() =>
            $"<group id=\"smrSettingsGroup\" label=\"{X(Messages.Get(Lang, "ribbon.group"))}\">" +
            $"<button id=\"smrOpenConfig\" label=\"{X(Messages.Get(Lang, "ribbon.config"))}\" imageMso=\"FileOpen\" onAction=\"OnOpenConfig\" />" +
            $"<button id=\"smrReload\" label=\"{X(Messages.Get(Lang, "ribbon.reload"))}\" imageMso=\"Refresh\" onAction=\"OnReload\" />" +
            $"<button id=\"smrStatus\" label=\"{X(Messages.Get(Lang, "ribbon.status"))}\" imageMso=\"Info\" onAction=\"OnStatus\" />" +
            "</group>";

        private static string X(string s) => SecurityElement.Escape(s) ?? string.Empty;

        public void OnRibbonLoad(IRibbonUI ui) => _ribbon = ui;

        private List<Ring> ActiveRings()
        {
            _config.Refresh();
            var now = DateTimeOffset.UtcNow;
            return _config.Current.Rings.Where(r => !Expiry.IsRingExpired(r, now)).ToList();
        }

        /// <summary>The mail a compose ribbon belongs to: the inspector's item or the inline reply.</summary>
        private static Outlook.MailItem? MailOf(IRibbonControl control)
        {
            try
            {
                switch (control.Context)
                {
                    case Outlook.Inspector inspector: return inspector.CurrentItem as Outlook.MailItem;
                    case Outlook.Explorer explorer: return explorer.ActiveInlineResponse as Outlook.MailItem;
                    default: return null;
                }
            }
            catch (COMException)
            {
                return null;
            }
        }

        public int GetRingCount(IRibbonControl control) => Guard(() => ActiveRings().Count + 1, 1);

        public string GetRingLabel(IRibbonControl control, int index) => Guard(() =>
        {
            if (index == 0) return Messages.Get(Lang, "ribbon.noRing");
            var rings = ActiveRings();
            return index <= rings.Count ? rings[index - 1].Name : string.Empty;
        }, string.Empty);

        public string GetRingItemId(IRibbonControl control, int index) => "smrRing" + index;

        public int GetSelectedRing(IRibbonControl control) => Guard(() =>
        {
            var mail = MailOf(control);
            if (mail == null) return 0;
            var rings = ActiveRings();
            var ring = RingBinding.Resolve(OutlookReader.StoredRingId(mail), mail.Subject, rings, DateTimeOffset.UtcNow);
            return ring == null ? 0 : rings.IndexOf(ring) + 1;
        }, 0);

        public void OnRingSelected(IRibbonControl control, string selectedId, int selectedIndex) => Guard(() =>
        {
            var mail = MailOf(control);
            if (mail == null) return 0;
            var rings = ActiveRings();
            var subject = mail.Subject ?? string.Empty;
            // Take off the tag of whichever ring the mail carried, then put on the new one.
            var previous = RingBinding.Resolve(OutlookReader.StoredRingId(mail), subject, rings, DateTimeOffset.UtcNow);
            if (previous != null) subject = RingBinding.RemoveTag(subject, previous.SubjectTag);
            var chosen = selectedIndex > 0 && selectedIndex <= rings.Count ? rings[selectedIndex - 1] : null;
            if (chosen != null) subject = RingBinding.ApplyTag(subject, chosen.SubjectTag);
            mail.Subject = subject;
            OutlookReader.StoreRingId(mail, chosen?.Id);
            Log.Write("ring-selected", "ring=" + (chosen != null));
            return 0;
        }, 0);

        public void OnCheckNow(IRibbonControl control) => Guard(() =>
        {
            var mail = MailOf(control);
            if (mail == null) return 0;
            var result = Evaluate(mail);
            Log.Write("check-now", "verdict=" + result.Verdict, "findings=" + result.Findings.Count);
            SendDialog.Ask(result, _config.Current.Rings, Lang, preview: true);
            return 0;
        }, 0);

        public void OnOpenConfig(IRibbonControl control) => Guard(() =>
        {
            _config.Refresh();
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + ConfigStore.FilePath + "\"") { UseShellExecute = false });
            return 0;
        }, 0);

        public void OnReload(IRibbonControl control) => Guard(() =>
        {
            _config.Refresh(force: true);
            _ribbon?.Invalidate();
            MessageBox.Show(_config.StatusText(), Title, MessageBoxButtons.OK,
                _config.Current.Errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            return 0;
        }, 0);

        public void OnStatus(IRibbonControl control) => Guard(() =>
        {
            _config.Refresh();
            MessageBox.Show(_config.StatusText(), Title, MessageBoxButtons.OK,
                _config.Current.Errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            return 0;
        }, 0);

        /// <summary>Ribbon callbacks must never throw into Outlook.</summary>
        private static T Guard<T>(Func<T> action, T fallback)
        {
            try
            {
                return action();
            }
            catch (Exception ex)
            {
                Log.Error("ribbon", ex);
                return fallback;
            }
        }
    }
}
