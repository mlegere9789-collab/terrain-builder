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
    public static string OrigDir => Environment.GetEnvironmentVariable("TERRA_ORIG_DIR") is { Length: > 0 } e ? e : Path.Combine(Root, "recovered_binaries_1.0.0", "cli");
    public static string NewDir
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("TERRA_NEW_DIR");
            if (!string.IsNullOrEmpty(env)) return env;
            // the rebuilt net7.0 libraries; gather them in one folder so the load context finds every Terra.* assembly
            var stage = Path.Combine(Root, "tests", "Terra.Tests.Differential", "bin", "new-stage");
            Directory.CreateDirectory(stage);
            foreach (var n in Side.LibNames)
            {
                var src = Path.Combine(Root, "src", n, "bin", "Release", "net7.0", n + ".dll");
                if (!File.Exists(src)) src = Path.Combine(Root, "src", n, "bin", "Debug", "net7.0", n + ".dll");
                var dst = Path.Combine(stage, n + ".dll");
                if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(src)) File.Copy(src, dst, true);
            }
            return stage;
        }
    }
    public static string Tutorial => Path.Combine(Root, "docs", "recovered_1.0.0", "tutorial", "E-1027_MNT_300m.tif");
    public static string OrigCliDll => Path.Combine(Root, "recovered_binaries_1.0.0", "cli", "terra.dll");
    public static string NewCliDll => Path.Combine(Root, "src", "Terra.Cli", "bin", "Release", "net8.0", "terra.dll");
}

public static class Sides
{
    public static readonly Side Orig = new("orig", Repo.OrigDir);
    public static readonly Side New = new("new", Repo.NewDir);
}
