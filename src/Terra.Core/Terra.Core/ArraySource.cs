using System;

namespace Terra.Core;

public sealed class ArraySource : IElevationSource
{
	private readonly float[] _v;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public ArraySource(GridInfo info, float[] values, SourceProvenance? prov = null)
	{
		if (values.LongLength != info.NodeCount)
		{
			throw new ArgumentException("size mismatch");
		}
		Info = info;
		_v = values;
		Provenance = prov ?? SourceProvenance.Empty;
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		for (int i = 0; i < w.Rows; i++)
		{
			for (int j = 0; j < w.Cols; j++)
			{
				int num = w.Col0 + j;
				int num2 = w.Row0 + i;
				dest[i * w.Cols + j] = ((num >= 0 && num2 >= 0 && num < Info.Cols && num2 < Info.Rows) ? _v[(long)num2 * (long)Info.Cols + num] : Info.NoData);
			}
		}
	}
}
