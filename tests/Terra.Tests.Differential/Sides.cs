using System.Reflection;
using System.Runtime.Loader;

namespace Terra.Tests.Differential;

/// <summary>One side of the comparison: a set of Terra.* assemblies loaded into an isolated AssemblyLoadContext.</summary>
public sealed class Side
{
    public string Name { get; }
    public string Dir { get; }
    public static readonly HashSet<string> Deps = new() { "System.Text.Json", "System.Text.Encodings.Web", "Microsoft.Bcl.AsyncInterfaces", "Microsoft.Bcl.HashCode" };
    readonly Ctx _ctx;
    public Side(string name, string dir) { Name = name; Dir = dir; _ctx = new Ctx(name, dir); }

    sealed class Ctx : AssemblyLoadContext
    {
        readonly string _dir;
        public Ctx(string n, string dir) : base(n, false) { _dir = dir; }
        protected override Assembly Load(AssemblyName an)
        {
            if (an.Name != null && (an.Name.StartsWith("Terra", StringComparison.Ordinal) || Side.Deps.Contains(an.Name)))
            {
                var p = Path.Combine(_dir, an.Name + ".dll");
                if (File.Exists(p)) return LoadFromAssemblyPath(p);
            }
            return null; // framework assemblies come from the default context
        }
    }

    public Assembly Load(string simpleName) => _ctx.LoadFromAssemblyName(new AssemblyName(simpleName));
    public Type Type(string asm, string fullName) => Load(asm).GetType(fullName, throwOnError: true);
    public static readonly string[] LibNames = { "Terra.Core", "Terra.Geodesy", "Terra.Mosaic", "Terra.IO", "Terra.Surface", "Terra.Style", "Terra.Verify", "Terra.Audit", "Terra.Pipeline" };
}

public static class Repo
{
    public static readonly string Root = FindRoot();
    static string FindRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Terrain.sln"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    /// <summary>"Release" or "Debug": the configuration this test assembly was built in (the libraries under test are built in the same one by the project references).</summary>
    public static string Config => AppContext.BaseDirectory.Replace('\\', '/').Contains("/Release/") ? "Release" : "Debug";

    static string Built(string project, string tfm, string file)
    {
        var own = Path.Combine(Root, "src", project, "bin", Config, tfm, file);
        if (File.Exists(own)) return own;
        var other = Path.Combine(Root, "src", project, "bin", Config == "Release" ? "Debug" : "Release", tfm, file);
        return File.Exists(other) ? other : own;
    }

    public static string OrigDir => Environment.GetEnvironmentVariable("TERRA_ORIG_DIR") is { Length: > 0 } e ? e : Path.Combine(Root, "recovered_binaries_1.0.0", "cli");
    public static string NewDir
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("TERRA_NEW_DIR");
            if (!string.IsNullOrEmpty(env)) return env;
            // the rebuilt net7.0 libraries; gather them in one folder so the load context finds every Terra.* assembly (under bin/ of this project: build output, never a tracked file)
            var stage = Path.Combine(Root, "tests", "Terra.Tests.Differential", "bin", "new-stage");
            Directory.CreateDirectory(stage);
            foreach (var n in Side.LibNames)
            {
                var src = Built(n, "net7.0", n + ".dll");
                var dst = Path.Combine(stage, n + ".dll");
                if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(src)) File.Copy(src, dst, true);
            }
            return stage;
        }
    }
    public static string Tutorial => Path.Combine(Root, "docs", "recovered_1.0.0", "tutorial", "E-1027_MNT_300m.tif");
    public static string OrigCliDll => Path.Combine(OrigDir, "terra.dll");
    public static string NewCliDll => Built("Terra.Cli", "net8.0", "terra.dll");

    /// <summary>Why the differential suite cannot run here, or null when it can. A developer without the recovered 1.0.0 binaries (or without a build of the libraries) gets a skipped test with this text, never a failure.</summary>
    public static string WhyUnavailable
    {
        get
        {
            if (Environment.GetEnvironmentVariable("TERRA_SKIP_DIFFERENTIAL") == "1") return "TERRA_SKIP_DIFFERENTIAL=1 is set";
            if (!File.Exists(OrigCliDll)) return "the original 1.0.0 binaries are not there (" + OrigDir + ": recovered_binaries_1.0.0/cli/terra.dll is missing); restore the folder recovered_binaries_1.0.0 of the repository or set TERRA_ORIG_DIR";
            if (!File.Exists(NewCliDll)) return "the rebuilt command-line tool is not built (" + NewCliDll + "); run: dotnet build Terrain.sln";
            if (!File.Exists(Path.Combine(Root, "docs", "recovered_1.0.0", "tutorial", "E-1027_MNT_300m.tif"))) return "the tutorial tile docs/recovered_1.0.0/tutorial/E-1027_MNT_300m.tif is missing";
            return null;
        }
    }

    static string _out;
    /// <summary>The folder for what the suite writes (work folders, per-scenario result texts, fuzz and sweep summaries): a temporary folder, never the repository. Set TERRA_DIFF_OUT to a folder to keep the files; without it the folder is deleted when the test run ends.</summary>
    public static string OutDir
    {
        get
        {
            if (_out != null) return _out;
            var env = Environment.GetEnvironmentVariable("TERRA_DIFF_OUT");
            if (!string.IsNullOrEmpty(env)) { Directory.CreateDirectory(env); return _out = env; }
            try // leftovers of earlier failed runs (kept on purpose as evidence) are removed after a day
            {
                foreach (var old in Directory.GetDirectories(Path.GetTempPath(), "terra-differential-*"))
                    if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(old) > TimeSpan.FromDays(1)) Directory.Delete(old, true);
            }
            catch { }
            var d = Path.Combine(Path.GetTempPath(), "terra-differential-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(d);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(d, true); } catch { } };
            return _out = d;
        }
    }
}

/// <summary>A test of the differential suite: skipped, with the reason, when the original 1.0.0 binaries or the build are not available.</summary>
public sealed class DiffFactAttribute : Xunit.FactAttribute
{
    public DiffFactAttribute() { var why = Repo.WhyUnavailable; if (why != null) Skip = "Differential suite skipped: " + why; }
}

/// <summary>A theory of the differential suite: skipped, with the reason, when the original 1.0.0 binaries or the build are not available.</summary>
public sealed class DiffTheoryAttribute : Xunit.TheoryAttribute
{
    public DiffTheoryAttribute() { var why = Repo.WhyUnavailable; if (why != null) Skip = "Differential suite skipped: " + why; }
}

public static class Sides
{
    public static readonly Side Orig = new("orig", Repo.OrigDir);
    public static readonly Side New = new("new", Repo.NewDir);
}
