using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Terra.Core;

public static class GeometryFingerprint
{
	public const string Tag = "TERRA-GEOM-CANON-1";

	public const string Description = "SHA-256 over: ASCII tag 'TERRA-GEOM-CANON-1\\n', int64 vertex count, int64 triangle count, vertices (used only, identical coordinates welded, sorted by x then y then z; each coordinate as an IEEE-754 binary64 little-endian value with -0 folded to +0), triangles (int32 little-endian vertex numbers in the sorted vertex order, each triangle rotated to start at its smallest number keeping orientation, triangles sorted lexicographically).";

	public static string Canonical(double[] verts, int[] tris)
	{
		double[] verts2 = verts;
		SortedDictionary<(double, double, double), int> used = new SortedDictionary<(double, double, double), int>(Comparer<(double, double, double)>.Create(delegate((double, double, double) a, (double, double, double) b)
		{
			int num10 = a.Item1.CompareTo(b.Item1);
			if (num10 != 0)
			{
				return num10;
			}
			num10 = a.Item2.CompareTo(b.Item2);
			return (num10 == 0) ? a.Item3.CompareTo(b.Item3) : num10;
		}));
		foreach (int i2 in tris)
		{
			used.TryAdd(Key(i2), 0);
		}
		int num = 0;
		List<(double, double, double)> list = new List<(double, double, double)>(used.Count);
		foreach (var item in used.Keys.ToList())
		{
			used[item] = num++;
			list.Add(item);
		}
		Dictionary<int, int> remap = new Dictionary<int, int>();
		(int, int, int)[] array = new(int, int, int)[tris.Length / 3];
		for (int k = 0; k < array.Length; k++)
		{
			int num2 = Map(tris[3 * k]);
			int num3 = Map(tris[3 * k + 1]);
			int num4 = Map(tris[3 * k + 2]);
			if (num3 < num2 && num3 < num4)
			{
				int num5 = num3;
				int num6 = num4;
				num4 = num2;
				num3 = num6;
				num2 = num5;
			}
			else if (num4 < num2 && num4 < num3)
			{
				int num7 = num4;
				int num8 = num2;
				num4 = num3;
				num3 = num8;
				num2 = num7;
			}
			array[k] = (num2, num3, num4);
		}
		Array.Sort(array, delegate((int a, int b, int c) x, (int a, int b, int c) y)
		{
			int num9 = x.a.CompareTo(y.a);
			if (num9 != 0)
			{
				return num9;
			}
			num9 = x.b.CompareTo(y.b);
			return (num9 == 0) ? x.c.CompareTo(y.c) : num9;
		});
		using (IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
		{
			incrementalHash.AppendData(Encoding.ASCII.GetBytes("TERRA-GEOM-CANON-1\n"));
			byte[] array2 = new byte[24];
			BinaryPrimitives.WriteInt64LittleEndian(array2, list.Count);
			BinaryPrimitives.WriteInt64LittleEndian(array2.AsSpan(8), array.Length);
			incrementalHash.AppendData(array2.AsSpan(0, 16));
			foreach (var (value, value2, value3) in list)
			{
				BinaryPrimitives.WriteInt64LittleEndian(array2, BitConverter.DoubleToInt64Bits(value));
				BinaryPrimitives.WriteInt64LittleEndian(array2.AsSpan(8), BitConverter.DoubleToInt64Bits(value2));
				BinaryPrimitives.WriteInt64LittleEndian(array2.AsSpan(16), BitConverter.DoubleToInt64Bits(value3));
				incrementalHash.AppendData(array2);
			}
			(int, int, int)[] array3 = array;
			for (int j = 0; j < array3.Length; j++)
			{
				var (value4, value5, value6) = array3[j];
				BinaryPrimitives.WriteInt32LittleEndian(array2, value4);
				BinaryPrimitives.WriteInt32LittleEndian(array2.AsSpan(4), value5);
				BinaryPrimitives.WriteInt32LittleEndian(array2.AsSpan(8), value6);
				incrementalHash.AppendData(array2.AsSpan(0, 12));
			}
			return Compat.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
		}
		(double, double, double) Key(int i)
		{
			return (verts2[3 * i] + 0.0, verts2[3 * i + 1] + 0.0, verts2[3 * i + 2] + 0.0);
		}
		int Map(int i)
		{
			if (!remap.TryGetValue(i, out var value7))
			{
				value7 = used[Key(i)];
				remap[i] = value7;
			}
			return value7;
		}
	}

	public static string JobHash(Job job)
	{
		Job job2 = Job.FromJson(job.ToJson());
		job2.ExpectedHashes = null;
		return Compat.ToHexString(Compat.Sha256(Encoding.UTF8.GetBytes(job2.ToJson()))).ToLowerInvariant();
	}
}
