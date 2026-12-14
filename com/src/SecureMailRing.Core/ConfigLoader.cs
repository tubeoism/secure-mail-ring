// Reads %APPDATA%\SecureMailRing\config.json (schema "smr-com/1"). A ring with an error is left out
// and the error is reported; the rest of the file still loads, so one typo never switches checks off.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SecureMailRing.Core
{
    public sealed class LoadedConfig
    {
        public Settings Settings { get; set; } = new Settings();
        public List<Ring> Rings { get; } = new List<Ring>();
        public List<string> Errors { get; } = new List<string>();
    }

    public static class ConfigLoader
    {
        public const string SchemaId = "smr-com/1";

        public static class Limits
        {
            public const int Rings = 200;
            public const int Members = 500;
            public const int Tokens = 50;
            public const int ExemptExtensions = 20;
            public const int LookalikeExceptions = 200;
            public const int Text = 254;
            public const int ShortText = 64;
        }

        private static readonly Dictionary<string, PolicyKey> PolicyKeys = new Dictionary<string, PolicyKey>(StringComparer.Ordinal)
        {
            ["outsider"] = PolicyKey.Outsider,
            ["missingToken"] = PolicyKey.MissingToken,
            ["foreignRingToken"] = PolicyKey.ForeignRingToken,
            ["lookalike"] = PolicyKey.Lookalike,
        };

        private static readonly Dictionary<string, PolicyMode> Modes = new Dictionary<string, PolicyMode>(StringComparer.Ordinal)
        {
            ["warn"] = PolicyMode.Warn,
            ["acknowledge"] = PolicyMode.Acknowledge,
            ["block"] = PolicyMode.Block,
        };

        /// <summary>Never throws: a file that does not parse gives no rings and one error.</summary>
        public static LoadedConfig Load(string text)
        {
            var config = new LoadedConfig();
            JsonValue root;
            try
            {
                root = Json.Parse(text);
            }
            catch (JsonException e)
            {
                config.Errors.Add("JSON: " + e.Message);
                return config;
            }

            if (root.Kind != JsonKind.Object) { config.Errors.Add("Gốc tệp phải là một đối tượng { }"); return config; }
            var schema = root["schema"];
            if (schema == null || schema.Kind != JsonKind.String || schema.String != SchemaId)
            {
                config.Errors.Add($"Thiếu hoặc sai \"schema\": cần \"{SchemaId}\"");
                return config;
            }
            foreach (var pair in root.Members)
                if (pair.Key != "schema" && pair.Key != "settings" && pair.Key != "rings")
                    config.Errors.Add($"Thuộc tính lạ ở gốc: \"{pair.Key}\" (bỏ qua)");

            var settings = root["settings"];
            if (settings != null) config.Settings = ReadSettings(settings, config.Errors);

            var rings = root["rings"];
            if (rings == null) return config;
            if (rings.Kind != JsonKind.Array) { config.Errors.Add("\"rings\" phải là một mảng"); return config; }
            if (rings.Items.Count > Limits.Rings) config.Errors.Add($"Quá {Limits.Rings} ring; phần thừa bị bỏ qua");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            int index = 0;
            foreach (var item in rings.Items.Take(Limits.Rings))
            {
                index++;
                var errors = new List<string>();
                var ring = ReadRing(item, errors);
                if (ring != null && !ids.Add(ring.Id)) errors.Add($"id \"{ring.Id}\" bị trùng");
                if (errors.Count == 0 && ring != null) config.Rings.Add(ring);
                else
                {
                    var label = ring != null && ring.Id.Length > 0 ? $"Ring \"{ring.Id}\"" : $"Ring thứ {index}";
                    foreach (var e in errors) config.Errors.Add($"{label} (dòng {item.Line}): {e}");
                }
            }
            return config;
        }

        private static Settings ReadSettings(JsonValue v, List<string> errors)
        {
            var settings = new Settings();
            if (v.Kind != JsonKind.Object) { errors.Add("\"settings\" phải là một đối tượng"); return settings; }
            foreach (var pair in v.Members)
            {
                var value = pair.Value;
                switch (pair.Key)
                {
                    case "language":
                        if (value.Kind == JsonKind.String && (value.String == "vi" || value.String == "en")) settings.Language = value.String;
                        else errors.Add("settings.language phải là \"vi\" hoặc \"en\"");
                        break;
                    case "checkExternalWithoutRing":
                        if (value.Kind == JsonKind.Bool) settings.CheckExternalWithoutRing = value.Bool;
                        else errors.Add("settings.checkExternalWithoutRing phải là true hoặc false");
                        break;
                    case "policyFloor":
                        var floor = new Policy();
                        var set = ReadPolicy(value, floor, "settings.policyFloor", errors);
                        foreach (var key in set) settings.PolicyFloor[key] = floor[key];
                        break;
                    case "lookalikeExceptions":
                        settings.LookalikeExceptions = ReadExceptions(value, errors);
                        break;
                    default:
                        errors.Add($"Thuộc tính lạ trong settings: \"{pair.Key}\" (bỏ qua)");
                        break;
                }
            }
            return settings;
        }

        private static List<DomainPair> ReadExceptions(JsonValue v, List<string> errors)
        {
            var list = new List<DomainPair>();
            if (v.Kind != JsonKind.Array) { errors.Add("settings.lookalikeExceptions phải là một mảng"); return list; }
            foreach (var item in v.Items.Take(Limits.LookalikeExceptions))
            {
                // Accepts ["a.vn", "b.vn"] or { "a": "a.vn", "b": "b.vn" }.
                string? a = null, b = null;
                if (item.Kind == JsonKind.Array && item.Items.Count == 2 &&
                    item.Items[0].Kind == JsonKind.String && item.Items[1].Kind == JsonKind.String)
                {
                    a = item.Items[0].String;
                    b = item.Items[1].String;
                }
                else if (item.Kind == JsonKind.Object && item["a"]?.Kind == JsonKind.String && item["b"]?.Kind == JsonKind.String)
                {
                    a = item["a"]!.String;
                    b = item["b"]!.String;
                }
                if (a == null || b == null || a.Length > Limits.Text || b.Length > Limits.Text)
                    errors.Add($"settings.lookalikeExceptions dòng {item.Line}: cần một cặp domain");
                else list.Add(new DomainPair(a, b));
            }
            if (v.Items.Count > Limits.LookalikeExceptions)
                errors.Add($"settings.lookalikeExceptions quá {Limits.LookalikeExceptions} cặp; phần thừa bị bỏ qua");
            return list;
        }

        private static List<PolicyKey> ReadPolicy(JsonValue v, Policy into, string where, List<string> errors)
        {
            var set = new List<PolicyKey>();
            if (v.Kind != JsonKind.Object) { errors.Add($"{where} phải là một đối tượng"); return set; }
            foreach (var pair in v.Members)
            {
                if (!PolicyKeys.TryGetValue(pair.Key, out var key)) { errors.Add($"{where}: loại \"{pair.Key}\" không có trong MVP"); continue; }
                if (pair.Value.Kind != JsonKind.String || !Modes.TryGetValue(pair.Value.String, out var mode))
                {
                    errors.Add($"{where}.{pair.Key} phải là \"warn\", \"acknowledge\" hoặc \"block\"");
                    continue;
                }
                into[key] = mode;
                set.Add(key);
            }
            return set;
        }

        private static string? ReadText(JsonValue? v, string name, int max, bool required, List<string> errors)
        {
            if (v == null || (!required && v.Kind == JsonKind.Null))
            {
                if (required) errors.Add($"thiếu \"{name}\"");
                return null;
            }
            if (v.Kind != JsonKind.String) { errors.Add($"\"{name}\" phải là chuỗi"); return null; }
            var s = Text.JsTrim(v.String);
            if (required && s.Length == 0) { errors.Add($"\"{name}\" không được để trống"); return null; }
            if (s.Length > max) { errors.Add($"\"{name}\" dài quá {max} ký tự"); return null; }
            return s;
        }

        private static List<string> ReadTextList(JsonValue? v, string name, int maxItems, int maxLength, List<string> errors)
        {
            var list = new List<string>();
            if (v == null) return list;
            if (v.Kind != JsonKind.Array) { errors.Add($"\"{name}\" phải là một mảng"); return list; }
            if (v.Items.Count > maxItems) { errors.Add($"\"{name}\" quá {maxItems} mục"); return list; }
            foreach (var item in v.Items)
            {
                if (item.Kind != JsonKind.String || Text.JsTrim(item.String).Length == 0 || item.String.Length > maxLength)
                    errors.Add($"\"{name}\" dòng {item.Line}: cần chuỗi không rỗng, tối đa {maxLength} ký tự");
                else list.Add(Text.JsTrim(item.String));
            }
            return list;
        }

        internal static Ring? ReadRing(JsonValue v, List<string> errors)
        {
            if (v.Kind != JsonKind.Object) { errors.Add("mỗi ring phải là một đối tượng"); return null; }
            var ring = new Ring();
            ring.Id = ReadText(v["id"], "id", Limits.ShortText, true, errors) ?? string.Empty;
            ring.Name = ReadText(v["name"], "name", Limits.Text, false, errors) ?? ring.Id;
            if (ring.Name.Length == 0) ring.Name = ring.Id;
            ring.SubjectTag = ReadText(v["subjectTag"], "subjectTag", Limits.ShortText, false, errors) ?? string.Empty;
            ring.ExpiresAt = ReadText(v["expiresAt"], "expiresAt", 40, false, errors);
            if (ring.ExpiresAt != null && ring.ExpiresAt.Length == 0) ring.ExpiresAt = null;

            var internalDomain = v["internalDomain"];
            if (internalDomain != null)
            {
                if (internalDomain.Kind == JsonKind.String && internalDomain.String == "allow") ring.InternalDomain = InternalDomainPolicy.Allow;
                else if (internalDomain.Kind == JsonKind.String && internalDomain.String == "warn") ring.InternalDomain = InternalDomainPolicy.Warn;
                else if (internalDomain.Kind == JsonKind.String && internalDomain.String == "outsider") ring.InternalDomain = InternalDomainPolicy.Outsider;
                else errors.Add("\"internalDomain\" phải là \"allow\", \"warn\" hoặc \"outsider\"");
            }

            ring.Members = ReadMembers(v["members"], errors);
            ring.Attachments = new AttachmentRules
            {
                Tokens = ReadTextList(v["tokens"], "tokens", Limits.Tokens, Limits.ShortText, errors),
            };
            var exempt = v["exemptExtensions"];
            if (exempt != null)
                ring.Attachments.ExemptExtensions = ReadTextList(exempt, "exemptExtensions", Limits.ExemptExtensions, 16, errors)
                    .Select(e => e.StartsWith(".", StringComparison.Ordinal) ? e.ToLowerInvariant() : "." + e.ToLowerInvariant())
                    .ToList();
            var ignoreInline = v["ignoreInline"];
            if (ignoreInline != null)
            {
                if (ignoreInline.Kind == JsonKind.Bool) ring.Attachments.IgnoreInline = ignoreInline.Bool;
                else errors.Add("\"ignoreInline\" phải là true hoặc false");
            }
            var policy = v["policy"];
            if (policy != null) ReadPolicy(policy, ring.Policy, "policy", errors);

            var known = new HashSet<string>(StringComparer.Ordinal)
            {
                "id", "name", "subjectTag", "expiresAt", "internalDomain", "members", "tokens",
                "exemptExtensions", "ignoreInline", "policy",
            };
            foreach (var pair in v.Members)
                if (!known.Contains(pair.Key)) errors.Add($"thuộc tính lạ \"{pair.Key}\"");
            return ring;
        }

        /// <summary>
        /// Short form: "a@b.vn" is an address, "*.b.vn" covers subdomains, anything else is a domain.
        /// Long form: { "kind": "address|domain|subdomains", "value": "..." }.
        /// </summary>
        internal static List<Member> ReadMembers(JsonValue? v, List<string> errors)
        {
            var list = new List<Member>();
            if (v == null) { errors.Add("thiếu \"members\""); return list; }
            if (v.Kind != JsonKind.Array) { errors.Add("\"members\" phải là một mảng"); return list; }
            if (v.Items.Count > Limits.Members) { errors.Add($"\"members\" quá {Limits.Members} mục"); return list; }
            foreach (var item in v.Items)
            {
                Member? member = null;
                if (item.Kind == JsonKind.String)
                {
                    var s = Text.JsTrim(item.String);
                    if (s.Length > 0 && s.Length <= Limits.Text)
                        member = s.Contains("@") ? new Member(MemberKind.Address, s)
                            : s.StartsWith("*.", StringComparison.Ordinal) ? new Member(MemberKind.Subdomains, s)
                            : new Member(MemberKind.Domain, s);
                }
                else if (item.Kind == JsonKind.Object && item["kind"]?.Kind == JsonKind.String && item["value"]?.Kind == JsonKind.String)
                {
                    var value = Text.JsTrim(item["value"]!.String);
                    var kind = item["kind"]!.String;
                    if (value.Length > 0 && value.Length <= Limits.Text)
                    {
                        if (kind == "address") member = new Member(MemberKind.Address, value);
                        else if (kind == "domain") member = new Member(MemberKind.Domain, value);
                        else if (kind == "subdomains") member = new Member(MemberKind.Subdomains, value);
                    }
                }
                if (member == null || Match.CompileMember(member) == null)
                    errors.Add($"thành viên dòng {item.Line} không hợp lệ");
                else list.Add(member);
            }
            return list;
        }
    }
}
