// A small JSON reader for the settings file. The add-in runs inside Outlook's process, where a
// System.Text.Json dependency would need binding redirects; this keeps the Core assembly free of them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SecureMailRing.Core
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    public sealed class JsonValue
    {
        private JsonValue(JsonKind kind, int line, int column)
        {
            Kind = kind;
            Line = line;
            Column = column;
        }

        public JsonKind Kind { get; }
        public int Line { get; }
        public int Column { get; }
        public bool Bool { get; private set; }
        public double Number { get; private set; }
        public string String { get; private set; } = string.Empty;
        public IReadOnlyList<JsonValue> Items { get; private set; } = System.Array.Empty<JsonValue>();
        /// <summary>Object members in file order.</summary>
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Members { get; private set; } =
            System.Array.Empty<KeyValuePair<string, JsonValue>>();

        public JsonValue? this[string key]
        {
            get
            {
                foreach (var pair in Members)
                    if (pair.Key == key) return pair.Value;
                return null;
            }
        }

        internal static JsonValue Null(int l, int c) => new JsonValue(JsonKind.Null, l, c);
        internal static JsonValue Of(bool b, int l, int c) => new JsonValue(JsonKind.Bool, l, c) { Bool = b };
        internal static JsonValue Of(double n, int l, int c) => new JsonValue(JsonKind.Number, l, c) { Number = n };
        internal static JsonValue Of(string s, int l, int c) => new JsonValue(JsonKind.String, l, c) { String = s };
        internal static JsonValue Array(List<JsonValue> items, int l, int c) =>
            new JsonValue(JsonKind.Array, l, c) { Items = items };
        internal static JsonValue Object(List<KeyValuePair<string, JsonValue>> members, int l, int c) =>
            new JsonValue(JsonKind.Object, l, c) { Members = members };
    }

    public sealed class JsonException : Exception
    {
        public JsonException(string message, int line, int column)
            : base($"{message} (dòng {line}, cột {column})")
        {
            Line = line;
            Column = column;
        }

        public int Line { get; }
        public int Column { get; }
    }

    public static class Json
    {
        public const int MaxDepth = 32;
        public const int MaxLength = 1024 * 1024;

        public static JsonValue Parse(string text)
        {
            if (text.Length > MaxLength) throw new JsonException("Tệp quá lớn", 1, 1);
            var reader = new Reader(text);
            reader.SkipBom();
            reader.SkipSpace();
            var value = reader.ReadValue(0);
            reader.SkipSpace();
            if (!reader.AtEnd) reader.Fail("Có ký tự thừa sau giá trị JSON");
            return value;
        }

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;
            private int _line = 1;
            private int _col = 1;

            public Reader(string s) => _s = s;

            public bool AtEnd => _i >= _s.Length;

            public void Fail(string message) => throw new JsonException(message, _line, _col);

            public void SkipBom()
            {
                if (_i < _s.Length && _s[_i] == '﻿') _i++;
            }

            private char Next()
            {
                char c = _s[_i++];
                if (c == '\n') { _line++; _col = 1; }
                else _col++;
                return c;
            }

            public void SkipSpace()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') Next();
                    else break;
                }
            }

            public JsonValue ReadValue(int depth)
            {
                if (depth > MaxDepth) Fail("Lồng quá sâu");
                if (AtEnd) Fail("Hết tệp khi đang chờ một giá trị");
                int line = _line, col = _col;
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject(depth, line, col);
                    case '[': return ReadArray(depth, line, col);
                    case '"': return JsonValue.Of(ReadString(), line, col);
                    case 't': Expect("true"); return JsonValue.Of(true, line, col);
                    case 'f': Expect("false"); return JsonValue.Of(false, line, col);
                    case 'n': Expect("null"); return JsonValue.Null(line, col);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return JsonValue.Of(ReadNumber(), line, col);
                        Fail($"Ký tự không hợp lệ '{c}'");
                        return null!;
                }
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) Fail("Giá trị không hợp lệ");
                for (int k = 0; k < word.Length; k++) Next();
            }

            private JsonValue ReadObject(int depth, int line, int col)
            {
                Next();
                var members = new List<KeyValuePair<string, JsonValue>>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                SkipSpace();
                if (!AtEnd && _s[_i] == '}') { Next(); return JsonValue.Object(members, line, col); }
                while (true)
                {
                    SkipSpace();
                    if (AtEnd || _s[_i] != '"') Fail("Cần tên thuộc tính trong ngoặc kép");
                    int keyLine = _line, keyCol = _col;
                    var key = ReadString();
                    if (!seen.Add(key)) throw new JsonException($"Thuộc tính \"{key}\" bị lặp", keyLine, keyCol);
                    SkipSpace();
                    if (AtEnd || _s[_i] != ':') Fail("Thiếu dấu ':'");
                    Next();
                    SkipSpace();
                    members.Add(new KeyValuePair<string, JsonValue>(key, ReadValue(depth + 1)));
                    SkipSpace();
                    if (AtEnd) Fail("Hết tệp khi đang đọc đối tượng");
                    char c = Next();
                    if (c == '}') return JsonValue.Object(members, line, col);
                    if (c != ',') Fail("Thiếu dấu ',' hoặc '}'");
                }
            }

            private JsonValue ReadArray(int depth, int line, int col)
            {
                Next();
                var items = new List<JsonValue>();
                SkipSpace();
                if (!AtEnd && _s[_i] == ']') { Next(); return JsonValue.Array(items, line, col); }
                while (true)
                {
                    SkipSpace();
                    items.Add(ReadValue(depth + 1));
                    SkipSpace();
                    if (AtEnd) Fail("Hết tệp khi đang đọc mảng");
                    char c = Next();
                    if (c == ']') return JsonValue.Array(items, line, col);
                    if (c != ',') Fail("Thiếu dấu ',' hoặc ']'");
                }
            }

            private string ReadString()
            {
                Next();
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) Fail("Chuỗi chưa đóng");
                    char c = Next();
                    if (c == '"') return sb.ToString();
                    if (c < 0x20) Fail("Ký tự điều khiển trong chuỗi");
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) Fail("Chuỗi chưa đóng");
                    char e = Next();
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) Fail("Mã \\u không đủ 4 chữ số");
                            var hex = _s.Substring(_i, 4);
                            if (!int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                                Fail("Mã \\u không hợp lệ");
                            for (int k = 0; k < 4; k++) Next();
                            sb.Append((char)code);
                            break;
                        default: Fail("Ký tự thoát không hợp lệ"); break;
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _i;
                if (_s[_i] == '-') Next();
                if (AtEnd || !char.IsDigit(_s[_i])) Fail("Số không hợp lệ");
                if (_s[_i] == '0') Next();
                else while (!AtEnd && _s[_i] >= '0' && _s[_i] <= '9') Next();
                if (!AtEnd && _s[_i] == '.')
                {
                    Next();
                    if (AtEnd || _s[_i] < '0' || _s[_i] > '9') Fail("Số không hợp lệ");
                    while (!AtEnd && _s[_i] >= '0' && _s[_i] <= '9') Next();
                }
                if (!AtEnd && (_s[_i] == 'e' || _s[_i] == 'E'))
                {
                    Next();
                    if (!AtEnd && (_s[_i] == '+' || _s[_i] == '-')) Next();
                    if (AtEnd || _s[_i] < '0' || _s[_i] > '9') Fail("Số không hợp lệ");
                    while (!AtEnd && _s[_i] >= '0' && _s[_i] <= '9') Next();
                }
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }
}
