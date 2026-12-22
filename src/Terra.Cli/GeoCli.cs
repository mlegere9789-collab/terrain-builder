using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.AnyPlace;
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
			string typed = string.Join(" ", a.Skip(1).TakeWhile((string x) => !x.StartsWith("--")));
			try
			{
				locationFix = LocationParser.Parse(typed, Opt(a, "--crs", ""));
			}
			catch (TerraException ex) when (ex.Msg.Code == "E343")
			{
				// not a position: a place name or a postal code of the offline lists (the same ones as the Where? box); several fits are listed, --pick N takes one, nothing is picked by size
				PlaceFix place;
				Msg problem;
				if (!PlaceParser.TryParse(typed, out place, out problem))
				{
					IReadOnlyList<PlaceChoice> choices = problem.Code == "E1410" ? PlaceParser.Choices(typed) : new PlaceChoice[0];
					int n;
					if (choices.Count < 2 || !int.TryParse(Opt(a, "--pick", ""), NumberStyles.Integer, Inv, out n) || n < 1 || n > choices.Count)
					{
						Console.Error.WriteLine(choices.Count >= 2 ? problem.ToString() : ex.Msg.ToString());
						for (int i = 0; i < choices.Count; i++)
						{
							Console.Error.WriteLine((i + 1).ToString(Inv) + ") " + choices[i].Display + "  [" + choices[i].Typed + "]");
						}
						if (choices.Count >= 2)
						{
							Console.Error.WriteLine(Localization.T("cli.place.pick"));
						}
						return 2;
					}
					place = choices[n - 1].Fix;
				}
				string named = place.FullName.Length > 0 ? place.FullName : place.Label;
				locationFix = new GeoPlace(named + (place.PostalCode.Length > 0 ? " (" + place.PostalCode + ")" : ""), place.Lat, place.Lon, "place", 0.0, null, "").ToFix();
			}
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
		double offset = double.Parse(Opt(a, "--offset", "0"), Inv);
		string mode = Opt(a, "--mode", "").ToLowerInvariant();
		HeightMode heightMode = HeightModeNames.TryParse(mode, out HeightMode parsedMode) ? parsedMode : HeightMode.AsSupplied;
		string lon = Opt(a, "--lon", "");
		string lat = Opt(a, "--lat", "");
		string table = lang.Equals("fr", StringComparison.OrdinalIgnoreCase) ? "fr" : "en";
		if (lon.Length > 0 && lat.Length > 0)
		{
			// the place decides which height model is named: a national one that comes with Terra where one serves the country, otherwise the world geoid
			IHeightModel model = HeightModels.ForPlace(double.Parse(lon, Inv), double.Parse(lat, Inv));
			if (heightMode == HeightMode.AsSupplied && mode.Length == 0)
			{
				heightMode = HeightMode.EllipsoidalToGeoid;
			}
			DatumContext forPlace = new DatumContext(horizontal, vertical.Length > 0 ? vertical : model.VerticalCrsId, heightMode, offset, heightMode == HeightMode.AsSupplied ? null : model.Name);
			Console.WriteLine(Localization.F("cli.datumnotes.place", model.VerticalCrsId, model.Name));
			Console.WriteLine(DatumNotes.Text(lang, forPlace));
			return 0;
		}
		if (horizontal.Length > 0 || vertical.Length > 0 || heightMode != HeightMode.AsSupplied)
		{
			// the systems of the user's own place: the notes name them and claim nothing about a country
			DatumContext own = new DatumContext(horizontal, vertical, heightMode, offset, null);
			Console.WriteLine(DatumNotes.Text(lang, own));
			return 0;
		}
		// no place and no system named: the general notes, which name no country
		Console.WriteLine(Localization.Table(table)["cli.datumnotes.scope"]);
		Console.WriteLine(DatumNotes.Text(lang, new DatumContext()));
		return 0;
	}

	public static int Height(string[] a)
	{
		if (Flag(a, "--list"))
		{
			var nums = a.Skip(1).Where((string x) => double.TryParse(x, System.Globalization.NumberStyles.Float, Inv, out _)).ToList();
			if (nums.Count < 2)
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra height --list <lon> <lat>");
				return 2;
			}
			foreach (string line in GridsCli.ListLines(double.Parse(nums[0], Inv), double.Parse(nums[1], Inv), Localization.French))
			{
				Console.WriteLine(line);
			}
			return 0;
		}
		if (a.Length < 4)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra height <lon> <lat> <z> [--to-ellipsoidal] [--model EPSG:n | --grid file]   (lon/lat in degrees; converts ellipsoidal h to the height system H; without --model or --grid the place decides: the national grid that comes with Terra where one serves the country, otherwise the world geoid EGM96, accuracy about 0.5 to 1 m)");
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
			// the system of the file is the one named with --model, else the one the file states itself, else unknown: never a country's (QC10-04)
			heightModel = HeightGrid.FromFile(text, modelId);
			Console.WriteLine(Localization.F("cli.height.scope.given", heightModel.VerticalCrsId.Length > 0 ? heightModel.VerticalCrsId : Localization.T("cli.height.unknownsystem"), text));
		}
		else if (Opt(a, "--method", "").Length > 0)
		{
			string wanted = Opt(a, "--method", "");
			HeightMethod method = HeightMethods.Find(wanted, lonDeg, latDeg);
			if (method == null)
			{
				Console.Error.WriteLine(Localization.F("cli.height.method.none", wanted, lonDeg.ToString("0.####", Inv), latDeg.ToString("0.####", Inv)));
				return 2;
			}
			heightModel = method.Grid != null ? GeoidStore.TryLoad(method.Grid) : HeightModels.TryFind(method.VerticalCrs);
			if (heightModel == null)
			{
				Console.Error.WriteLine(Localization.F("cli.height.method.download", method.Id, (method.Bytes / 1048576.0).ToString("0.0", Inv)));
				return 2;
			}
			Console.WriteLine(Localization.F("cli.height.scope.given", heightModel.VerticalCrsId, heightModel.Name));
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
			// the place decides: the national model that comes with Terra where one serves the country, otherwise the world geoid EGM96; nothing is a default elsewhere
			heightModel = HeightModels.ForPlace(lonDeg, latDeg);
			Console.WriteLine(Localization.F("cli.height.scope", heightModel.VerticalCrsId, heightModel.Name));
		}
		IHeightModel heightModel3 = heightModel;
		if (!heightModel3.TryGetSeparation(lonDeg, latDeg, out var n))
		{
			Console.Error.WriteLine(Localization.T("cli.height.outside"));
			return 2;
		}
		bool flag = Flag(a, "--to-ellipsoidal");
		// the numbers are written the way of the language of the run (decimal comma in French)
		Console.WriteLine(Localization.F(flag ? "cli.height.result.up" : "cli.height.result.down", heightModel3.Name, n.ToString("0.0000", FrFormat.RunCulture), (flag ? (num + n) : (num - n)).ToString("0.0000", FrFormat.RunCulture)));
		return 0;
	}
}
