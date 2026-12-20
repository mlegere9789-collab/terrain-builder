using System;
using System.Buffers.Binary;
using Terra.Core;

namespace Terra.IO;

internal static class SampleCodec
{
	public static double Read(byte[] b, int o, int bytes, char kind, bool le)
	{
		Span<byte> span = b.AsSpan(o);
		switch (kind)
		{
		case 'F':
			if (bytes == 4)
			{
				return Compat.Int32BitsToSingle(le ? BinaryPrimitives.ReadInt32LittleEndian(span) : BinaryPrimitives.ReadInt32BigEndian(span));
			}
			return BitConverter.Int64BitsToDouble(le ? BinaryPrimitives.ReadInt64LittleEndian(span) : BinaryPrimitives.ReadInt64BigEndian(span));
		case 'U':
			return bytes switch
			{
				1 => b[o], 
				2 => le ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt16BigEndian(span), 
				4 => le ? BinaryPrimitives.ReadUInt32LittleEndian(span) : BinaryPrimitives.ReadUInt32BigEndian(span), 
				_ => le ? BinaryPrimitives.ReadUInt64LittleEndian(span) : BinaryPrimitives.ReadUInt64BigEndian(span), 
			};
		default:
			return bytes switch
			{
				1 => (sbyte)b[o], 
				2 => le ? BinaryPrimitives.ReadInt16LittleEndian(span) : BinaryPrimitives.ReadInt16BigEndian(span), 
				4 => le ? BinaryPrimitives.ReadInt32LittleEndian(span) : BinaryPrimitives.ReadInt32BigEndian(span), 
				_ => le ? BinaryPrimitives.ReadInt64LittleEndian(span) : BinaryPrimitives.ReadInt64BigEndian(span), 
			};
		}
	}
}
