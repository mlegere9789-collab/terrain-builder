using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Differential;

public sealed record Scenario(string Name, string Settings, double[] Rect, string[] Args, string[] Expect);

/// <summary>Runs the ORIGINAL 1.0.0 `terra` CLI and the rebuilt one on the same job and compares every output file and the console text.</summary>
public class E2E
{
    readonly ITestOutputHelper _o;
    public E2E(ITestOutputHelper o) { _o = o; }

    static readonly double[] Villa = { 1059242.0, 6305757.0, 1059342.0, 6305857.0 };
    const string Solid0 = "Surface.Mode=ExactGrid;Solid.Enabled=true;Solid.CleanWalls=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0";
    const string Solid1 = "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0";
    const string AllPure = "obj,stl,stla,ply,plyb,3mf,fbx,fbxa,dxf,dxfacis,step,step203,step242,stepadv,iges,geotiff,geojson";

    public static IEnumerable<object[]> Scenarios()
    {
        var l = new List<Scenario>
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
            new("audit-tutorial", "", null, new[] { "audit", "{src}" }, new string[0]),
        };
        return l.Select(s => new object[] { s.Name });
    }
    static Scenario Get(string name) => ((IEnumerable<object[]>)Scenarios()).Select(x => (string)x[0]).Contains(name) ? Build().First(s => s.Name == name) : null;
    static IEnumerable<Scenario> Build() => Scenarios().Select(x => (string)x[0]).Select(n => Def(n));
    static Scenario Def(string n) { return AllDefs.First(s => s.Name == n); }
    static readonly List<Scenario> AllDefs = InitDefs();
    static List<Scenario> InitDefs()
    {
        var l = new List<Scenario>();
        // single source of truth: reuse the list above
        foreach (var o in ScenarioList()) l.Add(o);
        return l;
    }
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
            new("audit-tutorial", "", null, new[] { "audit", "{src}" }, new string[0]),
        };
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void OriginalAndRebuiltCliAgree(string name)
    {
        var sc = AllDefs.First(s => s.Name == name);
        var root = Path.Combine(Path.GetTempPath(), "terra-e2e", name + "-" + Environment.ProcessId);
        if (Directory.Exists(root)) Directory.Delete(root, true);
        var runs = new Dictionary<string, CliRun>();
        var jobs = new Dictionary<string, string>();
        foreach (var (side, dll, lib) in new[] { ("orig", Repo.OrigCliDll, Sides.Orig), ("new", Repo.NewCliDll, Sides.New) })
        {
            var dir = Path.Combine(root, side); Directory.CreateDirectory(dir);
            var jobPath = Path.Combine(dir, "job.terrajob");
            jobs[side] = sc.Name == "audit-tutorial" ? "" : Cli.MakeJob(lib, jobPath, new[] { Repo.Tutorial }, sc.Rect, sc.Settings);
            var args = sc.Args.Select(a => a.Replace("{job}", "job.terrajob").Replace("{src}", Repo.Tutorial)).ToArray();
            runs[side] = Cli.Run(dll, dir, args);
        }
        var problems = new List<string>();
        if (jobs["orig"] != jobs["new"]) problems.Add("job JSON differs");
        if (runs["orig"].Exit != runs["new"].Exit) problems.Add($"exit code {runs["orig"].Exit} vs {runs["new"].Exit}");
        var so = Cli.Normalize(runs["orig"].Stdout.Replace(Path.Combine(root, "orig"), "<DIR>")); var sn = Cli.Normalize(runs["new"].Stdout.Replace(Path.Combine(root, "new"), "<DIR>"));
        if (so != sn) problems.Add("stdout differs: " + FirstDiffText(so, sn));
        var eo = Cli.Normalize(runs["orig"].Stderr.Replace(Path.Combine(root, "orig"), "<DIR>")); var en = Cli.Normalize(runs["new"].Stderr.Replace(Path.Combine(root, "new"), "<DIR>"));
        if (Strip(eo) != Strip(en)) problems.Add("stderr differs: " + FirstDiffText(Strip(eo), Strip(en)));
        foreach (var e in sc.Expect) if (!runs["orig"].Stdout.Contains(e)) problems.Add("expected documented value not in ORIGINAL output: " + e);
        foreach (var e in sc.Expect) if (!runs["new"].Stdout.Contains(e)) problems.Add("expected documented value not in REBUILT output: " + e);
        var info = new List<string>();
        problems.AddRange(Cli.CompareDirs(Path.Combine(root, "orig"), Path.Combine(root, "new"), info).Where(d => !d.Contains("job.terrajob")));
        _o.WriteLine($"{name}: exit {runs["orig"].Exit}; files compared: {info.Count}; problems: {problems.Count}");
        foreach (var i in info.Take(60)) _o.WriteLine("  " + i);
        var outDir = Path.Combine(Repo.Root, "tests", "out"); Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "e2e-" + name + ".txt"), string.Join("\n", info) + "\nPROBLEMS:\n" + string.Join("\n", problems));
        Assert.True(problems.Count == 0, string.Join("\n", problems));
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
