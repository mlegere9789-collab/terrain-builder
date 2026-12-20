using System;
using System.IO;

namespace Terra.IO.Laz;

internal sealed class Layer
{
	public readonly ArithmeticDecoder Dec = new ArithmeticDecoder(Array.Empty<byte>(), 0, 0);

	public bool Active;

	public void Load(ByteCursor c, int size)
	{
		if (size > 0)
		{
			if (c.Pos + size > c.End)
			{
				throw new EndOfStreamException("LAZ layer extends past the chunk");
			}
			Dec.Reset(c.Buf, c.Pos, c.Pos + size);
			Dec.ReadInitBytes();
			c.Pos += size;
			Active = true;
		}
		else
		{
			Active = false;
		}
	}
}
