// User-facing text for findings and the send dialog, in Vietnamese and English (NFR-5).
using System;
using System.Collections.Generic;

namespace SecureMailRing.Core
{
    public static class Messages
    {
        private static readonly Dictionary<string, string> Vi = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["finding.outsider"] = "{address} ({field}) không thuộc ring",
            ["finding.outsider.noRing"] = "{address} ({field}) ở ngoài domain nội bộ",
            ["finding.outsider.unresolved"] = "{address} ({field}) chưa xác định được địa chỉ",
            ["finding.missingToken"] = "Tệp \"{file}\" không mang ký hiệu của ring",
            ["finding.foreignRingToken"] = "Tệp \"{file}\" mang ký hiệu của ring khác: {ring}",
            ["finding.lookalike"] = "{address} có domain rất giống {similarTo}",
            ["finding.lookalike.ring"] = "{address} có domain rất giống {similarTo} (ring {ring})",
            ["mode.warn"] = "Cảnh báo",
            ["mode.acknowledge"] = "Cần xác nhận",
            ["mode.block"] = "Chặn",
            ["dialog.title"] = "Secure Mail Ring: kiểm tra trước khi gửi",
            ["dialog.ring"] = "Ring: {ring}",
            ["dialog.noRing"] = "Thư chưa gắn ring.",
            ["dialog.suggest"] = "Ring phù hợp nhất với người nhận: {ring}.",
            ["dialog.intro.warn"] = "Kiểm tra các điểm dưới đây trước khi gửi.",
            ["dialog.intro.acknowledge"] = "Tick xác nhận từng mục \"Cần xác nhận\" để gửi.",
            ["dialog.intro.block"] = "Thư có mục bị chặn. Sửa thư rồi gửi lại.",
            ["dialog.send"] = "Vẫn gửi",
            ["dialog.cancel"] = "Không gửi, quay lại sửa",
            ["ribbon.group"] = "Secure Mail Ring",
            ["ribbon.ring"] = "Ring",
            ["ribbon.noRing"] = "(Không chọn ring)",
            ["ribbon.config"] = "Mở cấu hình",
            ["ribbon.reload"] = "Nạp lại cấu hình",
            ["ribbon.status"] = "Trạng thái",
            ["status.ok"] = "Đã nạp {rings} ring từ {path}.",
            ["status.errors"] = "Cấu hình có {count} lỗi; các ring lỗi bị bỏ qua:",
            ["status.missing"] = "Chưa có tệp cấu hình. Đã tạo tệp mẫu tại {path}.",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["finding.outsider"] = "{address} ({field}) is not in the ring",
            ["finding.outsider.noRing"] = "{address} ({field}) is outside your own domain",
            ["finding.outsider.unresolved"] = "{address} ({field}) has no resolved address",
            ["finding.missingToken"] = "File \"{file}\" lacks the ring's token",
            ["finding.foreignRingToken"] = "File \"{file}\" carries the token of another ring: {ring}",
            ["finding.lookalike"] = "{address} has a domain very similar to {similarTo}",
            ["finding.lookalike.ring"] = "{address} has a domain very similar to {similarTo} (ring {ring})",
            ["mode.warn"] = "Warning",
            ["mode.acknowledge"] = "Confirm",
            ["mode.block"] = "Blocked",
            ["dialog.title"] = "Secure Mail Ring: check before sending",
            ["dialog.ring"] = "Ring: {ring}",
            ["dialog.noRing"] = "This mail has no ring.",
            ["dialog.suggest"] = "Best matching ring for these recipients: {ring}.",
            ["dialog.intro.warn"] = "Review the points below before sending.",
            ["dialog.intro.acknowledge"] = "Tick each \"Confirm\" item to send.",
            ["dialog.intro.block"] = "This mail has a blocked item. Fix it, then send again.",
            ["dialog.send"] = "Send anyway",
            ["dialog.cancel"] = "Don't send, go back",
            ["ribbon.group"] = "Secure Mail Ring",
            ["ribbon.ring"] = "Ring",
            ["ribbon.noRing"] = "(No ring)",
            ["ribbon.config"] = "Open settings",
            ["ribbon.reload"] = "Reload settings",
            ["ribbon.status"] = "Status",
            ["status.ok"] = "Loaded {rings} rings from {path}.",
            ["status.errors"] = "The settings file has {count} errors; rings with errors are skipped:",
            ["status.missing"] = "No settings file yet. A sample was created at {path}.",
        };

        public static string Get(string language, string key, IReadOnlyDictionary<string, string>? parameters = null)
        {
            var table = language == "en" ? En : Vi;
            if (!table.TryGetValue(key, out var template) && !Vi.TryGetValue(key, out template)) template = key;
            if (parameters == null) return template;
            foreach (var pair in parameters) template = template.Replace("{" + pair.Key + "}", pair.Value);
            return template;
        }

        public static string Describe(string language, Finding finding)
        {
            var key = finding.MessageKey;
            if (key == "finding.lookalike" && finding.Params.TryGetValue("ring", out var ring) && ring.Length > 0)
                key = "finding.lookalike.ring";
            return Get(language, key, finding.Params);
        }

        public static string Mode(string language, PolicyMode mode) =>
            Get(language, mode == PolicyMode.Block ? "mode.block" : mode == PolicyMode.Acknowledge ? "mode.acknowledge" : "mode.warn");
    }
}
