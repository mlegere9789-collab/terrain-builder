using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Mosaic;

public sealed record TileMeta(DateTime? Edition, long? Points)
{
	public static TileMeta From(IReadOnlyDictionary<string, string> sidecar)
	{
		DateTime? edition = null;
		long? points = null;
		foreach (KeyValuePair<string, string> item in sidecar.OrderBy<KeyValuePair<string, string>, string>((KeyValuePair<string, string> k) => k.Key, StringComparer.Ordinal))
		{
			string text = item.Key.ToLowerInvariant();
			if (!edition.HasValue && text.Contains("edition") && TryDate(item.Value, out var d))
			{
				edition = d;
			}
			if (!points.HasValue && text.Contains("points") && long.TryParse(item.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				points = result;
			}
		}
		return new TileMeta(edition, points);
	}

	private static bool TryDate(string s, out DateTime d)
	{
		s = s.Trim();
		string[] formats = new string[5] { "yyyy-MM-dd", "yyyyMMdd", "dd/MM/yyyy", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ssZ" };
		return DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d);
	}
}
