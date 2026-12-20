using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;

internal static class GeoCli
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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

	public static int Origin(string[] a)
	{
		Job job = null;
		Aoi aoi = null;
		string text = Opt(a, "--job", "");
		if (text.Length > 0)
		{
			job = Terra.Pipeline.TerraApi.LoadJob(text);
			aoi = job.Aoi;
		}
		string text2 = Opt(a, "--aoi", "");
		if (text2.Length > 0)
		{
			double[] array = (from x in text2.Split(',')
				select double.Parse(x, Inv)).ToArray();
			if (array.Length != 4)
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + Localization.T("cli.origin.aoi"));
				return 2;
			}
			aoi = Aoi.Rect(array[0], array[1], array[2], array[3]);
		}
		if (aoi == null)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra origin (--job file.terrajob | --aoi xmin,ymin,xmax,ymax) --mode sw|center|picked|custom|raw [--round 100] [--x X --y Y --z Z] [--write]");
			return 2;
		}
		OriginChoice originChoice = new OriginChoice();
		OriginChoice originChoice2 = originChoice;
		string text3 = Opt(a, "--mode", "sw").ToLowerInvariant();
		OriginMode mode;
		switch (text3)
		{
		case "southwest":
		case "sw":
			mode = OriginMode.SouthWestCorner;
			break;
		case "center":
		case "centre":
			mode = OriginMode.AoiCenter;
			break;
		case "picked":
		case "pick":
			mode = OriginMode.PickedPoint;
			break;
		case "custom":
			mode = OriginMode.Custom;
			break;
		case "lambert93":
		case "l93":
		case "raw":
			mode = OriginMode.Lambert93Raw;
			break;
		default:
			throw new TerraException(GeodesyMessages.E340("unknown --mode " + text3));
		}
		originChoice2.Mode = mode;
		OriginChoice originChoice3 = originChoice;
		string text4 = Opt(a, "--mode", "sw");
		bool flag = ((text4 == "center" || text4 == "centre") ? true : false);
		originChoice3.RoundTo = double.Parse(Opt(a, "--round", flag ? "0" : "100"), Inv);
		originChoice.X = double.Parse(Opt(a, "--x", "0"), Inv);
		originChoice.Y = double.Parse(Opt(a, "--y", "0"), Inv);
		originChoice.Z = double.Parse(Opt(a, "--z", "0"), Inv);
		OriginChoice originChoice4 = originChoice;
		OriginResult originResult = originChoice4.Build(aoi, job?.Origin);
		Console.WriteLine($"origin X={originResult.Transform.OriginX.ToString("0.###", Inv)} Y={originResult.Transform.OriginY.ToString("0.###", Inv)} ZOffset={originResult.Transform.ZOffset.ToString("0.###", Inv)}");
		foreach (Msg message in originResult.Messages)
		{
			Console.WriteLine(message);
		}
		if (Flag(a, "--write") && job != null)
		{
			job.OriginChoice = originChoice4;
			job.Origin = originResult.Transform;
			File.WriteAllText(text, job.ToJson());
			Console.WriteLine("written to " + text);
		}
		return 0;
	}

	public static int Lookup(string[] a)
	{
		string text = Opt(a, "--place", "");
		double num = double.Parse(Opt(a, "--size", "100"), Inv);
		LocationFix locationFix;
		if (text.Length > 0)
		{
			GeocoderOptions geocoderOptions = new GeocoderOptions
			{
				OnlineLookupEnabled = Flag(a, "--online")
			};
			bool onlineLookup = Flag(a, "--online");
			using HttpClientGet http = new HttpClientGet(null, null, NetPurpose.PlaceSearch, () => onlineLookup);
			string text2 = Opt(a, "--geocoder-url", "");
			if (text2.Length > 0)
			{
				geocoderOptions.BaseUrl = text2;
			}
			IReadOnlyList<GeoPlace> result = new NominatimGeocoder(http, geocoderOptions).SearchAsync(text).GetAwaiter().GetResult();
			if (result.Count == 0)
			{
				Console.Error.WriteLine("No place found.");
				return 2;
			}
			for (int i = 0; i < result.Count; i++)
			{
				Console.WriteLine($"[{i}] {result[i].Name}  ({result[i].Lat.ToString("0.000000", Inv)}, {result[i].Lon.ToString("0.000000", Inv)})");
			}
			Console.WriteLine("Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright)");
			locationFix = result[Compat.Clamp(int.Parse(Opt(a, "--pick", "0"), Inv), 0, result.Count - 1)].ToFix();
		}
		else
		{
			locationFix = LocationParser.Parse(string.Join(" ", a.Skip(1).TakeWhile((string x) => !x.StartsWith("--"))), Opt(a, "--crs", ""));
		}
		Console.WriteLine("format: " + locationFix.Format);
		Console.WriteLine("latitude " + locationFix.Lat.ToString("0.000000", Inv) + "  longitude " + locationFix.Lon.ToString("0.000000", Inv));
		Console.WriteLine(locationFix.Crs + " X " + locationFix.CrsX.ToString("0.00", Inv) + "  Y " + locationFix.CrsY.ToString("0.00", Inv));
		if (locationFix.InMetropolitanFrance)
		{
			Console.WriteLine("Lambert-93 X " + locationFix.X.ToString("0.00", Inv) + "  Y " + locationFix.Y.ToString("0.00", Inv));
		}
		foreach (string note in locationFix.Notes)
		{
			Console.WriteLine("note: " + note);
		}
		Aoi aoi = locationFix.ToAoi(num, num);
		Console.WriteLine($"AOI {num.ToString("0.###", Inv)} m square: {aoi.XMin.ToString("0.00", Inv)},{aoi.YMin.ToString("0.00", Inv)},{aoi.XMax.ToString("0.00", Inv)},{aoi.YMax.ToString("0.00", Inv)}");
		string text3 = Opt(a, "--job", "");
		if (text3.Length > 0)
		{
			Job job = (File.Exists(text3) ? Terra.Pipeline.TerraApi.LoadJob(text3) : new Job());
			job.Aoi = aoi;
			File.WriteAllText(text3, job.ToJson());
			Console.WriteLine("AOI written to " + text3);
		}
		return 0;
	}

	public static int DatumNotesCmd(string[] a)
	{
		string lang = Opt(a, "--lang", "en");
		string horizontal = Opt(a, "--horizontal", "");
		string vertical = Opt(a, "--vertical", "");
		if (horizontal.Length > 0 || vertical.Length > 0)
		{
			// the systems of the user's own place: the notes name them and claim nothing about a country
			DatumContext own = new DatumContext(horizontal, vertical, HeightMode.Ign69AsSupplied, double.Parse(Opt(a, "--offset", "0"), Inv), null);
			Console.WriteLine(DatumNotes.Text(lang, own));
			return 0;
		}
		string text = Opt(a, "--mode", "ign69").ToLowerInvariant();
		HeightMode heightMode = ((text == "ellipsoidal-to-ign69") ? HeightMode.EllipsoidalToIgn69 : ((text == "ign69-to-ellipsoidal") ? HeightMode.Ign69ToEllipsoidal : HeightMode.Ign69AsSupplied));
		HeightMode heightMode2 = heightMode;
		DatumContext context = new DatumContext("EPSG:2154", "EPSG:5720", heightMode2, double.Parse(Opt(a, "--offset", "0"), Inv), (heightMode2 == HeightMode.Ign69AsSupplied) ? null : "RAF20");
		Console.WriteLine(Localization.Table(lang.Equals("fr", StringComparison.OrdinalIgnoreCase) ? "fr" : "en")["cli.datumnotes.scope"]);
		Console.WriteLine(DatumNotes.Text(lang, context));
		return 0;
	}

	public static int Height(string[] a)
	{
		if (a.Length < 4)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra height <lon> <lat> <z> [--to-ellipsoidal] [--model EPSG:n | --grid file]   (lon/lat in degrees; converts ellipsoidal h to the height system H; without --model or --grid the grid that comes with Terra and covers the point; those grids serve France only (RAF20 for IGN69, RAC23 for IGN78), so for any other place give --model or --grid)");
			return 2;
		}
		double lonDeg = double.Parse(a[1], Inv);
		double latDeg = double.Parse(a[2], Inv);
		double num = double.Parse(a[3], Inv);
		string text = Opt(a, "--grid", "");
		string modelId = Opt(a, "--model", "");
		IHeightModel heightModel;
		if (text.Length > 0)
		{
			heightModel = HeightGrid.FromFile(text, modelId.Length > 0 ? modelId : "EPSG:5720");
			Console.WriteLine(Localization.F("cli.height.scope.given", heightModel.VerticalCrsId, text));
		}
		else if (modelId.Length > 0)
		{
			heightModel = HeightModels.TryFind(modelId);
			if (heightModel == null)
			{
				Console.Error.WriteLine(HeightModels.MissingMessage(modelId));
				return 2;
			}
			Console.WriteLine(Localization.F("cli.height.scope.given", heightModel.VerticalCrsId, heightModel.Name));
		}
		else
		{
			// no country default: the grid that comes with Terra and covers the point is used, and for any other place the command says so (E342's reason) and how to give a grid
			heightModel = null;
			foreach (string shipped in new[] { "EPSG:5720", "EPSG:5721" })
			{
				IHeightModel candidate = HeightModels.TryFind(shipped);
				if (candidate != null && candidate.TryGetSeparation(lonDeg, latDeg, out _))
				{
					heightModel = candidate;
					break;
				}
			}
			if (heightModel == null)
			{
				Console.Error.WriteLine(Localization.F("cli.height.nogrid", lonDeg.ToString("0.####", Inv), latDeg.ToString("0.####", Inv)));
				return 2;
			}
			Console.WriteLine(Localization.F("cli.height.scope", (heightModel.VerticalCrsId == "EPSG:5721" ? "EPSG:5721 (IGN78), grid " : "EPSG:5720 (IGN69), grid ") + heightModel.Name));
		}
		IHeightModel heightModel3 = heightModel;
		if (!heightModel3.TryGetSeparation(lonDeg, latDeg, out var n))
		{
			Console.Error.WriteLine("The point is outside the grid.");
			return 2;
		}
		bool flag = Flag(a, "--to-ellipsoidal");
		Console.WriteLine($"zeta ({heightModel3.Name}) = {n.ToString("0.0000", Inv)} m; {(flag ? "h = H + zeta" : "H = h - zeta")} = {(flag ? (num + n) : (num - n)).ToString("0.0000", Inv)} m");
		return 0;
	}
}
