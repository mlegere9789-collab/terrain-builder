using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Terra.IO.Jp2;

/// <summary>
/// The tile-part index of a large JPEG 2000 file, kept in the application data folder of the user so that the second open is instant. Keyed by the size, the modification time and a hash of the first and
/// the last megabyte of the file; any mismatch means the file changed and the index is built again. Best effort: every failure to read or write the cache is silent.
/// </summary>
internal static class TileIndexCache
{
	private const int Magic = 0x49324A54; // "TJ2I"
	private const int Version = 1;
	public const long MinFileBytes = 32L << 20;

	public static string DefaultFolder()
	{
		string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
		return Path.Combine(root, "TerrainBuilder", "jp2index");
	}

	public static string PathFor(Stream s, long start, long end, string folder)
	{
		try
		{
			if (folder != null && folder.Length == 0) return null;
			FileStream fs = s as FileStream;
			if (fs == null || end - start < MinFileBytes) return null;
			FileInfo fi = new FileInfo(fs.Name);
			using (SHA256 sha = SHA256.Create())
			{
				byte[] head = new byte[1 << 20];
				byte[] tail = new byte[1 << 20];
				long save = s.Position;
				s.Position = 0;
				int h = Fill(s, head);
				long tailStart = Math.Max(0, s.Length - tail.Length);
				s.Position = tailStart;
				int t = Fill(s, tail);
				s.Position = save;
				byte[] meta = Encoding.UTF8.GetBytes(s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + start + "|" + end);
				sha.TransformBlock(meta, 0, meta.Length, null, 0);
				sha.TransformBlock(head, 0, h, null, 0);
				sha.TransformFinalBlock(tail, 0, t);
				StringBuilder sb = new StringBuilder();
				foreach (byte b in sha.Hash) sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
				string dir = folder ?? DefaultFolder();
				return Path.Combine(dir, sb.ToString() + ".tji");
			}
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static int Fill(Stream s, byte[] b)
	{
		int got = 0;
		while (got < b.Length)
		{
			int n = s.Read(b, got, b.Length - got);
			if (n <= 0) break;
			got += n;
		}
		return got;
	}

	public static bool TryLoad(string path, long csLength, out List<(int tile, long off, long len, bool trunc)> parts)
	{
		parts = null;
		try
		{
			if (path == null || !File.Exists(path)) return false;
			using (BinaryReader r = new BinaryReader(File.OpenRead(path)))
			{
				if (r.ReadInt32() != Magic || r.ReadInt32() != Version || r.ReadInt64() != csLength) return false;
				bool trunc = r.ReadBoolean();
				int n = r.ReadInt32();
				if (n < 0 || n > 70000 * 64) return false;
				List<(int, long, long, bool)> list = new List<(int, long, long, bool)>(n);
				for (int i = 0; i < n; i++) list.Add((r.ReadInt32(), r.ReadInt64(), r.ReadInt64(), i == 0 && trunc));
				parts = list;
				return true;
			}
		}
		catch (Exception)
		{
			parts = null;
			return false;
		}
	}

	public static void Save(string path, long csLength, List<(int Tile, long Offset, long Length)> parts, bool truncated)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
			using (BinaryWriter w = new BinaryWriter(File.Create(tmp)))
			{
				w.Write(Magic);
				w.Write(Version);
				w.Write(csLength);
				w.Write(truncated);
				w.Write(parts.Count);
				foreach ((int tile, long off, long len) in parts)
				{
					w.Write(tile);
					w.Write(off);
					w.Write(len);
				}
			}
			if (File.Exists(path)) File.Delete(path);
			File.Move(tmp, path);
		}
		catch (Exception)
		{
		}
	}
}
