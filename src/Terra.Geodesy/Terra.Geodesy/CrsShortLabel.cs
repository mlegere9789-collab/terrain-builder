using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Terra.Geodesy;

/// <summary>
/// A short, neutral text that names a coordinate system for a label (the text engraved on the base of a printed model, report lines): the registry code when there is one
/// ("EPSG:32735", "EPSG:26986", "EPSG:4326"), the name of a custom system when it is short, else "custom CRS". It never names a country and never assumes one.
/// </summary>
public static class CrsShortLabel
{
	/// <summary>The longest text returned (the base of a small print has little room).</summary>
	public const int MaxLength = 28;

	/// <summary>What is returned for a system that has neither a registry code nor a short name.</summary>
	public const string Custom = "custom CRS";

	private static readonly Regex Code = new Regex("^([A-Za-z][A-Za-z0-9-]{1,9}):(\\d{1,7})$", RegexOptions.CultureInvariant);

	public readonly struct Info
	{
		/// <summary>The short text; empty when the job names no coordinate system.</summary>
		public string Text { get; }

		/// <summary>The coordinates are angles (longitude, latitude), not metres.</summary>
		public bool Geographic { get; }

		public Info(string text, bool geographic)
		{
			Text = text;
			Geographic = geographic;
		}
	}

	public static Info Of(string? id)
	{
		string text = (id ?? "").Trim();
		if (text.EndsWith(LengthUnits.MetreSuffix, StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(0, text.Length - LengthUnits.MetreSuffix.Length).Trim();
		}
		if (text.Length == 0)
		{
			return new Info("", geographic: false);
		}
		ICrs crs = ModelCrs.TryResolve(text);
		ICrs horizontal = (crs is CompoundCrs compound) ? compound.Horizontal : crs;
		bool geographic = horizontal is GeographicCrs;
		int plus = text.IndexOf('+');
		string head = (plus > 0 && text.IndexOf("+proj", StringComparison.OrdinalIgnoreCase) < 0) ? text.Substring(0, plus).Trim() : text;
		if (Code.IsMatch(head))
		{
			return new Info(Normal(head), geographic);
		}
		if (horizontal != null)
		{
			string idText = (horizontal.Id ?? "").Trim();
			if (Code.IsMatch(idText))
			{
				return new Info(Normal(idText), geographic);
			}
			string name = (horizontal.Name ?? "").Trim();
			if (name.Length > 0 && name.Length <= MaxLength)
			{
				return new Info(name, geographic);
			}
			return new Info(Custom, geographic);
		}
		bool plain = head.Length <= MaxLength && head.IndexOfAny(new[] { '[', ']', '(', ')', '{', '}', '=', '+', '"', '\n', '\r' }) < 0;
		return new Info(plain ? head : Custom, geographic: false);
	}

	private static string Normal(string code)
	{
		Match m = Code.Match(code);
		return m.Groups[1].Value.ToUpperInvariant() + ":" + m.Groups[2].Value;
	}

	/// <summary>The model coordinates of a point as engraved: easting and northing for a map projection, longitude and latitude for angles.</summary>
	public static string Coordinates(Info crs, double x, double y)
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		string core = crs.Geographic
			? "lon " + x.ToString("F5", inv) + " lat " + y.ToString("F5", inv)
			: "E " + x.ToString("F2", inv) + " N " + y.ToString("F2", inv);
		return crs.Text.Length == 0 ? core : core + " " + crs.Text;
	}
}
