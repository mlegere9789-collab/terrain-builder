using System;
using System.Collections.Generic;

namespace Terra.Core;

public sealed class AnalyticSource : IElevationSource
{
	private readonly Func<double, double, double> _f;

	private readonly Func<int, int, bool>? _nodata;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public AnalyticSource(GridInfo info, Func<double, double, double> f, Func<int, int, bool>? nodata = null, string name = "analytic")
	{
		Info = info;
		_f = f;
		_nodata = nodata;
		Provenance = new SourceProvenance(new string[1] { name }, new string[1] { "" }, new Dictionary<string, string>());
	}

	public void Read(GridWindow w, Span<float> destination)
	{
		if (destination.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		GridWindow full = Info.Full;
		GridWindow inter = w.Intersect(full);
		float nd = Info.NoData;
		destination.Slice(0, (int)w.Count).Fill(nd);
		if (inter.IsEmpty)
		{
			return;
		}
		float[] tmp = new float[w.Count];
		Compat.Fill(tmp, nd);
		Par.ForBlocks(inter.Rows, 16, delegate(long r0, long r1)
		{
			for (long num = r0; num < r1; num++)
			{
				int num2 = inter.Row0 + (int)num;
				double arg = Info.Y(num2);
				long num3 = (long)(num2 - w.Row0) * (long)w.Cols;
				for (int i = 0; i < inter.Cols; i++)
				{
					int num4 = inter.Col0 + i;
					tmp[num3 + (num4 - w.Col0)] = ((_nodata != null && _nodata(num4, num2)) ? nd : ((float)_f(Info.X(num4), arg)));
				}
			}
		});
		tmp.AsSpan().CopyTo(destination);
	}
}
