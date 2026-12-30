using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Tests.Differential;

public sealed record CliRun(int Exit, string Stdout, string Stderr, string Dir);

public static class Cli
{
    public static CliRun Run(string dll, string cwd, params string[] args)
    {
        Directory.CreateDirectory(cwd);
        var psi = new ProcessStartInfo("dotnet") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.ArgumentList.Add(dll);
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["TZ"] = "UTC";
        using var p = Process.Start(psi);
        // Read both streams on dedicated threads into buffers: a reader that never sees end-of-file (a pipe still held by a leftover process) must not block the test host forever (diagnosed from a hang dump: host idle at 0 % CPU in Task.Result of ReadToEndAsync after both CLI runs had finished).
        var sbo = new StringBuilder(); var sbe = new StringBuilder();
        Thread Pump(StreamReader r, StringBuilder sb) { var t = new Thread(() => { try { var buf = new char[8192]; int n; while ((n = r.Read(buf, 0, buf.Length)) > 0) lock (sb) sb.Append(buf, 0, n); } catch { } }) { IsBackground = true }; t.Start(); return t; }
        var to = Pump(p.StandardOutput, sbo); var te = Pump(p.StandardError, sbe);
        if (!p.WaitForExit(540_000)) { try { p.Kill(true); } catch { } return new CliRun(-999, "TIMEOUT", "", cwd); }
        var deadline = DateTime.UtcNow.AddSeconds(30);
        to.Join(Math.Max(1, (int)(deadline - DateTime.UtcNow).TotalMilliseconds)); te.Join(Math.Max(1, (int)(deadline - DateTime.UtcNow).TotalMilliseconds));
        string Get(StringBuilder sb) { lock (sb) return sb.ToString(); }
        return new CliRun(p.ExitCode, Get(sbo), Get(sbe), cwd);
    }

    /// <summary>Create a job file through TerraApi of the given side (so the original API wrote the original job).</summary>
    public static string MakeJob(Side side, string path, string[] sources, double[] rect, string settings)
    {
        var pipe = side.Load("Terra.Pipeline");
        var api = pipe.GetType("Terra.Pipeline.TerraApi", true);
        var job = api.GetMethod("NewJob").Invoke(null, null);
        foreach (var s in sources) api.GetMethod("AddSource").Invoke(null, new[] { job, s });
        if (rect != null) api.GetMethod("SetRectangle").Invoke(null, new object[] { job, rect[0], rect[1], rect[2], rect[3] });
        if (!string.IsNullOrEmpty(settings))
        {
            var err = (string)api.GetMethod("Set").Invoke(null, new[] { job, settings });
            if (!string.IsNullOrEmpty(err)) throw new InvalidOperationException(err);
        }
        api.GetMethod("SaveJob").Invoke(null, new[] { job, path });
        return File.ReadAllText(path);
    }

    static readonly Regex[] Volatile =
    {
        new(@"\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:?\d{2})?", RegexOptions.Compiled),
        new(@"D:\d{14}[Z+\-0-9']*", RegexOptions.Compiled),            // PDF dates
        new(@"\b\d+(\.\d+)? ?(ms|s)\b(?=\s*$)", RegexOptions.Compiled | RegexOptions.Multiline),
        new(@"(?<=in )\d+(\.\d+)? s\b", RegexOptions.Compiled),
        new(@"(?<=Elapsed[: ]+)\d+(\.\d+)?", RegexOptions.Compiled),
        new(@"/Length \d+", RegexOptions.Compiled),
        new(@"\d{10} 00000 n", RegexOptions.Compiled),
        new(@"/ID \[<[0-9a-f]+> <[0-9a-f]+>\]", RegexOptions.Compiled),
        new(@"startxref\r?\n\d+", RegexOptions.Compiled),
        new(@"time scaled x\d+(\.\d+)?", RegexOptions.Compiled),
        new(@"about \d+(\.\d+)? ?(ms|s|min)\b", RegexOptions.Compiled),
        new(@"\(\d+ ms\)", RegexOptions.Compiled),
        new(@"\b\d+(\.\d+)? ?s\b(?= \()", RegexOptions.Compiled),
        new(@"""(seconds|elapsed|ms|duration\w*)""\s*:\s*[\d\.eE+-]+", RegexOptions.Compiled | RegexOptions.IgnoreCase),
    };
    static readonly Regex PdfStream = new(@"stream\r?\n", RegexOptions.Compiled);
    /// <summary>Replace every Flate stream of a PDF by its inflated text so that embedded dates can be normalised.</summary>
    public static string InflatePdf(byte[] bytes)
    {
        var sb = new StringBuilder(); int pos = 0;
        string latin = Encoding.Latin1.GetString(bytes);
        while (true)
        {
            int i = latin.IndexOf("stream", pos, StringComparison.Ordinal);
            if (i < 0) { sb.Append(latin, pos, latin.Length - pos); break; }
            int start = i + 6; if (start < latin.Length && latin[start] == '\r') start++; if (start < latin.Length && latin[start] == '\n') start++;
            int end = latin.IndexOf("endstream", start, StringComparison.Ordinal);
            if (end < 0) { sb.Append(latin, pos, latin.Length - pos); break; }
            sb.Append(latin, pos, start - pos);
            try
            {
                using var ms = new MemoryStream(bytes, start, end - start);
                using var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionMode.Decompress);
                using var o = new MemoryStream(); z.CopyTo(o);
                sb.Append("<<inflated>>").Append(Encoding.Latin1.GetString(o.ToArray()));
            }
            catch { sb.Append(latin, start, end - start); }
            pos = end + "endstream".Length; // past the keyword: searching on from "endstream" finds the "stream" inside it and every stream after the first went uninflated (compared as compressed bytes)
        }
        return sb.ToString();
    }
    // machine-specific text that both sides print identically on one machine but that differs between machines (fingerprints must not depend on it)
    static readonly Regex MachineLine = new(@"[^\r\n<>""|]{1,80} / (?:X64|X86|Arm64|Arm) / \.NET [0-9.]+ / \d+ logical processors", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static readonly Regex Runtime = new(@"\.NET (?:Core |Runtime )?\d+\.\d+\.\d+(?:-[A-Za-z0-9.]+)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static readonly Regex HostFields = new(@"(""(?:Os|Architecture|Machine|MachineName|OsVersion)""\s*:\s*)""[^""]*""", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    // the calendar date a report carries ("2026-12-21" in a PDF footer) and the SHA-256 of the job file, which hashes the absolute path of the source: neither is a property of the code
    static readonly Regex PlainDate = new(@"(?<![0-9A-Za-z.-])(?:19|20)\d{2}-\d{2}-\d{2}(?![0-9A-Za-z-])", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static readonly Regex JobHashJson = new(@"(""JobSha256""\s*:\s*"")[0-9a-fA-F]{64}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static readonly Regex JobHashHtml = new(@"(Job SHA-256</td><td><code>)[0-9a-fA-F]{64}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static readonly Regex JobHashPdf = new(@"(\(Job SHA-256\)[\s\S]{0,160}?\()[0-9a-fA-F]{64}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    static readonly Regex OutFolder = new(@"terra-differential-\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    public static string Normalize(string s, string dirA = null)
    {
        s = OutFolder.Replace(s, "terra-differential"); // the output folder of one test process carries its process id
        foreach (var r in Volatile) s = r.Replace(s, "<V>");
        s = PlainDate.Replace(s, "<DATE>");
        s = JobHashJson.Replace(s, "$1<JOBSHA256>");
        s = JobHashHtml.Replace(s, "$1<JOBSHA256>");
        s = JobHashPdf.Replace(s, "$1<JOBSHA256>");
        s = MachineLine.Replace(s, "<MACHINE>");
        s = Runtime.Replace(s, ".NET <RUNTIME>");
        s = HostFields.Replace(s, "$1\"<HOST>\"");
        // absolute paths of the clone and of the temporary folder (the source tile of the scenarios lives in the repository)
        foreach (var root in new[] { Path.GetFullPath(Path.GetTempPath()).TrimEnd('/', '\\'), Repo.Root }) // the temporary folder first: it may lie inside the clone
            if (root.Length > 3) s = s.Replace(root.Replace('\\', '/'), "<ROOT>").Replace(root, "<ROOT>").Replace(root.Replace("\\", "\\\\"), "<ROOT>");
        return s;
    }

    static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase) { ".json", ".html", ".csv", ".md", ".svg", ".txt", ".obj", ".dxf", ".geojson", ".prj", ".mtl", ".stl", ".ply", ".iges", ".igs", ".step", ".stp", ".fbx", ".xml", ".jobhash", ".terrajob", ".cpg", ".wld", ".pdf" };

    /// <summary>Compare two output folders. Returns a list of human-readable differences (empty = identical after normalisation of dates/timings).</summary>
    public static List<Prob> CompareDirs(string a, string b, List<string> info = null, string work = null, string scope = "")
    {
        var diffs = new List<Prob>();
        var fa = Directory.GetFiles(a, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(a, f)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var fb = Directory.GetFiles(b, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(b, f)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        foreach (var f in fa.Except(fb)) diffs.Add(new Prob("e2e", scope, "only in original: " + f, "-", "", f));
        foreach (var f in fb.Except(fa)) diffs.Add(new Prob("e2e", scope, "only in rebuilt: " + f, "-", "", f));
        foreach (var f in fa.Intersect(fb))
        {
            var ba = File.ReadAllBytes(Path.Combine(a, f)); var bb = File.ReadAllBytes(Path.Combine(b, f));
            if (ba.AsSpan().SequenceEqual(bb)) { info?.Add($"= {f} ({ba.Length} B)"); continue; }
            var ext = Path.GetExtension(f);
            if (TextExt.Contains(ext))
            {
                bool pdf = ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase);
                var ta = Normalize((pdf ? InflatePdf(ba) : Encoding.Latin1.GetString(ba)).Replace(a, "<DIR>").Replace(work ?? a, "<DIR>"));
                var tb = Normalize((pdf ? InflatePdf(bb) : Encoding.Latin1.GetString(bb)).Replace(b, "<DIR>").Replace(work ?? b, "<DIR>"));
                if (ta == tb) { info?.Add($"~ {f} (identical after normalising dates/timings)"); continue; }
                diffs.Add(new Prob("e2e", scope, "DIFFERENT " + f, Prob.Fingerprint(ta, tb), FirstDiff(ta, tb), FirstDiff(ta, tb) + f, ta, tb));
            }
            else diffs.Add(new Prob("e2e", scope, "DIFFERENT " + f, Prob.Fingerprint(Convert.ToHexString(SHA256.HashData(ba)), Convert.ToHexString(SHA256.HashData(bb))), $"binary, {ba.Length} vs {bb.Length} bytes", f, $"binary {ba.Length} bytes sha256 {Convert.ToHexString(SHA256.HashData(ba))}", $"binary {bb.Length} bytes sha256 {Convert.ToHexString(SHA256.HashData(bb))}"));
        }
        return diffs;
    }

    static string FirstDiff(string a, string b)
    {
        int n = Math.Min(a.Length, b.Length), i = 0;
        while (i < n && a[i] == b[i]) i++;
        string cut(string s) => s.Substring(Math.Max(0, i - 40), Math.Min(110, s.Length - Math.Max(0, i - 40))).Replace("\n", "\\n");
        return $"first difference at {i}: orig «{cut(a)}» vs new «{cut(b)}»";
    }
}
