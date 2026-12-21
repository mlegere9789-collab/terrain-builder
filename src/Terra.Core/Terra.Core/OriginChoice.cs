using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed class OriginChoice
{
	public static readonly double[] AllowedRounding = new double[4] { 1.0, 10.0, 100.0, 1000.0 };

	public OriginMode Mode { get; set; }

	public double RoundTo { get; set; } = 100.0;


	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double X { get; set; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double Y { get; set; }

	[JobCoordinate(JobCoordinateKind.Vertical)]
	public double Z { get; set; }

	[JsonIgnore]
	public static double FarDistance => 5000.0;

	public static OriginChoice SouthWest(double roundTo = 100.0)
	{
		return new OriginChoice
		{
			Mode = OriginMode.SouthWestCorner,
			RoundTo = roundTo
		};
	}

	public static OriginChoice Center(double roundTo = 0.0)
	{
		return new OriginChoice
		{
			Mode = OriginMode.AoiCenter,
			RoundTo = roundTo
		};
	}

	public static OriginChoice Picked(double x, double y)
	{
		return new OriginChoice
		{
			Mode = OriginMode.PickedPoint,
			X = x,
			Y = y
		};
	}

	public static OriginChoice CustomXyz(double x, double y, double z = 0.0)
	{
		return new OriginChoice
		{
			Mode = OriginMode.Custom,
			X = x,
			Y = y,
			Z = z
		};
	}

	public static OriginChoice Lambert93()
	{
		return new OriginChoice
		{
			Mode = OriginMode.Lambert93Raw
		};
	}

	public OriginResult Build(Aoi aoi, ModelTransform? template = null)
	{
		if ((object)template == null)
		{
			template = new ModelTransform();
		}
		List<Msg> list = new List<Msg>();
		double num = 0.0;
		double num2;
		double num3;
		string text;
		switch (Mode)
		{
		case OriginMode.SouthWestCorner:
			CheckRound(RoundTo, allowZero: false);
			num2 = Math.Floor(aoi.XMin / RoundTo) * RoundTo;
			num3 = Math.Floor(aoi.YMin / RoundTo) * RoundTo;
			text = Bi.T($"south-west corner of the area rounded down to {RoundTo.ToString("0", CultureInfo.InvariantCulture)} m = ({Fmt(num2)}, {Fmt(num3)})", $"angle sud-ouest de la zone arrondi vers le bas à {RoundTo.ToString("0", CultureInfo.InvariantCulture)} m = ({Fmt(num2)}, {Fmt(num3)})");
			break;
		case OriginMode.AoiCenter:
			CheckRound(RoundTo, allowZero: true);
			num2 = (aoi.XMin + aoi.XMax) / 2.0;
			num3 = (aoi.YMin + aoi.YMax) / 2.0;
			if (RoundTo > 0.0)
			{
				num2 = Math.Round(num2 / RoundTo, MidpointRounding.AwayFromZero) * RoundTo;
				num3 = Math.Round(num3 / RoundTo, MidpointRounding.AwayFromZero) * RoundTo;
			}
			text = Bi.T($"centre of the area{((RoundTo > 0.0) ? (" rounded to " + RoundTo.ToString("0", CultureInfo.InvariantCulture) + " m") : "")} = ({Fmt(num2)}, {Fmt(num3)})", $"centre de la zone{((RoundTo > 0.0) ? (" arrondi à " + RoundTo.ToString("0", CultureInfo.InvariantCulture) + " m") : "")} = ({Fmt(num2)}, {Fmt(num3)})");
			break;
		case OriginMode.PickedPoint:
			CheckFinite(X, Y, 0.0, "picked point");
			num2 = X;
			num3 = Y;
			text = Bi.T($"picked point ({Fmt(num2)}, {Fmt(num3)})", $"point choisi ({Fmt(num2)}, {Fmt(num3)})");
			break;
		case OriginMode.Custom:
			CheckFinite(X, Y, Z, "custom origin");
			num2 = X;
			num3 = Y;
			num = Z;
			text = Bi.T($"custom origin ({Fmt(num2)}, {Fmt(num3)}, {Fmt(num)})", $"origine libre ({Fmt(num2)}, {Fmt(num3)}, {Fmt(num)})");
			break;
		case OriginMode.Lambert93Raw:
			num2 = 0.0;
			num3 = 0.0;
			text = Bi.T("coordinates of the model's coordinate system kept raw (origin 0, 0)", "coordonnées du système de coordonnées du modèle gardées brutes (origine 0, 0)");
			list.Add(GeodesyMessages.W340(Math.Max(Math.Abs(aoi.XMin), Math.Abs(aoi.XMax)), Math.Max(Math.Abs(aoi.YMin), Math.Abs(aoi.YMax))));
			break;
		default:
			throw new TerraException(GeodesyMessages.E340("unknown origin mode " + Mode));
		}
		double num4 = 0.0;
		(double, double)[] array = new(double, double)[4]
		{
			(aoi.XMin, aoi.YMin),
			(aoi.XMin, aoi.YMax),
			(aoi.XMax, aoi.YMin),
			(aoi.XMax, aoi.YMax)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(double, double) tuple = array[i];
			double item = tuple.Item1;
			double item2 = tuple.Item2;
			num4 = Math.Max(num4, Math.Sqrt((item - num2) * (item - num2) + (item2 - num3) * (item2 - num3)));
		}
		if (num4 > FarDistance && Mode != OriginMode.Lambert93Raw)
		{
			list.Add(Messages.W305(num4 / 1000.0));
			list.Add(GeodesyMessages.W341(num4, text));
		}
		else if (num4 > FarDistance)
		{
			list.Add(Messages.W305(num4 / 1000.0));
		}
		list.Add(GeodesyMessages.I340(text));
		return new OriginResult(template with
		{
			OriginX = num2,
			OriginY = num3,
			ZOffset = template.ZOffset - num
		}, list, text);
	}

	private static string Fmt(double v)
	{
		return v.ToString("0.###", CultureInfo.InvariantCulture);
	}

	private static void CheckRound(double r, bool allowZero)
	{
		if (!(r == 0.0 && allowZero) && !AllowedRounding.Contains(r))
		{
			throw new TerraException(GeodesyMessages.E340($"rounding {r.ToString(CultureInfo.InvariantCulture)} m (allowed: 1, 10, 100, 1000{(allowZero ? ", or 0 for none" : "")})"));
		}
	}

	private static void CheckFinite(double x, double y, double z, string what)
	{
		if (!Compat.IsFinite(x) || !Compat.IsFinite(y) || !Compat.IsFinite(z))
		{
			throw new TerraException(GeodesyMessages.E340(what + " has a non-finite coordinate"));
		}
	}
}
