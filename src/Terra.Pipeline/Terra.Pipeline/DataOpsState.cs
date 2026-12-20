using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.Surface;

namespace Terra.Pipeline;

public sealed class DataOpsState : IDisposable
{
	public IElevationSource BuildSource { get; init; }

	public IElevationSource VerifySource { get; init; }

	public GridWindow Window { get; init; }

	public SmoothingReport? Smoothing { get; init; }

	public WaterReport? Water { get; init; }

	public FillReport? Fill { get; init; }

	public bool[]? FilledNode { get; init; }

	public bool[]? WaterNode { get; init; }

	public double MaxChangeFromSource { get; init; }

	public long NodesChangedFromSource { get; init; }

	public bool NewFill { get; init; }

	public List<string> Notes { get; } = new List<string>();


	public List<IDisposable> Handles { get; } = new List<IDisposable>();


	public List<string> Stamps { get; } = new List<string>();


	public bool ValuesModified => Stamps.Count > 0;

	public void Dispose()
	{
		foreach (IDisposable handle in Handles)
		{
			handle.Dispose();
		}
		Handles.Clear();
	}

	public SurfaceOptions Adjust(SurfaceOptions o)
	{
		if (NewFill)
		{
			return new SurfaceOptions
			{
				Mode = o.Mode,
				Diagonal = o.Diagonal,
				MaxError = o.MaxError,
				FaceBudget = o.FaceBudget,
				Nodata = NodataPolicy.Void,
				FillConstant = o.FillConstant,
				MaxFillDistance = o.MaxFillDistance,
				NurbsBlock = o.NurbsBlock,
				NurbsDegree = o.NurbsDegree,
				NurbsOverlap = o.NurbsOverlap,
				Smoothing = 0.0
			};
		}
		return o;
	}

	public static bool[]? Crop(GridWindow from, bool[]? mask, GridWindow to, bool[]? aoiMask)
	{
		if (mask == null)
		{
			return null;
		}
		bool[] array = new bool[to.Count];
		bool flag = false;
		for (int i = 0; i < to.Rows; i++)
		{
			for (int j = 0; j < to.Cols; j++)
			{
				int num = to.Col0 + j - from.Col0;
				int num2 = to.Row0 + i - from.Row0;
				if (num >= 0 && num2 >= 0 && num < from.Cols && num2 < from.Rows)
				{
					bool flag2 = mask[num2 * from.Cols + num] && (aoiMask == null || aoiMask[i * to.Cols + j]);
					array[i * to.Cols + j] = flag2;
					flag = flag || flag2;
				}
			}
		}
		if (!flag)
		{
			return null;
		}
		return array;
	}
}
