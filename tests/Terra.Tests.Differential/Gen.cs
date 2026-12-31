using System.Collections;
using System.Reflection;
using System.Text;

namespace Terra.Tests.Differential;

public sealed class Unsupported : Exception { public Unsupported(string m) : base(m) { } }

/// <summary>Deterministic structural value generator: the same seed produces structurally identical values in both load contexts.</summary>
public sealed class Gen
{
    readonly Random _r;
    public Gen(int seed) { _r = new Random(seed); }

    /// <summary>Every disposable object this generator made (a FileStream among them): released by <see cref="DisposeAll"/> when the call that used it is over. A handle left open by one call
    /// made the next call's attempt on the same file fail (a sharing violation), which changed which constructor was chosen and so the arguments generated: the orig and new calls of one
    /// method then received different arguments (AD-4: Terra.IO.RasterByteSource.get_Length, the file "a.tif" for one side and "EPSG:4326" for the other).</summary>
    readonly List<IDisposable> _created = new();

    public void DisposeAll()
    {
        for (int i = _created.Count - 1; i >= 0; i--) { try { _created[i].Dispose(); } catch { } }
        _created.Clear();
    }

    public void Track(object o) { if (o is IDisposable d && !_created.Contains(d)) _created.Add(d); }

    static readonly int[] Ints = { 0, 1, 2, 3, 4, 7, -1, 10, 64, 5, 0, 1, 2, 100 };
    static readonly double[] Doubles = { 0, 1, -1, 0.5, 2.5, 1e-9, 1e-7, 100, -273.15, 1059242.0, 6305757.0, 45.0, 90.0, 180.0, 2.5e5, 0.1, 1234.5678, 3.14159265358979, double.NaN, double.PositiveInfinity, -0.0, 6378137.0, 1e12 };
    static readonly string[] Strings = { "", "a", "abc", "EPSG:2154", "EPSG:4326", "EPSG:27572", "EPSG:5720", "1.5", "-3", "Terrain", "fr", "en", "FR", "1059_6306", "x,y,z", "WGS 84", "éàü", "a b  c", "0", "true", "Surface.Mode=ExactGrid", "Lambert-93", "NTF (Paris)", "RGF93", "#ff0000", "m", "ft", "OBJ", "{\"a\":1}", "[1,2,3]", "a.tif", "PROJCS[\"x\",GEOGCS[\"y\"]]", "N 48° 51' 24\"", "10 m", "1e3" };
    static readonly long[] Longs = { 0, 1, -1, 5, 1000, 123456789012L, 42 };

    public int Next(int n) => _r.Next(n);

    public object Make(Type t, int depth = 0)
    {
        if (t.IsByRef) t = t.GetElementType();
        if (t == typeof(bool)) return _r.Next(2) == 1;
        if (t == typeof(byte)) return (byte)Pick(Ints, 0, 255);
        if (t == typeof(sbyte)) return (sbyte)Pick(Ints, -128, 127);
        if (t == typeof(short)) return (short)Pick(Ints, -32768, 32767);
        if (t == typeof(ushort)) return (ushort)Pick(Ints, 0, 65535);
        if (t == typeof(int)) return Ints[_r.Next(Ints.Length)];
        if (t == typeof(uint)) return (uint)Math.Abs(Ints[_r.Next(Ints.Length)]);
        if (t == typeof(long)) return Longs[_r.Next(Longs.Length)];
        if (t == typeof(ulong)) return (ulong)Math.Abs(Longs[_r.Next(Longs.Length)]);
        if (t == typeof(float)) return (float)Doubles[_r.Next(Doubles.Length)];
        if (t == typeof(double)) return Doubles[_r.Next(Doubles.Length)];
        if (t == typeof(decimal)) return (decimal)(Doubles[_r.Next(6)]);
        if (t == typeof(char)) return "aZ0 é"[_r.Next(5)];
        if (t == typeof(string)) return Strings[_r.Next(Strings.Length)];
        if (t == typeof(object)) return _r.Next(3) == 0 ? null : (object)Strings[_r.Next(Strings.Length)];
        if (t == typeof(DateTime)) return new DateTime(2024, 5, 13, 1, 2, 3, DateTimeKind.Utc);
        if (t == typeof(TimeSpan)) return TimeSpan.FromSeconds(Ints[_r.Next(Ints.Length)]);
        if (t == typeof(Guid)) return new Guid(Ints[_r.Next(Ints.Length)], 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        if (t == typeof(CancellationToken)) return default(CancellationToken);
        if (t == typeof(Type) || typeof(Delegate).IsAssignableFrom(t) || t.IsPointer || t.IsByRefLike) throw new Unsupported(t.Name);
        if (t.IsEnum)
        {
            var vals = Enum.GetValues(t);
            if (vals.Length == 0) return Activator.CreateInstance(t);
            return vals.GetValue(_r.Next(vals.Length));
        }
        var nul = Nullable.GetUnderlyingType(t);
        if (nul != null) return _r.Next(4) == 0 ? null : Make(nul, depth);
        if (t.IsArray)
        {
            var et = t.GetElementType();
            int n = _r.Next(3) == 0 ? 0 : _r.Next(1, 8);
            if (t.GetArrayRank() == 2)
            {
                int a = _r.Next(0, 4), b = _r.Next(0, 4);
                var arr2 = Array.CreateInstance(et, a, b);
                for (int i = 0; i < a; i++) for (int j = 0; j < b; j++) arr2.SetValue(Make(et, depth + 1), i, j);
                return arr2;
            }
            if (t.GetArrayRank() != 1) throw new Unsupported("rank");
            if (et == typeof(double) || et == typeof(float) || et == typeof(int)) n = new[] { 0, 3, 6, 9, 12, 4, 2 }[_r.Next(7)];
            var arr = Array.CreateInstance(et, n);
            for (int i = 0; i < n; i++) arr.SetValue(Make(et, depth + 1), i);
            return arr;
        }
        if (t.IsGenericType)
        {
            var gd = t.GetGenericTypeDefinition(); var ga = t.GetGenericArguments();
            var name = gd.FullName;
            if (name == "System.Collections.Generic.List`1" || name == "System.Collections.Generic.IList`1" || name == "System.Collections.Generic.ICollection`1" ||
                name == "System.Collections.Generic.IReadOnlyList`1" || name == "System.Collections.Generic.IReadOnlyCollection`1" || name == "System.Collections.Generic.IEnumerable`1")
            {
                var lt = typeof(List<>).MakeGenericType(ga[0]);
                var l = (IList)Activator.CreateInstance(lt);
                int n = _r.Next(0, 5);
                for (int i = 0; i < n; i++) l.Add(Make(ga[0], depth + 1));
                return l;
            }
            if (name == "System.Collections.Generic.Dictionary`2" || name == "System.Collections.Generic.IDictionary`2" || name == "System.Collections.Generic.IReadOnlyDictionary`2")
            {
                var dt = typeof(Dictionary<,>).MakeGenericType(ga);
                var d = (IDictionary)Activator.CreateInstance(dt);
                int n = _r.Next(0, 4);
                for (int i = 0; i < n; i++) { var k = Make(ga[0], depth + 1); if (k != null && !d.Contains(k)) d.Add(k, Make(ga[1], depth + 1)); }
                return d;
            }
            if (name == "System.Collections.Generic.HashSet`1" || name == "System.Collections.Generic.ISet`1")
            {
                var h = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(ga[0]));
                var add = h.GetType().GetMethod("Add");
                int n = _r.Next(0, 4); for (int i = 0; i < n; i++) add.Invoke(h, new[] { Make(ga[0], depth + 1) });
                return h;
            }
            if (name.StartsWith("System.ValueTuple`", StringComparison.Ordinal))
            {
                var args = ga.Select(x => Make(x, depth + 1)).ToArray();
                return Activator.CreateInstance(t, args);
            }
            if (name.StartsWith("System.Func`") || name.StartsWith("System.Action`") || name == "System.Span`1" || name == "System.ReadOnlySpan`1" || name == "System.Memory`1") throw new Unsupported(name);
        }
        if (t.IsInterface || (t.IsAbstract && !t.IsSealed)) throw new Unsupported("abstract " + t.Name);
        if (t.IsGenericTypeDefinition || t.ContainsGenericParameters) throw new Unsupported("generic");
        if (depth > 3) throw new Unsupported("depth");
        return MakeObject(t, depth);
    }

    int Pick(int[] pool, int lo, int hi) { var v = pool[_r.Next(pool.Length)]; return Math.Clamp(v, lo, hi); }

    object MakeObject(Type t, int depth)
    {
        var ctors = t.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length).ThenBy(c => string.Join(",", c.GetParameters().Select(p => p.ParameterType.FullName))).ToList();
        foreach (var c in ctors)
        {
            var ps = c.GetParameters();
            if (ps.Any(p => p.ParameterType.IsByRef || p.ParameterType.IsByRefLike || p.ParameterType == t)) continue;
            try
            {
                var args = ps.Select(p => Make(p.ParameterType, depth + 1)).ToArray();
                var made = c.Invoke(args);
                Track(made);
                return made;
            }
            catch (Unsupported) { continue; }
            catch (TargetInvocationException) { continue; }
        }
        if (t.IsValueType) return FillMembers(Activator.CreateInstance(t), depth);
        throw new Unsupported("no ctor " + t.Name);
    }

    object FillMembers(object o, int depth)
    {
        foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            if (f.IsInitOnly) continue;
            try { f.SetValue(o, Make(f.FieldType, depth + 1)); } catch (Unsupported) { } catch (Exception) { }
        }
        return o;
    }
}

/// <summary>Canonical text of a value (bit-exact doubles, structural objects), identical for equal values in both contexts.</summary>
public static class Dump
{
    public static string Of(object o) { var sb = new StringBuilder(); W(sb, o, 0, new HashSet<object>(ReferenceEqualityComparer.Instance)); return sb.ToString(); }

    static void W(StringBuilder sb, object o, int depth, HashSet<object> seen)
    {
        if (o == null) { sb.Append("null"); return; }
        var t = o.GetType();
        if (o is double d) { sb.Append("d:").Append(double.IsNaN(d) ? "NaN" : BitConverter.DoubleToInt64Bits(d).ToString("x")); return; }
        if (o is float f) { sb.Append("f:").Append(float.IsNaN(f) ? "NaN" : BitConverter.SingleToInt32Bits(f).ToString("x")); return; }
        if (o is string s) { sb.Append('"').Append(s.Replace("\n", "\\n").Replace("\r", "\\r")).Append('"'); return; }
        if (t.IsPrimitive || o is decimal || o is DateTime || o is TimeSpan || o is Guid) { sb.Append(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)); return; }
        if (t.IsEnum) { sb.Append(t.Name).Append('.').Append(o.ToString()); return; }
        if (o is Exception ex) { sb.Append("EX:").Append(t.FullName).Append(':').Append(ex.Message); return; }
        if (o is Type ty) { sb.Append("T:").Append(ty.FullName); return; }
        if (o is Delegate) { sb.Append("delegate"); return; }
        if (depth > 6) { sb.Append("..."); return; }
        if (!t.IsValueType) { if (!seen.Add(o)) { sb.Append("<cycle>"); return; } }
        try
        {
            if (o is IDictionary dict)
            {
                sb.Append(NameOf(t)).Append('{');
                int n = 0;
                foreach (DictionaryEntry e in dict) { if (n++ > 200) { sb.Append('…'); break; } W(sb, e.Key, depth + 1, seen); sb.Append("=>"); W(sb, e.Value, depth + 1, seen); sb.Append(';'); }
                sb.Append('}'); return;
            }
            if (o is IEnumerable en && !(o is string))
            {
                sb.Append(NameOf(t)).Append('[');
                int n = 0;
                foreach (var e in en) { if (n++ > 400) { sb.Append('…'); break; } W(sb, e, depth + 1, seen); sb.Append(','); }
                sb.Append(']');
                if (!(o is Array) && !(t.IsGenericType && t.Name.StartsWith("List"))) AppendMembers(sb, o, depth, seen);
                return;
            }
            sb.Append(NameOf(t));
            AppendMembers(sb, o, depth, seen);
        }
        finally { if (!t.IsValueType) seen.Remove(o); }
    }

    /// <summary>A double or TimeSpan property called Elapsed (or ending in Elapsed): the time since an object was made, which depends on when it is read, not on the code.</summary>
    public static bool IsClockReading(PropertyInfo p) => (p.PropertyType == typeof(double) || p.PropertyType == typeof(TimeSpan)) && p.Name.EndsWith("Elapsed", StringComparison.Ordinal);

    static string NameOf(Type t) => System.Text.RegularExpressions.Regex.Replace(t.FullName ?? t.Name, @"__\d+", "__N");

    static void AppendMembers(StringBuilder sb, object o, int depth, HashSet<object> seen)
    {
        var t = o.GetType();
        sb.Append('(');
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(x => x.Name, StringComparer.Ordinal))
        { sb.Append(f.Name).Append('='); W(sb, f.GetValue(o), depth + 1, seen); sb.Append(';'); }
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (p.GetIndexParameters().Length != 0 || !p.CanRead || p.PropertyType.IsByRefLike) continue;
            if (IsClockReading(p)) { sb.Append(p.Name).Append("=<clock>;"); continue; }   // a reading of a running stopwatch (BuildGuard.Elapsed) is never the same twice: it made one difference in some runs
            object v;
            try { v = p.GetValue(o); } catch (TargetInvocationException e) { v = e.InnerException; }
            sb.Append(p.Name).Append('='); W(sb, v, depth + 1, seen); sb.Append(';');
        }
        sb.Append(')');
    }
}
