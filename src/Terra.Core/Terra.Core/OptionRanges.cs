using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class OptionRanges
{
	public static readonly IReadOnlyDictionary<string, OptionRange> Numeric = new Dictionary<string, OptionRange>(StringComparer.OrdinalIgnoreCase)
	{
		["Audit.PlacementTolerance"] = R(0.0001, 0.1, "m"),
		["Audit.SpikeThreshold"] = R(0.1, 50.0, "m"),
		["Audit.WaterFlatArea"] = R(1000.0, 1000000.0, "m2"),
		["Place.AreaSide"] = R(10.0, 100000.0, "m", off: false, "side of the square area around the place"),
		["Origin.Exaggeration"] = R(0.1, 20.0),
		["Origin.RotationDeg"] = R(-180.0, 180.0, "degrees"),
		["Origin.Scale"] = R(1E-09, 1000000000.0, "", off: false, "model scale, applied last"),
		["PrintScale"] = R(1.0, 100000.0, "", off: false, "denominator of 1:n"),
		["DataOps.BufferMeters"] = R(0.0, 500.0, "m"),
		["DataOps.Seams.BlendWidth"] = R(0.0, 50.0, "nodes"),
		["Surface.MaxFillDistance"] = R(1.0, 5000.0, "m"),
		["Surface.MaxError"] = R(0.0, 5.0, "m", off: false, "0 means exact grid"),
		["Surface.FaceBudget"] = R(10000.0, 50000000.0, "faces"),
		["Surface.NurbsBlock"] = R(9.0, 129.0, "nodes"),
		["Surface.NurbsDegree"] = R(2.0, 5.0),
		["Surface.NurbsOverlap"] = R(1.0, 8.0, "nodes", off: false, "nodes shared by neighbouring patches; 1 = the shared edge row and column of the plan"),
		["Solid.ShellThickness"] = R(0.1, 500.0, "m"),
		["Solid.ShellThicknessPrintedMm"] = R(0.01, 1000.0, "mm", off: true, "printed thickness at the print scale; 0 uses the thickness in metres"),
		["Solid.PlinthWidth"] = R(0.0, 100.0, "m"),
		["Solid.PlinthHeight"] = R(0.0, 100.0, "m"),
		["Solid.BaseDepth"] = R(0.001, 100000.0, "m", off: false, "depth below the lowest point"),
		["Solid.SplitCols"] = R(1.0, 1000.0),
		["Solid.SplitRows"] = R(1.0, 1000.0),
		["Solid.SplitSize"] = R(0.001, 1000000000.0, "model units", off: true),
		["Style.BandInterval"] = R(0.001, 1000000.0, "m", off: true, "1 mm to any interval"),
		["Style.SunAzimuth"] = R(0.0, 360.0, "degrees"),
		["Style.SunAltitude"] = R(5.0, 90.0, "degrees"),
		["Env.Latitude"] = R(-90.0, 90.0, "degrees"),
		["Env.Longitude"] = R(-180.0, 180.0, "degrees"),
		["Env.ElevationM"] = R(-500.0, 9000.0, "m"),
		["Env.NormalsYears"] = R(3.0, 30.0, "years"),
		["Env.ForecastDays"] = R(1.0, 16.0, "days"),
		["Env.BaseTempC"] = R(5.0, 30.0, "degrees Celsius"),
		["Env.SeismicRadiusKm"] = R(10.0, 500.0, "km"),
		["Env.SeismicMinMagnitude"] = R(2.5, 8.0, "magnitude"),
		["Env.SeismicYears"] = R(1.0, 100.0, "years"),
		["Env.PrivacyDecimals"] = R(0.0, 4.0, "decimals"),
		["Env.CacheMaxMb"] = R(10.0, 5000.0, "MB"),
		["Env.TimeoutSeconds"] = R(5.0, 120.0, "seconds"),
		["Intent.LlmConsentVersion"] = R(0.0, 2147483647.0),
		["Intent.LlmTimeoutSeconds"] = R(3.0, 120.0, "seconds"),
		["Sun.Latitude"] = R(-90.0, 90.0, "degrees"),
		["Sun.Longitude"] = R(-180.0, 180.0, "degrees"),
		["Sun.ElevationM"] = R(-500.0, 9000.0, "m"),
		["Sun.NorthAngleDeg"] = R(-180.0, 180.0, "degrees"),
		["Sun.DayStride"] = R(1.0, 366.0, "days"),
		["Sun.StepMinutes"] = R(0.5, 240.0, "minutes"),
		["Sun.MinElevationDeg"] = R(-20.0, 60.0, "degrees"),
		["Sun.FromHour"] = R(0.0, 23.99, "hour"),
		["Sun.ToHour"] = R(0.01, 24.0, "hour"),
		["Sun.SampleSpacing"] = R(0.0001, 1000000.0, "model units", off: true, "0 chooses the spacing from the size of the model"),
		["Sun.CellSize"] = R(0.0001, 1000000.0, "model units", off: true, "0 chooses the cell size from the size of the model"),
		["Sun.Supersample"] = R(1.0, 6.0, "per cell side"),
		["Sun.SeriesCount"] = R(1.0, 400.0, "pictures"),
		["Sun.SeriesMinutes"] = R(1.0, 1440.0, "minutes"),
		["Sun.ImageWidth"] = R(64.0, 16384.0, "pixels"),
		["Sun.ImageHeight"] = R(64.0, 16384.0, "pixels"),
		["Render.ImageWidth"] = R(16.0, 16384.0, "pixels"),
		["Render.ImageHeight"] = R(16.0, 16384.0, "pixels", off: true, "0 keeps the shape of the view"),
		["Render.ViewAzimuthDeg"] = R(0.0, 360.0, "degrees"),
		["Render.Turbidity"] = R(1.7, 10.0),
		["Render.CloudCover"] = R(0.0, 1.0),
		["Render.Seed"] = R(0.0, 2147483647.0),
		["Render.Threads"] = R(0.0, 256.0, "threads", off: true, "0 uses every processor thread"),
		["Render.ExposureEv"] = R(-8.0, 8.0, "stops"),
		["Render.LensRadiusM"] = R(0.0, 10.0, "m", off: true, "0 keeps everything sharp"),
		["Render.FocusDistanceM"] = R(0.0, 100000.0, "m", off: true, "0 takes the middle of the view"),
		["Render.WhiteBalanceK"] = R(0.0, 15000.0, "K", off: true, "0 leaves the colours as they are"),
		["Render.Bloom"] = R(0.0, 1.0),
		["Render.Vignette"] = R(0.0, 1.0),
		["Render.FogVisibilityM"] = R(0.0, 1000000.0, "m", off: true, "0 = no fog"),
		["Render.Clouds"] = R(0.0, 1.0),
		["Render.AnimationFrames"] = R(1.0, 1200.0, "pictures"),
		["Render.AnimationFps"] = R(1.0, 120.0, "pictures per second"),
		["Render.TriangleBudgetMillions"] = R(0.05, 60.0, "million triangles", off: true, "0 takes the limit of the quality level"),
		["Style.HillshadeStrength"] = R(0.0, 1.0),
		["Style.ContourInterval"] = R(0.01, 100.0, "m", off: true, "0 switches the contours off"),
		["Style.IndexInterval"] = R(2.0, 20.0, "contours"),
		["Derived.Labels.Spacing"] = R(10.0, 1000.0, "m"),
		["Texture.Opacity"] = R(0.0, 1.0),
		["Input.Band"] = R(0.0, 256.0, "", off: false, "0 = the band whose description says elevation, else the first"),
		["Input.ClasslessAs"] = R(-1.0, 255.0, "", off: false, "ASPRS class given to points of a file without classification; -1 keeps class 0"),
		["Input.TextSkipLines"] = R(0.0, 1000000.0, "lines"),
		["Input.RegridStep"] = R(0.001, 10000.0, "m", off: true, "0 = the ground size of the raster's own cells"),
		["Input.HgtWestLon"] = R(-180.0, 179.0, "degrees"),
		["Input.HgtSouthLat"] = R(-90.0, 89.0, "degrees"),
		["Texture.ImageryResolution"] = R(0.05, 10.0, "m/px", off: false, "aerial photographs are rarely finer than 0.1 m; finer values only enlarge them"),
		["City.CellSize"] = R(0.05, 20.0, "m", off: true, "0 chooses the cell from the point density"),
		["City.MinHeight"] = R(0.5, 50.0, "m"),
		["City.MinArea"] = R(1.0, 10000.0, "m2"),
		["City.SquareAngle"] = R(0.0, 45.0, "degrees", off: true, "0 keeps every edge as measured"),
		["City.PlaneTolerance"] = R(0.01, 2.0, "m"),
		["City.MinPlaneArea"] = R(0.5, 500.0, "m2"),
		["City.FlatSlope"] = R(0.5, 20.0, "degrees"),
		["City.MergeAngle"] = R(0.5, 20.0, "degrees"),
		["City.MemoryBudgetMb"] = R(64.0, 1000000.0, "MB"),
		["City.TileSize"] = R(50.0, 100000.0, "m", off: true, "0 lets the advisor choose"),
		["City.Threads"] = R(0.0, 256.0, "", off: true, "0 = automatic"),
		["City.Seed"] = R(0.0, 2147483647.0),
		["Verify.Tolerance"] = R(0.0, 1E-06, "m"),
		["Verify.RebuildCheckMaxNodes"] = R(1000.0, 1000000000.0, "nodes"),
		["Figures.Person.Age"] = R(0.0, 100.0, "years"),
		["Figures.Person.HeightCm"] = R(40.0, 240.0, "cm", off: true, "0 takes the height from the percentile"),
		["Figures.Person.HeightPercentile"] = R(0.1, 99.9, "percentile"),
		["Figures.Person.BuildPercentile"] = R(0.1, 99.9, "percentile"),
		["Figures.Person.PopulationScale"] = R(0.8, 1.2, "times the reference height"),
		["Figures.Person.SkinShade"] = R(0.0, 1.0),
		["Figures.Person.HairGrey"] = R(0.0, 1.0),
		["Figures.Person.Posture"] = R(0.0, 1.0),
		["Figures.Person.Phase"] = R(0.0, 1.0),
		["Figures.Person.Intensity"] = R(0.0, 1.0),
		["Figures.Person.FacingDeg"] = R(-360.0, 360.0, "degrees"),
		["Figures.Animal.SizeScale"] = R(0.4, 1.8),
		["Figures.Animal.Maturity"] = R(0.0, 1.0),
		["Figures.Animal.Phase"] = R(0.0, 1.0),
		["Figures.Animal.FacingDeg"] = R(-360.0, 360.0, "degrees"),
		["Figures.Crowd.Count"] = R(1.0, 20000.0, "people", off: true, "0 uses the density"),
		["Figures.Crowd.DensityPerSquareMetre"] = R(0.001, 4.0, "people per m2"),
		["Figures.Crowd.FlowDeg"] = R(-360.0, 360.0, "degrees"),
		["Figures.Crowd.GroupShare"] = R(0.0, 1.0),
		["Figures.Crowd.Variants"] = R(1.0, 200.0, "different people"),
		["Figures.Crowd.MinSpacing"] = R(0.2, 3.0, "m"),
		["Figures.Crowd.SkinShadeMin"] = R(0.0, 1.0),
		["Figures.Crowd.SkinShadeMax"] = R(0.0, 1.0),
		["Materials.PatternScale"] = R(0.05, 20.0, "", off: false, "1 = true size; 2 = twice as big"),
		["Materials.Rotation"] = R(-360.0, 360.0, "degrees"),
		["Materials.TintStrength"] = R(0.0, 1.0),
		["Materials.RoughnessShift"] = R(-0.5, 0.5),
		["Materials.Relief"] = R(0.0, 3.0),
		["Materials.Seed"] = R(0.0, 2147483647.0),
		["Materials.SkyWidth"] = R(256.0, 8192.0, "px"),
		["Materials.SkyExposure"] = R(0.05, 20.0)
	};

	private static readonly string[] Products = new string[3] { "MNT", "MNS", "MNH" };

	private static readonly string[] Cvd = new string[6] { "off", "deuteranopia", "protanopia", "tritanopia", "achromatopsia", "grayscale" };

	public static readonly string[] CityFormats = new string[6] { "obj", "gltf", "glb", "ifc", "dxf", "cityjson" };

	private static readonly string[] ReportFormats = new string[3] { "html", "pdf", "json" };

	private static readonly double[] OriginRounding = new double[5] { 0.0, 1.0, 10.0, 100.0, 1000.0 };

	private static OptionRange R(double min, double max, string unit = "", bool off = false, string? note = null)
	{
		return new OptionRange(min, max, unit, off, note);
	}

	public static OptionRange? For(string path)
	{
		if (!Numeric.TryGetValue(path, out OptionRange value))
		{
			return null;
		}
		return value;
	}

	public static bool Check(string path, object? value, out string error)
	{
		error = "";
		if (value == null)
		{
			return true;
		}
		if (Numeric.TryGetValue(path, out OptionRange value2))
		{
			double num5 = ((value is double num) ? num : ((value is float num2) ? ((double)num2) : ((value is int num3) ? ((double)num3) : ((!(value is long num4)) ? double.NaN : ((double)num4)))));
			double num6 = num5;
			bool flag = !double.IsNaN(num6);
			if (!flag)
			{
				bool flag2 = ((value is double || value is float) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				if (!value2.Allows(num6))
				{
					error = Format(value) + " is outside the allowed range " + value2.Describe() + ".";
					return false;
				}
				flag = ((value is int || value is long) ? true : false);
				if (flag && num6 != Math.Floor(num6))
				{
					error = "a whole number is required.";
					return false;
				}
			}
			return true;
		}
		switch (path.ToLowerInvariant())
		{
		case "originchoice.roundto":
			if (value is double value4 && !OriginRounding.Contains(value4))
			{
				error = Format(value) + " m is not allowed; use 0 (centre only), 1, 10, 100 or 1000.";
				return false;
			}
			break;
		case "points.classes":
			if (value is int[] array)
			{
				if (array.Length == 0)
				{
					error = "at least one point class (1 to 67) is required.";
					return false;
				}
				int value3 = array.FirstOrDefault((int c) => c < 1 || c > 67);
				if (array.Any((int c) => c < 1 || c > 67))
				{
					error = $"class {value3} is outside 1 to 67 (the ASPRS LAS classes and their extensions).";
					return false;
				}
			}
			break;
		case "audit.acceptedproducts":
			if (value is string[] array3)
			{
				string text4 = array3.FirstOrDefault((string p) => !Products.Contains(p.Trim().ToUpperInvariant()));
				if (array3.Length == 0 || text4 != null)
				{
					error = ((text4 == null) ? "at least one product (MNT, MNS, MNH) is required." : ("'" + text4 + "' is not a product; use MNT, MNS or MNH."));
					return false;
				}
			}
			break;
		case "style.colorvision":
			if (value is string text && !Cvd.Contains(text.Trim().ToLowerInvariant()))
			{
				error = $"'{text}' is not one of: {string.Join(", ", Cvd)}.";
				return false;
			}
			break;
		case "place.lidarsource":
		case "place.elevationsource":
		case "place.buildingssource":
		case "place.imagerysource":
			if (value is string closedChoice && !ChoiceLists.Check(path, closedChoice, out error))
			{
				return false;
			}
			break;
		case "verify.reportformat":
			if (value is string text2)
			{
				string[] array2 = Compat.SplitTrimmed(text2, ',', removeEmpty: true);
				string text3 = array2.FirstOrDefault((string p) => !ReportFormats.Contains(p.ToLowerInvariant()));
				if (array2.Length == 0 || text3 != null)
				{
					error = ((text3 == null) ? "at least one report format (html, pdf, json) is required." : ("'" + text3 + "' is not a report format; use html, pdf or json."));
					return false;
				}
			}
			break;
		case "city.exportformat":
			if (value is string cityFormat && !CityFormats.Contains(cityFormat.Trim().ToLowerInvariant()))
			{
				error = "'" + cityFormat + "' is not a city export format; use " + string.Join(", ", CityFormats) + ".";
				return false;
			}
			break;
		case "city.provider":
			if (value is string cityProvider && cityProvider.Any((char ch) => char.IsControl(ch) || ch == '/' || ch == '\\'))
			{
				error = "a provider name has no control characters, slashes or backslashes.";
				return false;
			}
			break;
		case "figures.person.haircolour":
		case "figures.person.eyecolour":
		case "figures.person.topcolour":
		case "figures.person.bottomcolour":
		case "figures.person.shoecolour":
		case "figures.person.hatcolour":
		case "figures.animal.coatcolour":
		case "figures.animal.secondarycolour":
			if (value is string colour && !FigureColours.TryParse(colour, out int _))
			{
				error = "'" + colour + "' is not a colour name (for example Blue, Brown, SilverGrey) or a #RRGGBB value.";
				return false;
			}
			break;
		case "figures.layername":
			if (value is string layer && (layer.Trim().Length == 0 || layer.Length > 200))
			{
				error = "the layer name must be 1 to 200 characters.";
				return false;
			}
			break;
		case "materials.material":
		case "materials.sky":
			if (value is string text5 && !System.Text.RegularExpressions.Regex.IsMatch(text5, "^[a-z0-9][a-z0-9-]{0,47}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
			{
				error = "'" + text5 + "' is not an id; use lower-case letters, digits and hyphens (for example brick-red).";
				return false;
			}
			if (value is string text5b && !ChoiceLists.Check(path, text5b, out error))
			{
				return false;
			}
			break;
		case "materials.tint":
			if (value is string text6 && text6.Length != 0 && !System.Text.RegularExpressions.Regex.IsMatch(text6, "^#[0-9A-Fa-f]{6}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
			{
				error = "'" + text6 + "' is not a colour; use #RRGGBB or leave it empty.";
				return false;
			}
			break;
		case "solid.baseelevation":
			if (value is double d && !Compat.IsFinite(d))
			{
				error = "the base elevation must be a finite number.";
				return false;
			}
			break;
		}
		return true;
	}

	private static string Format(object v)
	{
		if (!(v is double num))
		{
			if (v is float num2)
			{
				return num2.ToString("R", CultureInfo.InvariantCulture);
			}
			return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
		}
		return num.ToString("R", CultureInfo.InvariantCulture);
	}
}
