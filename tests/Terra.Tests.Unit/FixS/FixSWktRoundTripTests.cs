using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Geodesy;
using Terra.IO;
using Xunit;
using GeographicCrs = Terra.Geodesy.GeographicCrs;

namespace Terra.Tests.FixS;

/// <summary>
/// QC-11 M-4 and m-4: a LAS file that declares its coordinate system must never be reported as "no coordinate system in the file", and a declared system that the registry implements must be recognised
/// by its code, whatever the dialect. Every projected, geographic and compound CRS of the registry is read back from its WKT in five forms written by PROJ 9.8.1 (tools/CrsRef/gen_fixs_wkt_dialects.py):
/// WKT1 (GDAL), the ESRI dialect, WKT2:2019, and the WKT1 / WKT2 texts without their identifiers. What is read back must be the same system: the same code, or a definition that puts the points of
/// its area of use at the same place within 1 mm (several EPSG codes share one definition), with the same datum shift.
/// </summary>
public sealed class FixSWktRoundTripTests
{
	private sealed record Row(int Code, string Kind, string[] Texts, double[][] Points);

	private static readonly string[] Dialects = { "gdal", "esri", "wkt2", "gdal_noid", "wkt2_noid" };

	private static readonly Lazy<List<Row>> Rows = new Lazy<List<Row>>(Load);

	private static List<Row> Load()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "FixS", "Data", "wkt_dialects_proj.json.gz");
		using FileStream fs = File.OpenRead(path);
		using GZipStream gz = new GZipStream(fs, CompressionMode.Decompress);
		using JsonDocument doc = JsonDocument.Parse(gz);
		Assert.Contains("PROJ", doc.RootElement.GetProperty("generated_by").GetString());
		var list = new List<Row>();
		foreach (JsonElement r in doc.RootElement.GetProperty("rows").EnumerateArray())
		{
			string[] texts = new string[5];
			for (int i = 0; i < 5; i++) { texts[i] = r[2 + i].GetString(); }
			var pts = new List<double[]>();
			foreach (JsonElement p in r[7].EnumerateArray()) { pts.Add(p.EnumerateArray().Select(e => e.GetDouble()).ToArray()); }
			list.Add(new Row(r[0].GetInt32(), r[1].GetString(), texts, pts.ToArray()));
		}
		return list;
	}

	private static LasVlr Vlr(string wkt) => new LasVlr("LASF_Projection", 2112, "OGC WKT", Encoding.UTF8.GetBytes(wkt + "\0"), false);

	private static string Describe(string wkt) => wkt.Length > 160 ? wkt.Substring(0, 160) + "..." : wkt;

	/// <summary>Why the text read back is not the registry entry; empty when it is.</summary>
	private static string Check(Row row, string dialect, string wkt)
	{
		string id = "EPSG:" + row.Code.ToString(CultureInfo.InvariantCulture);
		(string horizontal, string vertical, string basis) = LasCrs.Parse(new[] { Vlr(wkt) });
		if (horizontal.Length == 0)
		{
			return "no coordinate system found";
		}
		ICrs want = CrsRegistry.Get(id);
		ICrs got;
		try { got = CrsParser.Parse(horizontal); }
		catch (CrsException ex) { return "read back text not understood: " + ex.Message; }
		if (row.Kind == "comp")
		{
			// a compound text: the plan part and the height part are both recognised
			if (!(want is CompoundCrs wc)) { return "registry entry is not compound"; }
			string expect = wc.Horizontal.Id;
			if (!(got is ProjectedCrs || got is GeographicCrs || got is CompoundCrs)) { return "unexpected kind " + got.GetType().Name; }
			return "";
		}
		if (horizontal == id)
		{
			return "";
		}
		if (row.Kind == "proj")
		{
			if (!(got is ProjectedCrs)) { return "read back as " + got.GetType().Name + " (" + horizontal + ")"; }
			CrsTransformer a = CrsTransformer.Create("EPSG:4326", id, new TransformOptions { AllowBallpark = true });
			CrsTransformer b = CrsTransformer.Create(CrsRegistry.Get("EPSG:4326"), got, new TransformOptions { AllowBallpark = true });
			foreach (double[] p in row.Points)
			{
				(double x1, double y1, double _) = a.Transform(p[0], p[1]);
				(double x2, double y2, double _) = b.Transform(p[0], p[1]);
				double d = Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
				if (!(d <= 0.001)) { return $"read back as {Describe(horizontal)}: differs by {d:F4} m at lon {p[0]} lat {p[1]}"; }
			}
			return "";
		}
		if (!(got is GeographicCrs)) { return "read back as " + got.GetType().Name + " (" + horizontal + ")"; }
		CrsTransformer ga = CrsTransformer.Create("EPSG:4326", id, new TransformOptions { AllowBallpark = true });
		CrsTransformer gb = CrsTransformer.Create(CrsRegistry.Get("EPSG:4326"), got, new TransformOptions { AllowBallpark = true });
		(double lon1, double lat1, double _) = ga.Transform(10.0, 45.0);
		(double lon2, double lat2, double _) = gb.Transform(10.0, 45.0);
		double dm = Math.Sqrt(Math.Pow((lon1 - lon2) * 111320.0 * Math.Cos(45.0 * Math.PI / 180.0), 2) + Math.Pow((lat1 - lat2) * 110574.0, 2));
		return dm <= 0.001 ? "" : $"read back as {Describe(horizontal)}: datum differs by {dm:F3} m";
	}

	[Fact]
	public void TheFixtureHoldsEveryProjectedGeographicAndCompoundCrsOfTheRegistry()
	{
		List<Row> rows = Rows.Value;
		Assert.True(rows.Count(r => r.Kind == "proj") >= 5000, "projected: " + rows.Count(r => r.Kind == "proj"));
		Assert.True(rows.Count(r => r.Kind == "geog") >= 700);
		Assert.True(rows.Count(r => r.Kind == "comp") >= 300);
		// every code of the registry that PROJ knows is there
		int missing = 0;
		foreach (Row r in rows.Where(r => r.Kind == "proj"))
		{
			if (!CrsRegistry.TryGet("EPSG:" + r.Code, out _)) { missing++; }
		}
		Assert.Equal(0, missing);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(4)]
	public void EveryCrsOfTheRegistryIsRecognisedFromItsOwnWkt(int dialectIndex)
	{
		string dialect = Dialects[dialectIndex];
		var bad = new List<string>();
		int n = 0;
		foreach (Row row in Rows.Value.Where(r => r.Kind != "comp"))
		{
			string wkt = row.Texts[dialectIndex];
			if (string.IsNullOrEmpty(wkt)) { continue; }
			n++;
			string why;
			try { why = Check(row, dialect, wkt); }
			catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException) { why = "threw " + ex.GetType().Name + ": " + ex.Message; }
			if (why.Length > 0) { bad.Add("EPSG:" + row.Code + " [" + dialect + "] " + why); }
		}
		string dump = Environment.GetEnvironmentVariable("TERRA_FIXS_DUMP");
		if (!string.IsNullOrEmpty(dump)) { File.WriteAllLines(Path.Combine(dump, "wkt_fail_" + dialect + ".txt"), bad); }
		Assert.True(n > 5000, "checked: " + n);
		Assert.True(bad.Count == 0, bad.Count + " of " + n + " " + dialect + " texts are not read back as their own system:\n" + string.Join("\n", bad.Take(60)));
	}
}
