using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Surface;

namespace Terra.Pipeline;

public static class UnderBuildingCommand
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string? Val(string[] a, string n)
	{
		int num = Array.IndexOf(a, n);
		if (num < 0 || num + 1 >= a.Length || a[num + 1].StartsWith("--"))
		{
			return null;
		}
		return a[num + 1];
	}

	private static bool Has(string[] a, string n)
	{
		return Array.IndexOf(a, n) >= 0;
	}

	public static void Apply(Job job, string[] a)
	{
		UnderBuildingOptions underBuilding = job.Derived.UnderBuilding;
		if (Has(a, "--under-building") || Has(a, "underbuilding"))
		{
			underBuilding.Enabled = true;
		}
		string text = Val(a, "--cell");
		if (text != null)
		{
			underBuilding.CellSize = double.Parse(text, Inv);
		}
		string text2 = Val(a, "--min-area");
		if (text2 != null)
		{
			underBuilding.MinArea = double.Parse(text2, Inv);
		}
		string text3 = Val(a, "--min-building");
		if (text3 != null)
		{
			underBuilding.MinBuildingFraction = double.Parse(text3, Inv);
		}
		string text4 = Val(a, "--building-class");
		if (text4 != null)
		{
			underBuilding.BuildingClass = int.Parse(text4, Inv);
		}
		if (Has(a, "--only-buildings"))
		{
			underBuilding.OnlyBuildings = true;
		}
		if (Has(a, "--no-nodata"))
		{
			underBuilding.IncludeNodata = false;
		}
	}

	public static int Run(string[] a, TextWriter w)
	{
		string[] a2 = a;
		if (a2.Length <= 1)
		{
			throw new TerraException(new Msg("E100", Severity.Block, "'underbuilding' needs a job file (.terrajob).", "", "terra underbuilding <job.terrajob> [options]"));
		}
		Job job = TerraApi.LoadJob(a2[1]);
		job.Derived.UnderBuilding.Enabled = true;
		Apply(job, a2);
		string text = Path.Combine(Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "terra-ub-" + Guid.NewGuid().ToString("N"))).FullName, "job.terrajob");
		File.WriteAllText(text, job.ToJson());
		List<string> list = new List<string>();
		list.Add("underbuilding");
		list.Add(text);
		list.AddRange(a2.Skip(2));
		string dir;
		using (PipelineResult pipelineResult = DerivedCommands.Load(list.ToArray()))
		{
			dir = Val(a2, "--out") ?? "out";
			Directory.CreateDirectory(dir);
			UnderBuildingResult underBuilding = pipelineResult.Derived.UnderBuilding;
			if (underBuilding == null)
			{
				w.WriteLine(Localization.T("cli.derived.underbuilding.none"));
				return 2;
			}
			foreach (string item in underBuilding.ToLines())
			{
				w.WriteLine(item);
			}
			string text2 = Out("--geojson", "under_buildings.geojson");
			if (text2 != null)
			{
				UnderBuildingStage.WriteGeoJson(text2, underBuilding, job.Verify.EffectiveAttribution());
				DerivedOutput.Seal(pipelineResult, text2, "underbuilding-geojson", 0.0);
				w.WriteLine(Localization.F("cli.derived.wrote", text2));
			}
			string text2n = Out("--geojson-native", "under_buildings.native.geojson");
			if (text2n != null)
			{
				UnderBuildingStage.WriteGeoJson(text2n, underBuilding, job.Verify.EffectiveAttribution(), Terra.IO.GeoJsonCoordinates.Native);
				DerivedOutput.Seal(pipelineResult, text2n, "underbuilding-geojson-native", 0.0);
				w.WriteLine(Localization.F("cli.derived.wrote", text2n));
			}
			string text3 = Out("--csv", "under_buildings.csv");
			if (text3 != null)
			{
				File.WriteAllText(text3, Credit.CsvComment(UnderBuildingStage.ToCsv(underBuilding), job.Verify.EffectiveAttribution()), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				DerivedOutput.Seal(pipelineResult, text3, "underbuilding-csv", 0.0);
				w.WriteLine(Localization.F("cli.derived.wrote", text3));
			}
			string text4 = Out("--dxf", "under_buildings.dxf");
			if (text4 != null)
			{
				UnderBuildingStage.ToDrawing(underBuilding).WithCredit(job.Verify.EffectiveAttribution()).WriteDxf(text4);
				DerivedOutput.Seal(pipelineResult, text4, "underbuilding-dxf", 0.0);
				w.WriteLine(Localization.F("cli.derived.wrote", text4));
			}
			string text5 = Out("--svg", "under_buildings.svg");
			if (text5 != null)
			{
				UnderBuildingStage.ToDrawing(underBuilding).WithCredit(job.Verify.EffectiveAttribution()).WriteSvg(text5);
				DerivedOutput.Seal(pipelineResult, text5, "underbuilding-svg", 0.0);
				w.WriteLine(Localization.F("cli.derived.wrote", text5));
			}
			return 0;
		}
		string? Out(string flag, string dflt)
		{
			object obj;
			if (Has(a2, flag))
			{
				obj = Val(a2, flag);
				if (obj == null)
				{
					return Path.Combine(dir, dflt);
				}
			}
			else
			{
				obj = null;
			}
			return (string?)obj;
		}
	}
}
