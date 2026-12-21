using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Mosaic;

public sealed class MosaicSource : IElevationSource
{
	private sealed record SeamCorrection(string A, string B, bool Vertical, int Boundary, int Start, double[] Offset, int Width);

	private readonly List<TilePlacement> _tiles;

	private readonly OverlapRule _overlap;

	private readonly MosaicOptions _opt;

	private readonly TileMeta[] _meta;

	private readonly OverlapRule[,] _rule;

	private readonly GridWindow[,] _ov;

	private readonly bool _anyAverage;

	private readonly List<SeamCorrection> _blend = new List<SeamCorrection>();

	public const double OffGridTolerance = 1E-06;

	public IReadOnlyList<TilePlacement> Tiles => _tiles;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public IReadOnlyList<Msg> Messages { get; }

	public IReadOnlyList<(string Tile, string Description)> Resampled { get; }

	public IReadOnlyList<SeamBlendStat> BlendStats { get; }

	public double MaxBlendChange
	{
		get
		{
			if (BlendStats.Count != 0)
			{
				return BlendStats.Max((SeamBlendStat b) => b.MaxChange);
			}
			return 0.0;
		}
	}

	public bool IsModified
	{
		get
		{
			if (BlendStats.Count > 0)
			{
				return BlendStats.Any((SeamBlendStat b) => b.NodesChanged > 0);
			}
			return false;
		}
	}

	public MosaicSource(IEnumerable<(IElevationSource src, string name)> tiles, OverlapRule overlap = OverlapRule.Ask, MosaicOptions? options = null)
	{
		_opt = options ?? new MosaicOptions();
		List<(IElevationSource, string)> list = tiles.OrderBy<(IElevationSource, string), string>(((IElevationSource src, string name) t) => t.name, StringComparer.Ordinal).ToList();
		if (list.Count == 0)
		{
			throw new ArgumentException("no tiles");
		}
		_overlap = overlap;
		GridInfo info = list[0].Item1.Info;
		List<Msg> list2 = new List<Msg>();
		// every coordinate system and every height system is looked at together (1.0.0 compared each tile with the first one only, so a tile that stated no height system hid a clash between two others);
		// a tile that states no height system joins any other. The messages name the systems found and the tiles that carry them (fix round U, QC-7 M-1/m-2).
		List<string> horizontals = list.Select(((IElevationSource src, string name) t) => t.src.Info.Horizontal).Distinct(StringComparer.Ordinal).ToList();
		if (horizontals.Count > 1)
		{
			throw new TerraException(PolicyMessages.E1210(horizontals.Select((string h) => (h.Length > 0) ? h : "none").ToList()));
		}
		List<(string system, string tile)> verticals = list.Where(((IElevationSource src, string name) t) => t.src.Info.Vertical.Length > 0).Select(((IElevationSource src, string name) t) => (t.src.Info.Vertical, t.name)).ToList();
		if (verticals.Select(((string system, string tile) v) => v.system).Distinct(StringComparer.Ordinal).Count() > 1)
		{
			throw new TerraException(Terra.Core.Messages.E202(verticals, Terra.Geodesy.ModelCrs.Describe));
		}
		// the height system of the mosaic is the one the tiles state (a tile that states none joins it), not the one of whichever tile sorts first
		string mosaicVertical = (verticals.Count > 0) ? verticals[0].system : info.Vertical;
		(IElevationSource, string) tuple = list.OrderBy<(IElevationSource, string), double>(((IElevationSource src, string name) t) => t.src.Info.Step).ThenBy<(IElevationSource, string), string>(((IElevationSource src, string name) t) => t.name, StringComparer.Ordinal).First();
		double num = ((_opt.TargetStep > 0.0) ? _opt.TargetStep : tuple.Item1.Info.Step);
		double x = tuple.Item1.Info.X0;
		double y = tuple.Item1.Info.Y0;
		List<(string, string)> list3 = new List<(string, string)>();
		List<(IElevationSource, string)> list4 = new List<(IElevationSource, string)>();
		foreach (var item8 in list)
		{
			IElevationSource item3 = item8.Item1;
			string item4 = item8.Item2;
			GridInfo info3 = item3.Info;
			bool flag = Math.Abs(info3.Dx - num) <= 1E-12 && Math.Abs(info3.Dy + num) <= 1E-12;
			double num2 = (info3.X0 - x) / num;
			double num3 = (y - info3.Y0) / num;
			double num4 = Math.Max(Math.Abs(num2 - Math.Round(num2)), Math.Abs(num3 - Math.Round(num3)));
			if (flag && num4 <= 1E-06)
			{
				list4.Add((item3, item4));
				continue;
			}
			if (_opt.Resample == ResamplePolicy.Block)
			{
				if (!flag)
				{
					throw new TerraException(Terra.Core.Messages.E205(Math.Abs(info3.Dx / num - 1.0), $"{item4}: step {info3.Dx}/{info3.Dy} vs {num} - resampling policy required (not applied silently)"));
				}
				throw new TerraException(Terra.Core.Messages.E205(num4, item4));
			}
			ResampledSource resampledSource = new ResampledSource(item3, num, x, y, _opt.Resample);
			list4.Add((resampledSource, item4));
			list3.Add((item4, resampledSource.Description));
			list2.Add(new Msg("W320", Severity.Warn, $"Tile {item4} is {(flag ? ("off the common grid by " + num4.ToString("G3", CultureInfo.InvariantCulture) + " steps") : ("on a different step (" + info3.Dx.ToString("G6", CultureInfo.InvariantCulture) + " m vs " + num.ToString("G6", CultureInfo.InvariantCulture) + " m)"))}: RESAMPLED by {_opt.Resample} interpolation.", resampledSource.Description, "Heights at the resampled tile's nodes are interpolated, not source nodes; verification compares against the resampled values. Prefer tiles on the common grid."));
		}
		Resampled = list3;
		double num5 = list4.Min<(IElevationSource, string)>(((IElevationSource src, string name) t) => t.src.Info.X0);
		double num6 = list4.Max<(IElevationSource, string)>(((IElevationSource src, string name) t) => t.src.Info.Y0);
		double num7 = num;
		double num8 = -num;
		double num9 = num5;
		double num10 = num6;
		List<TilePlacement> list5 = new List<TilePlacement>();
		int num11 = 0;
		int num12 = 0;
		foreach (var item9 in list4)
		{
			IElevationSource item5 = item9.Item1;
			string item6 = item9.Item2;
			GridInfo info4 = item5.Info;
			double num13 = (info4.X0 - num9) / num7;
			double num14 = (info4.Y0 - num10) / num8;
			int num15 = (int)Math.Round(num13);
			int num16 = (int)Math.Round(num14);
			double num17 = Math.Max(Math.Abs(num13 - (double)num15), Math.Abs(num14 - (double)num16));
			if (num17 > 1E-06)
			{
				throw new TerraException(Terra.Core.Messages.E205(num17, item6));
			}
			list5.Add(new TilePlacement(item5, num15, num16, item6));
			num11 = Math.Max(num11, num15 + info4.Cols);
			num12 = Math.Max(num12, num16 + info4.Rows);
		}
		_tiles = list5;
		_ = list4[0].Item1.Info;
		Info = new GridInfo(num9, num10, num7, num8, num11, num12, info.NoData, info.Horizontal, mosaicVertical);
		_meta = _tiles.Select((TilePlacement t) => (_opt.Meta == null || !_opt.Meta.TryGetValue(t.Name, out TileMeta value2)) ? TileMeta.From(t.Source.Provenance.Sidecar) : value2).ToArray();
		int count = _tiles.Count;
		_rule = new OverlapRule[count, count];
		_ov = new GridWindow[count, count];
		for (int i = 0; i < count; i++)
		{
			for (int j = i + 1; j < count; j++)
			{
				_rule[i, j] = (_rule[j, i] = overlap);
				GridWindow gridWindow = Rect(_tiles[i]).Intersect(Rect(_tiles[j]));
				_ov[i, j] = (_ov[j, i] = gridWindow);
				if (gridWindow.IsEmpty)
				{
					continue;
				}
				OverlapRule value;
				OverlapRule overlapRule = (_opt.PerSeam.TryGetValue(MosaicOptions.SeamKey(_tiles[i].Name, _tiles[j].Name), out value) ? value : overlap);
				_rule[i, j] = (_rule[j, i] = overlapRule);
				switch (overlapRule)
				{
				case OverlapRule.Ask:
					throw new TerraException(Terra.Core.Messages.E120($"{_tiles[i].Name} and {_tiles[j].Name} share {gridWindow.Cols}x{gridWindow.Rows} nodes"));
				case OverlapRule.NewestEdition:
					if (!_meta[i].Edition.HasValue || !_meta[j].Edition.HasValue)
					{
						throw new TerraException(new Msg("E121", Severity.Block, "The overlap rule 'newest edition' needs an edition date in the sidecar of both tiles.", _tiles[i].Name + " and " + _tiles[j].Name, "Choose another overlap rule for this seam."));
					}
					break;
				}
				if (overlapRule == OverlapRule.HighestDensity && (!_meta[i].Points.HasValue || !_meta[j].Points.HasValue))
				{
					throw new TerraException(new Msg("E121", Severity.Block, "The overlap rule 'highest density' needs the point count in the sidecar of both tiles.", _tiles[i].Name + " and " + _tiles[j].Name, "Choose another overlap rule for this seam."));
				}
				list2.Add(new Msg("W120", Severity.Warn, $"Tiles {_tiles[i].Name} and {_tiles[j].Name} overlap by {gridWindow.Cols}x{gridWindow.Rows} nodes; rule {overlapRule} applied{(_opt.PerSeam.ContainsKey(MosaicOptions.SeamKey(_tiles[i].Name, _tiles[j].Name)) ? " (per-seam choice)" : "")}.", "", "Check the overlap rule."));
			}
		}
		_anyAverage = overlap == OverlapRule.Average;
		for (int k = 0; k < count; k++)
		{
			if (_anyAverage)
			{
				break;
			}
			for (int l = k + 1; l < count; l++)
			{
				if (_rule[k, l] == OverlapRule.Average)
				{
					_anyAverage = true;
					break;
				}
			}
		}
		List<SeamBlendStat> stats = new List<SeamBlendStat>();
		if (_opt.BlendWidth > 0)
		{
			BuildBlend(stats, list2);
		}
		BlendStats = stats;
		Messages = list2;
		Provenance = new SourceProvenance(list.SelectMany<(IElevationSource, string), string>(((IElevationSource src, string name) t) => t.src.Provenance.Paths).ToList(), list.SelectMany<(IElevationSource, string), string>(((IElevationSource src, string name) t) => t.src.Provenance.Sha256).ToList(), new Dictionary<string, string>());
	}

	private static GridWindow Rect(TilePlacement t)
	{
		return new GridWindow(t.Col0, t.Row0, t.Source.Info.Cols, t.Source.Info.Rows);
	}

	private double Feather(TilePlacement t, TilePlacement other, int col, int row, GridWindow ov)
	{
		if (_opt.BlendWidth <= 0)
		{
			return 1.0;
		}
		GridInfo info = t.Source.Info;
		GridInfo info2 = other.Source.Info;
		bool num = ov.Cols < Math.Min(info.Cols, info2.Cols);
		bool flag = ov.Rows < Math.Min(info.Rows, info2.Rows);
		int num2 = int.MaxValue;
		if (num)
		{
			num2 = Math.Min(num2, Math.Min(col - t.Col0, t.Col0 + info.Cols - 1 - col));
		}
		if (flag)
		{
			num2 = Math.Min(num2, Math.Min(row - t.Row0, t.Row0 + info.Rows - 1 - row));
		}
		if (num2 == int.MaxValue)
		{
			return 1.0;
		}
		return (double)Math.Min(num2 + 1, _opt.BlendWidth) / (double)_opt.BlendWidth;
	}

	private void BuildBlend(List<SeamBlendStat> stats, List<Msg> msgs)
	{
		int blendWidth = _opt.BlendWidth;
		foreach (TilePlacement tile in _tiles)
		{
			foreach (TilePlacement tile2 in _tiles)
			{
				if ((object)tile == tile2)
				{
					continue;
				}
				GridInfo info = tile.Source.Info;
				GridInfo info2 = tile2.Source.Info;
				bool flag = tile2.Col0 == tile.Col0 + info.Cols && tile2.Row0 == tile.Row0 && info2.Rows == info.Rows;
				bool flag2 = tile2.Row0 == tile.Row0 + info.Rows && tile2.Col0 == tile.Col0 && info2.Cols == info.Cols;
				if (!flag && !flag2)
				{
					continue;
				}
				int num = (flag ? info.Rows : info.Cols);
				int val = (flag ? info.Cols : info.Rows);
				int val2 = (flag ? info2.Cols : info2.Rows);
				if (2 * blendWidth + 2 > Math.Min(val, val2))
				{
					throw new TerraException(new Msg("E123", Severity.Block, $"The seam blend width {blendWidth} nodes is too large for tiles {tile.Name} and {tile2.Name}.", "", "Choose a width of at most half the tile size."));
				}
				float noData = Info.NoData;
				double[] array = new double[num];
				float[] array2 = new float[num * 2];
				float[] array3 = new float[num * 2];
				if (flag)
				{
					tile.Source.Read(new GridWindow(info.Cols - 2, 0, 2, info.Rows), array2);
					tile2.Source.Read(new GridWindow(0, 0, 2, info2.Rows), array3);
				}
				else
				{
					float[] array4 = new float[num * 2];
					float[] array5 = new float[num * 2];
					tile.Source.Read(new GridWindow(0, info.Rows - 2, info.Cols, 2), array4);
					tile2.Source.Read(new GridWindow(0, 0, info2.Cols, 2), array5);
					for (int i = 0; i < num; i++)
					{
						array2[2 * i] = array4[i];
						array2[2 * i + 1] = array4[num + i];
						array3[2 * i] = array5[i];
						array3[2 * i + 1] = array5[num + i];
					}
				}
				double num2 = 0.0;
				double num3 = 0.0;
				int num4 = 0;
				for (int j = 0; j < num; j++)
				{
					float num5 = array2[2 * j];
					float num6 = array2[2 * j + 1];
					float num7 = array3[2 * j];
					float num8 = array3[2 * j + 1];
					if (num5 == noData || num6 == noData || num7 == noData || num8 == noData || float.IsNaN(num5 + num6 + num7 + num8))
					{
						array[j] = double.NaN;
						continue;
					}
					double num9 = (double)num7 - (double)num6;
					double num10 = ((double)num6 - (double)num5 + ((double)num8 - (double)num7)) / 2.0;
					array[j] = num9 - num10;
					num2 = Math.Max(num2, Math.Abs(array[j]) / 2.0);
					num3 += Math.Abs(array[j]);
					num4++;
				}
				int boundary = (flag ? tile2.Col0 : tile2.Row0);
				int start = (flag ? tile.Row0 : tile.Col0);
				_blend.Add(new SeamCorrection(tile.Name, tile2.Name, flag2, boundary, start, array, blendWidth));
				stats.Add(new SeamBlendStat(tile.Name, tile2.Name, flag2, blendWidth, (long)num4 * 2L * blendWidth, num2, (num4 > 0) ? (num3 / (double)num4) : 0.0));
			}
		}
		if (stats.Count > 0)
		{
			msgs.Add(new Msg("W352", Severity.Warn, System.FormattableString.Invariant($"Seam blending is ON (width {blendWidth} nodes): heights within {blendWidth} nodes of {stats.Count} tile seam(s) were changed by up to {stats.Max((SeamBlendStat s) => s.MaxChange):G6} m."), string.Join("; ", stats.Select((SeamBlendStat s) => System.FormattableString.Invariant($"{s.A}|{s.B}: max {s.MaxChange:G4} m"))), "The data does not need seam smoothing; the model no longer equals the tiles at those nodes."));
		}
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		float noData = Info.NoData;
		dest.Slice(0, (int)w.Count).Fill(noData);
		int[] array = null;
		double[] array2 = null;
		double[] array3 = null;
		bool[] array4 = null;
		foreach (var item3 in _tiles.Select((TilePlacement t, int i) => (t: t, i: i)))
		{
			TilePlacement item = item3.t;
			int item2 = item3.i;
			GridWindow gridWindow = w.Intersect(Rect(item));
			if (gridWindow.IsEmpty)
			{
				continue;
			}
			GridWindow window = new GridWindow(gridWindow.Col0 - item.Col0, gridWindow.Row0 - item.Row0, gridWindow.Cols, gridWindow.Rows);
			float[] array5 = new float[gridWindow.Count];
			Cancel.Poll();
			item.Source.Read(window, array5);
			float noData2 = item.Source.Info.NoData;
			for (int j = 0; j < gridWindow.Rows; j++)
			{
				if ((j & 0x3F) == 0)
				{
					Cancel.Poll();
				}
				for (int k = 0; k < gridWindow.Cols; k++)
				{
					float num = array5[j * gridWindow.Cols + k];
					if (num == noData2)
					{
						continue;
					}
					int num2 = (gridWindow.Row0 - w.Row0 + j) * w.Cols + (gridWindow.Col0 - w.Col0 + k);
					if (array == null)
					{
						array = new int[w.Count];
						Compat.Fill(array, -1);
						if (_anyAverage)
						{
							array2 = new double[w.Count];
							array3 = new double[w.Count];
							array4 = new bool[w.Count];
						}
					}
					if (array[num2] < 0)
					{
						dest[num2] = num;
						array[num2] = item2;
						if (array2 != null)
						{
							array2[num2] = num;
							array3[num2] = 1.0;
						}
						continue;
					}
					int num3 = array[num2];
					OverlapRule overlapRule = _rule[num3, item2];
					bool flag = overlapRule switch
					{
						OverlapRule.Last => true, 
						OverlapRule.NewestEdition => _meta[item2].Edition > _meta[num3].Edition, 
						OverlapRule.HighestDensity => _meta[item2].Points > _meta[num3].Points, 
						_ => false, 
					};
					if (overlapRule == OverlapRule.Average)
					{
						GridWindow ov = _ov[num3, item2];
						int col = gridWindow.Col0 + k;
						int row = gridWindow.Row0 + j;
						if (!array4[num2])
						{
							double num4 = Feather(_tiles[num3], item, col, row, ov);
							array2[num2] = num4 * (double)dest[num2];
							array3[num2] = num4;
						}
						double num5 = Feather(item, _tiles[num3], col, row, ov);
						array2[num2] += num5 * (double)num;
						array3[num2] += num5;
						array4[num2] = true;
						array[num2] = item2;
					}
					else if (flag)
					{
						dest[num2] = num;
						array[num2] = item2;
						if (array2 != null)
						{
							array2[num2] = num;
							array3[num2] = 1.0;
							array4[num2] = false;
						}
					}
				}
			}
		}
		if (array4 != null)
		{
			for (int l = 0; l < w.Count; l++)
			{
				if (array4[l] && array3[l] > 0.0)
				{
					dest[l] = (float)(array2[l] / array3[l]);
				}
			}
		}
		if (_blend.Count > 0)
		{
			ApplyBlend(w, dest, noData);
		}
	}

	private void ApplyBlend(GridWindow w, Span<float> dest, float nd)
	{
		foreach (SeamCorrection item in _blend)
		{
			for (int i = 0; i < item.Offset.Length; i++)
			{
				double num = item.Offset[i];
				if (double.IsNaN(num) || num == 0.0)
				{
					continue;
				}
				for (int j = 0; j < item.Width; j++)
				{
					double num2 = (double)(item.Width - j) / (double)item.Width;
					for (int k = 0; k < 2; k++)
					{
						int num3 = item.Start + i;
						int num4 = ((k == 0) ? (item.Boundary - 1 - j) : (item.Boundary + j));
						int num5 = (item.Vertical ? num3 : num4);
						int num6 = (item.Vertical ? num4 : num3);
						int num7 = num5 - w.Col0;
						int num8 = num6 - w.Row0;
						if (num7 >= 0 && num8 >= 0 && num7 < w.Cols && num8 < w.Rows)
						{
							int index = num8 * w.Cols + num7;
							if (dest[index] != nd)
							{
								dest[index] = (float)((double)dest[index] + ((k == 0) ? 0.5 : (-0.5)) * num * num2);
							}
						}
					}
				}
			}
		}
	}

	public IReadOnlyList<(int Col0, int Row0)> MissingTiles(int tileCols, int tileRows)
	{
		List<(int, int)> list = new List<(int, int)>();
		for (int r = 0; r < Info.Rows; r += tileRows)
		{
			int c;
			for (c = 0; c < Info.Cols; c += tileCols)
			{
				if (!_tiles.Any((TilePlacement t) => t.Col0 == c && t.Row0 == r))
				{
					list.Add((c, r));
				}
			}
		}
		return list;
	}

	public IReadOnlyList<SeamStat> SeamStats()
	{
		List<SeamStat> list = new List<SeamStat>();
		float noData = Info.NoData;
		foreach (TilePlacement tile in _tiles)
		{
			foreach (TilePlacement tile2 in _tiles)
			{
				Cancel.Poll();
				if ((object)tile == tile2)
				{
					continue;
				}
				GridInfo info = tile.Source.Info;
				GridInfo info2 = tile2.Source.Info;
				bool flag = tile2.Col0 == tile.Col0 + info.Cols && tile2.Row0 == tile.Row0 && info2.Rows == info.Rows;
				bool flag2 = tile2.Row0 == tile.Row0 + info.Rows && tile2.Col0 == tile.Col0 && info2.Cols == info.Cols;
				if (!flag && !flag2)
				{
					continue;
				}
				double num = 0.0;
				double num2 = 0.0;
				long num3 = 0L;
				long num4 = 0L;
				if (flag)
				{
					float[] array = new float[info.Rows * 2];
					float[] array2 = new float[info.Rows];
					tile.Source.Read(new GridWindow(info.Cols - 2, 0, 2, info.Rows), array);
					tile2.Source.Read(new GridWindow(0, 0, 1, info2.Rows), array2);
					for (int i = 0; i < info.Rows; i++)
					{
						float num5 = array[i * 2];
						float num6 = array[i * 2 + 1];
						float num7 = array2[i];
						if (num6 != noData && num7 != noData)
						{
							num += (double)Math.Abs(num7 - num6);
							num3++;
						}
						if (num5 != noData && num6 != noData)
						{
							num2 += (double)Math.Abs(num6 - num5);
							num4++;
						}
					}
				}
				else
				{
					float[] array3 = new float[info.Cols * 2];
					float[] array4 = new float[info.Cols];
					tile.Source.Read(new GridWindow(0, info.Rows - 2, info.Cols, 2), array3);
					tile2.Source.Read(new GridWindow(0, 0, info2.Cols, 1), array4);
					for (int j = 0; j < info.Cols; j++)
					{
						float num8 = array3[j];
						float num9 = array3[info.Cols + j];
						float num10 = array4[j];
						if (num9 != noData && num10 != noData)
						{
							num += (double)Math.Abs(num10 - num9);
							num3++;
						}
						if (num8 != noData && num9 != noData)
						{
							num2 += (double)Math.Abs(num9 - num8);
							num4++;
						}
					}
				}
				list.Add(new SeamStat(tile.Name, tile2.Name, flag2, num3, (num3 > 0) ? (num / (double)num3) : double.NaN, (num4 > 0) ? (num2 / (double)num4) : double.NaN, SpacingExact: true));
			}
		}
		return list;
	}
}
