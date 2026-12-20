using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Differential;

public sealed record CallResult(string Text, bool Hung);

public static class Caller
{
    public static CallResult Invoke(Side side, string asm, string typeName, string methodKey, int seed, int timeoutMs = 8000)
    {
        string result = null; bool done = false;
        var th = new Thread(() =>
        {
            try { result = InvokeCore(side, asm, typeName, methodKey, seed); }
            catch (Exception e) { result = "HARNESS:" + e.GetType().Name + ":" + e.Message; }
            finally { done = true; }
        }, 16 * 1024 * 1024) { IsBackground = true };
        th.Start();
        if (!th.Join(timeoutMs)) return new CallResult("HANG", true);
        return new CallResult(result, false);
    }

    public static MethodBase Find(Type t, string key)
    {
        foreach (var m in Methods(t)) if (Key(m) == key) return m;
        return null;
    }

    public const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    public static IEnumerable<MethodBase> Methods(Type t) =>
        t.GetMethods(All).Cast<MethodBase>().Concat(t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
    public static string Key(MethodBase m) =>
        (m.IsConstructor ? ".ctor" : m.Name) + "(" + string.Join(",", m.GetParameters().Select(p => Norm(p.ParameterType))) + ")";
    static string Norm(Type t) => (t.FullName ?? t.Name) + (t.IsByRef ? "" : "");

    static string InvokeCore(Side side, string asm, string typeName, string key, int seed)
    {
        var t = side.Type(asm, typeName);
        var m = Find(t, key);
        var g = new Gen(seed);
        object inst = null;
        if (!m.IsStatic && !m.IsConstructor) inst = g.Make(t);
        var ps = m.GetParameters();
        var args = new object[ps.Length];
        for (int i = 0; i < ps.Length; i++)
            args[i] = ps[i].IsOut ? null : g.Make(ps[i].ParameterType);
        object ret; string err = null;
        try { ret = m.IsConstructor ? ((ConstructorInfo)m).Invoke(args) : m.Invoke(inst, args); }
        catch (TargetInvocationException e) { ret = null; err = e.InnerException.GetType().FullName + ":" + (e.InnerException is AggregateException ag ? "[" + string.Join("|", ag.InnerExceptions.Select(x => x.GetType().FullName + ":" + x.Message).Distinct().OrderBy(x => x, StringComparer.Ordinal)) + "]" : e.InnerException.Message); }
        var sb = new StringBuilder();
        sb.Append("ret=").Append(err != null ? "EX " + err : Dump.Of(ret));
        for (int i = 0; i < args.Length; i++) if (ps[i].ParameterType.IsByRef || ps[i].ParameterType.IsArray || !ps[i].ParameterType.IsValueType) sb.Append("\narg").Append(i).Append('=').Append(Dump.Of(args[i]));
        if (inst != null) sb.Append("\ninst=").Append(Dump.Of(inst));
        return sb.ToString();
    }
}

public class DiffFuzz
{
    readonly ITestOutputHelper _o;
    public DiffFuzz(ITestOutputHelper o) { _o = o; }

    static readonly string[] Hazard = { "Download", "Http", "Process", "Delete", "Sleep", "Serve", "Listen", "Main", "Prof", "Bench", "Fuzz", "Scale", "Wait", "Spin", "Loop", "Exit", "Kill", "Start", "Launch", "OpenUrl", "Browse", "Online", "Fetch", "Planetary", "Nominatim", "Stac", "Geocode", "Imagery", "Wms" };

    public static IEnumerable<object[]> Libs() => Side.LibNames.Select(n => new object[] { n });

    [Theory, MemberData(nameof(Libs))]
    public void EveryMethodFamily(string asm)
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("TERRA_FUZZ_SEEDS"), out var s) ? s : 10;
        var cwd = Path.Combine(Path.GetTempPath(), "terra-fuzz-" + asm + "-" + Environment.ProcessId);
        Directory.CreateDirectory(cwd);
        var old = Directory.GetCurrentDirectory(); Directory.SetCurrentDirectory(cwd);
        var diffs = new List<string>(); int calls = 0, compared = 0, ok = 0, skipped = 0, hung = 0, nondet = 0;
        try
        {
            var to = Sides.Orig.Load(asm); var tn = Sides.New.Load(asm);
            var newTypes = tn.GetTypes().ToDictionary(t => t.FullName ?? t.Name, t => t);
            foreach (var t in to.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (!(t.FullName ?? "").StartsWith("Terra", StringComparison.Ordinal) || typeof(Delegate).IsAssignableFrom(t) || t.IsGenericTypeDefinition || t.GetCustomAttribute<CompilerGeneratedAttribute>() != null) continue;
                if (t.FullName.Contains("<>") || t.FullName.Contains("DisplayClass")) continue;
                if (!newTypes.ContainsKey(t.FullName)) { diffs.Add($"MISSING TYPE in rebuilt: {t.FullName}"); continue; }
                foreach (var m in Caller.Methods(t).OrderBy(Caller.Key, StringComparer.Ordinal))
                {
                    if (m.IsGenericMethodDefinition || m.IsAbstract) continue;
                    if (m.GetCustomAttribute<CompilerGeneratedAttribute>() != null && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_")) continue;
                    if (m.Name.Contains("<") ) continue;
                    if (Hazard.Any(h => m.Name.Contains(h, StringComparison.OrdinalIgnoreCase) || t.Name.Contains(h, StringComparison.OrdinalIgnoreCase))) continue;
                    if (m.GetParameters().Any(p => p.ParameterType.IsByRefLike || p.ParameterType.IsPointer || typeof(Delegate).IsAssignableFrom(p.ParameterType))) { skipped++; continue; }
                    var key = Caller.Key(m);
                    if (Caller.Find(newTypes[t.FullName], key) == null) { diffs.Add($"MISSING METHOD in rebuilt: {t.FullName}::{key}"); continue; }
                    try { File.WriteAllText(Path.Combine(Repo.Root, "tests", "out", "current-" + asm + ".txt"), t.FullName + "::" + key); } catch { }
                    for (int seed = 1; seed <= seeds; seed++)
                    {
                        calls++;
                        var a = Caller.Invoke(Sides.Orig, asm, t.FullName, key, seed * 7919 + 13);
                        if (a.Text.StartsWith("HARNESS:") ) { skipped++; break; }
                        var b = Caller.Invoke(Sides.New, asm, t.FullName, key, seed * 7919 + 13);
                        if (a.Hung || b.Hung)
                        {
                            a = Caller.Invoke(Sides.Orig, asm, t.FullName, key, seed * 7919 + 13, 90000);
                            b = Caller.Invoke(Sides.New, asm, t.FullName, key, seed * 7919 + 13, 90000);
                        }
                        if (a.Hung || b.Hung) { hung++; if (a.Hung != b.Hung) diffs.Add($"HANG-MISMATCH {t.FullName}::{key} seed {seed}: orig hung={a.Hung} new hung={b.Hung}"); break; }
                        compared++;
                        if (a.Text == b.Text) { ok++; continue; }
                        // nondeterminism check
                        var a2 = Caller.Invoke(Sides.Orig, asm, t.FullName, key, seed * 7919 + 13);
                        if (a2.Text != a.Text) { nondet++; break; }
                        diffs.Add($"DIFF {t.FullName}::{key} seed {seed}\n   orig: {Trunc(a.Text)}\n   new : {Trunc(b.Text)}");
                        break;
                    }
                }
            }
        }
        finally { Directory.SetCurrentDirectory(old); try { Directory.Delete(cwd, true); } catch { } }
        var summary = $"{asm}: calls {calls}, compared {compared}, identical {ok}, nondeterministic(skipped) {nondet}, hung {hung}, unsupported-skipped {skipped}, DIFFERENCES {diffs.Count}";
        _o.WriteLine(summary);
        var outDir = Path.Combine(Repo.Root, "tests", "out"); Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "fuzz-" + asm + ".txt"), summary + "\n" + string.Join("\n", diffs));
        Assert.True(diffs.Count == 0, summary + "\n" + string.Join("\n", diffs.Take(30)));
    }

    static string Trunc(string s) => s.Length > 600 ? s.Substring(0, 600) + "…" : s;
}
