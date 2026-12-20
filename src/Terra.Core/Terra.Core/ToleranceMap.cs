using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public sealed class ToleranceMap
{
	public GridWindow Window { get; }

	public ushort[] ClassOf { get; }

	public ToleranceClass[] Classes { get; }

	public string[] ZoneNames { get; }

	public double[] ZoneErrors { get; }

	public double BaseError => ZoneErrors[0];

	private ToleranceMap(GridWindow w, ushort[] cls, ToleranceClass[] classes, string[] names, double[] errs)
	{
		Window = w;
		ClassOf = cls;
		Classes = classes;
		ZoneNames = names;
		ZoneErrors = errs;
	}

	public double LimitOfClass(int cls)
	{
		ToleranceClass toleranceClass = Classes[cls];
		double num = double.PositiveInfinity;
		int[] zones = toleranceClass.Zones;
		foreach (int num2 in zones)
		{
			num = Math.Min(num, ZoneErrors[num2]);
		}
		if (toleranceClass.Zones.Length == 0 || toleranceClass.OnBoundary)
		{
			num = Math.Min(num, ZoneErrors[0]);
		}
		return num;
	}

	public int OwnerOfClass(int cls)
	{
		ToleranceClass toleranceClass = Classes[cls];
		double num = double.PositiveInfinity;
		int result = 0;
		if (toleranceClass.Zones.Length == 0 || toleranceClass.OnBoundary)
		{
			num = ZoneErrors[0];
			result = 0;
		}
		foreach (int item in toleranceClass.Zones.OrderBy((int i) => i))
		{
			if (ZoneErrors[item] < num)
			{
				num = ZoneErrors[item];
				result = item;
			}
		}
		return result;
	}

	public double[] ClassLimits()
	{
		double[] array = new double[Classes.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = LimitOfClass(i);
		}
		return array;
	}

	public int[] ClassOwners()
	{
		int[] array = new int[Classes.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = OwnerOfClass(i);
		}
		return array;
	}

	public double LimitAt(int col, int row)
	{
		int num = col - Window.Col0;
		int num2 = row - Window.Row0;
		if (num < 0 || num2 < 0 || num >= Window.Cols || num2 >= Window.Rows)
		{
			return BaseError;
		}
		return LimitOfClass(ClassOf[(long)num2 * (long)Window.Cols + num]);
	}

	public ToleranceMap WithBase(double baseE)
	{
		double[] array = (double[])ZoneErrors.Clone();
		array[0] = baseE;
		return new ToleranceMap(Window, ClassOf, Classes, ZoneNames, array);
	}

	public ToleranceMap WithErrors(double[] errs)
	{
		return new ToleranceMap(Window, ClassOf, Classes, ZoneNames, (double[])errs.Clone());
	}

	public ToleranceMap WithExtraZone(string name, double e, Func<long, bool> select)
	{
		int element = ZoneNames.Length;
		string[] names = ZoneNames.Append(name).ToArray();
		double[] errs = ZoneErrors.Append(e).ToArray();
		List<ToleranceClass> list = Classes.ToList();
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		ushort[] array = (ushort[])ClassOf.Clone();
		for (long num = 0L; num < array.LongLength; num++)
		{
			if (select(num))
			{
				int num2 = array[num];
				if (!dictionary.TryGetValue(num2, out var value))
				{
					ToleranceClass toleranceClass = Classes[num2];
					value = list.Count;
					list.Add(new ToleranceClass(toleranceClass.Zones.Append(element).ToArray(), toleranceClass.OnBoundary || toleranceClass.Zones.Length == 0));
					dictionary[num2] = value;
				}
				array[num] = checked((ushort)value);
			}
		}
		return new ToleranceMap(Window, array, list.ToArray(), names, errs);
	}

	public ToleranceMap Slice(GridWindow sub)
	{
		GridWindow w = sub.Intersect(Window);
		ushort[] array = new ushort[w.Count];
		for (int i = 0; i < w.Rows; i++)
		{
			Array.Copy(ClassOf, (long)(w.Row0 + i - Window.Row0) * (long)Window.Cols + (w.Col0 - Window.Col0), array, (long)i * (long)w.Cols, w.Cols);
		}
		return new ToleranceMap(w, array, Classes, ZoneNames, ZoneErrors);
	}

	public static ToleranceMap FromClasses(GridWindow w, ushort[] cls, ToleranceClass[] classes, string[] names, double[] errs)
	{
		return new ToleranceMap(w, cls, classes, names, errs);
	}

	public static ToleranceMap Uniform(GridWindow w, double e)
	{
		return new ToleranceMap(w, new ushort[w.Count], new ToleranceClass[1]
		{
			new ToleranceClass(Array.Empty<int>(), OnBoundary: false)
		}, new string[1] { "(base)" }, new double[1] { e });
	}

	public static ToleranceMap Build(GridInfo g, GridWindow w, double baseE, IReadOnlyList<DetailZone>? zones)
	{
		IReadOnlyList<DetailZone> zones2 = zones;
		if (zones2 == null || zones2.Count == 0)
		{
			return Uniform(w, baseE);
		}
		foreach (DetailZone item in zones2)
		{
			item.Validate();
		}
		string[] array = new string[zones2.Count + 1];
		double[] array2 = new double[zones2.Count + 1];
		array[0] = "(base)";
		array2[0] = baseE;
		for (int j = 0; j < zones2.Count; j++)
		{
			array[j + 1] = zones2[j].Name;
			array2[j + 1] = zones2[j].MaxError;
		}
		List<ToleranceClass> classes = new List<ToleranceClass>
		{
			new ToleranceClass(Array.Empty<int>(), OnBoundary: false)
		};
		Dictionary<string, int> classId = new Dictionary<string, int> { [Sig(Array.Empty<int>(), boundary: false)] = 0 };
		ushort[] cls = new ushort[w.Count];
		object sync = new object();
		Par.ForBlocks(w.Rows, 8, delegate(long r0, long r1)
		{
			List<int> list = new List<int>();
			for (long num2 = r0; num2 < r1; num2++)
			{
				double y = g.Y(w.Row0 + (int)num2);
				for (int m = 0; m < w.Cols; m++)
				{
					double x = g.X(w.Col0 + m);
					list.Clear();
					bool flag = false;
					for (int n = 0; n < zones2.Count; n++)
					{
						ZoneHit zoneHit = zones2[n].Classify(x, y);
						if (zoneHit != 0)
						{
							list.Add(n + 1);
							if (zoneHit == ZoneHit.Boundary)
							{
								flag = true;
							}
						}
					}
					if (list.Count != 0)
					{
						int[] zones3 = list.ToArray();
						string key2 = Sig(zones3, flag);
						int value;
						lock (sync)
						{
							if (!classId.TryGetValue(key2, out value))
							{
								value = classes.Count;
								classes.Add(new ToleranceClass(zones3, flag));
								classId[key2] = value;
							}
						}
						cls[num2 * w.Cols + m] = checked((ushort)value);
					}
				}
			}
		});
		int[] array3 = Enumerable.Range(0, classes.Count).OrderBy<int, string>((int i) => (i != 0) ? Sig(classes[i].Zones, classes[i].OnBoundary) : "", StringComparer.Ordinal).ToArray();
		ushort[] array4 = new ushort[classes.Count];
		for (int k = 0; k < array3.Length; k++)
		{
			array4[array3[k]] = (ushort)k;
		}
		ToleranceClass[] array5 = new ToleranceClass[classes.Count];
		for (int l = 0; l < array3.Length; l++)
		{
			array5[l] = classes[array3[l]];
		}
		for (long num = 0L; num < cls.LongLength; num++)
		{
			cls[num] = array4[cls[num]];
		}
		return new ToleranceMap(w, cls, array5, array, array2);
	}

	private static string Sig(int[] zones, bool boundary)
	{
		return string.Join(",", zones) + (boundary ? "|b" : "|i");
	}
}
