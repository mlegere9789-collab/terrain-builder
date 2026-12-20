using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Terra.Core;

namespace Terra.Env;

/// <summary>Numbers and units as the report prints them. Independent of the computer's culture: a French report uses the decimal comma, an English one the point, whatever the settings of Windows are.</summary>
public sealed class EnvFormat
{
	public bool French { get; }

	public EnvUnits Units { get; }

	public EnvFormat(bool french, EnvUnits units)
	{
		French = french;
		Units = units;
	}

	public const string Dash = "\u2013";

	public string N(double v, int decimals)
	{
		if (double.IsNaN(v) || double.IsInfinity(v))
		{
			return Dash;
		}
		double r = Math.Round(v, decimals, MidpointRounding.AwayFromZero);
		if (r == 0.0)
		{
			r = 0.0;
		}
		string s = r.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
		return French ? s.Replace('.', ',') : s;
	}

	public string Temp(double c, int decimals = 1)
	{
		if (double.IsNaN(c))
		{
			return Dash;
		}
		return Units == EnvUnits.Imperial ? N(c * 9.0 / 5.0 + 32.0, decimals) + " \u00B0F" : N(c, decimals) + " \u00B0C";
	}

	public string Precip(double mm, int decimals = 0)
	{
		if (double.IsNaN(mm))
		{
			return Dash;
		}
		return Units == EnvUnits.Imperial ? N(mm / 25.4, decimals == 0 ? 1 : decimals + 1) + " in" : N(mm, decimals) + " mm";
	}

	public string Speed(double ms, int decimals = 0)
	{
		if (double.IsNaN(ms))
		{
			return Dash;
		}
		return Units == EnvUnits.Imperial ? N(ms * 2.2369362921, decimals) + " mph" : N(ms * 3.6, decimals) + " km/h";
	}

	public string Length(double m, int decimals = 0)
	{
		if (double.IsNaN(m))
		{
			return Dash;
		}
		return Units == EnvUnits.Imperial ? N(m / 0.3048, decimals) + " ft" : N(m, decimals) + " m";
	}

	public string Pct(double v, int decimals = 0)
	{
		return double.IsNaN(v) ? Dash : N(v, decimals) + " %";
	}

	public string DegreeDays(double cDays)
	{
		if (double.IsNaN(cDays))
		{
			return Dash;
		}
		return Units == EnvUnits.Imperial ? N(cDays * 1.8, 0) + " \u00B0F\u00B7d" : N(cDays, 0) + " \u00B0C\u00B7d";
	}

	public string Pressure(double hpa)
	{
		return double.IsNaN(hpa) ? Dash : N(hpa, 0) + " hPa";
	}

	public string Latitude(double lat)
	{
		return N(Math.Abs(lat), 4) + "\u00B0 " + (lat < 0 ? "S" : "N");
	}

	public string Longitude(double lon)
	{
		return N(Math.Abs(lon), 4) + "\u00B0 " + (lon < 0 ? (French ? "O" : "W") : "E");
	}

	public string Hours(double h)
	{
		if (double.IsNaN(h))
		{
			return Dash;
		}
		int totalMin = (int)Math.Round(h * 60.0, MidpointRounding.AwayFromZero);
		return (totalMin / 60).ToString(CultureInfo.InvariantCulture) + " h " + (totalMin % 60).ToString("00", CultureInfo.InvariantCulture) + " min";
	}

	public string Count(double v)
	{
		return double.IsNaN(v) ? Dash : N(v, v < 10.0 ? 1 : 0);
	}

	public string T(string key)
	{
		return EnvText.T(key, French);
	}

	public string F(string key, params object[] args)
	{
		return EnvText.F(key, French, args);
	}

	public static readonly string[] CardinalEn = { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };

	public static readonly string[] CardinalFr = { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSO", "SO", "OSO", "O", "ONO", "NO", "NNO" };

	public string Sector(int i)
	{
		return (French ? CardinalFr : CardinalEn)[((i % 16) + 16) % 16];
	}

	public string MonthShort(int month)
	{
		return EnvText.T("env.month." + month.ToString(CultureInfo.InvariantCulture), French);
	}
}
