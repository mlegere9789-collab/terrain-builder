using Xunit;
using Xunit.Abstractions;
namespace Terra.Tests.Differential;
public class Repro
{
    readonly ITestOutputHelper _o; public Repro(ITestOutputHelper o) { _o = o; }
    [Fact]
    public void FromEnvironment()
    {
        var v = Environment.GetEnvironmentVariable("TERRA_REPRO");
        if (string.IsNullOrEmpty(v)) return;
        var p = v.Split('|'); int seed = int.Parse(p[3]); int to = int.Parse(p.ElementAtOrDefault(4) ?? "60000");
        var a = Caller.Invoke(Sides.Orig, p[0], p[1], p[2], seed, to);
        var b = Caller.Invoke(Sides.New, p[0], p[1], p[2], seed, to);
        File.WriteAllText(Path.Combine(Repo.Root, "tests", "out", "repro.txt"), "ORIG(hung=" + a.Hung + "):\n" + a.Text + "\nNEW(hung=" + b.Hung + "):\n" + b.Text);
    }
}
