using System;
using System.IO;
using System.Text;

namespace Terra.Tests.FixS;

/// <summary>Writes small LAS files in the encodings of the any-place matrix: LAS 1.2 point format 1 with GeoKeys, LAS 1.4 point format 6 with an OGC WKT record (global-encoding bit set), or no coordinate system at all.</summary>
internal static class SyntheticLas
{
	public static void Write(string path, double[] x, double[] y, double[] z, string version, string wkt, int[] geoKeys)
	{
		bool v14 = version == "1.4";
		int n = x.Length;
		double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
		for (int i = 0; i < n; i++)
		{
			minX = Math.Min(minX, x[i]); maxX = Math.Max(maxX, x[i]);
			minY = Math.Min(minY, y[i]); maxY = Math.Max(maxY, y[i]);
			minZ = Math.Min(minZ, z[i]); maxZ = Math.Max(maxZ, z[i]);
		}
		double sx = 0.001, sy = 0.001, sz = 0.001;
		double ox = Math.Floor(minX), oy = Math.Floor(minY), oz = Math.Floor(minZ);
		var vlrs = new System.Collections.Generic.List<byte[]>();
		if (geoKeys != null)
		{
			using var ms = new MemoryStream();
			using var w = new BinaryWriter(ms);
			w.Write((ushort)1); w.Write((ushort)1); w.Write((ushort)0); w.Write((ushort)(geoKeys.Length / 4));
			foreach (int v in geoKeys) { w.Write((ushort)v); }
			vlrs.Add(Vlr(34735, "GeoKeyDirectoryTag", ms.ToArray()));
		}
		if (wkt != null)
		{
			vlrs.Add(Vlr(2112, "OGC WKT", Encoding.UTF8.GetBytes(wkt + "\0")));
		}
		int headerSize = v14 ? 375 : 227;
		int vlrBytes = 0;
		foreach (byte[] v in vlrs) { vlrBytes += v.Length; }
		int recLen = v14 ? 30 : 28;
		using var fs = File.Create(path);
		using var bw = new BinaryWriter(fs);
		bw.Write(Encoding.ASCII.GetBytes("LASF"));
		bw.Write((ushort)0);
		bw.Write((ushort)(v14 && wkt != null ? 16 : 0));
		bw.Write(new byte[16]);
		bw.Write((byte)1); bw.Write((byte)(v14 ? 4 : 2));
		bw.Write(Pad("terra fixs", 32)); bw.Write(Pad("terra fixs", 32));
		bw.Write((ushort)1); bw.Write((ushort)2026);
		bw.Write((ushort)headerSize);
		bw.Write((uint)(headerSize + vlrBytes));
		bw.Write((uint)vlrs.Count);
		bw.Write((byte)(v14 ? 6 : 1));
		bw.Write((ushort)recLen);
		bw.Write(v14 ? 0u : (uint)n);
		for (int i = 0; i < 5; i++) { bw.Write(v14 ? 0u : (i == 0 ? (uint)n : 0u)); }
		bw.Write(sx); bw.Write(sy); bw.Write(sz);
		bw.Write(ox); bw.Write(oy); bw.Write(oz);
		bw.Write(maxX); bw.Write(minX); bw.Write(maxY); bw.Write(minY); bw.Write(maxZ); bw.Write(minZ);
		if (v14)
		{
			bw.Write(0UL); bw.Write(0UL); bw.Write(0u);
			bw.Write((ulong)n);
			for (int i = 0; i < 15; i++) { bw.Write(i == 0 ? (ulong)n : 0UL); }
		}
		foreach (byte[] v in vlrs) { bw.Write(v); }
		for (int i = 0; i < n; i++)
		{
			bw.Write((int)Math.Round((x[i] - ox) / sx));
			bw.Write((int)Math.Round((y[i] - oy) / sy));
			bw.Write((int)Math.Round((z[i] - oz) / sz));
			bw.Write((ushort)0);
			if (v14)
			{
				bw.Write((byte)0x11);      // return 1 of 1
				bw.Write((byte)0);         // flags
				bw.Write((byte)2);         // ground
				bw.Write((byte)0);         // user data
				bw.Write((short)0);        // scan angle
				bw.Write((ushort)0);       // point source
				bw.Write(0.0);             // gps time
			}
			else
			{
				bw.Write((byte)0x09);      // return 1 of 1
				bw.Write((byte)2);         // ground
				bw.Write((sbyte)0);
				bw.Write((byte)0);
				bw.Write((ushort)0);
				bw.Write(0.0);
			}
		}
	}

	private static byte[] Vlr(int id, string description, byte[] data)
	{
		using var ms = new MemoryStream();
		using var w = new BinaryWriter(ms);
		w.Write((ushort)0);
		w.Write(Pad("LASF_Projection", 16));
		w.Write((ushort)id);
		w.Write((ushort)data.Length);
		w.Write(Pad(description, 32));
		w.Write(data);
		return ms.ToArray();
	}

	private static byte[] Pad(string s, int n)
	{
		byte[] b = new byte[n];
		Encoding.ASCII.GetBytes(s).CopyTo(b, 0);
		return b;
	}
}
