using System;
using System.Collections.Generic;
using System.IO;
using Terra.Core;
using Terra.IO;
using Terra.Surface;

namespace Terra.Pipeline;

public static class DataOpsStage
{
	public static SmoothingOptions EffectiveSmoothing(Job job)
	{
		SmoothingOptions smoothing = job.DataOps.Smoothing;
		if (smoothing.Enabled)
		{
			return smoothing;
		}
		if (!(job.Surface.Smoothing > 0.0))
		{
			return smoothing;
		}
		return new SmoothingOptions
		{
			Method = SmoothingMethod.Gaussian,
			Strength = job.Surface.Smoothing
		};
	}

	public static bool IsNewFill(NodataPolicy p)
	{
		if ((uint)(p - 3) <= 3u)
		{
			return true;
		}
		return false;
	}

	public static bool Needed(Job job)
	{
		if (!EffectiveSmoothing(job).Enabled && !job.DataOps.SeaLevel.Detect && !job.DataOps.SeaLevel.Flatten && !job.Style.Masks.ColorWater)
		{
			return IsNewFill(job.Surface.Nodata);
		}
		return true;
	}

	public static IElevationSource OpenOther(FillOptions fo, DataOpsState? owner = null)
	{
		if (fo.OtherSourcePath.Length == 0)
		{
			throw new TerraException(new Msg("E180", Severity.Block, "Fill from another source needs a source file.", "", "Choose the coarser model to use for the holes."));
		}
		if (!File.Exists(fo.OtherSourcePath))
		{
			throw new TerraException(Messages.E101("missing file " + fo.OtherSourcePath));
		}
		string text = Hashing.Sha256File(fo.OtherSourcePath);
		if (fo.OtherSourceSha256.Length > 0 && !string.Equals(fo.OtherSourceSha256, text, StringComparison.OrdinalIgnoreCase))
		{
			throw new TerraException(new Msg("E103", Severity.Block, "The fill source changed since the job was saved.", Path.GetFileName(fo.OtherSourcePath), "Check the file; update the job's hash only if you intend to use the new data."));
		}
		fo.OtherSourceSha256 = text;
		IElevationSource elevationSource;
		if (FileDetect.DetectFile(fo.OtherSourcePath) != FileKind.EsriAscii)
		{
			elevationSource = GeoTiffSource.OpenNorthUp(fo.OtherSourcePath, text);
		}
		else
		{
			IElevationSource elevationSource2 = new AsciiGridSource(fo.OtherSourcePath);
			elevationSource = elevationSource2;
		}
		if (elevationSource is IDisposable item)
		{
			owner?.Handles.Add(item);
		}
		return elevationSource;
	}

	public static GridWindow Expand(GridWindow w, int m, GridInfo g)
	{
		return new GridWindow(w.Col0 - m, w.Row0 - m, w.Cols + 2 * m, w.Rows + 2 * m).Intersect(g.Full);
	}

	public static DataOpsState? Apply(Job job, IElevationSource source, IReadOnlyList<Aoi> parts, BuildLog log, List<Msg> messages, IElevationSource? fillSource = null, Progress? progress = null)
	{
		if (!Needed(job))
		{
			return null;
		}
		GridInfo g = source.Info;
		DataOpsOptions dataOps = job.DataOps;
		SmoothingOptions smoothingOptions = EffectiveSmoothing(job);
		GridWindow w = default(GridWindow);
		bool flag = true;
		foreach (Aoi part in parts)
		{
			GridWindow gridWindow = part.NodeWindow(g).Intersect(g.Full);
			if (!gridWindow.IsEmpty)
			{
				GridWindow gridWindow3;
				if (!flag)
				{
					GridWindow gridWindow2 = new GridWindow(Math.Min(w.Col0, gridWindow.Col0), Math.Min(w.Row0, gridWindow.Row0), 0, 0);
					gridWindow2.Cols = Math.Max(w.Col1, gridWindow.Col1) - Math.Min(w.Col0, gridWindow.Col0);
					gridWindow2.Rows = Math.Max(w.Row1, gridWindow.Row1) - Math.Min(w.Row0, gridWindow.Row0);
					gridWindow3 = gridWindow2;
				}
				else
				{
					gridWindow3 = gridWindow;
				}
				w = gridWindow3;
				flag = false;
			}
		}
		if (flag)
		{
			throw new TerraException(Messages.E130("no area of interest intersects the data"));
		}
		int m = ((dataOps.BufferMeters > 0.0) ? ((int)Math.Ceiling(dataOps.BufferMeters / g.Step) + 1) : 0) + (smoothingOptions.Enabled ? Smoothing.Margin(smoothingOptions) : 0);
		w = Expand(w, m, g);
		int cols = w.Cols;
		int rows = w.Rows;
		float noData = g.NoData;
		float[] array = new float[w.Count];
		source.Read(w, array);
		progress?.Step("data operations", 0.12);
		bool[] array2 = new bool[w.Count];
		foreach (Aoi part2 in parts)
		{
			GridWindow w2 = part2.NodeWindow(g).Intersect(g.Full);
			if (w2.IsEmpty)
			{
				continue;
			}
			bool[] array3 = part2.NodeMask(g, w2);
			for (int i = 0; i < w2.Rows; i++)
			{
				for (int j = 0; j < w2.Cols; j++)
				{
					if (array3 == null || array3[i * w2.Cols + j])
					{
						array2[(w2.Row0 + i - w.Row0) * cols + (w2.Col0 + j - w.Col0)] = true;
					}
				}
			}
		}
		float[] array4 = (float[])array.Clone();
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		WaterReport waterReport = null;
		bool[] array5 = null;
		if (dataOps.SeaLevel.Detect || dataOps.SeaLevel.Flatten || job.Style.Masks.ColorWater)
		{
			(array5, waterReport) = SeaLevel.Detect(array4, cols, rows, noData, dataOps.SeaLevel, g.Step * g.Step);
			if (dataOps.SeaLevel.Flatten)
			{
				waterReport = SeaLevel.Flatten(array4, array5, waterReport);
				if (waterReport.Flattened > 0)
				{
					list2.Add("FLATTENED");
				}
				messages.Add(new Msg("W353", Severity.Warn, $"Water areas were flattened to exactly 0 m ({waterReport.Flattened:N0} nodes changed, up to {waterReport.MaxChange:G6} m).", waterReport.Describe(), "Heights at those nodes no longer equal the data; the model is labelled FLATTENED."));
			}
			list.Add(waterReport.Describe());
			log.Add("water", waterReport.Describe());
		}
		SmoothingReport smoothingReport = null;
		float[] before = array4;
		if (smoothingOptions.Enabled)
		{
			array4 = Smoothing.Apply(array4, cols, rows, noData, smoothingOptions);
			smoothingReport = Smoothing.Compare(before, array4, cols, rows, noData, smoothingOptions, null, array2, w.Col0, w.Row0);
			list2.Add("SMOOTHED");
			list.Add(smoothingReport.Describe());
			log.Add("smoothing", smoothingReport.Describe());
			messages.Add(Messages.W308());
			messages.Add(new Msg("W350", Severity.Warn, smoothingReport.Describe(), "", "Disable smoothing for a verified model."));
		}
		float[] array6 = array4;
		float[] array7 = array6;
		FillReport fillReport = null;
		bool[] array8 = null;
		bool flag2 = IsNewFill(job.Surface.Nodata);
		if (flag2)
		{
			array7 = (float[])array6.Clone();
			double maxGapNodes = job.Surface.MaxFillDistance / g.Step;
			IElevationSource other = null;
			if (job.Surface.Nodata == NodataPolicy.OtherSource)
			{
				other = fillSource ?? null;
				maxGapNodes = ((dataOps.Fill.OtherSourceMaxGap > 0.0) ? (dataOps.Fill.OtherSourceMaxGap / g.Step) : double.PositiveInfinity);
			}
			(bool[] filled, FillReport report) tuple2 = GapFill.Fill(array7, cols, rows, noData, job.Surface.Nodata, dataOps.Fill, maxGapNodes, null, (int c, int r) => g.X(c), (int c, int r) => g.Y(r), other, w, progress);
			array8 = tuple2.filled;
			fillReport = tuple2.report;
			for (int k = 0; k < array8.Length; k++)
			{
				if (!array2[k])
				{
					array8[k] = false;
				}
			}
			list.Add(fillReport.Describe());
			log.Add("nodata", fillReport.Describe());
			if (fillReport.Remaining > 0)
			{
				messages.Add(new Msg("W351", Severity.Warn, $"{fillReport.Remaining:N0} nodata nodes were left void (holes deeper than the maximum fill distance or outside the other source).", fillReport.Describe(), "Raise the maximum fill distance or choose another method."));
			}
		}
		double num = 0.0;
		long num2 = 0L;
		for (int l = 0; l < array.Length; l++)
		{
			if (array2[l] && array[l] != noData && !float.IsNaN(array[l]))
			{
				double num3 = Math.Abs((double)array6[l] - (double)array[l]);
				if (num3 > 0.0)
				{
					num2++;
					num = Math.Max(num, num3);
				}
			}
		}
		bool flag3 = list2.Count > 0;
		SourceProvenance provenance = source.Provenance;
		IElevationSource elevationSource;
		if (!(flag2 || flag3))
		{
			elevationSource = source;
		}
		else
		{
			IElevationSource elevationSource2 = new OpsSource(g, w, array7, provenance);
			elevationSource = elevationSource2;
		}
		IElevationSource buildSource = elevationSource;
		IElevationSource elevationSource3;
		if (!flag3)
		{
			elevationSource3 = source;
		}
		else
		{
			IElevationSource elevationSource2 = new OpsSource(g, w, array6, provenance);
			elevationSource3 = elevationSource2;
		}
		IElevationSource verifySource = elevationSource3;
		DataOpsState dataOpsState = new DataOpsState();
		dataOpsState.BuildSource = buildSource;
		dataOpsState.VerifySource = verifySource;
		dataOpsState.Window = w;
		dataOpsState.Smoothing = smoothingReport;
		dataOpsState.Water = waterReport;
		dataOpsState.Fill = fillReport;
		dataOpsState.FilledNode = array8;
		dataOpsState.WaterNode = array5;
		dataOpsState.MaxChangeFromSource = num;
		dataOpsState.NodesChangedFromSource = num2;
		dataOpsState.NewFill = flag2;
		dataOpsState.Notes.AddRange(list);
		dataOpsState.Stamps.AddRange(list2);
		return dataOpsState;
	}
}
