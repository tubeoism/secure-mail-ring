// Spike for gate G2 (evaluation doc section 5): a throw-away "hello" add-in that answers, on the
// owner's own machine, whether a per-user COM add-in loads in classic Outlook, how fast it starts,
// whether it reads SMTP addresses without the object-model security prompt, whether ItemSend can
// cancel a mail (pop-out and inline reply), and whether a ribbon button works. It writes counts and
// timings only, never an address, subject or file name.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SecureMailRing.Interop;
using Outlook = Microsoft.Office.Interop.Outlook;

namespace SecureMailRing.Spike
{
    [ComVisible(true)]
    [Guid("FD7C6305-F794-4395-8237-5141B555B0A5")]
    [ProgId("SecureMailRing.Spike")]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class SpikeConnect : IDTExtensibility2, IRibbonExtensibility
    {
        private Outlook.Application? _app;
        private int _sendCount;

        public void OnConnection(object application, ExtConnectMode connectMode, object addInInst, ref Array custom)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                _app = (Outlook.Application)application;
                _app.ItemSend += OnItemSend;
                SpikeLog.Write(
                    "connect",
                    "mode=" + connectMode,
                    "outlook=" + SafeVersion(_app),
                    "process64=" + Environment.Is64BitProcess,
                    "clr=" + Environment.Version,
                    "netfxRelease=" + SpikeLog.NetFxRelease(),
                    "elapsedMs=" + watch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                SpikeLog.Write("connect-error", ex.GetType().Name, "hresult=0x" + ex.HResult.ToString("X8"));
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
                SpikeLog.Write("disconnect-error", ex.GetType().Name);
            }
            _app = null;
            SpikeLog.Write("disconnect", "mode=" + removeMode, "sends=" + _sendCount);
        }

        public void OnAddInsUpdate(ref Array custom) { }

        public void OnStartupComplete(ref Array custom) => SpikeLog.Write("startup-complete");

        public void OnBeginShutdown(ref Array custom) => SpikeLog.Write("begin-shutdown");

        public string GetCustomUI(string ribbonId)
        {
            SpikeLog.Write("ribbon-request", "ribbonId=" + ribbonId);
            if (ribbonId != "Microsoft.Outlook.Mail.Compose") return string.Empty;
            return "<customUI xmlns=\"http://schemas.microsoft.com/office/2009/07/customui\">" +
                   "<ribbon><tabs><tab idMso=\"TabNewMailMessage\">" +
                   "<group id=\"smrSpikeGroup\" label=\"SMR Spike\">" +
                   "<button id=\"smrSpikeButton\" label=\"Kiểm tra spike\" size=\"large\" imageMso=\"HappyFace\" onAction=\"OnSpikeButton\" />" +
                   "</group></tab></tabs></ribbon></customUI>";
        }

        /// <summary>Ribbon callback: proves that callbacks reach the add-in and see the compose item.</summary>
        public void OnSpikeButton(IRibbonControl control)
        {
            try
            {
                var inspector = control.Context as Outlook.Inspector;
                var mail = inspector?.CurrentItem as Outlook.MailItem;
                var count = mail?.Recipients.Count ?? -1;
                SpikeLog.Write("ribbon-click", "recipients=" + count);
                MessageBox.Show(
                    "Nút ribbon hoạt động. Thư đang soạn có " + count + " người nhận.",
                    "Secure Mail Ring – spike", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                SpikeLog.Write("ribbon-error", ex.GetType().Name, "hresult=0x" + ex.HResult.ToString("X8"));
            }
        }

        private void OnItemSend(object item, ref bool cancel)
        {
            _sendCount++;
            try
            {
                if (!(item is Outlook.MailItem mail))
                {
                    SpikeLog.Write("send-skip", "notMail");
                    return;
                }
                var watch = Stopwatch.StartNew();
                int total = 0, smtp = 0, unresolved = 0, to = 0, cc = 0, bcc = 0;
                foreach (Outlook.Recipient r in mail.Recipients)
                {
                    total++;
                    switch ((Outlook.OlMailRecipientType)r.Type)
                    {
                        case Outlook.OlMailRecipientType.olTo: to++; break;
                        case Outlook.OlMailRecipientType.olCC: cc++; break;
                        case Outlook.OlMailRecipientType.olBCC: bcc++; break;
                    }
                    if (!r.Resolved) unresolved++;
                    var address = SmtpOf(r);
                    if (address.IndexOf('@') > 0) smtp++;
                    Marshal.ReleaseComObject(r);
                }
                int files = 0, named = 0;
                foreach (Outlook.Attachment a in mail.Attachments)
                {
                    files++;
                    try
                    {
                        if (!string.IsNullOrEmpty(a.DisplayName)) named++;
                    }
                    catch (COMException) { }
                    Marshal.ReleaseComObject(a);
                }
                var inline = IsInline(mail);
                var readMs = watch.ElapsedMilliseconds;
                SpikeLog.Write(
                    "send", "n=" + _sendCount, "inline=" + inline,
                    "recipients=" + total, "to=" + to, "cc=" + cc, "bcc=" + bcc,
                    "smtp=" + smtp, "unresolved=" + unresolved,
                    "attachments=" + files, "named=" + named, "readMs=" + readMs);

                var answer = MessageBox.Show(
                    "Spike đọc được " + smtp + "/" + total + " địa chỉ SMTP (To " + to + ", CC " + cc +
                    ", BCC " + bcc + ") và " + named + "/" + files + " tên tệp trong " + readMs + " ms.\n" +
                    "Thư " + (inline ? "trả lời trong khung đọc" : "cửa sổ riêng") + ".\n\n" +
                    "Có hiện hộp thoại bảo mật của Outlook trước bảng này không? Ghi lại vào phiếu kết quả.\n\n" +
                    "Yes = CHẶN thư (thư ở lại, chưa gửi)\nNo = cho gửi",
                    "Secure Mail Ring – spike", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button1);
                cancel = answer == DialogResult.Yes;
                SpikeLog.Write("send-decision", "n=" + _sendCount, "cancelled=" + cancel);
            }
            catch (Exception ex)
            {
                // Fail open: an error in the add-in never stops a mail.
                SpikeLog.Write("send-error", ex.GetType().Name, "hresult=0x" + ex.HResult.ToString("X8"));
            }
        }

        private bool IsInline(Outlook.MailItem mail)
        {
            try
            {
                var explorer = _app?.ActiveExplorer();
                var inline = explorer?.ActiveInlineResponse;
                // The CLR hands out one wrapper per COM object, so the same item is the same reference.
                return inline != null && ReferenceEquals(inline, mail);
            }
            catch (COMException)
            {
                return false;
            }
        }

        /// <summary>SMTP address of a recipient without the security prompt (all objects come from Application).</summary>
        internal static string SmtpOf(Outlook.Recipient r)
        {
            const string PrSmtpAddress = "http://schemas.microsoft.com/mapi/proptag/0x39FE001E";
            try
            {
                var entry = r.AddressEntry;
                if (entry != null)
                {
                    var type = entry.AddressEntryUserType;
                    if (type == Outlook.OlAddressEntryUserType.olExchangeUserAddressEntry ||
                        type == Outlook.OlAddressEntryUserType.olExchangeRemoteUserAddressEntry)
                    {
                        var user = entry.GetExchangeUser();
                        if (user != null && !string.IsNullOrEmpty(user.PrimarySmtpAddress)) return user.PrimarySmtpAddress;
                    }
                    else if (type == Outlook.OlAddressEntryUserType.olExchangeDistributionListAddressEntry)
                    {
                        var list = entry.GetExchangeDistributionList();
                        if (list != null && !string.IsNullOrEmpty(list.PrimarySmtpAddress)) return list.PrimarySmtpAddress;
                    }
                    if (string.Equals(entry.Type, "SMTP", StringComparison.OrdinalIgnoreCase)) return entry.Address ?? string.Empty;
                }
                var viaProperty = r.PropertyAccessor.GetProperty(PrSmtpAddress) as string;
                if (!string.IsNullOrEmpty(viaProperty)) return viaProperty!;
            }
            catch (COMException) { }
            return r.Address ?? string.Empty;
        }

        private static string SafeVersion(Outlook.Application app)
        {
            try { return app.Version; }
            catch (COMException) { return "?"; }
        }
    }
}
