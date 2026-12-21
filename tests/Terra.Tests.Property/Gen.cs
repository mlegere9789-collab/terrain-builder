using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Terra.Tests.Property;

/// <summary>
/// A small seeded case generator. A property is run for many seeds; the same seed always draws the same case, and a failure message carries the seed,
/// so a counter-example found once is reproduced exactly (run <c>Property.Cases(...)</c> with that single seed).
/// </summary>
internal sealed class Gen
{
	public int Seed { get; }

	private readonly Random _r;

	public Gen(int seed)
	{
		Seed = seed;
		_r = new Random(seed);
	}

	public int Int(int lo, int hi) => _r.Next(lo, hi + 1);

	/// <summary>A number from a short grid of dyadic values (multiples of 1/16 within the range), so that float32 heights built from them are exact.</summary>
	public double Dyadic(double lo, double hi)
	{
		int steps = (int)Math.Round((hi - lo) * 16);
		return lo + _r.Next(0, steps + 1) / 16.0;
	}

	public double Real(double lo, double hi) => lo + (hi - lo) * _r.NextDouble();

	public bool Chance(double p) => _r.NextDouble() < p;

	public T Pick<T>(IList<T> items) => items[_r.Next(items.Count)];

	public int[] Shuffled(int n)
	{
		int[] a = Enumerable.Range(0, n).ToArray();
		for (int i = n - 1; i > 0; i--)
		{
			int j = _r.Next(i + 1);
			(a[i], a[j]) = (a[j], a[i]);
		}
		return a;
	}
}

internal static class Property
{
	/// <summary>Runs <paramref name="body"/> for <paramref name="count"/> seeds starting at <paramref name="first"/>; any failure is rethrown with the seed that produced it.</summary>
	public static void Cases(int count, Action<Gen> body, int first = 1)
	{
		for (int seed = first; seed < first + count; seed++)
		{
			try
			{
				body(new Gen(seed));
			}
			catch (Xunit.Sdk.XunitException ex)
			{
				throw new Xunit.Sdk.XunitException("property failed for seed " + seed + ": " + ex.Message, ex);
			}
			catch (Exception ex) when (!(ex is Xunit.Sdk.XunitException))
			{
				throw new InvalidOperationException("property threw for seed " + seed + ": " + ex.GetType().Name + ": " + ex.Message, ex);
			}
		}
	}
}
