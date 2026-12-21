using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Terra.Core;

public static class SourceSnapshot
{
	private static readonly byte[] Magic = new byte[5] { 84, 83, 78, 80, 1 };

	public static byte[] Encode(IElevationSource src, GridWindow win, Aoi? maskAoi = null, IEnumerable<string>? sourceHashes = null, string? credit = null)
	{
		GridInfo info = src.Info;
		win = win.Intersect(info.Full);
		if (win.IsEmpty)
		{
			throw new TerraException(SolidMessages.E788("the window is outside the data"));
		}
		float[] array = new float[win.Count];
		src.Read(win, array);
		if (maskAoi != null)
		{
			bool[] array2 = maskAoi.NodeMask(info, win);
			if (array2 != null)
			{
				for (int i = 0; i < array.Length; i++)
				{
					if (!array2[i])
					{
						array[i] = info.NoData;
					}
				}
			}
		}
		byte[] array3 = new byte[array.Length * 4];
		for (int j = 0; j < array.Length; j++)
		{
			BinaryPrimitives.WriteInt32LittleEndian(array3.AsSpan(4 * j), Compat.SingleToInt32Bits(array[j]));
		}
		string s = Compat.ToHexString(Compat.Sha256(array3)).ToLowerInvariant();
		List<string> list = (sourceHashes ?? src.Provenance.Sha256).ToList();
		using MemoryStream memoryStream = new MemoryStream();
		using (BinaryWriter binaryWriter = new BinaryWriter(memoryStream, Encoding.UTF8, leaveOpen: true))
		{
			binaryWriter.Write(Magic);
			binaryWriter.Write(info.X(win.Col0));
			binaryWriter.Write(info.Y(win.Row0));
			binaryWriter.Write(info.Dx);
			binaryWriter.Write(info.Dy);
			binaryWriter.Write(win.Cols);
			binaryWriter.Write(win.Rows);
			binaryWriter.Write(info.NoData);
			binaryWriter.Write(info.Horizontal);
			binaryWriter.Write(info.Vertical);
			binaryWriter.Write(win.Col0);
			binaryWriter.Write(win.Row0);
			binaryWriter.Write(Compat.FromHexString(s));
			binaryWriter.Write(list.Count);
			foreach (string item in list)
			{
				binaryWriter.Write(item);
			}
			byte[] array4 = Pack(array, win.Cols, win.Rows);
			binaryWriter.Write(array4.Length);
			binaryWriter.Write(array4);
			if (credit != null)
			{
				binaryWriter.Write(Credit.Line(credit));
			}
		}
		return memoryStream.ToArray();
	}

	private static uint Key(float f)
	{
		uint num = (uint)Compat.SingleToInt32Bits(f);
		if ((num & 0x80000000u) == 0)
		{
			return num | 0x80000000u;
		}
		return ~num;
	}

	private static float Unkey(uint k)
	{
		return Compat.Int32BitsToSingle((int)(((k & 0x80000000u) != 0) ? (k & 0x7FFFFFFF) : (~k)));
	}

	private static uint Zig(uint r)
	{
		return (r << 1) ^ (uint)((int)r >> 31);
	}

	private static uint Unzig(uint z)
	{
		return (z >> 1) ^ (0 - (z & 1));
	}

	private static byte[] Pack(float[] z, int W, int H)
	{
		int num = z.Length;
		byte[] array = new byte[4 * num];
		uint[] array2 = new uint[num];
		for (int i = 0; i < num; i++)
		{
			array2[i] = Key(z[i]);
		}
		for (int j = 0; j < H; j++)
		{
			for (int k = 0; k < W; k++)
			{
				int num2 = j * W + k;
				uint num3 = ((k > 0) ? array2[num2 - 1] : ((j > 0) ? array2[num2 - W] : 0u));
				uint num4 = ((j > 0) ? array2[num2 - W] : num3);
				uint num5 = ((j > 0 && k > 0) ? array2[num2 - W - 1] : num4);
				uint num6 = num3 + num4 - num5;
				uint num7 = Zig(array2[num2] - num6);
				array[num2] = (byte)num7;
				array[num + num2] = (byte)(num7 >> 8);
				array[2 * num + num2] = (byte)(num7 >> 16);
				array[3 * num + num2] = (byte)(num7 >> 24);
			}
		}
		using MemoryStream memoryStream = new MemoryStream();
		using (DeflateStream deflateStream = new DeflateStream(memoryStream, Compat.SmallestSize, leaveOpen: true))
		{
			deflateStream.Write(array);
		}
		return memoryStream.ToArray();
	}

	private static float[] Unpack(byte[] payload, int W, int H)
	{
		long cells = (long)W * H;
		if (W <= 0 || H <= 0 || cells * 4L > InflateBudget.PartLimit(payload.Length))
		{
			throw new TerraException(SolidMessages.E788("the stored size of the heights is not possible for their compressed bytes: " + InflateBudget.PartRefusal(cells * 4L, payload.Length, "the heights")));
		}
		int num = (int)cells;
		byte[] array = new byte[4 * num];
		using (DeflateStream deflateStream = new DeflateStream(new MemoryStream(payload), CompressionMode.Decompress))
		{
			int num2;
			for (int i = 0; i < array.Length; i += num2)
			{
				num2 = deflateStream.Read(array, i, array.Length - i);
				if (num2 <= 0)
				{
					throw new TerraException(SolidMessages.E788("the compressed heights are truncated"));
				}
			}
		}
		uint[] array2 = new uint[num];
		float[] array3 = new float[num];
		for (int j = 0; j < H; j++)
		{
			for (int k = 0; k < W; k++)
			{
				int num3 = j * W + k;
				uint num4 = ((k > 0) ? array2[num3 - 1] : ((j > 0) ? array2[num3 - W] : 0u));
				uint num5 = ((j > 0) ? array2[num3 - W] : num4);
				uint num6 = ((j > 0 && k > 0) ? array2[num3 - W - 1] : num5);
				uint num7 = num4 + num5 - num6;
				uint z = (uint)(array[num3] | (array[num + num3] << 8) | (array[2 * num + num3] << 16) | (array[3 * num + num3] << 24));
				array2[num3] = num7 + Unzig(z);
				array3[num3] = Unkey(array2[num3]);
			}
		}
		return array3;
	}

	public static SnapshotSource Decode(byte[] data)
	{
		try
		{
			using BinaryReader binaryReader = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
			if (!binaryReader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
			{
				throw new TerraException(SolidMessages.E788("not a snapshot (wrong header)"));
			}
			double x = binaryReader.ReadDouble();
			double y = binaryReader.ReadDouble();
			double dx = binaryReader.ReadDouble();
			double dy = binaryReader.ReadDouble();
			int num = binaryReader.ReadInt32();
			int num2 = binaryReader.ReadInt32();
			float noData = binaryReader.ReadSingle();
			string horizontal = binaryReader.ReadString();
			string vertical = binaryReader.ReadString();
			int col = binaryReader.ReadInt32();
			int row = binaryReader.ReadInt32();
			if (num <= 0 || num2 <= 0 || (long)num * (long)num2 > 400000000)
			{
				throw new TerraException(SolidMessages.E788("implausible grid size"));
			}
			string text = Compat.ToHexString(binaryReader.ReadBytes(32)).ToLowerInvariant();
			int num3 = binaryReader.ReadInt32();
			List<string> list = new List<string>();
			for (int i = 0; i < num3; i++)
			{
				list.Add(binaryReader.ReadString());
			}
			int num4 = binaryReader.ReadInt32();
			byte[] array = binaryReader.ReadBytes(num4);
			if (array.Length != num4)
			{
				throw new TerraException(SolidMessages.E788("the snapshot is truncated"));
			}
			float[] array2 = Unpack(array, num, num2);
			byte[] array3 = new byte[array2.Length * 4];
			for (int j = 0; j < array2.Length; j++)
			{
				BinaryPrimitives.WriteInt32LittleEndian(array3.AsSpan(4 * j), Compat.SingleToInt32Bits(array2[j]));
			}
			string text2 = Compat.ToHexString(Compat.Sha256(array3)).ToLowerInvariant();
			if (text2 != text)
			{
				throw new TerraException(SolidMessages.E788("hash mismatch: stored " + text.Substring(0, 12) + ", decoded " + text2.Substring(0, 12)));
			}
			string credit = null;
			try
			{
				if (binaryReader.BaseStream.Position < binaryReader.BaseStream.Length)
				{
					credit = binaryReader.ReadString();
				}
			}
			catch (EndOfStreamException)
			{
			}
			return new SnapshotSource(new GridInfo(x, y, dx, dy, num, num2, noData, horizontal, vertical), array2, text, col, row, list)
			{
				Credit = credit
			};
		}
		catch (EndOfStreamException)
		{
			throw new TerraException(SolidMessages.E788("the snapshot is truncated"));
		}
		catch (InvalidDataException)
		{
			throw new TerraException(SolidMessages.E788("the compressed heights are damaged"));
		}
	}

	public static SnapshotInfo Describe(byte[] data, int chunk = 32000)
	{
		SnapshotSource snapshotSource = Decode(data);
		long num = (long)snapshotSource.Info.Cols * (long)snapshotSource.Info.Rows * 4;
		int num2 = (data.Length + 2) / 3 * 4;
		return new SnapshotInfo(snapshotSource.Info.Cols, snapshotSource.Info.Rows, num, data.Length, (num == 0L) ? 0.0 : ((double)data.Length / (double)num), snapshotSource.Sha256, num2, (num2 + chunk - 1) / chunk);
	}

	public static string ToBase64(byte[] data)
	{
		return Convert.ToBase64String(data);
	}

	public static byte[] FromBase64(string s)
	{
		try
		{
			return Convert.FromBase64String(s);
		}
		catch (FormatException)
		{
			throw new TerraException(SolidMessages.E788("the text is not valid base64"));
		}
	}

	public static Dictionary<string, string> ToUserText(byte[] data, string prefix = "terra.snapshot", int chunk = 32000)
	{
		string text = ToBase64(data);
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		int num = (text.Length + chunk - 1) / chunk;
		dictionary[prefix + ".count"] = num.ToString(CultureInfo.InvariantCulture);
		dictionary[prefix + ".format"] = "TSNP1 base64";
		for (int i = 0; i < num; i++)
		{
			dictionary[System.FormattableString.Invariant($"{prefix}.{i + 1:D4}")] = text.Substring(i * chunk, Math.Min(chunk, text.Length - i * chunk));
		}
		return dictionary;
	}

	public static byte[] FromUserText(IReadOnlyDictionary<string, string> kv, string prefix = "terra.snapshot")
	{
		if (!kv.TryGetValue(prefix + ".count", out string value) || !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result <= 0)
		{
			throw new TerraException(SolidMessages.E788("no snapshot entries found"));
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 1; i <= result; i++)
		{
			if (!kv.TryGetValue(System.FormattableString.Invariant($"{prefix}.{i:D4}"), out string value2))
			{
				throw new TerraException(SolidMessages.E788($"part {i} of {result} is missing"));
			}
			stringBuilder.Append(value2);
		}
		return FromBase64(stringBuilder.ToString());
	}
}
