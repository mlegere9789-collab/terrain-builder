using System;
using System.Buffers.Binary;
using System.IO;

namespace Terra.IO.Laz;

internal sealed class ByteCursor
{
	public readonly byte[] Buf;

	public int Pos;

	public readonly int End;

	public ByteCursor(byte[] buf, int pos, int end)
	{
		Buf = buf;
		Pos = pos;
		End = end;
	}

	public uint ReadU32()
	{
		if (Pos + 4 > End)
		{
			throw new EndOfStreamException("LAZ chunk is shorter than its layer table");
		}
		uint result = BinaryPrimitives.ReadUInt32LittleEndian(Buf.AsSpan(Pos));
		Pos += 4;
		return result;
	}

	public ReadOnlySpan<byte> Take(int n)
	{
		if (n < 0 || Pos + n > End)
		{
			throw new EndOfStreamException("LAZ chunk is shorter than expected");
		}
		ReadOnlySpan<byte> result = new ReadOnlySpan<byte>(Buf, Pos, n);
		Pos += n;
		return result;
	}
}
