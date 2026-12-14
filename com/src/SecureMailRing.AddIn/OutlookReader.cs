// Reads a mail being composed into a ComposeSnapshot. Every object comes from the Application that
// Outlook handed to the add-in, which is what keeps the object-model security prompt away.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SecureMailRing.Core;
using Outlook = Microsoft.Office.Interop.Outlook;

namespace SecureMailRing.AddIn
{
    internal static class OutlookReader
    {
        private const string PrSmtpAddress = "http://schemas.microsoft.com/mapi/proptag/0x39FE001E";
        private const string PrAttachmentHidden = "http://schemas.microsoft.com/mapi/proptag/0x7FFE000B";
        private const string PrAttachContentId = "http://schemas.microsoft.com/mapi/proptag/0x3712001F";

        /// <summary>Named property that keeps the chosen ring on the item while it is composed.</summary>
        internal const string RingIdProperty =
            "http://schemas.microsoft.com/mapi/string/{00020329-0000-0000-C000-000000000046}/SmrRingId";

        internal static ComposeSnapshot Read(Outlook.MailItem mail)
        {
            var to = new List<RecipientEntry>();
            var cc = new List<RecipientEntry>();
            var bcc = new List<RecipientEntry>();
            var recipients = mail.Recipients;
            try
            {
                foreach (Outlook.Recipient r in recipients)
                {
                    try
                    {
                        var address = SmtpOf(r);
                        var entry = new RecipientEntry(address, Safe(() => r.Name) ?? string.Empty, Safe(() => r.Resolved));
                        switch ((Outlook.OlMailRecipientType)r.Type)
                        {
                            case Outlook.OlMailRecipientType.olCC: cc.Add(entry); break;
                            case Outlook.OlMailRecipientType.olBCC: bcc.Add(entry); break;
                            default: to.Add(entry); break;
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(r);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(recipients);
            }

            return new ComposeSnapshot
            {
                From = SenderOf(mail),
                Subject = Safe(() => mail.Subject) ?? string.Empty,
                To = to,
                Cc = cc,
                Bcc = bcc,
                Attachments = AttachmentsOf(mail),
            };
        }

        internal static string? StoredRingId(Outlook.MailItem mail)
        {
            try
            {
                return mail.PropertyAccessor.GetProperty(RingIdProperty) as string;
            }
            catch (COMException)
            {
                return null; // Property not set.
            }
        }

        internal static void StoreRingId(Outlook.MailItem mail, string? ringId)
        {
            try
            {
                if (string.IsNullOrEmpty(ringId)) mail.PropertyAccessor.DeleteProperty(RingIdProperty);
                else mail.PropertyAccessor.SetProperty(RingIdProperty, ringId);
            }
            catch (COMException) { }
        }

        private static List<AttachmentInfo> AttachmentsOf(Outlook.MailItem mail)
        {
            var list = new List<AttachmentInfo>();
            var attachments = mail.Attachments;
            string? html = null;
            try
            {
                foreach (Outlook.Attachment a in attachments)
                {
                    try
                    {
                        var name = Safe(() => a.FileName);
                        if (string.IsNullOrEmpty(name)) name = Safe(() => a.DisplayName) ?? string.Empty;
                        var kind = Safe(() => a.Type) switch
                        {
                            Outlook.OlAttachmentType.olEmbeddeditem => AttachmentKind.Item,
                            Outlook.OlAttachmentType.olByReference => AttachmentKind.Cloud,
                            _ => AttachmentKind.File,
                        };
                        list.Add(new AttachmentInfo(name ?? string.Empty, IsInline(mail, a, ref html), kind));
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(a);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(attachments);
            }
            return list;
        }

        /// <summary>A picture in the body: hidden, or referenced by content id from the HTML body.</summary>
        private static bool IsInline(Outlook.MailItem mail, Outlook.Attachment a, ref string? html)
        {
            try
            {
                var accessor = a.PropertyAccessor;
                if (accessor.GetProperty(PrAttachmentHidden) is bool hidden && hidden) return true;
                var cid = accessor.GetProperty(PrAttachContentId) as string;
                if (string.IsNullOrEmpty(cid)) return false;
                html ??= Safe(() => mail.HTMLBody) ?? string.Empty;
                return html.IndexOf("cid:" + cid, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (COMException)
            {
                return false; // Property absent: a normal attachment.
            }
        }

        /// <summary>The address the mail goes out from: the chosen account, else the profile's user.</summary>
        private static string SenderOf(Outlook.MailItem mail)
        {
            try
            {
                var account = mail.SendUsingAccount;
                if (account != null)
                {
                    var smtp = account.SmtpAddress;
                    Marshal.ReleaseComObject(account);
                    if (!string.IsNullOrEmpty(smtp)) return smtp;
                }
                var session = mail.Session;
                var user = session.CurrentUser;
                var entry = user.AddressEntry;
                if (entry.AddressEntryUserType == Outlook.OlAddressEntryUserType.olExchangeUserAddressEntry)
                {
                    var exchange = entry.GetExchangeUser();
                    if (exchange != null && !string.IsNullOrEmpty(exchange.PrimarySmtpAddress)) return exchange.PrimarySmtpAddress;
                }
                return string.Equals(entry.Type, "SMTP", StringComparison.OrdinalIgnoreCase) ? entry.Address ?? string.Empty : string.Empty;
            }
            catch (COMException)
            {
                return string.Empty;
            }
        }

        /// <summary>SMTP address of a recipient: Exchange user or list, SMTP entry, then PR_SMTP_ADDRESS.</summary>
        internal static string SmtpOf(Outlook.Recipient r)
        {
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
                if (r.PropertyAccessor.GetProperty(PrSmtpAddress) is string viaProperty && viaProperty.Length > 0) return viaProperty;
            }
            catch (COMException) { }
            var raw = Safe(() => r.Address) ?? string.Empty;
            // An unresolved Exchange (X.500) path is not an address; leave it empty so it reads as unresolved.
            return raw.IndexOf('@') > 0 ? raw : string.Empty;
        }

        private static T? Safe<T>(Func<T> read)
        {
            try { return read(); }
            catch (COMException) { return default; }
        }
    }
}
