using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Terra.IO.Laz;

public static class LazChunkDecoder
{
	public readonly record struct ChunkEntry(long Offset, long Bytes, long Points);

	private static SeqItem MakeSeq(LazItemInfo it)
	{
		int type = it.Type;
		int version = it.Version;
		switch (type)
		{
		case 6:
			switch (version)
			{
			case 1:
				return new Point10V1();
			case 2:
				return new Point10V2();
			}
			break;
		case 7:
			switch (version)
			{
			case 1:
				return new GpsTimeV1();
			case 2:
				return new GpsTimeV2();
			}
			break;
		case 8:
			switch (version)
			{
			case 1:
				return new RgbV1();
			case 2:
				return new RgbV2();
			}
			break;
		case 9:
			if ((uint)(version - 1) > 1u)
			{
				break;
			}
			return new WavepacketSeq();
		case 0:
			if ((uint)(version - 1) > 1u)
			{
				break;
			}
			return new ExtraBytesSeq(it.Size);
		}
		throw new NotSupportedException($"LASzip item type {it.Type} version {it.Version} is not supported");
	}

	private static List<LayerItem> MakeLayered(IReadOnlyList<LazItemInfo> items)
	{
		List<LayerItem> list = new List<LayerItem>();
		foreach (LazItemInfo item in items)
		{
			if (item.Version != 3 && item.Version != 4)
			{
				throw new NotSupportedException($"LASzip item type {item.Type} version {item.Version} is not supported in a layered chunk");
			}
			switch (item.Type)
			{
			case 10:
				list.Add(new Point14V3());
				break;
			case 11:
				list.Add(new Rgb14V3());
				break;
			case 12:
				list.Add(new Rgb14V3());
				list.Add(new Nir14V3());
				break;
			case 13:
				list.Add(new Wavepacket14V3());
				break;
			case 14:
				list.Add(new ExtraBytes14V3(item.Size));
				break;
			default:
				throw new NotSupportedException($"LASzip item type {item.Type} is not supported in a layered chunk");
			}
		}
		return list;
	}

	public static void Decode(LazVlr vlr, byte[] buf, int start, int end, int count, byte[] records)
	{
		int recordSize = vlr.RecordSize;
		if (records.Length < (long)count * (long)recordSize)
		{
			throw new ArgumentException("output buffer too small");
		}
		if (count == 0)
		{
			return;
		}
		if (!vlr.Layered)
		{
			SeqItem[] array = vlr.Items.Select(MakeSeq).ToArray();
			int num = start;
			int num2 = 0;
			SeqItem[] array2 = array;
			foreach (SeqItem seqItem in array2)
			{
				if (num + seqItem.Size > end)
				{
					throw new EndOfStreamException("LAZ chunk is shorter than one point");
				}
				seqItem.First(new ReadOnlySpan<byte>(buf, num, seqItem.Size), records.AsSpan(num2, seqItem.Size));
				num += seqItem.Size;
				num2 += seqItem.Size;
			}
			if (count == 1)
			{
				return;
			}
			ArithmeticDecoder arithmeticDecoder = new ArithmeticDecoder(buf, num, end);
			arithmeticDecoder.ReadInitBytes();
			for (int j = 1; j < count; j++)
			{
				num2 = j * recordSize;
				array2 = array;
				foreach (SeqItem seqItem2 in array2)
				{
					seqItem2.Next(arithmeticDecoder, records.AsSpan(num2, seqItem2.Size));
					num2 += seqItem2.Size;
				}
			}
			return;
		}
		List<LayerItem> list = MakeLayered(vlr.Items);
		ByteCursor byteCursor = new ByteCursor(buf, start, end);
		int context = 0;
		int num3 = 0;
		foreach (LayerItem item in list)
		{
			item.InitFirst(byteCursor, records.AsSpan(num3, item.Size), ref context);
			num3 += item.Size;
		}
		if (count == 1)
		{
			return;
		}
		uint num4 = byteCursor.ReadU32();
		if (num4 != count)
		{
			throw new InvalidDataException($"LAZ chunk declares {num4} points, the chunk table says {count}");
		}
		foreach (LayerItem item2 in list)
		{
			item2.ReadLayerSizes(byteCursor);
		}
		foreach (LayerItem item3 in list)
		{
			item3.ReadLayers(byteCursor);
		}
		for (int k = 1; k < count; k++)
		{
			context = 0;
			num3 = k * recordSize;
			foreach (LayerItem item4 in list)
			{
				item4.Next(records.AsSpan(num3, item4.Size), ref context);
				num3 += item4.Size;
			}
		}
	}

	/// <summary>The most chunks a table may list: 4,194,304 chunks of the usual 50,000 points are 200 billion points, far beyond any file; the list of them takes about 100 MB.</summary>
	public const uint MaxChunks = 4194304u;

	public static List<ChunkEntry> ReadChunkTable(LazVlr vlr, byte[] tableBytes, long firstChunkOffset, long totalPoints)
	{
		if (tableBytes.Length < 8)
		{
			throw new InvalidDataException("LAZ chunk table is truncated");
		}
		uint num = BinaryPrimitives.ReadUInt32LittleEndian(tableBytes.AsSpan(4));
		// the count is a field of the file: an adaptive arithmetic decoder can give many entries per byte, so a table that claims billions would fill the list until memory ends (QC10-05)
		if (num > MaxChunks)
		{
			throw new InvalidDataException("the LAZ chunk table claims " + num.ToString(System.Globalization.CultureInfo.InvariantCulture) + " chunks (the most that is read is " + MaxChunks.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
		}
		ArithmeticDecoder arithmeticDecoder = new ArithmeticDecoder(tableBytes, 8, tableBytes.Length);
		arithmeticDecoder.ReadInitBytes();
		IntegerDecompressor integerDecompressor = new IntegerDecompressor(32u, 2u).Init();
		List<ChunkEntry> list = new List<ChunkEntry>((int)Math.Min(num, 1048576u));
		int num2 = 0;
		int num3 = 0;
		long num4 = firstChunkOffset;
		long num5 = totalPoints;
		for (uint num6 = 0u; num6 < num; num6++)
		{
			long num7;
			if (vlr.VariableChunks)
			{
				num2 = integerDecompressor.Decompress(arithmeticDecoder, num2);
				num7 = (uint)num2;
			}
			else
			{
				num7 = Math.Min(vlr.ChunkSize, num5);
			}
			num3 = integerDecompressor.Decompress(arithmeticDecoder, num3, 1u);
			list.Add(new ChunkEntry(num4, (uint)num3, num7));
			num4 += (uint)num3;
			num5 -= num7;
		}
		return list;
	}
}
