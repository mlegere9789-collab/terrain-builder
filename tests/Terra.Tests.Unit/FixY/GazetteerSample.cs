using System;
using System.Collections.Generic;
using System.Linq;
using Terra.AnyPlace;

namespace Terra.Tests.FixY;

/// <summary>
/// The list of places is cut into shards and holds millions of rows: the tests that read "every place" read it once, in one pass, and keep a sample (every 25th place) and the large places (a city of 100,000 and over,
/// and every row of rank 3 and over, which holds the hand-made rows). The pass is shared by every test of the process.
/// </summary>
internal static class GazetteerSample
{
	private static readonly Lazy<(List<GazetteerPlace> Every25th, List<GazetteerPlace> Large, int Total)> Once = new Lazy<(List<GazetteerPlace>, List<GazetteerPlace>, int)>(Read, true);

	private static (List<GazetteerPlace>, List<GazetteerPlace>, int) Read()
	{
		List<GazetteerPlace> every = new List<GazetteerPlace>();
		List<GazetteerPlace> large = new List<GazetteerPlace>();
		int n = 0;
		foreach (GazetteerPlace p in Gazetteer.Enumerate())
		{
			if (n % 25 == 0)
			{
				every.Add(p);
			}
			if (p.PopK >= 100 || p.Rank >= 3)
			{
				large.Add(p);
			}
			n++;
		}
		return (every, large, n);
	}

	public static IReadOnlyList<GazetteerPlace> Every25th => Once.Value.Every25th;

	public static IReadOnlyList<GazetteerPlace> Large => Once.Value.Large;

	/// <summary>The number of places the pass counted (equal to <see cref="Gazetteer.Count"/>).</summary>
	public static int Total => Once.Value.Total;
}
