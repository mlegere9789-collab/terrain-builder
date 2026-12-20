using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class PanelModel
{
	public const string HashKey = "Terra.GeometryHash";

	public const int HashLength = 12;

	public const string Dash = "-";

	public static PanelSummary Empty => new PanelSummary(HasTerrain: false, "", "", "-", "-", "-", PanelBadge.None, Word(PanelBadge.None), Color(PanelBadge.None), "-", 0, 0.0, 0);

	public static PanelBadge BadgeOf(string? status)
	{
		string text = (status ?? "").Trim();
		if (text.StartsWith("VERIFIED", StringComparison.OrdinalIgnoreCase))
		{
			return PanelBadge.Verified;
		}
		if (text.StartsWith("FAILED", StringComparison.OrdinalIgnoreCase))
		{
			return PanelBadge.Failed;
		}
		return PanelBadge.Unverified;
	}

	public static PanelBadge Worst(IEnumerable<PanelBadge> badges)
	{
		PanelBadge panelBadge = PanelBadge.None;
		using IEnumerator<PanelBadge> enumerator = badges.GetEnumerator();
		while (enumerator.MoveNext())
		{
			switch (enumerator.Current)
			{
			case PanelBadge.Failed:
				return PanelBadge.Failed;
			case PanelBadge.Unverified:
				panelBadge = PanelBadge.Unverified;
				break;
			case PanelBadge.Verified:
				if (panelBadge == PanelBadge.None)
				{
					panelBadge = PanelBadge.Verified;
				}
				break;
			}
		}
		return panelBadge;
	}

	public static string Word(PanelBadge b)
	{
		return b switch
		{
			PanelBadge.Verified => Localization.T("panel.badge.verified"), 
			PanelBadge.Failed => Localization.T("panel.badge.failed"), 
			PanelBadge.Unverified => Localization.T("panel.badge.unverified"), 
			_ => Localization.T("panel.badge.none"), 
		};
	}

	public static int Color(PanelBadge b)
	{
		return b switch
		{
			PanelBadge.Verified => Accessibility.Palette.Pass, 
			PanelBadge.Failed => Accessibility.Palette.Block, 
			PanelBadge.Unverified => Accessibility.Palette.Warn, 
			_ => Accessibility.Palette.HintText, 
		};
	}

	public static string ShortHash(string? hash, int length = 12)
	{
		string text = (hash ?? "").Trim();
		if (text.Length != 0)
		{
			if (text.Length > length)
			{
				return text.Substring(0, length);
			}
			return text;
		}
		return "-";
	}

	public static double AoiAreaM2(Aoi? a)
	{
		if (a == null)
		{
			return 0.0;
		}
		switch (a.Shape)
		{
		case AoiShape.Circle:
			return Math.PI * a.Radius * a.Radius;
		case AoiShape.Polygon:
		{
			double[] polygonXY = a.PolygonXY;
			if (polygonXY == null || polygonXY.Length < 6)
			{
				return 0.0;
			}
			int num = polygonXY.Length / 2;
			double num2 = 0.0;
			for (int i = 0; i < num; i++)
			{
				int num3 = (i + 1) % num;
				num2 += polygonXY[2 * i] * polygonXY[2 * num3 + 1] - polygonXY[2 * num3] * polygonXY[2 * i + 1];
			}
			return Math.Abs(num2) / 2.0;
		}
		default:
			return Math.Abs((a.XMax - a.XMin) * (a.YMax - a.YMin));
		}
	}

	public static string AreaText(double m2)
	{
		if (!(m2 > 0.0) || !Compat.IsFinite(m2))
		{
			return "-";
		}
		if (!(m2 >= 1000000.0))
		{
			return m2.ToString("N0", CultureInfo.InvariantCulture) + " m²";
		}
		return (m2 / 1000000.0).ToString("0.000", CultureInfo.InvariantCulture) + " km²";
	}

	public static string FacesText(int faces)
	{
		if (faces <= 0)
		{
			return "-";
		}
		return faces.ToString("N0", CultureInfo.InvariantCulture);
	}

	public static string Stored(string? v)
	{
		string text = (v ?? "").Trim();
		if (text.Length != 0 && !string.Equals(text, "unknown", StringComparison.OrdinalIgnoreCase))
		{
			return text;
		}
		return "-";
	}

	public static string ExaggerationText(string? stored)
	{
		string text = Stored(stored);
		if (text == "-")
		{
			return text;
		}
		if (!Compat.TryParseDouble(text.AsSpan(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !Compat.IsFinite(result))
		{
			return text;
		}
		return ExaggerationStamp.Format(result);
	}

	public static string ErrorText(string? stored)
	{
		string text = Stored(stored);
		if (text == "-")
		{
			return text;
		}
		if (!Compat.TryParseDouble(text.AsSpan(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !Compat.IsFinite(result))
		{
			return text;
		}
		return result.ToString("0.####", CultureInfo.InvariantCulture) + " m";
	}

	public static PanelSummary Build(IReadOnlyDictionary<string, string> stamp, IReadOnlyList<PanelPart> parts, Aoi? aoi)
	{
		IReadOnlyDictionary<string, string> stamp2 = stamp;
		if (parts.Count == 0)
		{
			return Empty;
		}
		PanelBadge panelBadge = Worst(parts.Select((PanelPart p) => BadgeOf(p.Status)));
		string text = ((parts[0].Name.Length > 0) ? parts[0].Name : Stored(Get("Terra.JobId")));
		if (parts.Count > 1)
		{
			text = text + " (+" + (parts.Count - 1).ToString(CultureInfo.InvariantCulture) + ")";
		}
		return new PanelSummary(HasTerrain: true, Get("Terra.JobId"), text, Stored(Get("Terra.Mode")), ErrorText(Get("Terra.MaxError")), ExaggerationText(Get("Terra.Exaggeration")), panelBadge, Word(panelBadge), Color(panelBadge), (parts.Count == 1) ? ShortHash(parts[0].Hash) : (ShortHash(parts[0].Hash) + "..."), parts.Sum((PanelPart p) => p.Faces), AoiAreaM2(aoi), parts.Count);
		string Get(string k)
		{
			if (!stamp2.TryGetValue(k, out string value))
			{
				return "";
			}
			return value;
		}
	}

	public static IReadOnlyList<(string Label, string Value)> Rows(PanelSummary s)
	{
		return new(string, string)[7]
		{
			(Localization.T("panel.row.name"), s.HasTerrain ? s.Name : "-"),
			(Localization.T("panel.row.mode"), s.Mode),
			(Localization.T("panel.row.error"), s.MaxError),
			(Localization.T("panel.row.exag"), s.Exaggeration),
			(Localization.T("panel.row.hash"), s.HashShort),
			(Localization.T("panel.row.faces"), FacesText(s.Faces)),
			(Localization.T("panel.row.area"), AreaText(s.AreaM2))
		};
	}

	public static string OneLine(PanelSummary s)
	{
		if (!s.HasTerrain)
		{
			return Localization.T("panel.none");
		}
		return s.BadgeWord + " - " + string.Join(", ", from r in Rows(s)
			select r.Label + " " + r.Value);
	}
}
