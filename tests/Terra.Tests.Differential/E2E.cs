using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Differential;

public sealed record Scenario(string Name, string Settings, double[] Rect, string[] Args, string[] Expect, string[] Pre = null, string SourceDir = null, bool NoJob = false);

/// <summary>Runs the ORIGINAL 1.0.0 `terra` CLI and the rebuilt one on the same job and compares every output file and the console text.</summary>
[Xunit.Collection("process-wide current directory")]
public class E2E
{
    readonly ITestOutputHelper _o;
    public E2E(ITestOutputHelper o) { _o = o; }

    static readonly double[] Villa = { 1059242.0, 6305757.0, 1059342.0, 6305857.0 };
    const string Solid0 = "Surface.Mode=ExactGrid;Solid.Enabled=true;Solid.CleanWalls=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0";
    const string Solid1 = "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0";
    const string AllPure = "obj,stl,stla,ply,plyb,3mf,fbx,fbxa,dxf,dxfacis,step,step203,step242,stepadv,iges,geotiff,geojson";

    public static IEnumerable<object[]> Scenarios() => ScenarioList().Select(x => new object[] { x.Name });
    static readonly List<Scenario> AllDefs = ScenarioList().ToList();
    static IEnumerable<Scenario> ScenarioList()
    {
        return new List<Scenario>
        {
            new("build-solid-cleanwalls-off", Solid0, Villa, new[] { "build", "{job}", "--out", "out", "--export", "obj,stl,step" }, new[] { "82,398 faces", "c6866ad2d47d5b55" }),
            new("build-solid-default", Solid1, Villa, new[] { "build", "{job}", "--out", "out", "--export", "obj" }, new[] { "80,806", "3a28da455502a211" }),
            new("export-all-formats", Solid0, Villa, new[] { "export", "{job}", "--out", "out", "--format", AllPure }, new string[0]),
            new("build-adaptive-0.05", "Surface.Mode=AdaptiveTin;Surface.MaxError=0.05;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0", Villa, new[] { "build", "{job}", "--out", "out", "--export", "obj" }, new[] { "994b0c7ef8492741" }),
            new("build-adaptive-0.05-walls-off", "Surface.Mode=AdaptiveTin;Surface.MaxError=0.05;Solid.Enabled=true;Solid.CleanWalls=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0", Villa, new[] { "build", "{job}", "--out", "out", "--export", "obj" }, new[] { "337dfb71393a254" }),
            new("build-nurbs", "Surface.Mode=NurbsPatches;AcknowledgeAllWarnings=true;Style.ContourInterval=0", Villa, new[] { "build", "{job}", "--out", "out", "--export", "obj" }, new string[0]),
            new("contours", "Surface.Mode=ExactGrid;AcknowledgeAllWarnings=true", Villa, new[] { "contours", "{job}", "--out", "out", "--interval", "1", "--index", "5", "--shp", "--geojson", "--dxf" }, new string[0]),
            new("estimate", Solid0, Villa, new[] { "estimate", "{job}" }, new string[0]),
            new("sensitivity", Solid0, Villa, new[] { "sensitivity", "{job}" }, new string[0]),
            new("audit-tutorial", "", null, new[] { "audit", "{src}" }, new string[0], NoJob: true),
            new("crs-info", "", null, new[] { "crs", "info", "EPSG:2154" }, new string[0], NoJob: true),
            new("crs-info-wkt", "", null, new[] { "crs", "info", "L93" }, new string[0], NoJob: true),
            new("crs-find", "", null, new[] { "crs", "find", "lambert", "93" }, new string[0], NoJob: true),
            new("crs-transform", "", null, new[] { "crs", "transform", "EPSG:2154", "EPSG:4326", "1059242", "6305757", "35" }, new string[0], NoJob: true),
            new("crs-transform-grid", "", null, new[] { "crs", "transform", "EPSG:27572", "EPSG:2154", "600000", "2100000", "--grid-shifts" }, new string[0], NoJob: true),
            new("crs-transform-utm", "", null, new[] { "crs", "transform", "EPSG:4326", "UTM32N", "7.5", "48.2" }, new string[0], NoJob: true),
            new("height", "", null, new[] { "height", "2.35", "48.85", "100" }, new string[0], NoJob: true),
            new("datumnotes", "", null, new[] { "datumnotes" }, new string[0], NoJob: true),
            new("options", "", null, new[] { "options" }, new string[0], NoJob: true),
            new("manual-en", "", null, new[] { "manual" }, new string[0], NoJob: true),
            new("known-answer", "", null, new[] { "known-answer" }, new string[0], NoJob: true),
            new("golden-audit", "", null, new[] { "audit", "g" }, new string[0], new[] { "golden", "g", "--tile-nodes", "2000" }, "g", true),
            new("golden-seam-build", "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0", new[] { 1058950.0, 6306950.0, 1059050.0, 6307050.0 }, new[] { "build", "{job}", "--out", "out", "--export", "obj" }, new string[0], new[] { "golden", "g", "--tile-nodes", "2000" }, "g"),
            new("golden-nodata-build", "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0", new[] { 1061850.0, 6307400.0, 1061950.0, 6307500.0 }, new[] { "build", "{job}", "--out", "out", "--export", "obj" }, new string[0], new[] { "golden", "g", "--tile-nodes", "2000" }, "g"),
            new("golden-adaptive-seam", "Surface.Mode=AdaptiveTin;Surface.MaxError=0.1;AcknowledgeAllWarnings=true;Style.ContourInterval=0", new[] { 1058950.0, 6306950.0, 1059050.0, 6307050.0 }, new[] { "build", "{job}", "--out", "out", "--export", "obj,stl" }, new string[0], new[] { "golden", "g", "--tile-nodes", "2000" }, "g"),
        };
    }

    [DiffTheory, MemberData(nameof(Scenarios))]
    public void OriginalAndRebuiltCliAgree(string name)
    {
        var sc = AllDefs.First(s => s.Name == name);
        var root = Path.Combine(Repo.OutDir, "e2e-work", name);
        if (Directory.Exists(root)) Directory.Delete(root, true);
        var runs = new Dictionary<string, CliRun>();
        var jobs = new Dictionary<string, string>();
        foreach (var (side, dll, lib) in new[] { ("orig", Repo.OrigCliDll, Sides.Orig), ("new", Repo.NewCliDll, Sides.New) })
        {
            var dir = Path.Combine(root, "work"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
            var jobPath = Path.Combine(dir, "job.terrajob");
            if (sc.Pre != null) Cli.Run(dll, dir, sc.Pre);
            var srcs = sc.SourceDir != null ? new[] { Path.Combine(dir, sc.SourceDir) } : new[] { Repo.Tutorial };
            jobs[side] = sc.NoJob ? "" : Cli.Normalize(Cli.MakeJob(lib, jobPath, srcs, sc.Rect, sc.Settings).Replace(Path.Combine(root, "work"), "<DIR>"));
            var args = sc.Args.Select(a => a.Replace("{job}", "job.terrajob").Replace("{src}", sc.SourceDir != null ? Path.Combine(dir, sc.SourceDir) : Repo.Tutorial)).ToArray();
            runs[side] = Cli.Run(dll, dir, args);
            Directory.Move(dir, Path.Combine(root, side));
        }
        var problems = new List<Prob>();
        void P(string item, string a, string b, string detail = "") => problems.Add(new Prob("e2e", name, item, Prob.Fingerprint(a, b), detail, item + detail, a, b));
        if (jobs["orig"] != jobs["new"]) P("job JSON", jobs["orig"], jobs["new"]);
        if (runs["orig"].Exit != runs["new"].Exit) P("exit code", runs["orig"].Exit.ToString(), runs["new"].Exit.ToString(), $"{runs["orig"].Exit} vs {runs["new"].Exit}");
        var so = Cli.Normalize(runs["orig"].Stdout.Replace(Path.Combine(root, "work"), "<DIR>")); var sn = Cli.Normalize(runs["new"].Stdout.Replace(Path.Combine(root, "work"), "<DIR>"));
        if (so != sn) P("stdout", so, sn, FirstDiffText(so, sn));
        var eo = Strip(Cli.Normalize(runs["orig"].Stderr.Replace(Path.Combine(root, "work"), "<DIR>"))); var en = Strip(Cli.Normalize(runs["new"].Stderr.Replace(Path.Combine(root, "work"), "<DIR>")));
        if (eo != en) P("stderr", eo, en, FirstDiffText(eo, en));
        foreach (var x in sc.Expect) if (!runs["orig"].Stdout.Contains(x)) P("documented value missing in ORIGINAL: " + x, "", "");
        foreach (var x in sc.Expect) if (!runs["new"].Stdout.Contains(x)) P("documented value missing in REBUILT: " + x, "", "");
        var info = new List<string>();
        problems.AddRange(Cli.CompareDirs(Path.Combine(root, "orig"), Path.Combine(root, "new"), info, Path.Combine(root, "work"), name).Where(d => !d.Item.Contains("job.terrajob")));
        var total = problems.Count;
        problems = IntentionalDiffs.Filter(problems);
        _o.WriteLine($"{name}: exit {runs["orig"].Exit}; files compared: {info.Count}; differences {total}, not allow-listed {problems.Count}");
        foreach (var i in info.Take(60)) _o.WriteLine("  " + i);
        var outDir = Repo.OutDir;
        File.WriteAllText(Path.Combine(outDir, "e2e-" + name + ".txt"), string.Join("\n", info) + "\nPROBLEMS:\n" + string.Join("\n", problems));
        Assert.True(problems.Count == 0, string.Join("\n", problems.Select(p => p.ToString())) + (problems.Count == 0 ? "" : IntentionalDiffs.Explain(problems.Count)));
        try { Directory.Delete(root, true); } catch { }
    }

    static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"\r[^\n\r]*%\s*", "");
    static string FirstDiffText(string a, string b)
    {
        int n = Math.Min(a.Length, b.Length), i = 0; while (i < n && a[i] == b[i]) i++;
        string cut(string s) => s.Substring(Math.Max(0, i - 80), Math.Min(220, s.Length - Math.Max(0, i - 80))).Replace("\n", "\\n");
        return $"at {i}: orig «{cut(a)}» vs new «{cut(b)}»";
    }
}
