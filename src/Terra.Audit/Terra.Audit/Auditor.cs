using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Geodesy;
using Terra.Mosaic;
using Terra.Surface;

namespace Terra.Audit;

public static class Auditor
{
	private static string F(double v, int d = 3)
	{
		return v.ToString("F" + d, FrFormat.RunCulture);
	}

	public static AuditReport Run(IReadOnlyList<TileInfo> tiles, MosaicSource? mosaic, AuditOptions opt)
	{
		AuditOptions opt2 = opt;
		List<AuditItem> items = new List<AuditItem>();
		List<TileInfo> ok = tiles.Where((TileInfo t) => t.LoadError == null).ToList();
		foreach (TileInfo tile in tiles)
		{
			if (tile.LoadError != null)
			{
				Add("A-01", "File integrity: " + tile.Name, "BLOCK", tile.LoadError.Text, tile.LoadError);
			}
		}
		if (ok.Count == tiles.Count)
		{
			Add("A-01", "File integrity", "PASS", Bi.T($"{tiles.Count} files: headers valid, strip/tile tables inside file length, dimensions plausible", Terra.Core.FrFormat.Invariant($"{tiles.Count} fichiers : en-têtes valides, tables de bandes ou de tuiles dans la longueur du fichier, dimensions plausibles")));
		}
		if (ok.Count == 0)
		{
			return new AuditReport(items, tiles, null, null, SeamRatioOk: true, "");
		}
		foreach (TileInfo item in ok)
		{
			switch (ModelCrs.Classify(item.Grid.Horizontal))
			{
			case SourceCrsStatus.Missing:
				Add("A-02", "CRS: " + item.Name, "BLOCK", Bi.T("no coordinate system in file", "aucun système de coordonnées dans le fichier"), Messages.E201(item.Name));
				break;
			case SourceCrsStatus.Unknown:
				Add("A-02", "CRS: " + item.Name, "BLOCK", Bi.T("unrecognized " + item.Grid.Horizontal + ": not in the CRS library", "système " + item.Grid.Horizontal + " non reconnu : il n'est pas dans la bibliothèque"), Messages.E201(item.Name + ": " + item.Grid.Horizontal));
				break;
			case SourceCrsStatus.NotMetric:
				Add("A-02", "CRS: " + item.Name, "BLOCK", Bi.T(ModelCrs.Describe(item.Grid.Horizontal) + " is not a plane in metres", Terra.Core.FrenchPhrases.CrsName(ModelCrs.Describe(item.Grid.Horizontal)) + " n'est pas un plan en mètres"), PolicyMessages.E207(item.Grid.Horizontal, item.Name));
				break;
			case SourceCrsStatus.KnownOther:
				Add("A-02", "CRS: " + item.Name, "INFO", Bi.T(ModelCrs.Describe(item.Grid.Horizontal) + ": known to the CRS library; basis: " + item.Header?.CrsBasis, Terra.Core.FrenchPhrases.CrsName(ModelCrs.Describe(item.Grid.Horizontal)) + " : connu de la bibliothèque ; base : " + item.Header?.CrsBasis), PolicyMessages.I1120(ModelCrs.Describe(item.Grid.Horizontal), item.Name));
				break;
			}
		}
		if (!items.Any((AuditItem i) => i.Id == "A-02"))
		{
			Add("A-02", "Embedded CRS present and recognized", "PASS", Bi.T($"{ok[0].Grid.Horizontal} on all {ok.Count} tiles; basis: {string.Join(" | ", ok.Select((TileInfo t) => t.Header?.CrsBasis ?? "").Distinct())}", Terra.Core.FrFormat.Invariant($"{ok[0].Grid.Horizontal} sur les {ok.Count} dalles ; base : {string.Join(" | ", ok.Select((TileInfo t) => t.Header?.CrsBasis ?? "").Distinct())}")));
		}
		else if (ok.Select((TileInfo t) => t.Grid.Horizontal).Distinct().Count() > 1)
		{
			Add("A-02", "Same CRS on every tile", "BLOCK", Bi.T("tiles use " + string.Join(" and ", ok.Select((TileInfo t) => t.Grid.Horizontal).Distinct()), "les dalles utilisent " + string.Join(" et ", ok.Select((TileInfo t) => t.Grid.Horizontal).Distinct())), PolicyMessages.E1210(ok.Select((TileInfo t) => t.Grid.Horizontal).Distinct().ToList()));
		}
		List<string> source = ok.Select((TileInfo t) => VerticalOf(t)).ToList();
		List<string> list = source.Where((string v) => v.Length > 0).Distinct().ToList();
		if (list.Count > 1)
		{
			Add("A-03", "Vertical datum", "BLOCK", Bi.T("mixed: ", "mélange : ") + string.Join(", ", list), Messages.E202(ok.Where((TileInfo t) => VerticalOf(t).Length > 0).Select((TileInfo t) => (VerticalOf(t), t.Name)), ModelCrs.Describe));
		}
		else if (list.Count == 0 || source.Any((string v) => v.Length == 0))
		{
			Add("A-03", "Vertical datum", "WARN", ok.Any((TileInfo t) => t.NameInfo != null) ? Bi.T("not identified on every tile; IGN69 is assumed for mainland LiDAR HD only if stated by the user", "non identifiée sur chaque dalle ; l'IGN69 n'est supposé pour le LiDAR HD métropolitain que si l'utilisateur l'indique") : Bi.T("not identified on every tile; heights are used as delivered and no vertical reference is assumed", "non identifiée sur chaque dalle ; les altitudes sont utilisées telles que livrées et aucune référence altimétrique n'est supposée"));
		}
		else
		{
			Add("A-03", "Vertical datum identified", "PASS", list[0] + Bi.T(" on all tiles (heights are used as delivered", " sur toutes les dalles (altitudes utilisées telles que livrées") + (DatumNotes.IsFrenchDatum(new DatumContext("", list[0])) ? Bi.T("; the Height settings convert to ellipsoidal heights with the shipped RAF20 / RAC23 grids, G-03)", " ; les réglages d'altitude convertissent en hauteurs ellipsoïdales avec les grilles RAF20 / RAC23 livrées, G-03)") : ")"));
		}
		List<double> list2 = ok.Select((TileInfo t) => t.Grid.Step).Distinct().ToList();
		if (list2.Count > 1)
		{
			Add("A-04", "Grid step equal across tiles", "WARN", Bi.T("steps ", "pas de ") + string.Join(Bi.T(" and ", " et "), list2.Select((double s) => F(s))) + " m", Messages.W304(list2[0], list2[1]));
		}
		else
		{
			Add("A-04", "Grid step equal across tiles", (Math.Abs(list2[0] - opt2.ExpectedStep) < 1E-09) ? "PASS" : "INFO", F(list2[0]) + Bi.T(" m on all tiles", " m sur toutes les dalles"));
		}
		double num = 0.0;
		bool flag = false;
		List<string> list3 = new List<string>();
		foreach (TileInfo item2 in ok)
		{
			double num2 = 0.0;
			if (item2.NameInfo != null)
			{
				flag = true;
				num2 = Math.Max(num2, Math.Max(Math.Abs(item2.Grid.X0 - (double)item2.NameInfo.XKm * 1000.0), Math.Abs(item2.Grid.Y0 - (double)item2.NameInfo.YKm * 1000.0)));
			}
			double[] array = item2.Sidecar?.Bbox;
			if (array != null && array.Length == 4)
			{
				flag = true;
				GridInfo grid = item2.Grid;
				double num3 = grid.X(grid.Cols - 1);
				double num4 = grid.Y(grid.Rows - 1);
				double val = Math.Max(Math.Max(Math.Abs(array[0] - grid.X0), Math.Abs(array[2] - num3)), Math.Max(Math.Abs(array[1] - num4), Math.Abs(array[3] - grid.Y0)));
				double num5 = grid.Step / 2.0;
				double val2 = Math.Max(Math.Max(Math.Abs(array[0] - (grid.X0 - num5)), Math.Abs(array[2] - (num3 + num5))), Math.Max(Math.Abs(array[1] - (num4 - num5)), Math.Abs(array[3] - (grid.Y0 + num5))));
				double val3 = Math.Max(Math.Max(Math.Abs(array[0] - grid.X0), Math.Abs(array[2] - (grid.X0 + (double)grid.Cols * grid.Step))), Math.Max(Math.Abs(array[1] - (grid.Y0 - (double)grid.Rows * grid.Step)), Math.Abs(array[3] - grid.Y0)));
				num2 = Math.Max(num2, Math.Min(val, Math.Min(val2, val3)));
			}
			num = Math.Max(num, num2);
			if (num2 > opt2.PlacementTolerance)
			{
				list3.Add(item2.Name + ": " + F(num2, 4) + " m");
			}
		}
		double? placementDeviation = (flag ? new double?(num) : null);
		if (!flag)
		{
			Add("A-05", "Placement agreement", "INFO", Bi.T("no file name or sidecar to cross-check; embedded georeference used alone", "aucun nom de fichier ni fichier annexe à recouper ; géoréférencement intégré utilisé seul"));
		}
		else if (list3.Count > 0)
		{
			Add("A-05", "Placement agreement", "BLOCK", string.Join("; ", list3), Messages.E203(num, string.Join("; ", list3)));
		}
		else
		{
			Add("A-05", "Placement agreement", "PASS", Bi.T($"embedded tags vs file name vs sidecar bounding box agree within {F(num, 6)} m (limit {F(opt2.PlacementTolerance, 4)} m)", Terra.Core.FrFormat.Invariant($"balises intégrées, nom du fichier et emprise du fichier annexe concordent à {F(num, 6)} m près (limite {F(opt2.PlacementTolerance, 4)} m)")));
		}
		foreach (TileInfo item3 in ok)
		{
			if (item3.Header != null && item3.Header.RasterType == RasterType.Unknown)
			{
				Add("A-06", "Raster type: " + item3.Name, "BLOCK", Bi.T("GTRasterType missing", "GTRasterType absent"), Messages.E204(item3.Name));
			}
		}
		if (!items.Any((AuditItem i) => i.Id == "A-06"))
		{
			Add("A-06", "Raster type", "PASS", string.Join(", ", ok.Select((TileInfo t) => (!(t.Header != null)) ? "node-registered text/raw grid" : t.Header.RasterType.ToString()).Distinct()) + Bi.T(" handled explicitly", " traité explicitement"));
		}
		GridInfo grid2 = ok[0].Grid;
		double num6 = 0.0;
		foreach (TileInfo item4 in ok)
		{
			double num7 = (item4.Grid.X0 - grid2.X0) / grid2.Dx;
			double num8 = (item4.Grid.Y0 - grid2.Y0) / grid2.Dy;
			num6 = Math.Max(num6, Math.Max(Math.Abs(num7 - Math.Round(num7)), Math.Abs(num8 - Math.Round(num8))));
		}
		if (num6 > 1E-06 && opt2.AllowResampling)
		{
			Add("A-07", "Grid alignment", "WARN", Bi.T(System.FormattableString.Invariant($"residual {num6:E2} grid steps: off-grid tiles will be resampled by the chosen policy and reported"), Terra.Core.FrFormat.Invariant($"écart résiduel {num6:E2} pas de grille : les dalles hors grille seront rééchantillonnées selon la règle choisie et signalées")), new Msg("W320", Severity.Warn, "Some tiles are off the common grid and will be resampled.", System.FormattableString.Invariant($"residual {num6:E2} steps"), "Heights at resampled nodes are interpolated, not source nodes."));
		}
		else if (num6 > 1E-06)
		{
			Add("A-07", "Grid alignment", "BLOCK", Bi.T(System.FormattableString.Invariant($"residual {num6:E2} grid steps"), Terra.Core.FrFormat.Invariant($"écart résiduel {num6:E2} pas de grille")), Messages.E205(num6));
		}
		else
		{
			Add("A-07", "Grid alignment", "PASS", Bi.T(System.FormattableString.Invariant($"all tiles on integer steps of one grid (max residual {num6:E1} steps)"), Terra.Core.FrFormat.Invariant($"toutes les dalles sont sur des pas entiers d'une même grille (écart maximal {num6:E1} pas)")));
		}
		List<TileInfo> list4 = ok.Where((TileInfo t) => t.NameInfo != null).ToList();
		object obj = opt2.AoiArea;
		if (obj == null)
		{
			double[] aoiBox = opt2.AoiBox;
			obj = ((aoiBox != null && aoiBox.Length == 4) ? Aoi.Rect(aoiBox[0], aoiBox[1], aoiBox[2], aoiBox[3]) : null);
		}
		Aoi aoi = (Aoi)obj;
		List<MissingTileInfo> list5 = MissingTileMap.Compute(ok, aoi);
		if (list4.Count > 0)
		{
			int num9 = list4.Min((TileInfo t) => t.NameInfo.XKm);
			int num10 = list4.Max((TileInfo t) => t.NameInfo.XKm);
			int num11 = list4.Min((TileInfo t) => t.NameInfo.YKm);
			int num12 = list4.Max((TileInfo t) => t.NameInfo.YKm);
			if (list5.Count == 0)
			{
				Add("A-08", "Missing tiles", "PASS", Bi.T($"{list4.Count} tiles fill the {num10 - num9 + 1} x {num12 - num11 + 1} grid", Terra.Core.FrFormat.Invariant($"{list4.Count} dalles remplissent la grille de {num10 - num9 + 1} x {num12 - num11 + 1}")));
			}
			else
			{
				double step = ok[0].Grid.Step;
				foreach (MissingTileInfo item5 in list5)
				{
					Msg m2 = Messages.W301(item5.Key);
					string value;
					if (aoi == null)
					{
						value = Bi.T("effect on the area: unknown until an area is chosen; the area will be empty wherever it overlaps this tile", "effet sur la zone : inconnu tant qu'aucune zone n'est choisie ; la zone sera vide partout où elle recouvre cette dalle");
					}
					else if (item5.TouchesAoi)
					{
						double num13 = Math.Min(100.0, 100.0 * item5.AoiOverlapFraction);
						long value2 = (long)(item5.AoiOverlapM2 / (step * step));
						value = MissingTileMap.Effect(item5, aoi) + Bi.T(System.FormattableString.Invariant($"; about {value2:N0} of its nodes ({F(num13, 1)}%) will be empty"), Terra.Core.FrFormat.Invariant($" ; environ {value2:N0} de ses nœuds ({F(num13, 1)} %) seront vides"));
						m2 = PolicyMessages.W381(item5.Key, num13);
					}
					else
					{
						value = MissingTileMap.Effect(item5, aoi);
					}
					Add("A-08", "Missing tile " + item5.Key, "WARN", Bi.T($"{list4.Count} of {(num10 - num9 + 1) * (num12 - num11 + 1)} grid positions present; {value}", Terra.Core.FrFormat.Invariant($"{list4.Count} positions de grille sur {(num10 - num9 + 1) * (num12 - num11 + 1)} présentes ; {value}")), m2);
				}
				HashSet<(int, int)> hashSet = list4.Select((TileInfo t) => (XKm: t.NameInfo.XKm, YKm: t.NameInfo.YKm)).ToHashSet();
				List<string> list6 = new List<string>();
				for (int num14 = num12; num14 >= num11; num14--)
				{
					StringBuilder stringBuilder = new StringBuilder();
					for (int j = num9; j <= num10; j++)
					{
						stringBuilder.Append(hashSet.Contains((j, num14)) ? '#' : '.');
					}
					list6.Add($"{num14}: {stringBuilder}");
				}
				Add("A-08m", "Tile map (north up, # present, . missing)", "INFO", string.Join(" | ", list6));
			}
		}
		else
		{
			Add("A-08", "Missing tiles", "INFO", Bi.T("no tile names to build a tile grid from", "aucun nom de dalle pour construire une grille de dalles"));
		}
		// a strip of missing nodes between two data tiles (a one-node gap included) is not a missing tile of the name grid: it is found from the extents of the tiles
		foreach (TileGap gap in TileGaps.Find(ok))
		{
			string axisEn = gap.Horizontal ? "east-west" : "north-south";
			string axisFr = gap.Horizontal ? "est-ouest" : "nord-sud";
			Add("A-08", "Gap between tiles " + gap.A + " | " + gap.B, "WARN", Bi.T(System.FormattableString.Invariant($"{gap.Nodes} node(s) ({F(gap.Metres, 1)} m) missing between the two tiles, {axisEn}, along {gap.SharedNodes:N0} nodes: the area there has no data"), Terra.Core.FrFormat.Invariant($"{gap.Nodes} nœud(s) ({F(gap.Metres, 1)} m) manquant(s) entre les deux dalles, {axisFr}, sur {gap.SharedNodes:N0} nœuds : la zone n'a pas de données à cet endroit")), PolicyMessages.W1212(gap.A, gap.B, gap.Nodes, gap.Metres));
		}
		long num15 = 0L;
		for (int k = 0; k < ok.Count; k++)
		{
			for (int l = k + 1; l < ok.Count; l++)
			{
				num15 += Overlap(ok[k].Grid, ok[l].Grid);
			}
		}
		Add("A-09", "Overlap or duplicate nodes", (num15 == 0L) ? "PASS" : "WARN", (num15 == 0L) ? Bi.T("no tile shares a node position", "aucune dalle ne partage de position de nœud") : Bi.T(System.FormattableString.Invariant($"{num15:N0} nodes covered by more than one tile; choose an overlap rule"), Terra.Core.FrFormat.Invariant($"{num15:N0} nœuds couverts par plus d'une dalle ; choisissez une règle de recouvrement")));
		bool? seamsExact = null;
		bool seamRatioOk = true;
		string text = "";
		if (mosaic != null)
		{
			IReadOnlyList<SeamStat> readOnlyList = mosaic.SeamStats();
			if (readOnlyList.Count > 0)
			{
				seamsExact = readOnlyList.All((SeamStat s) => s.SpacingExact);
				double num16 = (from s in readOnlyList
					where !s.Vertical && s.Pairs > 0
					select s.SeamMeanAbs).DefaultIfEmpty(double.NaN).Average();
				double num17 = (from s in readOnlyList
					where !s.Vertical && s.Pairs > 0
					select s.InteriorMeanAbs).DefaultIfEmpty(double.NaN).Average();
				double num18 = (from s in readOnlyList
					where s.Vertical && s.Pairs > 0
					select s.SeamMeanAbs).DefaultIfEmpty(double.NaN).Average();
				double num19 = (from s in readOnlyList
					where s.Vertical && s.Pairs > 0
					select s.InteriorMeanAbs).DefaultIfEmpty(double.NaN).Average();
				text = Bi.T($"{((readOnlyList.Sum((SeamStat q) => q.Pairs) < 2000) ? "few samples (all of them are used, the ratio limits are widened; " + SeamLimits(readOnlyList.Sum((SeamStat q) => q.Pairs), opt2) + "); " : "")}seam spacing = grid step exactly; mean |dz| across seams vs interior: E-W {F(num16, 4)} vs {F(num17, 4)} m, N-S {F(num18, 4)} vs {F(num19, 4)} m ({readOnlyList.Count} seams)", Terra.Core.FrFormat.Invariant($"{((readOnlyList.Sum((SeamStat q) => q.Pairs) < 2000) ? "peu d'échantillons (tous sont utilisés, les limites de rapport sont élargies ; " + SeamLimits(readOnlyList.Sum((SeamStat q) => q.Pairs), opt2) + ") ; " : "")}espacement des raccords = pas de grille exactement ; |dz| moyen aux raccords et à l'intérieur : E-O {F(num16, 4)} contre {F(num17, 4)} m, N-S {F(num18, 4)} contre {F(num19, 4)} m ({readOnlyList.Count} raccords)"));
				long num20 = readOnlyList.Where((SeamStat q) => !q.Vertical).Sum((SeamStat q) => q.Pairs);
				long num21 = readOnlyList.Where((SeamStat q) => q.Vertical).Sum((SeamStat q) => q.Pairs);
				if (OutOfLimits(num16, num17, num20, opt2))
				{
					seamRatioOk = false;
				}
				if (OutOfLimits(num18, num19, num21, opt2))
				{
					seamRatioOk = false;
				}
				foreach (SeamStat item6 in readOnlyList)
				{
					if (OutOfLimits(item6.SeamMeanAbs, item6.InteriorMeanAbs, item6.Pairs, opt2))
					{
						{
							Add("A-10", "Seam outlier " + item6.A + "|" + item6.B, "WARN", Bi.T(System.FormattableString.Invariant($"seam {F(item6.SeamMeanAbs, 4)} m vs interior {F(item6.InteriorMeanAbs, 4)} m over {item6.Pairs:N0} pairs (limit ratio {SeamLimits(item6.Pairs, opt2)}, plug-in defined)"), Terra.Core.FrFormat.Invariant($"raccord {F(item6.SeamMeanAbs, 4)} m contre intérieur {F(item6.InteriorMeanAbs, 4)} m sur {item6.Pairs:N0} paires (rapport limite {SeamLimits(item6.Pairs, opt2)}, fixé par le plug-in)")));
						}
					}
				}
				if (!items.Any((AuditItem i) => i.Id == "A-10"))
				{
					Add("A-10", "Seam continuity", "PASS", text);
				}
			}
			else
			{
				int separated = TileGaps.Find(ok).Count;
				Add("A-10", "Seam continuity", (separated > 0) ? "WARN" : "INFO", (separated > 0) ? Bi.T(System.FormattableString.Invariant($"no adjacent tiles; {separated} pair(s) of tiles are cut apart by a gap of a few nodes (see A-08): there is no seam to compare"), Terra.Core.FrFormat.Invariant($"aucune dalle adjacente ; {separated} paire(s) de dalles sont séparées par un trou de quelques nœuds (voir A-08) : il n'y a pas de raccord à comparer")) : Bi.T("no adjacent tiles", "aucune dalle adjacente"));
			}
		}
		else
		{
			Add("A-10", "Seam continuity", "INFO", Bi.T("single tile or no mosaic", "une seule dalle ou pas de mosaïque"));
		}
		long num23 = 0L;
		foreach (TileInfo item7 in ok.Where((TileInfo t) => t.Stats.NodataCount > 0))
		{
			TileStats stats = item7.Stats;
			num23 += stats.NodataCount;
			double num24 = 100.0 * (double)stats.NodataCount / (double)item7.Grid.NodeCount;
			(int, int, int, int) value3 = stats.NodataBox.Value;
			Add("A-11", "Nodata census: " + item7.Name, "WARN", Bi.T(System.FormattableString.Invariant($"{stats.NodataCount:N0} nodes ({F(num24, 2)}%), bounding box cols {value3.Item1}-{value3.Item3}, rows {value3.Item2}-{value3.Item4}; mask image: {Path.GetFileNameWithoutExtension(item7.Name)}_nodata_mask.png"), Terra.Core.FrFormat.Invariant($"{stats.NodataCount:N0} nœuds ({F(num24, 2)} %), emprise colonnes {value3.Item1}-{value3.Item3}, lignes {value3.Item2}-{value3.Item4} ; image du masque : {Path.GetFileNameWithoutExtension(item7.Name)}_nodata_mask.png")), Messages.W302(stats.NodataCount, num24, TileKey(item7)));
		}
		if (num23 == 0L)
		{
			Add("A-11", "Nodata census", "PASS", Bi.T("no nodata nodes", "aucun nœud sans donnée"));
		}
		foreach (TileInfo item8 in ok)
		{
			TileStats stats2 = item8.Stats;
			if (stats2.NanCount > 0)
			{
				Add("A-12", "Value sanity: " + item8.Name, "BLOCK", Bi.T(System.FormattableString.Invariant($"{stats2.NanCount:N0} NaN or infinite values"), Terra.Core.FrFormat.Invariant($"{stats2.NanCount:N0} valeurs NaN ou infinies")), new Msg("E125", Severity.Block, "The file contains NaN or infinite elevations.", item8.Name, "Repair or replace the file."));
			}
			else if (stats2.Valid > 0 && ((double)stats2.Min < -opt2.ImpossibleZ || (double)stats2.Max > opt2.ImpossibleZ))
			{
				Add("A-12", "Value sanity: " + item8.Name, "BLOCK", $"range {F(stats2.Min, 2)} to {F(stats2.Max, 2)} m: no real height is beyond {F(opt2.ImpossibleZ, 0)} m", new Msg("E1150", Severity.Block, "The file has elevations beyond any real height; it probably uses a fill value that it does not declare as nodata.", item8.Name + ": " + F(stats2.Min, 2) + " to " + F(stats2.Max, 2) + " m", "Declare the nodata value of the file (NODATA_value in the header, or the GDAL nodata tag), or repair the file."));
			}
			else if (stats2.Valid > 0 && ((double)stats2.Min < opt2.MinPlausibleZ || (double)stats2.Max > opt2.MaxPlausibleZ))
			{
				Add("A-12", "Value sanity: " + item8.Name, "WARN", Bi.T($"range {F(stats2.Min, 2)} to {F(stats2.Max, 2)} m outside {opt2.MinPlausibleZ} to {opt2.MaxPlausibleZ}", Terra.Core.FrFormat.Invariant($"plage de {F(stats2.Min, 2)} à {F(stats2.Max, 2)} m hors de {opt2.MinPlausibleZ} à {opt2.MaxPlausibleZ}")));
			}
		}
		if (!items.Any((AuditItem i) => i.Id == "A-12"))
		{
			Add("A-12", "Value sanity", "PASS", Bi.T($"min {F(ok.Min((TileInfo t) => t.Stats.Min), 2)} m, max {F(ok.Max((TileInfo t) => t.Stats.Max), 2)} m, mean {F(ok.Sum((TileInfo t) => t.Stats.Mean * (double)t.Stats.Valid) / (double)Math.Max(1L, ok.Sum((TileInfo t) => t.Stats.Valid)), 2)} m; no NaN or infinity", Terra.Core.FrFormat.Invariant($"min {F(ok.Min((TileInfo t) => t.Stats.Min), 2)} m, max {F(ok.Max((TileInfo t) => t.Stats.Max), 2)} m, moyenne {F(ok.Sum((TileInfo t) => t.Stats.Mean * (double)t.Stats.Valid) / (double)Math.Max(1L, ok.Sum((TileInfo t) => t.Stats.Valid)), 2)} m ; ni NaN ni infini")));
		}
		long num25 = ok.Sum((TileInfo t) => t.Stats.Spikes);
		Add("A-13", "Spike and pit detection", (num25 > 0) ? "WARN" : "PASS", Bi.T(System.FormattableString.Invariant($"{num25:N0} isolated nodes differ from all 8 neighbours by more than {F(opt2.SpikeThreshold, 1)} m (reported, never removed)"), Terra.Core.FrFormat.Invariant($"{num25:N0} nœuds isolés diffèrent de leurs 8 voisins de plus de {F(opt2.SpikeThreshold, 1)} m (signalés, jamais supprimés)")));
		List<FlatArea> list7 = FlatAreaLabeller.Join(ok);
		List<FlatArea> list8 = list7.Where((FlatArea f) => f.AreaM2 >= opt2.WaterFlatArea).ToList();
		if (list8.Count > 0)
		{
			Add("A-14", "Water-surface check", "INFO", Bi.T($"{list8.Count} connected flat area(s) near 0 m of at least {F(opt2.WaterFlatArea, 0)} m2: ", Terra.Core.FrFormat.Invariant($"{list8.Count} zone(s) plane(s) connexe(s) près de 0 m d'au moins {F(opt2.WaterFlatArea, 0)} m2 : ")) + string.Join("; ", from f in list8.Take(5)
				select $"{F(f.AreaM2, 0)} m2 around {F((f.XMin + f.XMax) / 2.0, 0)}, {F((f.YMin + f.YMax) / 2.0, 0)} ({string.Join("+", f.Tiles)})") + ((list8.Count > 5) ? $"; {list8.Count - 5} more" : "") + ": probable water or sea (not changed)");
		}
		else
		{
			Add("A-14", "Water-surface check", "PASS", (list7.Count == 0) ? Bi.T("no flat ground near 0 m", "aucun terrain plat près de 0 m") : Bi.T($"no connected flat area near 0 m reaches {F(opt2.WaterFlatArea, 0)} m2 (largest {F(list7[0].AreaM2, 0)} m2)", Terra.Core.FrFormat.Invariant($"aucune zone plane connexe près de 0 m n'atteint {F(opt2.WaterFlatArea, 0)} m2 (la plus grande : {F(list7[0].AreaM2, 0)} m2)")));
		}
		List<DateTime> list9 = ok.SelectMany((TileInfo t) => t.Sidecar?.Fields.Where((KeyValuePair<string, string> f) => f.Key.Contains("acquisition", StringComparison.OrdinalIgnoreCase)).Select((KeyValuePair<string, string> f) => f.Value) ?? Enumerable.Empty<string>()).ToList().SelectMany(ExtractDates)
			.ToList();
		CaptureCensus census = null;
		if (list9.Count == 0)
		{
			Add("A-15", "Capture-date census", "INFO", Bi.T("no acquisition dates in sidecars", "aucune date d'acquisition dans les fichiers annexes"));
		}
		else
		{
			DateTime dateTime = list9.Min();
			DateTime dateTime2 = list9.Max();
			DateTime dateTime3 = dateTime;
			long num26 = ok.Sum(delegate(TileInfo t)
			{
				string text2 = t.Sidecar?.Fields.FirstOrDefault<KeyValuePair<string, string>>((KeyValuePair<string, string> f) => f.Key.Contains("nombre_points", StringComparison.OrdinalIgnoreCase)).Value;
				long result;
				return (text2 == null || !long.TryParse(text2, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) ? 0 : result;
			});
			string ev2 = Bi.T(System.FormattableString.Invariant($"acquired {dateTime3:yyyy-MM-dd} to {dateTime2:yyyy-MM-dd}"), Terra.Core.FrFormat.Invariant($"acquis du {dateTime3:yyyy-MM-dd} au {dateTime2:yyyy-MM-dd}")) + ((F2("code_mission").Length > 0) ? (Bi.T("; mission ", " ; mission ") + F2("code_mission")) : "") + ((F2("date_edition").Length > 0) ? (Bi.T("; edition ", " ; édition ") + F2("date_edition")) : "") + ((num26 > 0) ? Bi.T(System.FormattableString.Invariant($"; {num26:N0} points in the sidecars"), Terra.Core.FrFormat.Invariant($" ; {num26:N0} points dans les fichiers annexes")) : "") + ((F2("capteur").Length > 0) ? (Bi.T("; sensors ", " ; capteurs ") + F2("capteur")) : "");
			census = new CaptureCensus(dateTime3.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dateTime2.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), F2("code_mission"), F2("date_edition"), F2("capteur"), num26, ok.Count);
			Add("A-15", "Capture-date census", ((dateTime2 - dateTime3).TotalDays > 365.0) ? "WARN" : "INFO", ev2, Messages.W307(dateTime3.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dateTime2.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
		}
		bool flag2 = ok.Any((TileInfo t) => t.NameInfo != null || (t.Sidecar?.Fields.Values.Any((string v) => v.Contains("IGN", StringComparison.OrdinalIgnoreCase)) ?? false));
		string named = (opt2.Attribution ?? "").Trim();
		if (named.Length > 0)
		{
			Add("A-16", "Licence and attribution", "INFO", Bi.T("credit \"", "la mention \"") + named + "\"" + ((Credit.LicenceOf(named).Length > 0) ? (" (" + Credit.LicenceOf(named) + ")") : "") + Bi.T(" will be written into every report and export", " sera écrite dans chaque rapport et chaque export"));
		}
		else if (flag2)
		{
			Add("A-16", "Licence and attribution", "INFO", Bi.T("IGN origin recognised from the tile names or sidecars: credit \"" + Credit.IgnLidarHdCredit + "\" (" + Credit.LicenceOf(Credit.IgnLidarHdCredit) + ") will be written into every report and export", "origine IGN reconnue d'après les noms de dalles ou les fichiers annexes : la mention \"" + Credit.IgnLidarHdCredit + "\" (" + Credit.LicenceOf(Credit.IgnLidarHdCredit) + ") sera écrite dans chaque rapport et chaque export"));
		}
		else
		{
			Add("A-16", "Licence and attribution", "WARN", Bi.T("origin not recognised and no credit named; licence unknown. Reports will say the credit is not recorded. Name the credit in Verify > Attribution (data found with the plug-in's data finder carries its provider's credit)", "origine non reconnue et aucune mention nommée ; licence inconnue. Les rapports diront que la mention n'est pas enregistrée. Nommez-la dans Vérification > Attribution (les données trouvées avec l'assistant de données du plug-in portent la mention de leur fournisseur)"));
		}
		GridWindow? aoi2 = opt2.Aoi;
		if (aoi2.HasValue)
		{
			GridWindow valueOrDefault = aoi2.GetValueOrDefault();
			if (opt2.Surface != null)
			{
				Estimate estimate = Estimator.For(valueOrDefault, opt2.Surface);
				bool flag3 = estimate.Faces > opt2.Surface.FaceBudget;
				Add("A-17", "Memory and face estimates", flag3 ? "WARN" : "PASS", Bi.T(System.FormattableString.Invariant($"{estimate.Nodes:N0} nodes, about {estimate.Faces:N0} faces, {(double)estimate.MemoryBytes / 1048576.0:F0} MB, about {estimate.Seconds:F0} s ({estimate.Basis})"), Terra.Core.FrFormat.Invariant($"{estimate.Nodes:N0} nœuds, environ {estimate.Faces:N0} faces, {(double)estimate.MemoryBytes / 1048576.0:F0} Mo, environ {estimate.Seconds:F0} s ({estimate.Basis})")), flag3 ? Messages.W309((double)estimate.Faces / 1000000.0, (double)opt2.Surface.FaceBudget / 1000000.0) : null);
				goto IL_2422;
			}
		}
		Add("A-17", "Memory and face estimates", "INFO", Bi.T("choose an area and surface settings to see estimates", "choisissez une zone et les réglages de surface pour voir les estimations"));
		goto IL_2422;
		IL_2422:
		RhinoEnv rhino = opt2.Rhino;
		if ((object)rhino != null)
		{
			Add("A-18", "Rhino environment", "INFO", Bi.T($"Rhino {rhino.Version}, runtime {rhino.Runtime}, platform {rhino.Platform}, units {rhino.Units}, tolerance {rhino.AbsoluteTolerance}", Terra.Core.FrFormat.Invariant($"Rhino {rhino.Version}, exécution {rhino.Runtime}, plateforme {rhino.Platform}, unités {rhino.Units}, tolérance {rhino.AbsoluteTolerance}")));
			double step2 = ok[0].Grid.Step;
			Add("A-19", "Document tolerance check", (rhino.AbsoluteTolerance > step2 / 10.0) ? "WARN" : "PASS", Bi.T($"absolute tolerance {rhino.AbsoluteTolerance} {rhino.Units}; node step {F(step2)} m (advice: tolerance below one tenth of the step)", Terra.Core.FrFormat.Invariant($"tolérance absolue {rhino.AbsoluteTolerance} {rhino.Units} ; pas des nœuds {F(step2)} m (conseil : tolérance inférieure au dixième du pas)")));
			Add("A-20", "Extent versus origin", (rhino.OriginDistanceKm > opt2.FarFromOriginKm) ? "WARN" : "PASS", Bi.T($"area is {F(rhino.OriginDistanceKm, 2)} km from the Rhino origin (limit {opt2.FarFromOriginKm} km)", Terra.Core.FrFormat.Invariant($"la zone est à {F(rhino.OriginDistanceKm, 2)} km de l'origine de Rhino (limite {opt2.FarFromOriginKm} km)")), (rhino.OriginDistanceKm > opt2.FarFromOriginKm) ? Messages.W305(rhino.OriginDistanceKm) : null);
		}
		else
		{
			Add("A-18", "Rhino environment", "INFO", Bi.T("not running inside Rhino", "ne s'exécute pas dans Rhino"));
			Add("A-19", "Document tolerance check", "INFO", Bi.T("not running inside Rhino", "ne s'exécute pas dans Rhino"));
			Add("A-20", "Extent versus origin", "INFO", Bi.T("not running inside Rhino", "ne s'exécute pas dans Rhino"));
		}
		List<string> list10 = (from t in ok
			where t.NameInfo != null
			select t.NameInfo.Zone).Distinct().ToList();
		if (list10.Count > 1)
		{
			Add("A-21", "Zone and territory", "BLOCK", Bi.T("mixed zones ", "zones mélangées ") + string.Join(", ", list10), Messages.E202(ok.Where((TileInfo t) => t.NameInfo != null).Select((TileInfo t) => ("zone " + t.NameInfo.Zone, t.Name))));
		}
		else if (list10.Any((string z) => !z.Equals("FXX", StringComparison.OrdinalIgnoreCase)))
		{
			Add("A-21", "Zone and territory", "WARN", Bi.T("zone " + list10[0] + " is not mainland (FXX): the vertical system differs", "la zone " + list10[0] + " n'est pas la métropole (FXX) : le système altimétrique diffère"));
		}
		else
		{
			Add("A-21", "Zone and territory", "PASS", (list10.Count == 1) ? ("zone " + list10[0]) : Bi.T("no zone tokens in names", "aucun repère de zone dans les noms"));
		}
		List<string> list11 = (from t in ok
			where t.NameInfo != null
			select t.NameInfo.Product).Distinct<string>(StringComparer.OrdinalIgnoreCase).OrderBy<string, string>((string x) => x, StringComparer.Ordinal).ToList();
		if (list11.Count > 1)
		{
			Add("T-04", "Mixed product types", "BLOCK", "tiles of " + string.Join(", ", list11) + " are present: " + string.Join("; ", from g in (from t in ok
					where t.NameInfo != null
					group t by t.NameInfo.Product).OrderBy<IGrouping<string, TileInfo>, string>((IGrouping<string, TileInfo> g) => g.Key, StringComparer.Ordinal)
				select g.Key + ": " + string.Join(", ", g.Select((TileInfo t) => TileKey(t)))), PolicyMessages.E206(string.Join(", ", list11)));
		}
		foreach (TileInfo item9 in ok.Where((TileInfo t) => t.NameInfo != null && !opt2.AcceptedProducts.Contains<string>(t.NameInfo.Product, StringComparer.OrdinalIgnoreCase)))
		{
			Add("A-06b", "Product type: " + item9.Name, "WARN", item9.NameInfo.Product + Bi.T(" is not bare earth", " n'est pas du sol nu"), Messages.W303(item9.NameInfo.Product));
		}
		if (!items.Any((AuditItem i) => i.Id == "A-06b"))
		{
			Add("A-06b", "Product type", "PASS", (list11.Count == 1) ? (list11[0] + Bi.T(" (accepted)", " (accepté)")) : Bi.T("MNT (bare earth) or unnamed", "MNT (sol nu) ou sans nom"));
		}
		Add("A-22", "Point-cloud class census", "INFO", Bi.T("no point-cloud input", "aucun nuage de points en entrée"));
		List<string> list12 = new List<string>();
		foreach (TileInfo item10 in ok)
		{
			try
			{
				if (Hashing.Sha256File(item10.Path) != item10.Sha256)
				{
					list12.Add(item10.Name);
				}
			}
			catch (IOException)
			{
				list12.Add(item10.Name + " (unreadable)");
			}
		}
		Add("A-23", "Hash stability", (list12.Count == 0) ? "PASS" : "BLOCK", (list12.Count == 0) ? Bi.T($"{ok.Count} files re-hashed (SHA-256), unchanged", Terra.Core.FrFormat.Invariant($"{ok.Count} fichiers re-hachés (SHA-256), inchangés")) : (Bi.T("changed since loading: ", "modifiés depuis le chargement : ") + string.Join(", ", list12)));
		Add("A-24", "Audit report export", "INFO", Bi.T("HTML and PDF audit sheets available; nodata mask images (one PNG per tile with nodata) and the seam statistics can be exported from the report", "feuilles d'audit HTML et PDF disponibles ; les images de masque des sans-données (un PNG par dalle) et les statistiques de raccord peuvent être exportées depuis le rapport"));
		return new AuditReport(items, tiles, placementDeviation, seamsExact, seamRatioOk, text, null, census)
		{
			MissingTiles = list5,
			Seams = (mosaic?.SeamStats() ?? Array.Empty<SeamStat>()),
			FlatAreas = list7,
			Attribution = ((opt2.Attribution ?? "").Trim().Length > 0) ? opt2.Attribution.Trim() : (flag2 ? Credit.IgnLidarHdCredit : "")
		};
		void Add(string id, string name, string status, string ev, Msg? m = null)
		{
			items.Add(new AuditItem(id, name, status, ev, m));
		}
		string F2(string key)
		{
			string key2 = key;
			return string.Join(", ", ok.SelectMany((TileInfo t) => (t.Sidecar?.Fields.FirstOrDefault<KeyValuePair<string, string>>((KeyValuePair<string, string> f) => f.Key.Contains(key2, StringComparison.OrdinalIgnoreCase)).Value ?? "").Split(new string[1] { "; " }, StringSplitOptions.RemoveEmptyEntries)).Distinct().OrderBy<string, string>((string x) => x, StringComparer.Ordinal));
		}
	}

	/// <summary>The number of sample pairs of a seam above which the ratio limits are those of the options; with fewer pairs every pair is used and the limits are widened by the square root of the shortfall, so that a short seam is judged as strictly as a long one (fix round Q; before, a seam of fewer than 2,000 pairs was never judged).</summary>
	private const long SeamFullPairs = 2000L;

	/// <summary>A seam of fewer pairs than this is not judged: the mean of three nodes says nothing.</summary>
	private const long SeamMinPairs = 4L;

	private static (double Low, double High) SeamRatioLimits(long pairs, AuditOptions o)
	{
		double w = (pairs >= SeamFullPairs) ? 1.0 : Math.Sqrt((double)SeamFullPairs / (double)Math.Max(1L, pairs));
		return (Math.Max(0.0, 1.0 - (1.0 - o.SeamRatioLow) * w), 1.0 + (o.SeamRatioHigh - 1.0) * w);
	}

	private static string SeamLimits(long pairs, AuditOptions o)
	{
		(double lo, double hi) = SeamRatioLimits(pairs, o);
		return F(lo, 2) + "-" + F(hi, 2);
	}

	/// <summary>True when the mean step across a seam is out of the limits against the mean step inside the tiles; a flat interior and a step at the seam is an infinite ratio.</summary>
	private static bool OutOfLimits(double seam, double interior, long pairs, AuditOptions o)
	{
		if (pairs < SeamMinPairs || double.IsNaN(seam) || double.IsNaN(interior))
		{
			return false;
		}
		if (!(interior > 0.0))
		{
			return seam > 1E-9;
		}
		(double lo, double hi) = SeamRatioLimits(pairs, o);
		double ratio = seam / interior;
		return ratio < lo || ratio > hi;
	}

	private static string TileKey(TileInfo t)
	{
		if (!(t.NameInfo != null))
		{
			return t.Name;
		}
		return $"{t.NameInfo.XKm}_{t.NameInfo.YKm}";
	}

	private static string VerticalOf(TileInfo t)
	{
		if (t.Grid.Vertical.Length > 0)
		{
			return t.Grid.Vertical;
		}
		string text = t.NameInfo?.Vertical;
		if (text != null && text.Length > 0)
		{
			if (!(text == "IGN69"))
			{
				if (text == "IGN78C")
				{
					return "EPSG:5721";
				}
				return text;
			}
			return "EPSG:5720";
		}
		return "";
	}

	private static long Overlap(GridInfo a, GridInfo b)
	{
		double x = a.X0;
		double val = a.X(a.Cols - 1);
		double x2 = b.X0;
		double val2 = b.X(b.Cols - 1);
		double y = a.Y0;
		double val3 = a.Y(a.Rows - 1);
		double y2 = b.Y0;
		double val4 = b.Y(b.Rows - 1);
		double num = Math.Min(val, val2) - Math.Max(x, x2);
		double num2 = Math.Min(y, y2) - Math.Max(val3, val4);
		if (num < -1E-09 || num2 < -1E-09)
		{
			return 0L;
		}
		return (long)(Math.Round(num / a.Step) + 1.0) * (long)(Math.Round(num2 / a.Step) + 1.0);
	}

	private static IEnumerable<DateTime> ExtractDates(string s)
	{
		foreach (Match item in Regex.Matches(s, "\\d{4}-\\d{2}-\\d{2}", RegexOptions.CultureInvariant))
		{
			if (DateTime.TryParseExact(item.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
			{
				yield return result;
			}
		}
	}
}
