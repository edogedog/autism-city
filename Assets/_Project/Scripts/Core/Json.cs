using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SundownCounty
{
    /// <summary>An insertion-ordered JSON object (Python dict semantics: a repeated key keeps its first position, last value).</summary>
    public sealed class JObject
    {
        readonly List<string> order = new List<string>();
        readonly Dictionary<string, object> map = new Dictionary<string, object>();

        public object this[string key]
        {
            get => map.TryGetValue(key, out var v) ? v : throw new KeyNotFoundException(key);
            set { if (!map.ContainsKey(key)) order.Add(key); map[key] = value; }
        }

        public bool Has(string key) => map.ContainsKey(key);
        public object Get(string key, object fallback = null) => map.TryGetValue(key, out var v) ? v : fallback;
        public IEnumerable<string> Keys => order;
        public int Count => order.Count;
    }

    /// <summary>The json module as the game uses it: loads (with NaN/Infinity) and dumps(indent=2, allow_nan=False).
    /// Values are JObject, List&lt;object&gt;, string, long, double, bool or null.</summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            Space(text, ref i);
            var v = Value(text, ref i);
            Space(text, ref i);
            if (i != text.Length) throw new FormatException("Extra data");
            return v;
        }

        static void Space(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++; }

        static object Value(string s, ref int i)
        {
            if (i >= s.Length) throw new FormatException("Expecting value");
            char c = s[i];
            if (c == '{')
            {
                var o = new JObject(); i++; Space(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return o; }
                while (true)
                {
                    Space(s, ref i);
                    if (i >= s.Length || s[i] != '"') throw new FormatException("Expecting property name");
                    string key = Str(s, ref i); Space(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw new FormatException("Expecting ':'");
                    i++; Space(s, ref i);
                    o[key] = Value(s, ref i); Space(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return o; }
                    throw new FormatException("Expecting ',' delimiter");
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; Space(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    Space(s, ref i);
                    l.Add(Value(s, ref i)); Space(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw new FormatException("Expecting ',' delimiter");
                }
            }
            if (c == '"') return Str(s, ref i);
            if (Word(s, ref i, "true")) return true;
            if (Word(s, ref i, "false")) return false;
            if (Word(s, ref i, "null")) return null;
            if (Word(s, ref i, "NaN")) return double.NaN;
            if (Word(s, ref i, "Infinity")) return double.PositiveInfinity;
            if (Word(s, ref i, "-Infinity")) return double.NegativeInfinity;
            int start = i;
            if (i < s.Length && s[i] == '-') i++;
            if (i < s.Length && s[i] == '0') i++;
            else if (i < s.Length && s[i] >= '1' && s[i] <= '9') while (i < s.Length && char.IsDigit(s[i])) i++;
            else throw new FormatException("Expecting value");
            bool real = false;
            if (i < s.Length && s[i] == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])) { real = true; i++; while (i < s.Length && char.IsDigit(s[i])) i++; }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                int save = i; i++;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                if (i < s.Length && char.IsDigit(s[i])) { real = true; while (i < s.Length && char.IsDigit(s[i])) i++; }
                else i = save;
            }
            string num = s.Substring(start, i - start);
            if (!real)
            {
                if (long.TryParse(num, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n)) return n;
                return double.Parse(num, CultureInfo.InvariantCulture);
            }
            return double.Parse(num, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static bool Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length; return true;
        }

        static string Str(string s, ref int i)
        {
            var b = new StringBuilder(); i++;
            while (true)
            {
                if (i >= s.Length) throw new FormatException("Unterminated string");
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c < 0x20) throw new FormatException("Invalid control character");
                if (c != '\\') { b.Append(c); continue; }
                if (i >= s.Length) throw new FormatException("Unterminated string");
                char e = s[i++];
                switch (e)
                {
                    case '"': b.Append('"'); break;
                    case '\\': b.Append('\\'); break;
                    case '/': b.Append('/'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("Invalid \\uXXXX escape");
                        b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; break;
                    default: throw new FormatException("Invalid \\escape");
                }
            }
        }

        // ---- dumps(indent=2, allow_nan=False) ----
        public static string Dumps(object value)
        {
            var b = new StringBuilder();
            Write(b, value, 0);
            return b.ToString();
        }

        static void Write(StringBuilder b, object v, int depth)
        {
            switch (v)
            {
                case null: b.Append("null"); return;
                case bool t: b.Append(t ? "true" : "false"); return;
                case string s: Quote(b, s); return;
                case int n: b.Append(n.ToString(CultureInfo.InvariantCulture)); return;
                case long n: b.Append(n.ToString(CultureInfo.InvariantCulture)); return;
                case float f: b.Append(Real(f.ToString("R", CultureInfo.InvariantCulture), f)); return;
                case double d: b.Append(Real(d.ToString("R", CultureInfo.InvariantCulture), d)); return;
                case JObject o:
                    if (o.Count == 0) { b.Append("{}"); return; }
                    b.Append("{");
                    bool first = true;
                    foreach (var k in o.Keys)
                    {
                        b.Append(first ? "\n" : ",\n"); first = false;
                        b.Append(' ', (depth + 1) * 2); Quote(b, k); b.Append(": "); Write(b, o[k], depth + 1);
                    }
                    b.Append('\n').Append(' ', depth * 2).Append('}');
                    return;
                case System.Collections.IEnumerable list:
                {
                    var items = new List<object>(); foreach (var x in list) items.Add(x);
                    if (items.Count == 0) { b.Append("[]"); return; }
                    b.Append("[");
                    for (int k = 0; k < items.Count; k++)
                    {
                        b.Append(k == 0 ? "\n" : ",\n"); b.Append(' ', (depth + 1) * 2); Write(b, items[k], depth + 1);
                    }
                    b.Append('\n').Append(' ', depth * 2).Append(']');
                    return;
                }
                default: throw new ArgumentException("Object of type " + v.GetType().Name + " is not JSON serializable");
            }
        }

        /// <summary>Python float repr: always a decimal point or exponent, exponents written e+NN / e-NN.</summary>
        static string Real(string r, double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentException("Out of range float values are not JSON compliant");
            int e = r.IndexOfAny(new[] { 'E', 'e' });
            if (e < 0) return r.Contains(".") ? r : r + ".0";
            string mantissa = r.Substring(0, e); int exp = int.Parse(r.Substring(e + 1), CultureInfo.InvariantCulture);
            return mantissa + (exp < 0 ? "e-" : "e+") + Math.Abs(exp).ToString("00", CultureInfo.InvariantCulture);
        }

        static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    case '\b': b.Append("\\b"); break;
                    case '\f': b.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c > 0x7e) b.Append("\\u").Append(((int)c).ToString("x4"));
                        else b.Append(c);
                        break;
                }
            }
            b.Append('"');
        }

        // ---- Python conversions used by the save decoder ----
        /// <summary>float(value) followed by the finite check of safehouse.number.</summary>
        public static double Number(object v)
        {
            double d = v switch
            {
                long n => n,
                double x => x,
                bool t => t ? 1 : 0,
                string s => double.Parse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture),
                null => throw new InvalidCastException("float() argument must be a string or a real number, not 'NoneType'"),
                _ => throw new InvalidCastException("float() argument must be a string or a real number"),
            };
            if (double.IsNaN(d) || double.IsInfinity(d)) throw new FormatException("Non-finite save value");
            return d;
        }

        /// <summary>int(value): floats truncate, strings must spell an integer.</summary>
        public static long Int(object v)
        {
            switch (v)
            {
                case long n: return n;
                case bool t: return t ? 1 : 0;
                case double x:
                    if (double.IsNaN(x) || double.IsInfinity(x)) throw new OverflowException("cannot convert float to integer");
                    x = Math.Truncate(x);
                    return x > long.MaxValue ? long.MaxValue : x < long.MinValue ? long.MinValue : (long)x;
                case string s: return long.Parse(s.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                default: throw new InvalidCastException("int() argument must be a string or a real number");
            }
        }

        /// <summary>bool(value): Python truthiness.</summary>
        public static bool Truthy(object v) => v switch
        {
            null => false,
            bool t => t,
            long n => n != 0,
            double x => x != 0,
            string s => s.Length > 0,
            List<object> l => l.Count > 0,
            JObject o => o.Count > 0,
            _ => true,
        };

        /// <summary>Iterating a JSON value the way a Python for-loop would (lists, dict keys, string characters).</summary>
        public static IEnumerable<object> Iterate(object v)
        {
            switch (v)
            {
                case List<object> l: foreach (var x in l) yield return x; break;
                case JObject o: foreach (var k in o.Keys) yield return k; break;
                case string s: foreach (char c in s) yield return c.ToString(); break;
                default: throw new InvalidCastException("object is not iterable");
            }
        }

        public static int Len(object v) => v switch
        {
            List<object> l => l.Count,
            JObject o => o.Count,
            string s => s.Length,
            _ => throw new InvalidCastException("object has no len()"),
        };

        public static object Index(object v, int i) => v switch
        {
            List<object> l => l[i],
            string s => s[i].ToString(),
            _ => throw new InvalidCastException("object is not subscriptable"),
        };

        /// <summary>Python ==/in containment between a JSON value and a small integer (True == 1, 2.0 == 2).</summary>
        public static bool IsInt(object v, out long n)
        {
            switch (v)
            {
                case long x: n = x; return true;
                case bool t: n = t ? 1 : 0; return true;
                case double d when Math.Truncate(d) == d && !double.IsInfinity(d): n = (long)d; return true;
                default: n = 0; return false;
            }
        }
    }
}
