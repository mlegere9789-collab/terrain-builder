using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class RgbModels
{
	public readonly ArithmeticModel ByteUsed = new ArithmeticModel(128u);

	public readonly ArithmeticModel LowRed = new ArithmeticModel(256u);

	public readonly ArithmeticModel HighRed = new ArithmeticModel(256u);

	public readonly ArithmeticModel LowGreen = new ArithmeticModel(256u);

	public readonly ArithmeticModel HighGreen = new ArithmeticModel(256u);

	public readonly ArithmeticModel LowBlue = new ArithmeticModel(256u);

	public readonly ArithmeticModel HighBlue = new ArithmeticModel(256u);

	public static (ushort r, ushort g, ushort b) Decode(ArithmeticDecoder dec, RgbModels m, (ushort r, ushort g, ushort b) last)
	{
		uint num = dec.DecodeSymbol(m.ByteUsed);
		ushort num2 = (((num & 1) == 0) ? ((ushort)(last.r & 0xFFu)) : ((byte)(dec.DecodeSymbol(m.LowRed) + Lo(last.r))));
		num2 = (((num & 2) == 0) ? ((ushort)(num2 | (ushort)(last.r & 0xFF00u))) : ((ushort)(num2 | (ushort)((byte)(dec.DecodeSymbol(m.HighRed) + Hi(last.r)) << 8))));
		ushort num4;
		ushort num6;
		if ((num & 0x40u) != 0)
		{
			int num3 = Lo(num2) - Lo(last.r);
			num4 = (((num & 4) == 0) ? ((ushort)(last.g & 0xFFu)) : ((byte)(dec.DecodeSymbol(m.LowGreen) + Clamp(num3 + Lo(last.g)))));
			if ((num & 0x10u) != 0)
			{
				uint num5 = dec.DecodeSymbol(m.LowBlue);
				num3 = (num3 + Lo(num4) - Lo(last.g)) / 2;
				num6 = (byte)(num5 + Clamp(num3 + Lo(last.b)));
			}
			else
			{
				num6 = (ushort)(last.b & 0xFFu);
			}
			num3 = Hi(num2) - Hi(last.r);
			num4 = (((num & 8) == 0) ? ((ushort)(num4 | (ushort)(last.g & 0xFF00u))) : ((ushort)(num4 | (ushort)((byte)(dec.DecodeSymbol(m.HighGreen) + Clamp(num3 + Hi(last.g))) << 8))));
			if ((num & 0x20u) != 0)
			{
				uint num7 = dec.DecodeSymbol(m.HighBlue);
				num3 = (num3 + Hi(num4) - Hi(last.g)) / 2;
				num6 |= (ushort)((byte)(num7 + Clamp(num3 + Hi(last.b))) << 8);
			}
			else
			{
				num6 |= (ushort)(last.b & 0xFF00u);
			}
		}
		else
		{
			num4 = num2;
			num6 = num2;
		}
		return (r: num2, g: num4, b: num6);
		static byte Clamp(int v)
		{
			return (byte)Compat.Clamp(v, 0, 255);
		}
		static int Hi(ushort v)
		{
			return v >> 8;
		}
		static int Lo(ushort v)
		{
			return v & 0xFF;
		}
	}
}
