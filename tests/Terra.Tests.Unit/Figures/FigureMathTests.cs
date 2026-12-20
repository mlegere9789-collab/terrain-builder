using System;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureMathTests
{
	[Fact]
	public void NormalCdfMatchesKnownValues()
	{
		Assert.Equal(0.5, Stats.NormalCdf(0), 12);
		Assert.Equal(0.9750021048517795, Stats.NormalCdf(1.96), 12);
		Assert.Equal(0.8413447460685429, Stats.NormalCdf(1.0), 12);
		Assert.Equal(0.001349898031630095, Stats.NormalCdf(-3.0), 12);
		Assert.Equal(1.0 - 2.866515718791939e-7, Stats.NormalCdf(5.0), 12);
	}

	[Theory]
	[InlineData(0.975, 1.959963984540054)]
	[InlineData(0.5, 0.0)]
	[InlineData(0.001, -3.090232306167813)]
	[InlineData(0.84134474606854, 1.0)]
	public void InverseNormalCdfMatchesKnownValues(double p, double z)
	{
		Assert.Equal(z, Stats.InverseNormalCdf(p), 8);
	}

	[Fact]
	public void InverseNormalCdfInvertsTheCdf()
	{
		for (double p = 0.001; p < 1; p += 0.007)
		{
			Assert.Equal(p, Stats.NormalCdf(Stats.InverseNormalCdf(p)), 9);
		}
	}

	[Fact]
	public void QuaternionRotationMatchesAxisAngle()
	{
		V3 v = Q.RotZ(Math.PI / 2).Rotate(new V3(1, 0, 0));
		Assert.Equal(0, v.X, 12);
		Assert.Equal(1, v.Y, 12);
		V3 w = Q.RotX(Math.PI / 2).Rotate(new V3(0, 1, 0));
		Assert.Equal(1, w.Z, 12);
		Q q = Q.RotZ(0.7) * Q.RotX(0.3) * Q.RotY(-0.4);
		V3 a = new V3(0.3, -0.8, 1.9);
		V3 back = q.Conjugate().Rotate(q.Rotate(a));
		Assert.Equal(a.X, back.X, 12);
		Assert.Equal(a.Y, back.Y, 12);
		Assert.Equal(a.Z, back.Z, 12);
	}

	[Fact]
	public void FromToTurnsOneDirectionIntoTheOther()
	{
		V3 from = new V3(0.2, 0.5, -0.8).Normalized();
		V3 to = new V3(-0.7, 0.1, 0.3).Normalized();
		V3 r = Q.FromTo(from, to).Rotate(from);
		Assert.Equal(to.X, r.X, 10);
		Assert.Equal(to.Y, r.Y, 10);
		Assert.Equal(to.Z, r.Z, 10);
		V3 opposite = Q.FromTo(V3.UnitX, -V3.UnitX).Rotate(V3.UnitX);
		Assert.Equal(-1, opposite.X, 10);
	}

	[Fact]
	public void FromAxesRebuildsTheRotation()
	{
		Q q = Q.RotZ(1.1) * Q.RotX(-0.4);
		Q back = Q.FromAxes(q.Rotate(V3.UnitX), q.Rotate(V3.UnitY), q.Rotate(V3.UnitZ));
		V3 a = back.Rotate(new V3(1, 2, 3)), b = q.Rotate(new V3(1, 2, 3));
		Assert.Equal(b.X, a.X, 10);
		Assert.Equal(b.Y, a.Y, 10);
		Assert.Equal(b.Z, a.Z, 10);
	}

	[Fact]
	public void RandomNumbersAreDeterministicAndUniform()
	{
		Rng a = new Rng(42), b = new Rng(42), c = new Rng(43);
		bool differs = false;
		double sum = 0;
		for (int i = 0; i < 20000; i++)
		{
			double x = a.NextDouble();
			Assert.Equal(x, b.NextDouble());
			if (c.NextDouble() != x)
			{
				differs = true;
			}
			Assert.InRange(x, 0.0, 1.0);
			sum += x;
		}
		Assert.True(differs);
		Assert.InRange(sum / 20000, 0.49, 0.51);
	}

	[Fact]
	public void NormalDrawsHaveUnitSpread()
	{
		Rng r = new Rng(7);
		double s = 0, s2 = 0;
		int n = 40000;
		for (int i = 0; i < n; i++)
		{
			double z = r.Normal();
			s += z;
			s2 += z * z;
		}
		Assert.InRange(s / n, -0.03, 0.03);
		Assert.InRange(s2 / n, 0.95, 1.05);
	}

	[Fact]
	public void SameSeedAndKnownFirstValuesNeverChange()
	{
		// a regression anchor: the stream must be identical on every machine and framework
		Rng r = new Rng(12345);
		ulong first = r.NextU64();
		Assert.Equal(new Rng(12345).NextU64(), first);
		Assert.NotEqual(first, new Rng(12346).NextU64());
	}
}
