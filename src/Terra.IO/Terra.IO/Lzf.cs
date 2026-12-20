using System;
using System.IO;

namespace Terra.IO;

public static class Lzf
{
	public static byte[] Decompress(byte[] input, int outLength)
	{
		byte[] array = new byte[outLength];
		int num = 0;
		int num2 = 0;
		while (num < input.Length)
		{
			int num3 = input[num++];
			if (num3 < 32)
			{
				int num4 = num3 + 1;
				if (num + num4 > input.Length || num2 + num4 > outLength)
				{
					throw new InvalidDataException("LZF literal run overruns its buffer");
				}
				Buffer.BlockCopy(input, num, array, num2, num4);
				num += num4;
				num2 += num4;
				continue;
			}
			int num5 = num3 >> 5;
			if (num5 == 7)
			{
				if (num >= input.Length)
				{
					throw new InvalidDataException("LZF truncated");
				}
				num5 += input[num++];
			}
			if (num >= input.Length)
			{
				throw new InvalidDataException("LZF truncated");
			}
			int num6 = num2 - ((num3 & 0x1F) << 8) - 1 - input[num++];
			num5 += 2;
			if (num6 < 0 || num2 + num5 > outLength)
			{
				throw new InvalidDataException("LZF back reference outside the output");
			}
			for (int i = 0; i < num5; i++)
			{
				array[num2++] = array[num6++];
			}
		}
		if (num2 != outLength)
		{
			throw new InvalidDataException($"LZF produced {num2} bytes, {outLength} expected");
		}
		return array;
	}
}
