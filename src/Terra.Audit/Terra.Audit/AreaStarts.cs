using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Audit;

public static class AreaStarts
{
	public const long MaxDefaultNodes = 4000000L;

	public static AreaStart For(IReadOnlyList<TileInfo> tiles)
	{
		List<TileInfo> list = tiles.Where((TileInfo t) => AreaFit.Footprint(t).HasValue).ToList();
		if (list.Count == 0)
		{
			return new AreaStart(null, NeedsSite: false, 0, 0L, 0.0);
		}
		double num = 0.0;
		foreach (TileInfo item in list)
		{
			num += (double)item.Grid.Cols * item.Grid.Step * ((double)item.Grid.Rows * item.Grid.Step);
		}
		DataRect value = AreaFit.DataBounds(list).Value;
		double step = list[0].Grid.Step;
		long nodes = (long)(Math.Round(value.Width / step) + 1.0) * (long)(Math.Round(value.Height / step) + 1.0);
		double squareKm = num / 1000000.0;
		if (list.Count == 1 && list[0].Grid.NodeCount <= 4000000)
		{
			return new AreaStart(AreaFit.DefaultArea(list), NeedsSite: false, 1, nodes, squareKm);
		}
		return new AreaStart(null, NeedsSite: true, list.Count, nodes, squareKm);
	}

	public static bool IsWholeData(Aoi? area, IReadOnlyList<TileInfo> tiles)
	{
		if (area == null)
		{
			return false;
		}
		List<TileInfo> list = tiles.Where((TileInfo t) => AreaFit.Footprint(t).HasValue).ToList();
		if (list.Count < 2)
		{
			return false;
		}
		DataRect value = AreaFit.DataBounds(list).Value;
		double step = list[0].Grid.Step;
		if (area.XMin <= value.X0 + step && area.XMax >= value.X1 - step && area.YMin <= value.Y0 + step)
		{
			return area.YMax >= value.Y1 - step;
		}
		return false;
	}

	public static string CoverText(double squareKm, bool french)
	{
		if (squareKm < 0.995)
		{
			double num = Math.Max(1.0, Math.Round(squareKm * 100.0));
			return N(num, "0") + ((!french) ? ((num == 1.0) ? " hectare" : " hectares") : ((num == 1.0) ? " hectare" : " hectares"));
		}
		double num2 = ((squareKm >= 9.5) ? Math.Round(squareKm, 0, MidpointRounding.AwayFromZero) : Math.Round(squareKm, 1, MidpointRounding.AwayFromZero));
		bool flag = Math.Abs(num2 - 1.0) < 1E-09;
		return N(num2, (num2 == Math.Floor(num2)) ? "0" : "0.#") + ((!french) ? (flag ? " square kilometre" : " square kilometres") : (flag ? " kilomètre carré" : " kilomètres carrés"));
		string N(double v, string f)
		{
			string text = v.ToString(f, CultureInfo.InvariantCulture);
			if (!french)
			{
				return text;
			}
			return text.Replace('.', ',');
		}
	}

	public static string ChooseSiteText(double squareKm, bool french)
	{
		if (!french)
		{
			return "Your data covers " + CoverText(squareKm, french: false) + ". Choose your site: select an outline in Rhino, draw on the map, or use one whole tile.";
		}
		return "Vos données couvrent " + CoverText(squareKm, french: true) + ". Choisissez votre site : sélectionnez un contour dans Rhino, dessinez sur la carte ou utilisez une dalle entière.";
	}
}
