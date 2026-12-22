using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.Geodesy;

internal static class CrsCli
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static int Run(string[] a)
	{
		string text = ((a.Length > 1) ? a[1] : "help");
		switch (text)
		{
		case "info":
			return Info(a);
		case "find":
			return Find(a);
		case "transform":
			return Transform(a);
		case "batch":
			return Batch(a);
		case "suggest":
			return Terra.Cli.InputCrsCli.Suggest(a);
		default:
			Console.WriteLine("terra crs suggest <files> [--place \"lat, lon\"]  suggest the systems the numbers of a file without a coordinate system may be in\nterra crs info <crs>                       describe a CRS (EPSG code, URN, WKT, PROJ string, names like L93, CC48, UTM32N)\nterra crs find <words...>                  search the embedded EPSG registry\nterra crs transform <from> <to> [x y [z]]  transform one point, or a CSV/whitespace table from stdin (-) or --file <path>\n      options: --grid-shifts (IGN gr3df97a grid for NTF<->RGF93 instead of the 3-parameter shift), --authority-axes (EPSG axis order instead of x=east/lon), --ballpark (when no datum shift is known, keep the latitude and longitude: no shift is made up),\n               --precision <decimals> (default 4, or 9 for angles), --inverse, --height-grid <file> [--height-grid-crs EPSG:code] (a vertical grid, default for IGN69 EPSG:5720; give the code of the height system the grid belongs to)");
			return (!(text == "help")) ? 2 : 0;
		}
	}

	private static string Opt(string[] a, string name, string dflt)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return dflt;
		}
		return a[num + 1];
	}

	private static bool Flag(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static int Info(string[] a)
	{
		if (a.Length < 3)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra crs info <crs>");
			return 2;
		}
		ICrs crs = CrsParser.Parse(string.Join(" ", from x in a.Skip(2)
			where !x.StartsWith("--")
			select x));
		Console.WriteLine(Describe(crs));
		if (a.Contains("--proj"))
		{
			Console.WriteLine("PROJ string: " + CrsFormats.ToProjString(crs));
		}
		return 0;
	}

	public static string Describe(ICrs crs)
	{
		StringBuilder sb = new StringBuilder();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		stringBuilder2.AppendLine($"{(((crs.Id.Length > 0) ? crs.Id : Bi.T("(no authority code)", "(pas de code d'autorité)")))}  {crs.Name}");
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		stringBuilder3.AppendLine(Bi.T($"  kind: {crs.Kind}; axes (authority order): {crs.AxisDirections}", $"  genre : {crs.Kind} ; axes (ordre de l'autorité) : {crs.AxisDirections}"));
		if (!(crs is GeographicCrs geographicCrs))
		{
			if (!(crs is ProjectedCrs projectedCrs))
			{
				if (!(crs is GeocentricCrs geocentricCrs))
				{
					if (!(crs is VerticalCrs verticalCrs))
					{
						if (!(crs is CompoundCrs compoundCrs))
						{
							if (crs is LocalCrs localCrs)
							{
								stringBuilder = sb;
								StringBuilder stringBuilder4 = stringBuilder;
								stringBuilder4.AppendLine(Bi.T($"  parent: {localCrs.Parent}; parent = T + M * local with M=[[{localCrs.A11},{localCrs.A12}],[{localCrs.A21},{localCrs.A22}]] T=({localCrs.Tx},{localCrs.Ty})", $"  parent : {localCrs.Parent} ; parent = T + M * local avec M=[[{localCrs.A11},{localCrs.A12}],[{localCrs.A21},{localCrs.A22}]] T=({localCrs.Tx},{localCrs.Ty})"));
							}
						}
						else
						{
							sb.Append(Bi.T("  horizontal: ", "  horizontal : ")).AppendLine(compoundCrs.Horizontal.ToString());
							sb.Append(Bi.T("  vertical: ", "  vertical : ")).AppendLine(compoundCrs.Vertical.ToString());
						}
					}
					else
					{
						stringBuilder = sb;
						StringBuilder stringBuilder5 = stringBuilder;
						stringBuilder5.AppendLine(Bi.T($"  unit: {verticalCrs.UnitToMetre.ToString("R", Inv)} m; {((verticalCrs.Up ? "up" : "down"))}", $"  unité : {verticalCrs.UnitToMetre.ToString("R", Inv)} m ; {((verticalCrs.Up ? "vers le haut" : "vers le bas"))}"));
					}
				}
				else
				{
					Datum(geocentricCrs.Datum);
				}
			}
			else
			{
				stringBuilder = sb;
				StringBuilder stringBuilder6 = stringBuilder;
				stringBuilder6.AppendLine(Bi.T($"  projection: {projectedCrs.Projection}", $"  projection : {projectedCrs.Projection}"));
				stringBuilder = sb;
				StringBuilder stringBuilder7 = stringBuilder;
				stringBuilder7.AppendLine(Bi.T($"  unit: {projectedCrs.UnitToMetre.ToString("R", Inv)} m", $"  unité : {projectedCrs.UnitToMetre.ToString("R", Inv)} m"));
				Datum(projectedCrs.Datum);
				if (projectedCrs.SphereRadius.HasValue)
				{
					stringBuilder = sb;
					StringBuilder stringBuilder8 = stringBuilder;
					stringBuilder8.AppendLine(Bi.T($"  sphere radius: {projectedCrs.SphereRadius}", $"  rayon de la sphère : {projectedCrs.SphereRadius}"));
				}
			}
		}
		else
		{
			Datum(geographicCrs.Datum);
			stringBuilder = sb;
			StringBuilder stringBuilder9 = stringBuilder;
			stringBuilder9.AppendLine(Bi.T($"  angular unit: {geographicCrs.AngleUnitDeg.ToString("R", Inv)} deg; {((geographicCrs.Is3D ? "3D (ellipsoidal height)" : "2D"))}", $"  unité angulaire : {geographicCrs.AngleUnitDeg.ToString("R", Inv)} deg ; {((geographicCrs.Is3D ? "3D (hauteur ellipsoïdale)" : "2D"))}"));
		}
		double[] areaOfUse = crs.AreaOfUse;
		if (areaOfUse != null && areaOfUse.Length == 4)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder10 = stringBuilder;
			stringBuilder10.AppendLine(Bi.T($"  area of use (W S E N): {areaOfUse[0]} {areaOfUse[1]} {areaOfUse[2]} {areaOfUse[3]}", $"  zone d'usage (O S E N) : {areaOfUse[0]} {areaOfUse[1]} {areaOfUse[2]} {areaOfUse[3]}"));
		}
		foreach (string note in crs.Notes)
		{
			sb.AppendLine(Bi.T("  note: ", "  remarque : ") + (Localization.French ? NoteInFrench(note) : note));
		}
		return sb.ToString().TrimEnd();
		void Datum(GeodeticDatum d)
		{
			StringBuilder stringBuilder11 = sb;
			stringBuilder11.AppendLine(Bi.T($"  datum: {d.Name}; ellipsoid {d.Ellipsoid}; prime meridian {d.PrimeMeridianDeg.ToString("R", Inv)} deg", $"  référentiel : {d.Name} ; ellipsoïde {d.Ellipsoid} ; méridien origine {d.PrimeMeridianDeg.ToString("R", Inv)} deg"));
			sb.AppendLine(Bi.T("  shift to WGS 84: ", "  décalage vers WGS 84 : ") + ((d.ToWgs84 == null) ? Bi.T("unknown", "inconnu") : (d.ToWgs84.IsIdentity ? Bi.T("none (equal within the datum's accuracy)", "aucun (égal dans la précision du référentiel)") : $"tx={d.ToWgs84.Tx} ty={d.ToWgs84.Ty} tz={d.ToWgs84.Tz} m, rx={d.ToWgs84.Rx} ry={d.ToWgs84.Ry} rz={d.ToWgs84.Rz} arcsec, ds={d.ToWgs84.Ds} ppm; {d.ToWgs84.Note}")));
		}
	}

	/// <summary>The two notes about the datum shift that the registry writes in English, in French (the registry keeps one text per CRS, so the command line translates them when it prints).</summary>
	internal static string NoteInFrench(string note)
	{
		string s = note ?? "";
		s = s.Replace("Datum shift to WGS 84: ", "Décalage de référentiel vers WGS 84 : ");
		s = System.Text.RegularExpressions.Regex.Replace(s, "(\\d+) operation\\(s\\) by area of use; at the centre of this CRS: ", "$1 opération(s) selon la zone d'usage ; au centre de ce système : ", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		s = System.Text.RegularExpressions.Regex.Replace(s, "(\\d+) operation\\(s\\), each valid only inside its own area of use; where none covers a point a ballpark \\(zero\\) shift applies and the accuracy is not stated\\.", "$1 opération(s), chacune valable seulement dans sa propre zone d'usage ; là où aucune ne couvre un point, un décalage approximatif (nul) s'applique et la précision n'est pas donnée.", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		s = System.Text.RegularExpressions.Regex.Replace(s, "\\(accuracy about ([0-9.]+) m\\)", "(précision d'environ $1 m)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		return Plurals.Resolve(s, true);
	}

	private static int Batch(string[] a)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(a[2]));
		StringBuilder stringBuilder = new StringBuilder("[");
		bool flag = true;
		foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
		{
			if (!flag)
			{
				stringBuilder.Append(',');
			}
			flag = false;
			try
			{
				JsonElement value;
				JsonElement value2;
				TransformOptions options = new TransformOptions
				{
					AllowBallpark = (item.TryGetProperty("ballpark", out value) && value.GetBoolean()),
					AuthorityAxisOrder = (item.TryGetProperty("authority", out value2) && value2.GetBoolean())
				};
				CrsTransformer crsTransformer = CrsTransformer.Create(item.GetProperty("src").GetString(), item.GetProperty("dst").GetString(), options);
				double[][] array = (from p in item.GetProperty("pts").EnumerateArray()
					select (from v in p.EnumerateArray()
						select v.GetDouble()).ToArray()).ToArray();
				stringBuilder.Append("{\"ok\":true,\"pts\":[");
				for (int i = 0; i < array.Length; i++)
				{
					(double, double, double) tuple = crsTransformer.Transform(array[i][0], array[i][1], (array[i].Length > 2) ? array[i][2] : double.NaN);
					if (i > 0)
					{
						stringBuilder.Append(',');
					}
					stringBuilder.Append('[').Append(tuple.Item1.ToString("R", Inv)).Append(',')
						.Append(tuple.Item2.ToString("R", Inv));
					if (!double.IsNaN(tuple.Item3))
					{
						stringBuilder.Append(',').Append(tuple.Item3.ToString("R", Inv));
					}
					stringBuilder.Append(']');
				}
				stringBuilder.Append("]}");
			}
			catch (Exception ex)
			{
				stringBuilder.Append("{\"ok\":false,\"error\":").Append(JsonSerializer.Serialize(ex.Message)).Append('}');
			}
		}
		stringBuilder.Append(']');
		File.WriteAllText(a[3], stringBuilder.ToString());
		return 0;
	}

	private static int Find(string[] a)
	{
		IReadOnlyList<CrsInfo> readOnlyList = CrsRegistry.Search(string.Join(" ", a.Skip(2)), 60);
		foreach (CrsInfo item in readOnlyList)
		{
			Console.WriteLine($"{item.Id,-12} {item.Kind,-10} {item.Method,-8} {item.Name}");
		}
		Console.WriteLine($"{readOnlyList.Count} match(es).");
		return (readOnlyList.Count <= 0) ? 1 : 0;
	}

	private static int Transform(string[] a)
	{
		if (a.Length < 4)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra crs transform <from> <to> [x y [z]] [options]");
			return 2;
		}
		List<string> list = new List<string>();
		for (int i = 4; i < a.Length; i++)
		{
			bool flag;
			switch (a[i])
			{
			case "--precision":
			case "--file":
			case "--height-grid":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				i++;
			}
			else if (!a[i].StartsWith("--"))
			{
				list.Add(a[i]);
			}
		}
		TransformOptions options = new TransformOptions
		{
			AuthorityAxisOrder = Flag(a, "--authority-axes"),
			AllowBallpark = Flag(a, "--ballpark"),
			PreferGridShifts = Flag(a, "--grid-shifts")
		};
		string text = Opt(a, "--height-grid", "");
		if (text.Length > 0)
		{
			HeightModels.Register(HeightGrid.FromFile(text, Opt(a, "--height-grid-crs", "EPSG:5720")));
		}
		CrsTransformer crsTransformer = CrsTransformer.Create(CrsParser.Parse(a[2]), CrsParser.Parse(a[3]), options);
		if (Flag(a, "--inverse"))
		{
			crsTransformer = crsTransformer.Inverse;
		}
		bool flag2 = crsTransformer.Target is GeographicCrs;
		string text2 = "F" + int.Parse(Opt(a, "--precision", flag2 ? "9" : "4"), Inv);
		string text3 = Opt(a, "--file", "");
		if (list.Count >= 2 && text3.Length == 0 && !Flag(a, "--stdin"))
		{
			double x = double.Parse(list[0], Inv);
			double y = double.Parse(list[1], Inv);
			double z = ((list.Count > 2) ? double.Parse(list[2], Inv) : double.NaN);
			(double, double, double) tuple = crsTransformer.Transform(x, y, z);
			Console.WriteLine(double.IsNaN(tuple.Item3) ? (tuple.Item1.ToString(text2, Inv) + " " + tuple.Item2.ToString(text2, Inv)) : $"{tuple.Item1.ToString(text2, Inv)} {tuple.Item2.ToString(text2, Inv)} {tuple.Item3.ToString(text2, Inv)}");
			foreach (string note in crsTransformer.Notes)
			{
				Console.Error.WriteLine("note: " + note);
			}
			if (!double.IsNaN(crsTransformer.AccuracyM) && crsTransformer.AccuracyM > 0.0)
			{
				Console.Error.WriteLine("note: transformation accuracy about " + crsTransformer.AccuracyM.ToString("0.##", Inv) + " m (datum shift)");
			}
			return 0;
		}
		TextReader textReader = ((text3.Length > 0) ? new StreamReader(text3) : Console.In);
		string text4;
		while ((text4 = textReader.ReadLine()) != null)
		{
			text4 = text4.Trim();
			if (text4.Length != 0 && !text4.StartsWith('#'))
			{
				string[] array = text4.Split(new char[4] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
				if (array.Length < 2)
				{
					Console.Error.WriteLine("skipped: " + text4);
					continue;
				}
				double x2 = double.Parse(array[0], Inv);
				double y2 = double.Parse(array[1], Inv);
				double z2 = ((array.Length > 2) ? double.Parse(array[2], Inv) : double.NaN);
				(double, double, double) tuple2 = crsTransformer.Transform(x2, y2, z2);
				Console.WriteLine(double.IsNaN(tuple2.Item3) ? (tuple2.Item1.ToString(text2, Inv) + " " + tuple2.Item2.ToString(text2, Inv)) : $"{tuple2.Item1.ToString(text2, Inv)} {tuple2.Item2.ToString(text2, Inv)} {tuple2.Item3.ToString(text2, Inv)}");
			}
		}
		return 0;
	}
}
