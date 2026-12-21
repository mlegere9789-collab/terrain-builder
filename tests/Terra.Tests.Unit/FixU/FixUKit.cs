using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Terra.Core;
using Terra.IO;
using Terra.Surface;
using Terra.Tests.FixM;

namespace Terra.Tests.FixU;

/// <summary>Helpers of the fix-round-U tests: scratch folders, GeoTIFF tiles with a vertical coordinate system key, and a few analytic grids.</summary>
internal static class FixUKit
{
	public static string NewDir(string tag)
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixu-" + tag + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		return dir;
	}

	public static void TryDelete(string dir)
	{
		try
		{
			Directory.Delete(dir, true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	/// <summary>
	/// Writes the tile as a GeoTIFF and adds VerticalCSTypeGeoKey (4096) to its GeoKey directory: the writer of the plug-in writes none. Classic little-endian TIFF only (what the writer produces); the new key list is
	/// written at the end of the file and the directory entry is pointed at it.
	/// </summary>
	public static string WriteTile(string dir, string name, ArraySource src, int verticalEpsg)
	{
		string path = Path.Combine(dir, name + ".tif");
		GeoTiffWriter.Write(path, src, src.Info.Full, true);
		if (verticalEpsg <= 0)
		{
			return path;
		}
		byte[] d = File.ReadAllBytes(path);
		if (d[0] != (byte)'I' || d[1] != (byte)'I')
		{
			throw new InvalidOperationException("the test helper reads little-endian TIFF only");
		}
		int ifd = (int)BitConverter.ToUInt32(d, 4);
		int n = BitConverter.ToUInt16(d, ifd);
		List<byte> data = new List<byte>(d);
		for (int i = 0; i < n; i++)
		{
			int eo = ifd + 2 + 12 * i;
			ushort tag = BitConverter.ToUInt16(d, eo);
			if (tag != 34735)
			{
				continue;
			}
			int count = (int)BitConverter.ToUInt32(d, eo + 4);
			int offset = (int)BitConverter.ToUInt32(d, eo + 8);
			ushort[] keys = new ushort[count];
			for (int k = 0; k < count; k++)
			{
				keys[k] = BitConverter.ToUInt16(d, offset + 2 * k);
			}
			List<ushort> nk = new List<ushort>(keys);
			nk[3] = (ushort)(nk[3] + 1);
			nk.AddRange(new ushort[] { 4096, 0, 1, (ushort)verticalEpsg });
			int newOffset = data.Count;
			foreach (ushort u in nk)
			{
				data.AddRange(BitConverter.GetBytes(u));
			}
			byte[] arr = data.ToArray();
			Array.Copy(BitConverter.GetBytes((uint)nk.Count), 0, arr, eo + 4, 4);
			Array.Copy(BitConverter.GetBytes((uint)newOffset), 0, arr, eo + 8, 4);
			File.WriteAllBytes(path, arr);
			return path;
		}
		throw new InvalidOperationException("the tile has no GeoKey directory");
	}

	/// <summary>A tilted plane z = 100 + 0.1 x + 0.05 y on its own lattice, anywhere on a metre grid; the tile at column offset <paramref name="tileIndex"/> (each 11 nodes of 1 m side by side).</summary>
	public static ArraySource PlaneTile(int tileIndex, string crs = MKit.Crs)
	{
		return MKit.Tile(11, 11, 1.0, MKit.X0 + 10.0 * tileIndex, MKit.YTop, (x, y) => 100.0 + 0.1 * (x - MKit.X0) + 0.05 * (y - (MKit.YTop - 10.0)), null, crs);
	}
}
