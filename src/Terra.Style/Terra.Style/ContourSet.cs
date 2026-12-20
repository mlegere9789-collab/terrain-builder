using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Terra.Core;

namespace Terra.Style;

public sealed record ContourSet(List<Polyline> Lines, double Interval, double Start, int IndexEvery, ContourSmoothing Smoothing, ContourSmoothingMethod Method)
{
	public bool Smoothed => Smoothing != ContourSmoothing.Off;

	public int Count => Lines.Count;

	public double TotalLength
	{
		get
		{
			double num = 0.0;
			foreach (Polyline line in Lines)
			{
				for (int i = 1; i < line.Points.Count; i++)
				{
					(double, double, double) tuple = line.Points[i - 1];
					(double, double, double) tuple2 = line.Points[i];
					num += Math.Sqrt((tuple2.Item1 - tuple.Item1) * (tuple2.Item1 - tuple.Item1) + (tuple2.Item2 - tuple.Item2) * (tuple2.Item2 - tuple.Item2));
				}
			}
			return num;
		}
	}

	public string Hash()
	{
		IncrementalHash h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		byte[] b;
		try
		{
			b = new byte[8];
			foreach (Polyline line in Lines)
			{
				D(line.Level);
				h.AppendData(new byte[2]
				{
					line.IsIndex ? ((byte)1) : ((byte)0),
					line.Closed ? ((byte)1) : ((byte)0)
				});
				D(line.Points.Count);
				foreach (var point in line.Points)
				{
					D(point.x);
					D(point.y);
					D(point.z);
				}
			}
			return Compat.ToHexString(h.GetHashAndReset()).ToLowerInvariant();
		}
		finally
		{
			if (h != null)
			{
				((IDisposable)h).Dispose();
			}
		}
		void D(double d)
		{
			Compat.TryWriteBytes(b, d);
			h.AppendData(b);
		}
	}
}
