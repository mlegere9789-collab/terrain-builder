using Xunit;

namespace Terra.Tests.Differential;

/// <summary>A type like Terra.IO.RasterByteSource: its constructor takes a FileStream, which the generator makes by trying the FileStream constructors with generated paths and modes.</summary>
public sealed class HandleHolder
{
    public readonly string Path;
    public HandleHolder(FileStream fs) { Path = fs.Name; }
}

/// <summary>
/// AD-4: the generator must give the same arguments to every call of one seed. A call that leaves its FileStream open makes the next call's attempt on the same file fail (a sharing violation); the generator then
/// takes another constructor and the call gets other arguments: the orig and the new call of Terra.IO.RasterByteSource.get_Length got "EPSG:4326" and "a.tif" (fuzz difference of the pure tag, orig 0, new 398).
/// </summary>
[Xunit.Collection("process-wide current directory")]
public class HarnessDeterminism
{
    static string Work()
    {
        var d = Path.Combine(Path.GetTempPath(), "terra-harness-" + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(d);
        return d;
    }

    public sealed class Clocked { public double Elapsed { get; set; } public int Value { get; set; } }

    [DiffFact]
    public void TheReadingOfAStopwatchIsNotPartOfTheDump_ButOtherMembersStillAre()
    {
        // BuildGuard.Elapsed differed in one run of the fuzz because two readings of a running stopwatch are rarely equal
        Assert.Equal(Dump.Of(new Clocked { Elapsed = 1.0, Value = 3 }), Dump.Of(new Clocked { Elapsed = 2.5, Value = 3 }));
        Assert.NotEqual(Dump.Of(new Clocked { Elapsed = 1.0, Value = 3 }), Dump.Of(new Clocked { Elapsed = 1.0, Value = 4 }));
    }

    [DiffFact]
    public void WithoutReleasingTheHandles_TheSecondCallOfASeedCanGetOtherArguments_TheHazardThatWasFixed()
    {
        var old = Directory.GetCurrentDirectory(); var d = Work(); Directory.SetCurrentDirectory(d);
        var leaked = new List<object>();
        try
        {
            int differ = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var g1 = new Gen(seed * 7919 + 13); var a = (HandleHolder)g1.Make(typeof(HandleHolder)); leaked.Add(a);   // the handle stays open, as before the fix
                var g2 = new Gen(seed * 7919 + 13); var b = (HandleHolder)g2.Make(typeof(HandleHolder)); leaked.Add(b);
                if (a.Path != b.Path) differ++;
                g1.DisposeAll(); g2.DisposeAll();
            }
            Assert.True(differ > 0, "no seed of 40 showed the hazard; the test no longer shows what it was written for");
        }
        finally { Directory.SetCurrentDirectory(old); try { Directory.Delete(d, true); } catch { } }
    }

    [DiffFact]
    public void WhenEachCallReleasesWhatItMade_EveryCallOfASeedGetsTheSameArguments()
    {
        var old = Directory.GetCurrentDirectory(); var d = Work(); Directory.SetCurrentDirectory(d);
        try
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                var g1 = new Gen(seed * 7919 + 13); var a = (HandleHolder)g1.Make(typeof(HandleHolder)); var pa = a.Path; g1.DisposeAll(); FuzzFolder.Clean();
                var g2 = new Gen(seed * 7919 + 13); var b = (HandleHolder)g2.Make(typeof(HandleHolder)); var pb = b.Path; g2.DisposeAll(); FuzzFolder.Clean();
                var g3 = new Gen(seed * 7919 + 13); var c = (HandleHolder)g3.Make(typeof(HandleHolder)); var pc = c.Path; g3.DisposeAll(); FuzzFolder.Clean();
                Assert.True(pa == pb && pb == pc, $"seed {seed}: {pa} / {pb} / {pc}");
            }
        }
        finally { Directory.SetCurrentDirectory(old); try { Directory.Delete(d, true); } catch { } }
    }

    [DiffFact]
    public void TheWorkingFolderOfAFuzzRunIsTheProcessesOwn_AndAFolderOfAGoneProcessIsRemoved()
    {
        var mine = FuzzFolder.For("Terra.IO", Environment.ProcessId);
        var other = FuzzFolder.For("Terra.IO", Environment.ProcessId + 1);
        Assert.NotEqual(mine, other);
        Assert.EndsWith("terra-fuzz-Terra.IO-" + Environment.ProcessId, mine);
        // the scrubber of the fuzz texts takes the folder name away, whatever the process id is
        Assert.Matches(@"terra-fuzz-Terra\.\w+(-\d+)?", mine);
        var gone = FuzzFolder.For("Terra.Core", 2147483000);   // no such process
        Directory.CreateDirectory(gone);
        try
        {
            FuzzFolder.RemoveStale();
            Assert.False(Directory.Exists(gone));
        }
        finally { try { Directory.Delete(gone, true); } catch { } }
    }
}
