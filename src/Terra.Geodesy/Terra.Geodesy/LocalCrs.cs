using System;
using System.Collections.Generic;

namespace Terra.Geodesy;

public sealed class LocalCrs : ICrs
{
	public string Id { get; }

	public string Name { get; }

	public CrsKind Kind => CrsKind.Local;

	public ICrs Parent { get; }

	public double A11 { get; }

	public double A12 { get; }

	public double A21 { get; }

	public double A22 { get; }

	public double Tx { get; }

	public double Ty { get; }

	public double ZOffset { get; }

	public double ZScale { get; }

	public string AxisDirections => "EN";

	public IReadOnlyList<string> Notes { get; }

	public double[]? AreaOfUse => Parent.AreaOfUse;

	public LocalCrs(string name, ICrs parent, double a11, double a12, double a21, double a22, double tx, double ty, double zOffset = 0.0, double zScale = 1.0, string id = "")
	{
		if (parent.Kind != CrsKind.Projected && parent.Kind != CrsKind.Local && parent.Kind != CrsKind.Compound)
		{
			throw new CrsException("A local CRS needs a projected (or local / compound) parent.");
		}
		if (Math.Abs(a11 * a22 - a12 * a21) < 1E-300)
		{
			throw new CrsException("The local CRS matrix is singular.");
		}
		Id = id;
		Name = name;
		Parent = parent;
		A11 = a11;
		A12 = a12;
		A21 = a21;
		A22 = a22;
		Tx = tx;
		Ty = ty;
		ZOffset = zOffset;
		ZScale = zScale;
		Notes = new string[1] { "Local engineering system: not an official CRS; the stored matrix is the only link to the parent." };
	}

	public static LocalCrs FromOrigin(string name, ICrs parent, double originE, double originN, double rotationDeg = 0.0, double scale = 1.0, double zOffset = 0.0)
	{
		double num = rotationDeg * Math.PI / 180.0;
		double num2 = Math.Cos(num) * scale;
		double num3 = Math.Sin(num) * scale;
		return new LocalCrs(name, parent, num2, 0.0 - num3, num3, num2, originE, originN, zOffset);
	}

	public void ToParent(double x, double y, out double e, out double n)
	{
		e = Tx + A11 * x + A12 * y;
		n = Ty + A21 * x + A22 * y;
	}

	public void FromParent(double e, double n, out double x, out double y)
	{
		double num = A11 * A22 - A12 * A21;
		double num2 = e - Tx;
		double num3 = n - Ty;
		x = (A22 * num2 - A12 * num3) / num;
		y = ((0.0 - A21) * num2 + A11 * num3) / num;
	}

	public override string ToString()
	{
		return Name + " [local on " + Parent.Name + "]";
	}
}
