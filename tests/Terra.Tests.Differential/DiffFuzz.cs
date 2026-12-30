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
        FuzzFolder.Clean();   // every call starts in an empty folder: a file left by an earlier call (CreateNew on an existing name) made the constructor, and so the arguments, differ
        var g = new Gen(seed);
        try { return InvokeWith(g, t, m); } finally { g.DisposeAll(); }
    }

    static string InvokeWith(Gen g, Type t, MethodBase m)
    {
        object inst = null;
        if (!m.IsStatic && !m.IsConstructor) inst = g.Make(t);
        var ps = m.GetParameters();
        var args = new object[ps.Length];
        for (int i = 0; i < ps.Length; i++)
            args[i] = ps[i].IsOut ? null : g.Make(ps[i].ParameterType);
        object ret; string err = null;
        try { ret = m.IsConstructor ? ((ConstructorInfo)m).Invoke(args) : m.Invoke(inst, args); }
        catch (TargetInvocationException e) { ret = null; err = e.InnerException.GetType().FullName + ":" + (e.InnerException is AggregateException ag ? "[" + string.Join("|", ag.InnerExceptions.Select(x => x.GetType().FullName + ":" + x.Message).Distinct().OrderBy(x => x, StringComparer.Ordinal)) + "]" : e.InnerException.Message); }
        g.Track(ret);
        var sb = new StringBuilder();
        sb.Append("ret=").Append(err != null ? "EX " + err : Dump.Of(ret));
        for (int i = 0; i < args.Length; i++) if (ps[i].ParameterType.IsByRef || ps[i].ParameterType.IsArray || !ps[i].ParameterType.IsValueType) sb.Append("\narg").Append(i).Append('=').Append(Dump.Of(args[i]));
        if (inst != null) sb.Append("\ninst=").Append(Dump.Of(inst));
        return sb.ToString();
    }
}

/// <summary>
/// The working folder of one fuzz run: the current directory while the methods are called (a generated file name such as "a.tif" is relative to it). One folder per process and library, so that two test
/// processes (a run of master and a run of the pure tag, a verification pass and a regeneration) never see each other's files and nothing deletes the folder of a run that is still going.
/// </summary>
public static class FuzzFolder
{
    public static string For(string asm, int processId) => Path.Combine(Path.GetTempPath(), "terra-fuzz-" + asm + "-" + processId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Empties the current directory (the working folder of the run): files and folders.</summary>
    public static void Clean()
    {
        try
        {
            var cwd = Directory.GetCurrentDirectory();
            foreach (var f in Directory.GetFiles(cwd)) { try { File.Delete(f); } catch { } }
            foreach (var d in Directory.GetDirectories(cwd)) { try { Directory.Delete(d, true); } catch { } }
        }
        catch { }
    }

    /// <summary>Removes the folders of processes that are gone (a run that was killed leaves its folder).</summary>
    public static void RemoveStale()
    {
        try
        {
            foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "terra-fuzz-Terra.*-*"))
            {
                var tail = Path.GetFileName(d); int dash = tail.LastIndexOf('-');
                if (dash < 0 || !int.TryParse(tail.Substring(dash + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var pid) || pid == Environment.ProcessId) continue;
                bool alive; try { alive = !System.Diagnostics.Process.GetProcessById(pid).HasExited; } catch (ArgumentException) { alive = false; }
                if (!alive) { try { Directory.Delete(d, true); } catch { } }
            }
        }
        catch { }
    }
}

[Xunit.Collection("process-wide current directory")]
public class DiffFuzz
{
    readonly ITestOutputHelper _o;
    public DiffFuzz(ITestOutputHelper o) { _o = o; }

    // Private walkers that run over a range taken straight from their arguments: their public callers clip the range to the window first (BreakLineRaster.Rasterize), so random arguments only make
    // them allocate without limit (QC-2 F-10: one such call took 8.7 GB and the kernel killed the test host). They are exercised through their public callers instead.
    static readonly HashSet<string> BoundedByCaller = new HashSet<string>(StringComparer.Ordinal) { "BreakLineRaster::SnapSegment" };

    static readonly string[] Hazard = { "Download", "Http", "Process", "Delete", "Sleep", "Serve", "Listen", "Main", "Prof", "Bench", "Fuzz", "Scale", "Wait", "Spin", "Loop", "Exit", "Kill", "Start", "Launch", "OpenUrl", "Browse", "Online", "Fetch", "Planetary", "Nominatim", "Stac", "Geocode", "Imagery", "Wms" };

    public static IEnumerable<object[]> Libs() => Side.LibNames.Select(n => new object[] { n });

    [DiffTheory, MemberData(nameof(Libs))]
    public void EveryMethodFamily(string asm)
    {
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("TERRA_FUZZ_SEEDS"), out var s) ? s : 10;
        var cwd = FuzzFolder.For(asm, Environment.ProcessId); FuzzFolder.RemoveStale(); if (Directory.Exists(cwd)) Directory.Delete(cwd, true);
        Directory.CreateDirectory(cwd);
        var old = Directory.GetCurrentDirectory(); Directory.SetCurrentDirectory(cwd);
        var hungList = new List<string>(); var diffs = new List<Prob>(); int calls = 0, compared = 0, ok = 0, skipped = 0, hung = 0, nondet = 0;
        try
        {
            var to = Sides.Orig.Load(asm); var tn = Sides.New.Load(asm);
            var newTypes = tn.GetTypes().ToDictionary(t => t.FullName ?? t.Name, t => t);
            foreach (var t in to.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (!(t.FullName ?? "").StartsWith("Terra", StringComparison.Ordinal) || typeof(Delegate).IsAssignableFrom(t) || t.IsGenericTypeDefinition || t.GetCustomAttribute<CompilerGeneratedAttribute>() != null) continue;
                if (t.FullName.Contains("<>") || t.FullName.Contains("DisplayClass")) continue;
                if (!newTypes.ContainsKey(t.FullName)) { diffs.Add(new Prob("fuzz", asm, $"MISSING TYPE {t.FullName}", "-", "", t.FullName)); continue; }
                foreach (var m in Caller.Methods(t).OrderBy(Caller.Key, StringComparer.Ordinal))
                {
                    if (m.IsGenericMethodDefinition || m.IsAbstract) continue;
                    if (m.GetCustomAttribute<CompilerGeneratedAttribute>() != null && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_")) continue;
                    if (m.Name.Contains("<") || m.Name == "GetHashCode") continue;
                    if (BoundedByCaller.Contains(t.Name + "::" + m.Name)) { skipped++; continue; }
                    if (EndToEnd.Contains(t.Name + "::" + m.Name)) continue; // whole-pipeline entry points: exercised (with real data) by E2E; with random jobs their text embeds temp paths/timings
                    if (Hazard.Any(h => m.Name.Contains(h, StringComparison.OrdinalIgnoreCase) || t.Name.Contains(h, StringComparison.OrdinalIgnoreCase))) continue;
                    if (m.GetParameters().Any(p => p.ParameterType.IsByRefLike || p.ParameterType.IsPointer || typeof(Delegate).IsAssignableFrom(p.ParameterType))) { skipped++; continue; }
                    var key = Caller.Key(m);
                    if (Caller.Find(newTypes[t.FullName], key) == null) { diffs.Add(new Prob("fuzz", asm, $"MISSING METHOD {t.FullName}::{key}", "-", "", t.FullName)); continue; }
                    try { File.WriteAllText(Path.Combine(Repo.OutDir, "current-" + asm + ".txt"), t.FullName + "::" + key); } catch { }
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
                        if (a.Hung || b.Hung) { hung++; hungList.Add(t.Name + "::" + m.Name + $" (orig {a.Hung}, new {b.Hung})"); if (a.Hung != b.Hung) diffs.Add(new Prob("fuzz", asm, $"HANG-MISMATCH {t.FullName}::{key}", $"{a.Hung}/{b.Hung}", $"seed {seed}: orig hung={a.Hung} new hung={b.Hung}", t.FullName)); break; }
                        compared++;
                        if (Scrub(a.Text) == Scrub(b.Text)) { ok++; continue; }
                        // nondeterminism check
                        var a2 = Caller.Invoke(Sides.Orig, asm, t.FullName, key, seed * 7919 + 13);
                        if (a2.Text != a.Text) { nondet++; break; }
                        diffs.Add(new Prob("fuzz", asm, $"DIFF {t.FullName}::{key}", Prob.DiffFingerprint(Scrub(a.Text), Scrub(b.Text)), $"seed {seed}\n   orig: {Trunc(a.Text)}\n   new : {Trunc(b.Text)}", t.FullName + a.Text + b.Text, Scrub(a.Text), Scrub(b.Text)));
                        break;
                    }
                }
            }
        }
        finally { Directory.SetCurrentDirectory(old); try { Directory.Delete(cwd, true); } catch { } }
        var rawCount = diffs.Count; diffs = IntentionalDiffs.Filter(diffs);
        var summary = $"{asm}: allow-listed {rawCount - diffs.Count},  calls {calls}, compared {compared}, identical {ok}, nondeterministic(skipped) {nondet}, hung {hung}, unsupported-skipped {skipped}, DIFFERENCES {diffs.Count}";
        _o.WriteLine(summary);
        var outDir = Repo.OutDir;
        File.WriteAllText(Path.Combine(outDir, "fuzz-" + asm + ".txt"), summary + "\nhung: " + string.Join("; ", hungList) + "\n" + string.Join("\n", diffs.Select(p => p.ToString())));
        Assert.True(diffs.Count == 0, summary + "\n" + string.Join("\n", diffs.Take(30).Select(p => p.ToString())) + (diffs.Count == 0 ? "" : IntentionalDiffs.Explain(diffs.Count)));
    }

    // paths of the two load roots and process-randomised hash codes must not count as differences
    static string Scrub(string s) => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(s.Replace(Repo.OrigDir, "<D>").Replace(Repo.NewDir, "<D>").Replace(Path.GetFullPath(Path.GetTempPath()).TrimEnd('/', '\\') + Path.DirectorySeparatorChar, "<ROOT>/").Replace(Repo.Root, "<ROOT>"), @"terra-fuzz-Terra\.\w+(-\d+)?", "<CWD>"), @"/[^ ]*kernel32\.dll\.so[^\n]*", "<kernel32>");
    static readonly HashSet<string> EndToEnd = new() { "MosaicExport::Write", "MultiArea::Run", "PipelineRunner::RedetailPart", "PipelineRunner::Run", "PipelineRunner::RunCore", "PipelineRunner::RunLod", "PointCloudStage::BuildModel", "Reproducibility::RebuildAndCompare", "ContourLabeler::Add", "ContourLabeler::Collides", "ContourLabeler::Cells", "ContourBuilder::Chaikin", "Par::get_ParallelRuns", "MqDecoder::Renorm", "Estimates::PredictInserted", "ContourLabeler::NormalizeRad" }; // ContourLabeler: loops over int.MinValue..int.MaxValue cells for NaN/huge boxes (out of memory); Chaikin: 2^iterations points, so whether it finishes depends on the machine (one side "hung" on a loaded machine, the code is the same in both); MqDecoder.Renorm, Estimates.PredictInserted and ContourLabeler.NormalizeRad loop for ever on the NaN / huge arguments of the fuzz (both sides hang past 90 s; whether a faster machine finishes is not a property of the code); Par.ParallelRuns: a process-wide counter of the parallel loops run so far (depends on the core count and on which methods ran before, never a result)
    static string Trunc(string s) => s.Length > 600 ? s.Substring(0, 600) + "…" : s;
}
