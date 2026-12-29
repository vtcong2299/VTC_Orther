using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Vtcong.Orther.Editor
{
    // Đọc JSON có khoá động (JsonUtility không đọc được); object ra Dictionary, mảng ra List, số ra double
    public class Rig2DJson
    {
        private readonly string _s;
        private int _i;

        private Rig2DJson(string s) => _s = s;

        // đọc cả văn bản, sai cú pháp thì ném FormatException
        public static object Parse(string text)
        {
            var json = new Rig2DJson(text);
            var value = json.Value();
            json.Space();
            if (json._i < text.Length) throw json.Bad();
            return value;
        }

        // lấy object con, không có thì null
        public static Dictionary<string, object> Obj(Dictionary<string, object> from, string key) => from != null && from.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;

        // lấy mảng con, không có thì mảng rỗng
        public static List<object> List(Dictionary<string, object> from, string key) => from != null && from.TryGetValue(key, out var v) && v is List<object> list ? list : new List<object>();

        // lấy số, không có thì giá trị mặc định
        public static float Num(Dictionary<string, object> from, string key, float missing = 0f) => from.TryGetValue(key, out var v) && v is double d ? (float)d : missing;

        // lấy chuỗi, không có thì null
        public static string Str(Dictionary<string, object> from, string key) => from.TryGetValue(key, out var v) ? v as string : null;

        // lỗi cú pháp tại vị trí hiện tại
        private FormatException Bad() => new($"JSON sai cú pháp ở ký tự {_i}.");

        // bỏ khoảng trắng
        private void Space()
        {
            while (_i < _s.Length && (char.IsWhiteSpace(_s[_i]) || _s[_i] == '\uFEFF')) _i++;
        }

        // ký tự có nghĩa kế tiếp
        private char Peek()
        {
            Space();
            return _i < _s.Length ? _s[_i] : throw Bad();
        }

        // ăn một ký tự bắt buộc
        private void Eat(char c)
        {
            if (Peek() != c) throw Bad();
            _i++;
        }

        // đọc một giá trị bất kỳ
        private object Value()
        {
            switch (Peek())
            {
                case '{': return Object();
                case '[': return Array();
                case '"': return Text();
                case 't': return Word("true", true);
                case 'f': return Word("false", false);
                case 'n': return Word("null", null);
                default: return Number();
            }
        }

        // đọc từ khoá
        private object Word(string word, object value)
        {
            if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Bad();
            _i += word.Length;
            return value;
        }

        // đọc object
        private Dictionary<string, object> Object()
        {
            var result = new Dictionary<string, object>();
            Eat('{');
            while (Peek() != '}')
            {
                if (result.Count > 0) Eat(',');
                Space();
                var key = Text();
                Eat(':');
                result[key] = Value();
            }
            _i++;
            return result;
        }

        // đọc mảng
        private List<object> Array()
        {
            var result = new List<object>();
            Eat('[');
            while (Peek() != ']')
            {
                if (result.Count > 0) Eat(',');
                result.Add(Value());
            }
            _i++;
            return result;
        }

        // đọc số
        private object Number()
        {
            var start = _i;
            while (_i < _s.Length && "+-.eE0123456789".IndexOf(_s[_i]) >= 0) _i++;
            if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) throw Bad();
            return d;
        }

        // đọc chuỗi có ký tự thoát
        private string Text()
        {
            Eat('"');
            var sb = new StringBuilder();
            while (true)
            {
                if (_i >= _s.Length) throw Bad();
                var c = _s[_i++];
                if (c == '"') return sb.ToString();
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                if (_i >= _s.Length) throw Bad();
                c = _s[_i++];
                if (c != 'u')
                {
                    sb.Append(c switch { 'n' => '\n', 't' => '\t', 'r' => '\r', 'b' => '\b', 'f' => '\f', _ => c });
                    continue;
                }
                if (_i + 4 > _s.Length || !int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)) throw Bad();
                sb.Append((char)code);
                _i += 4;
            }
        }
    }
}
