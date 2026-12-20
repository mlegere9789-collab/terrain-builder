using System;

namespace Terra.Core;

public sealed class PointSet
{
	public double[] X = new double[1024];

	public double[] Y = new double[1024];

	public double[] Z = new double[1024];

	public byte[] Class = new byte[1024];

	public byte[] ReturnNumber = new byte[1024];

	public byte[] NumberOfReturns = new byte[1024];

	public ushort[] Intensity = new ushort[1024];

	public int Count { get; private set; }

	public void Add(double x, double y, double z, byte cls, byte rn, byte nr, ushort inten)
	{
		if (Count == X.Length)
		{
			int newSize = Count * 2;
			Array.Resize(ref X, newSize);
			Array.Resize(ref Y, newSize);
			Array.Resize(ref Z, newSize);
			Array.Resize(ref Class, newSize);
			Array.Resize(ref ReturnNumber, newSize);
			Array.Resize(ref NumberOfReturns, newSize);
			Array.Resize(ref Intensity, newSize);
		}
		X[Count] = x;
		Y[Count] = y;
		Z[Count] = z;
		Class[Count] = cls;
		ReturnNumber[Count] = rn;
		NumberOfReturns[Count] = nr;
		Intensity[Count] = inten;
		Count++;
	}

	public void AddRange(PointSet o)
	{
		for (int i = 0; i < o.Count; i++)
		{
			Add(o.X[i], o.Y[i], o.Z[i], o.Class[i], o.ReturnNumber[i], o.NumberOfReturns[i], o.Intensity[i]);
		}
	}
}
