using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>Finds the tiles of a provider that cover an area. Names that can be computed (grids, degree tiles, map tiles, web coverage requests) need no internet.</summary>
public static class TileSelector
{
	public static async Task<TileSelection> SelectAsync(Provider p, GeoBox area, SelectionContext ctx, CancellationToken ct = default(CancellationToken), ProviderKind kind = ProviderKind.None)
	{
		if (p == null)
		{
			throw new ArgumentNullException(nameof(p));
		}
		if (ctx == null)
		{
			throw new ArgumentNullException(nameof(ctx));
		}
		ProviderKind k = kind != ProviderKind.None ? kind : FirstKind(p);
		List<Msg> warnings = new List<Msg>();
		if (!p.Coverage.Intersects(area))
		{
			warnings.Add(AnyPlaceMessages.E1043(KindWord(k), "outside the coverage of " + p.Name));
			return new TileSelection(p, area, new TileRef[0], warnings, 0, false);
		}
		if (p.Licence.Length > 0 && (p.KeyRequired || NeedsAttention(p)))
		{
			warnings.Add(AnyPlaceMessages.W1049(p.Name, p.Licence));
		}
		Fetcher f = new Fetcher(ctx);
		try
		{
			switch (p.AccessKind)
			{
			case AccessKind.Grid:
				return GridSelectors.Grid(p, area, k, warnings);
			case AccessKind.DegreeGrid:
				return GridSelectors.DegreeGrid(p, area, k, warnings);
			case AccessKind.Xyz:
				return GridSelectors.Xyz(p, area, k, warnings);
			case AccessKind.Wcs:
				return CoverageSelectors.Wcs(p, area, k, warnings, ctx);
			case AccessKind.BoxRequest:
				return CoverageSelectors.BoxRequest(p, area, k, warnings, ctx);
			case AccessKind.Portal:
				return new TileSelection(p, area, new TileRef[0], warnings, 0, false, p.Homepage, p.KeyRequired);
			case AccessKind.Stac:
				return await StacSelector.SelectAsync(p, area, k, warnings, f, ct).ConfigureAwait(false);
			case AccessKind.StaticStac:
				return await StacSelector.SelectStaticAsync(p, area, k, warnings, f, ct).ConfigureAwait(false);
			case AccessKind.Tnm:
				return await IndexSelectors.TnmAsync(p, area, k, warnings, f, ct).ConfigureAwait(false);
			case AccessKind.Index:
				return await IndexSelectors.IndexAsync(p, area, k, warnings, f, ct).ConfigureAwait(false);
			default:
				return new TileSelection(p, area, new TileRef[0], warnings, 0, false, p.Homepage);
			}
		}
		catch (RequestCapException)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "stopped after " + ctx.MaxRequests.ToString(CultureInfo.InvariantCulture) + " requests; choose a smaller area"));
			return new TileSelection(p, area, new TileRef[0], warnings, f.Requests, true);
		}
	}

	private static bool NeedsAttention(Provider p)
	{
		string l = p.Licence.ToLowerInvariant();
		return l.Contains("share") || l.Contains("-sa") || l.Contains("non-commercial") || l.Contains("odbl");
	}

	internal static ProviderKind FirstKind(Provider p)
	{
		ProviderKind f = p.KindFlags;
		foreach (ProviderKind k in new[] { ProviderKind.Lidar, ProviderKind.Dem, ProviderKind.Imagery, ProviderKind.Buildings })
		{
			if ((f & k) != ProviderKind.None)
			{
				return k;
			}
		}
		return ProviderKind.None;
	}

	internal static string KindWord(ProviderKind k)
	{
		switch (k)
		{
		case ProviderKind.Lidar:
			return "LiDAR";
		case ProviderKind.Dem:
			return "elevation";
		case ProviderKind.Imagery:
			return "imagery";
		case ProviderKind.Buildings:
			return "buildings";
		default:
			return "data";
		}
	}

	internal static string Format(double v, string fmt)
	{
		return v.ToString(fmt, CultureInfo.InvariantCulture);
	}

	/// <summary>Replaces {name} and {name:format} tokens with values; unknown tokens are left as they are.</summary>
	internal static string Expand(string template, IDictionary<string, double> numbers, IDictionary<string, string> texts)
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		int i = 0;
		while (i < template.Length)
		{
			char c = template[i];
			if (c != '{')
			{
				sb.Append(c);
				i++;
				continue;
			}
			int end = template.IndexOf('}', i);
			if (end < 0)
			{
				sb.Append(template.Substring(i));
				break;
			}
			string tok = template.Substring(i + 1, end - i - 1);
			string name = tok;
			string fmt = "";
			int colon = tok.IndexOf(':');
			if (colon >= 0)
			{
				name = tok.Substring(0, colon);
				fmt = tok.Substring(colon + 1);
			}
			double d;
			string t;
			if (texts != null && texts.TryGetValue(name, out t))
			{
				sb.Append(t);
			}
			else if (numbers != null && numbers.TryGetValue(name, out d))
			{
				sb.Append(fmt.Length > 0 ? d.ToString(fmt, CultureInfo.InvariantCulture) : d.ToString("0.###############", CultureInfo.InvariantCulture));
			}
			else
			{
				sb.Append('{').Append(tok).Append('}');
			}
			i = end + 1;
		}
		return sb.ToString();
	}
}
