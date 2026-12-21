using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.City;
using Terra.Core;

/// <summary>
/// terra city FILE... [--crs EPSG:n] [--lod 1|2] [--classes auto|file|self] [--cell m] [--min-height m] [--min-area m2] [--no-sheds] [--no-towers]
/// [--no-walls] [--no-fences] [--no-bridges] [--update city.json] [--out city.json] [--export FORMAT PATH]... [--french]
/// Builds the city of one or more LAS/LAZ/COPC files without Rhino and prints its report. Exit code 0, 2 for a bad option, 3 for a blocked run.
/// </summary>
internal static class CityCli
{
	public static int Run(string[] a)
	{
		List<string> files = new List<string>();
		CityOptions opt = new CityOptions { Enabled = true };
		string crs = "";
		string outPath = "";
		string update = "";
		bool french = false;
		List<(string format, string path)> exports = new List<(string, string)>();
		for (int i = 1; i < a.Length; i++)
		{
			string o = a[i];
			Func<string> next = delegate
			{
				if (i + 1 >= a.Length)
				{
					throw new ArgumentException("option " + o + " needs a value");
				}
				return a[++i];
			};
			try
			{
				switch (o)
				{
				case "--crs":
					crs = next();
					break;
				case "--lod":
					opt.Lod = next() == "1" ? CityLod.Lod1 : CityLod.Lod2;
					break;
				case "--classes":
					string c = next();
					opt.ClassMode = c == "file" ? CityClassMode.UseFile : (c == "self" ? CityClassMode.SelfClassify : CityClassMode.Auto);
					break;
				case "--cell":
					opt.CellSize = double.Parse(next(), CultureInfo.InvariantCulture);
					break;
				case "--min-height":
					opt.MinHeight = double.Parse(next(), CultureInfo.InvariantCulture);
					break;
				case "--min-area":
					opt.MinArea = double.Parse(next(), CultureInfo.InvariantCulture);
					break;
				case "--no-sheds":
					opt.DetectSheds = false;
					break;
				case "--no-towers":
					opt.DetectTowers = false;
					break;
				case "--no-walls":
					opt.DetectWalls = false;
					break;
				case "--no-fences":
					opt.DetectFences = false;
					break;
				case "--no-bridges":
					opt.DetectBridges = false;
					break;
				case "--update":
					update = next();
					break;
				case "--out":
					outPath = next();
					break;
				case "--export":
					exports.Add((next().ToLowerInvariant(), next()));
					break;
				case "--french":
					french = true;
					break;
				default:
					if (o.StartsWith("--", StringComparison.Ordinal))
					{
						Console.Error.WriteLine("unknown option " + o);
						return 2;
					}
					files.Add(o);
					break;
				}
			}
			catch (Exception ex) when (ex is ArgumentException || ex is FormatException)
			{
				Console.Error.WriteLine(ex.Message);
				return 2;
			}
		}
		if (files.Count == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra city FILE.laz... [--crs EPSG:n] [--lod 1|2] [--classes auto|file|self] [--out city.json] [--export cityjson|ifc|obj|gltf|glb|dxf PATH] [--update city.json] [--french]");
			return 2;
		}
		Localization.French = french;
		try
		{
			FilePointProvider prov = new FilePointProvider(files)
			{
				CrsOverride = crs
			};
			CityRequest template = new CityRequest
			{
				Name = Path.GetFileNameWithoutExtension(files[0]),
				Progress = (CityProgress p) => Console.Error.WriteLine(Localization.T(p.Step) + " " + p.Done.ToString(CultureInfo.InvariantCulture) + "/" + p.Total.ToString(CultureInfo.InvariantCulture))
			};
			CityResult r;
			if (update.Length > 0)
			{
				CityModel previous = CityModelIo.FromJson(File.ReadAllText(update, Encoding.UTF8));
				CityFetchOptions fo = new CityFetchOptions();
				CityPointBatch batch = prov.Fetch(new CityArea(-1E15, -1E15, 1E15, 1E15, crs), fo, CancellationToken.None);
				List<Msg> pre = new List<Msg>(batch.Messages);
				CityCloud cloud = CityPreflight.ToCloud(batch.Points, batch.Crs, batch.VerticalCrs, pre);
				template.Cloud = cloud;
				template.Options = opt;
				template.Credit = batch.Credit;
				r = CityBuilder.Update(template, previous);
				r.Messages.InsertRange(0, pre);
			}
			else
			{
				r = CityRunner.Run(prov, new CityArea(-1E15, -1E15, 1E15, 1E15, crs), opt, null, template, CancellationToken.None);
			}
			if (outPath.Length > 0)
			{
				File.WriteAllText(outPath, CityModelIo.ToJson(r.Model), new UTF8Encoding(false));
			}
			foreach ((string format, string path) e in exports)
			{
				foreach (string f in CityExporter.Write(r.Model, e.format, e.path))
				{
					Console.WriteLine(f);
				}
			}
			Console.Write(CityReportText.Render(r, french));
			return 0;
		}
		catch (TerraException ex)
		{
			Console.Error.WriteLine(ex.Msg.ToString());
			return 3;
		}
	}
}
