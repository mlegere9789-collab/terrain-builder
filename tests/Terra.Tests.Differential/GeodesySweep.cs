using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Differential;

/// <summary>
/// Numeric sweep of the CRS library: for EVERY coordinate system of the 1.0.0 registry, at the centre of its area of use, the original and the rebuilt
/// <c>ModelCrs</c> convert the point to WGS 84 and back; results (or the exception type and message) must be bit-identical, otherwise the
/// difference is a Prob that needs an allow-list line. The reflection fuzz cannot do this: it sees a handful of generated values only, never the
/// registry. A difference here is a changed datum shift, projection or area-of-use rule, i.e. a changed number.
/// </summary>
public class GeodesySweep
{
    readonly ITestOutputHelper _o;
    public GeodesySweep(ITestOutputHelper o) { _o = o; }

    static string R(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    static string Pair(object ret)
    {
        var t = (ITuple)ret;
        return R((double)t[0]) + "," + R((double)t[1]);
    }

    static string Call(MethodInfo m, params object[] args)
    {
        try { return Pair(m.Invoke(null, args)); }
        catch (TargetInvocationException e) { var x = e.InnerException; return "EX " + x.GetType().FullName + ": " + x.Message; }
    }

    [DiffFact]
    public void EveryRegistryCrsConvertsToWgs84AndBackIdentically()
    {
        var mo = Sides.Orig.Type("Terra.Geodesy", "Terra.Geodesy.ModelCrs"); var mn = Sides.New.Type("Terra.Geodesy", "Terra.Geodesy.ModelCrs");
        var ro = Sides.Orig.Type("Terra.Geodesy", "Terra.Geodesy.CrsRegistry"); var rn = Sides.New.Type("Terra.Geodesy", "Terra.Geodesy.CrsRegistry");
        var toLonLatO = mo.GetMethod("ToLonLat"); var toLonLatN = mn.GetMethod("ToLonLat");
        var fromLonLatO = mo.GetMethod("FromLonLat"); var fromLonLatN = mn.GetMethod("FromLonLat");
        var all = ((System.Collections.IEnumerable)ro.GetMethod("All").Invoke(null, null)).Cast<object>().ToList();
        var allNew = ((System.Collections.IEnumerable)rn.GetMethod("All").Invoke(null, null)).Cast<object>().ToList();
        var idsNew = allNew.Select(c => (string)c.GetType().GetProperty("Id").GetValue(c)).ToHashSet();
        var problems = new List<Prob>();
        int same = 0, total = 0, errorsBothSides = 0;
        // one Prob per CLASS of difference (not per point: the registry has thousands of CRS); its fingerprint is the hash of the sorted list of
        // "CRS point operation" entries, so a CRS that starts to differ, stops differing or moves to another class changes the fingerprint
        var classes = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        void Add(string cls, string entry) { if (!classes.TryGetValue(cls, out var l)) classes[cls] = l = new List<string>(); l.Add(entry); }
        foreach (var c in all.OrderBy(c => (string)c.GetType().GetProperty("Id").GetValue(c), StringComparer.Ordinal))
        {
            var id = (string)c.GetType().GetProperty("Id").GetValue(c);
            var area = (double[])c.GetType().GetProperty("AreaOfUse").GetValue(c);
            if (!idsNew.Contains(id)) { Add("CRS of the 1.0.0 registry absent from the rebuilt registry", id); continue; }
            // centre of the area of use (lon/lat), with two interior points so a 'wrong area' shift cannot hide at the centre
            double w = area != null && area.Length >= 4 ? area[0] : 0, s = area != null && area.Length >= 4 ? area[1] : 0, e = area != null && area.Length >= 4 ? area[2] : 0, n = area != null && area.Length >= 4 ? area[3] : 0;
            var pts = new List<(double lon, double lat)>();
            if (area != null && area.Length >= 4)
            {
                if (e < w) e += 360.0; // an area that crosses the antimeridian lists its west longitude above its east one
                double Wrap(double lon) => lon > 180.0 ? lon - 360.0 : lon;
                pts.Add((Wrap((w + e) / 2), (s + n) / 2)); pts.Add((Wrap(w + (e - w) * 0.2), s + (n - s) * 0.2)); pts.Add((Wrap(w + (e - w) * 0.8), s + (n - s) * 0.8));
            }
            else pts.Add((10, 45));
            for (int k = 0; k < pts.Count; k++)
            {
                var (lon, lat) = pts[k];
                total++;
                // forward: WGS 84 lon/lat -> the CRS (the ORIGINAL decides the test coordinates so both sides get the same input)
                string fwdO = Call(fromLonLatO, id, lon, lat), fwdN = Call(fromLonLatN, id, lon, lat);
                double x = lon, y = lat;
                if (!fwdO.StartsWith("EX ")) { var p = fwdO.Split(','); x = double.Parse(p[0], CultureInfo.InvariantCulture); y = double.Parse(p[1], CultureInfo.InvariantCulture); }
                string toO = Call(toLonLatO, id, x, y), toN = Call(toLonLatN, id, x, y);
                bool any = false;
                foreach (var (op, a, b) in new[] { ("from", fwdO, fwdN), ("to", toO, toN) })
                {
                    if (a == b) { if (a.StartsWith("EX ")) errorsBothSides++; continue; }
                    any = true;
                    Add(Class(a, b), id + " #" + k + " " + op);
                }
                if (!any) same++;
            }
        }
        foreach (var kv in classes)
        {
            var list = kv.Value; var text = string.Join("\n", list);
            problems.Add(new Prob("geo-sweep", "Terra.Geodesy", $"SWEEP {kv.Key}", Prob.Fingerprint(text, list.Count.ToString(CultureInfo.InvariantCulture)), $"{list.Count} entries, first: {string.Join(", ", list.Take(5))}", kv.Key, "", text));
        }
        var raw = problems.Count; problems = IntentionalDiffs.Filter(problems);
        var summary = $"CRS sweep: {all.Count} registry entries, {total} points, with no difference at all {same}, both sides refuse the same way {errorsBothSides} operations; classes of difference {raw}: " + string.Join("; ", classes.Select(kv => kv.Key + " = " + kv.Value.Count)) + $"; not allow-listed {problems.Count}";
        _o.WriteLine(summary);
        var outDir = Repo.OutDir;
        File.WriteAllText(Path.Combine(outDir, "geodesy-sweep.txt"), summary + "\n" + string.Join("\n", problems.Select(p => p.ToString())));
        Assert.True(problems.Count == 0, summary + "\n" + string.Join("\n", problems.Take(30).Select(p => p.ToString())) + (problems.Count == 0 ? "" : IntentionalDiffs.Explain(problems.Count)));
    }

    /// <summary>The magnitude class of one difference between the original and the rebuilt result (angles in degrees, projected systems in their unit).</summary>
    static string Class(string a, string b)
    {
        bool ea = a.StartsWith("EX "), eb = b.StartsWith("EX ");
        if (ea && !eb) return "the original refuses, the rebuilt converts";
        if (!ea && eb) return "the original converts, the rebuilt REFUSES";
        if (ea && eb) return "both refuse, message differs";
        var x = a.Split(','); var y = b.Split(',');
        double d = Math.Max(Math.Abs(double.Parse(x[0], CultureInfo.InvariantCulture) - double.Parse(y[0], CultureInfo.InvariantCulture)), Math.Abs(double.Parse(x[1], CultureInfo.InvariantCulture) - double.Parse(y[1], CultureInfo.InvariantCulture)));
        string bucket = d < 1e-9 ? "below 1e-9" : d < 1e-6 ? "1e-9 to 1e-6" : d < 1e-3 ? "1e-6 to 1e-3" : d < 1 ? "1e-3 to 1" : d < 100 ? "1 to 100" : "100 and more";
        return "both convert, results differ by " + bucket;
    }

}
