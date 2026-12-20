using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class ConvertedElevationSource : IElevationSource
{
	private readonly IElevationSource _inner;

	private readonly IHeightModel _model;

	private readonly bool _toOrthometric;

	private readonly CrsTransformer _toGeographic;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public long NodesOutsideGrid { get; private set; }

	public (double Min, double Max) SeparationRange { get; }

	public bool ToOrthometric => _toOrthometric;

	public IHeightModel Model => _model;

	public ConvertedElevationSource(IElevationSource inner, IHeightModel model, bool toOrthometric, string targetVertical)
	{
		_inner = inner;
		_model = model;
		_toOrthometric = toOrthometric;
		GridInfo info = inner.Info;
		// no coordinate system is never replaced by a national one: a grid that names none cannot be converted between height systems (E201)
		ModelCrs.RequireNamed(info.Horizontal);
		_toGeographic = CrsTransformer.Create(CrsParser.Parse(info.Horizontal), CrsRegistry.Get("EPSG:4258"), new TransformOptions
		{
			AllowBallpark = false
		});
		Info = info with
		{
			Vertical = targetVertical
		};
		double num = double.MaxValue;
		double num2 = double.MinValue;
		(int, int)[] array = new(int, int)[5]
		{
			(0, 0),
			(info.Cols - 1, 0),
			(0, info.Rows - 1),
			(info.Cols - 1, info.Rows - 1),
			(info.Cols / 2, info.Rows / 2)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (col, row) = array[i];
			if (TrySeparation(info.X(col), info.Y(row), out var n))
			{
				num = Math.Min(num, n);
				num2 = Math.Max(num2, n);
			}
		}
		SeparationRange = (Min: num, Max: num2);
		Dictionary<string, string> dictionary = new Dictionary<string, string>(Compat.Copy(inner.Provenance.Sidecar))
		{
			["vertical.conversion"] = (toOrthometric ? "ellipsoidal height -> normal altitude (H = h - N)" : "normal altitude -> ellipsoidal height (h = H + N)"),
			["vertical.model"] = model.Name,
			["vertical.model_description"] = model.Description,
			["vertical.target"] = targetVertical
		};
		if (model is HeightGrid heightGrid && heightGrid.Sha256.Length > 0)
		{
			dictionary["vertical.model_sha256"] = heightGrid.Sha256;
		}
		Provenance = new SourceProvenance(inner.Provenance.Paths, inner.Provenance.Sha256, dictionary);
	}

	/// <summary>True when the height model has a value at this position (x, y in the coordinate system of the data).</summary>
	public bool Covers(double x, double y)
	{
		return TrySeparation(x, y, out _);
	}

	private bool TrySeparation(double x, double y, out double n)
	{
		var (lonDeg, latDeg, _) = _toGeographic.Transform(x, y);
		return _model.TryGetSeparation(lonDeg, latDeg, out n);
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		_inner.Read(w, dest);
		long num = 0L;
		float noData = Info.NoData;
		for (int i = 0; i < w.Rows; i++)
		{
			int row = w.Row0 + i;
			for (int j = 0; j < w.Cols; j++)
			{
				float num2 = dest[i * w.Cols + j];
				if (num2 != noData && !float.IsNaN(num2))
				{
					if (!TrySeparation(Info.X(w.Col0 + j), Info.Y(row), out var n))
					{
						dest[i * w.Cols + j] = noData;
						num++;
					}
					else
					{
						dest[i * w.Cols + j] = (float)(_toOrthometric ? ((double)num2 - n) : ((double)num2 + n));
					}
				}
			}
		}
		NodesOutsideGrid += num;
	}
}
