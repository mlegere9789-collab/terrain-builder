using System;
using Terra.Core;
using System.Globalization;
using System.Text;

namespace Terra.AnyPlace;

/// <summary>Open Location Code ("plus code") encoder and decoder (open-source specification, Apache 2.0).</summary>
public static class PlusCode
{
	public const string Alphabet = "23456789CFGHJMPQRVWX";

	private const char Separator = '+';

	private const char Padding = '0';

	private const int SeparatorPosition = 8;

	private const int PairCodeLength = 10;

	private const int GridColumns = 4;

	private const int GridRows = 5;

	public static bool IsValidShape(string code)
	{
		if (string.IsNullOrEmpty(code))
		{
			return false;
		}
		code = code.Trim().ToUpperInvariant();
		int sep = code.IndexOf(Separator);
		if (sep < 0 || sep != code.LastIndexOf(Separator) || sep > SeparatorPosition || sep % 2 == 1)
		{
			return false;
		}
		if (code.Length - sep - 1 == 1)
		{
			return false;
		}
		int pad = code.IndexOf(Padding);
		if (pad >= 0)
		{
			if (sep < SeparatorPosition || pad == 0 || code.Length - 1 != sep)
			{
				return false;
			}
			string pads = code.Substring(pad, sep - pad);
			if (pads.Length % 2 == 1 || pads.Replace("0", "").Length > 0)
			{
				return false;
			}
		}
		foreach (char c in code)
		{
			if (c != Separator && c != Padding && Alphabet.IndexOf(c) < 0)
			{
				return false;
			}
		}
		return true;
	}

	public static bool IsFull(string code)
	{
		return IsValidShape(code) && code.Trim().IndexOf(Separator) == SeparatorPosition;
	}

	public static bool IsShort(string code)
	{
		return IsValidShape(code) && code.Trim().IndexOf(Separator) < SeparatorPosition;
	}

	public static string Encode(double lat, double lon, int length = 10)
	{
		if (length < 2 || (length < PairCodeLength && length % 2 == 1) || length > 15)
		{
			throw new ArgumentOutOfRangeException(nameof(length), "A plus code has 2, 4, 6, 8, 10, 11, 12, 13, 14 or 15 digits.");
		}
		lat = Num.Clamp(lat, -90.0, 90.0);
		lon = Num.WrapLon(lon);
		// integer arithmetic as the specification: 8000 x 5^5 latitude steps, 8000 x 4^5 longitude steps per degree
		long latVal = (long)Math.Floor((lat + 90.0) * 2.5e7 + 1e-6);
		long lonVal = (long)Math.Floor((lon + 180.0) * 8.192e6 + 1e-6);
		if (latVal >= 180L * 25000000L)
		{
			latVal = 180L * 25000000L - 1;
		}
		StringBuilder sb = new StringBuilder();
		// grid digits (positions 11..15): 5 steps of 4 x 5
		StringBuilder grid = new StringBuilder();
		for (int i = 0; i < 5; i++)
		{
			int latDigit = (int)(latVal % GridRows);
			int lonDigit = (int)(lonVal % GridColumns);
			grid.Insert(0, Alphabet[latDigit * GridColumns + lonDigit]);
			latVal /= GridRows;
			lonVal /= GridColumns;
		}
		StringBuilder pairs = new StringBuilder();
		for (int i = 0; i < 5; i++)
		{
			pairs.Insert(0, Alphabet[(int)(lonVal % 20)]);
			pairs.Insert(0, Alphabet[(int)(latVal % 20)]);
			latVal /= 20;
			lonVal /= 20;
		}
		sb.Append(pairs.ToString());
		sb.Append(grid.ToString());
		string full = sb.ToString();
		if (length <= PairCodeLength)
		{
			string head = full.Substring(0, length);
			if (length < SeparatorPosition)
			{
				return head + new string(Padding, SeparatorPosition - length) + Separator;
			}
			return head.Substring(0, SeparatorPosition) + Separator + head.Substring(SeparatorPosition);
		}
		return full.Substring(0, SeparatorPosition) + Separator + full.Substring(SeparatorPosition, length - SeparatorPosition);
	}

	/// <summary>Decodes a FULL code to its centre and half-size (degrees).</summary>
	public static (double Lat, double Lon, double LatHeight, double LonWidth) Decode(string code)
	{
		if (!IsFull(code))
		{
			throw new FormatException(Bi.T("not a full plus code", "ce n'est pas un code plus complet"));
		}
		string digits = code.Trim().ToUpperInvariant().Replace("+", "").Replace("0", "");
		if (digits.Length > 15)
		{
			digits = digits.Substring(0, 15);
		}
		double latLo = -90.0;
		double lonLo = -180.0;
		double latRes = 20.0;
		double lonRes = 20.0;
		int n = Math.Min(digits.Length, PairCodeLength);
		for (int i = 0; i < n; i += 2)
		{
			latRes = i == 0 ? 20.0 : latRes / 20.0;
			lonRes = i == 0 ? 20.0 : lonRes / 20.0;
			latLo += Alphabet.IndexOf(digits[i]) * latRes;
			lonLo += Alphabet.IndexOf(digits[i + 1]) * lonRes;
		}
		double latSize = latRes;
		double lonSize = lonRes;
		for (int i = PairCodeLength; i < digits.Length; i++)
		{
			int idx = Alphabet.IndexOf(digits[i]);
			latSize /= GridRows;
			lonSize /= GridColumns;
			latLo += (idx / GridColumns) * latSize;
			lonLo += (idx % GridColumns) * lonSize;
		}
		return (latLo + latSize / 2.0, lonLo + lonSize / 2.0, latSize, lonSize);
	}

	/// <summary>Turns a short code into a full one using a reference position near it (within about 0.5 code squares).</summary>
	public static string RecoverNearest(string shortCode, double refLat, double refLon)
	{
		if (!IsShort(shortCode))
		{
			throw new FormatException(Bi.T("not a short plus code", "ce n'est pas un code plus court"));
		}
		string code = shortCode.Trim().ToUpperInvariant();
		int missing = SeparatorPosition - code.IndexOf(Separator);
		string refCode = Encode(refLat, refLon, 10);
		string prefix = refCode.Substring(0, missing);
		string full = prefix + code;
		(double lat, double lon, double h, double w) = Decode(full);
		double areaToEdge = 20.0 / Math.Pow(20.0, (missing - 2) / 2) / 2.0;
		double latDiff = lat - refLat;
		if (latDiff > areaToEdge)
		{
			lat -= areaToEdge * 2.0;
		}
		else if (latDiff < -areaToEdge)
		{
			lat += areaToEdge * 2.0;
		}
		double lonDiff = lon - refLon;
		if (lonDiff > areaToEdge)
		{
			lon -= areaToEdge * 2.0;
		}
		else if (lonDiff < -areaToEdge)
		{
			lon += areaToEdge * 2.0;
		}
		lat = Num.Clamp(lat, -90.0 + 1e-9, 90.0 - 1e-9);
		return Encode(lat, Num.WrapLon(lon), full.Replace("+", "").Length);
	}
}
