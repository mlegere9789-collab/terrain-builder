using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Flora;

namespace Terra.Tests.Flora;

internal static class Repo
{
	private static string _root;

	public static string Root
	{
		get
		{
			if (_root == null)
			{
				string d = AppContext.BaseDirectory;
				while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
				{
					d = Path.GetDirectoryName(d);
				}
				_root = d ?? throw new InvalidOperationException("repository root (Terrain.sln) not found above " + AppContext.BaseDirectory);
			}
			return _root;
		}
	}

	public static string Path_(params string[] parts)
	{
		return Path.Combine(new string[] { Root }.Concat(parts).ToArray());
	}

	public static string Read(params string[] parts)
	{
		return File.ReadAllText(Path_(parts));
	}

	public static IEnumerable<string> SourceFiles(string dir, string pattern = "*.cs")
	{
		return Directory.GetFiles(Path_(dir), pattern, SearchOption.AllDirectories).Where((string f) => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)).OrderBy((string f) => f, StringComparer.Ordinal);
	}
}

internal static class Shapes
{
	public static List<Vec2> Square(double s, double x0 = 0, double y0 = 0)
	{
		return new List<Vec2> { new Vec2(x0, y0), new Vec2(x0 + s, y0), new Vec2(x0 + s, y0 + s), new Vec2(x0, y0 + s) };
	}

	public static List<Vec2> LShape()
	{
		return new List<Vec2> { new Vec2(0, 0), new Vec2(20, 0), new Vec2(20, 8), new Vec2(8, 8), new Vec2(8, 20), new Vec2(0, 20) };
	}

	public static List<Vec2> Star(int points, double rOuter, double rInner, double cx = 0, double cy = 0)
	{
		List<Vec2> p = new List<Vec2>();
		for (int i = 0; i < points * 2; i++)
		{
			double r = (i % 2 == 0) ? rOuter : rInner;
			double a = Math.PI * i / points;
			p.Add(new Vec2(cx + r * Math.Cos(a), cy + r * Math.Sin(a)));
		}
		return p;
	}

	public static List<Vec2> Comb()
	{
		return new List<Vec2> { new Vec2(0, 0), new Vec2(30, 0), new Vec2(30, 10), new Vec2(26, 10), new Vec2(26, 4), new Vec2(22, 4), new Vec2(22, 10), new Vec2(18, 10), new Vec2(18, 4), new Vec2(14, 4), new Vec2(14, 10), new Vec2(10, 10), new Vec2(10, 4), new Vec2(6, 4), new Vec2(6, 10), new Vec2(0, 10) };
	}

	/// <summary>A random star-shaped (hence simple) polygon.</summary>
	public static List<Vec2> RandomStar(ulong seed, int n)
	{
		Rng r = new Rng(seed);
		List<Vec2> p = new List<Vec2>();
		for (int i = 0; i < n; i++)
		{
			double a = 2 * Math.PI * (i + r.Range(0, 0.8)) / n;
			double rad = r.Range(4, 20);
			p.Add(new Vec2(rad * Math.Cos(a), rad * Math.Sin(a)));
		}
		return p;
	}
}

/// <summary>Tests that read or change the global language run alone so that none of them sees another's setting.</summary>
[Xunit.CollectionDefinition("Localization", DisableParallelization = true)]
public sealed class LocalizationCollection
{
}
