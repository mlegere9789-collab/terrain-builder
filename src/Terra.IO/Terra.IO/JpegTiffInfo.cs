using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Terra.IO;

public sealed record JpegTiffInfo(byte[]? Tables, long InterchangeOffset, long InterchangeLength, long[] QOffsets, long[] DcOffsets, long[] AcOffsets, int RestartInterval, int Photometric)
{
	public static JpegTiffInfo From(IReadOnlyDictionary<int, (int type, long count, byte[] data)> tags, bool le, long photometric)
	{
		IReadOnlyDictionary<int, (int type, long count, byte[] data)> tags2 = tags;
		long[] array = Longs(513);
		long[] array2 = Longs(514);
		long[] array3 = Longs(515);
		(int, long, byte[]) value;
		return new JpegTiffInfo(tags2.TryGetValue(347, out value) ? value.Item3 : null, (array.Length != 0) ? array[0] : 0, (array2.Length != 0) ? array2[0] : 0, Longs(519), Longs(520), Longs(521), (int)((array3.Length != 0) ? array3[0] : 0), (int)photometric);
		long[] Longs(int tag)
		{
			if (!tags2.TryGetValue(tag, out (int, long, byte[]) value2))
			{
				return Array.Empty<long>();
			}
			int num = value2.Item1 switch
			{
				3 => 2, 
				4 => 4, 
				16 => 8, 
				_ => 0, 
			};
			if (num == 0)
			{
				return Array.Empty<long>();
			}
			long[] array4 = new long[value2.Item2];
			for (int i = 0; i < array4.Length; i++)
			{
				Span<byte> span = value2.Item3.AsSpan(i * num, num);
				array4[i] = num switch
				{
					4 => le ? BinaryPrimitives.ReadUInt32LittleEndian(span) : BinaryPrimitives.ReadUInt32BigEndian(span), 
					2 => le ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt16BigEndian(span), 
					_ => (long)(le ? BinaryPrimitives.ReadUInt64LittleEndian(span) : BinaryPrimitives.ReadUInt64BigEndian(span)), 
				};
			}
			return array4;
		}
	}
}
