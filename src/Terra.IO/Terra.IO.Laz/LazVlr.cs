using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Terra.IO.Laz;

public sealed class LazVlr
{
	public const string UserId = "laszip encoded";

	public const int RecordId = 22204;

	public int Compressor { get; private set; }

	public uint ChunkSize { get; private set; }

	public IReadOnlyList<LazItemInfo> Items { get; private set; } = Array.Empty<LazItemInfo>();


	public bool VariableChunks => ChunkSize == uint.MaxValue;

	public int RecordSize => Items.Sum((LazItemInfo i) => i.Size);

	public bool Layered => Compressor == 3;

	public static LazVlr Parse(ReadOnlySpan<byte> d)
	{
		if (d.Length < 34)
		{
			throw new InvalidDataException("LASzip VLR is truncated");
		}
		LazVlr lazVlr = new LazVlr
		{
			Compressor = BinaryPrimitives.ReadUInt16LittleEndian(d)
		};
		ref ReadOnlySpan<byte> reference = ref d;
		if (BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(2, reference.Length - 2)) != 0)
		{
			throw new NotSupportedException("LASzip coder other than the arithmetic coder");
		}
		reference = ref d;
		lazVlr.ChunkSize = BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(12, reference.Length - 12));
		reference = ref d;
		int num = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(32, reference.Length - 32));
		if (d.Length < 34 + 6 * num)
		{
			throw new InvalidDataException("LASzip VLR item table is truncated");
		}
		List<LazItemInfo> list = new List<LazItemInfo>();
		int num2;
		for (int i = 0; i < num; i++)
		{
			reference = ref d;
			num2 = 34 + 6 * i;
			ushort type = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(num2, reference.Length - num2));
			reference = ref d;
			num2 = 36 + 6 * i;
			ushort size = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(num2, reference.Length - num2));
			reference = ref d;
			num2 = 38 + 6 * i;
			list.Add(new LazItemInfo(type, size, BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(num2, reference.Length - num2))));
		}
		lazVlr.Items = list;
		num2 = lazVlr.Compressor;
		if ((num2 < 1 || num2 > 3) ? true : false)
		{
			throw new NotSupportedException($"LASzip compressor type {lazVlr.Compressor}");
		}
		return lazVlr;
	}
}
