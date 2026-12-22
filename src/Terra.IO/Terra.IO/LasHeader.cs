using System;
using System.Buffers.Binary;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public sealed class LasHeader
{
	public static readonly int[] RecordSizes = new int[11]
	{
		20, 28, 26, 34, 57, 63, 30, 36, 38, 59,
		67
	};

	public int VersionMajor { get; init; }

	public int VersionMinor { get; init; }

	public string SystemId { get; init; } = "";


	public string GeneratingSoftware { get; init; } = "";


	public int FileSourceId { get; init; }

	public int GlobalEncoding { get; init; }

	public int HeaderSize { get; init; }

	public long OffsetToPointData { get; init; }

	public uint NumberOfVlrs { get; init; }

	public int PointFormat { get; init; }

	public int RecordLength { get; init; }

	public long PointCount { get; init; }

	public long[] PointsByReturn { get; init; } = Array.Empty<long>();


	public double ScaleX { get; init; }

	public double ScaleY { get; init; }

	public double ScaleZ { get; init; }

	public double OffsetX { get; init; }

	public double OffsetY { get; init; }

	public double OffsetZ { get; init; }

	public double MinX { get; init; }

	public double MaxX { get; init; }

	public double MinY { get; init; }

	public double MaxY { get; init; }

	public double MinZ { get; init; }

	public double MaxZ { get; init; }

	public long StartOfWaveform { get; init; }

	public long StartOfFirstEvlr { get; init; }

	public uint NumberOfEvlrs { get; init; }

	public bool CompressionFlagInFormat { get; init; }

	public int MinimumRecordLength
	{
		get
		{
			int pointFormat = PointFormat;
			if (pointFormat < 0 || pointFormat > 10)
			{
				return 0;
			}
			return RecordSizes[PointFormat];
		}
	}

	public int ExtraBytes => RecordLength - MinimumRecordLength;

	public bool IsLegacyFormat => PointFormat <= 5;

	public bool HasGps
	{
		get
		{
			int pointFormat = PointFormat;
			if ((pointFormat != 1 && (uint)(pointFormat - 3) > 2u) || 1 == 0)
			{
				return PointFormat >= 6;
			}
			return true;
		}
	}

	public bool HasRgb
	{
		get
		{
			switch (PointFormat)
			{
			case 2:
			case 3:
			case 5:
			case 7:
			case 8:
			case 10:
				return true;
			default:
				return false;
			}
		}
	}

	public bool HasNir
	{
		get
		{
			int pointFormat = PointFormat;
			if (pointFormat == 8 || pointFormat == 10)
			{
				return true;
			}
			return false;
		}
	}

	public bool HasWaveform
	{
		get
		{
			int pointFormat = PointFormat;
			if ((uint)(pointFormat - 4) <= 1u || (uint)(pointFormat - 9) <= 1u)
			{
				return true;
			}
			return false;
		}
	}

	public double Width => MaxX - MinX;

	public double Height => MaxY - MinY;

	public double ExtentArea => Math.Max(0.0, Width) * Math.Max(0.0, Height);

	public static LasHeader Parse(ReadOnlySpan<byte> h, string name = "")
	{
		if (h.Length < 227 || h[0] != 76 || h[1] != 65 || h[2] != 83 || h[3] != 70)
		{
			throw new TerraException(Messages.E101(name + ": not a LAS/LAZ file"));
		}
		int num = h[24];
		int num2 = h[25];
		if (num != 1 || num2 > 4)
		{
			throw new TerraException(Messages.E110($"LAS version {num}.{num2}", name));
		}
		// a scale of zero (or no number) puts every point on the offset: the file would look like a single spot (FixZ)
		foreach (int at in new[] { 131, 139, 147 })
		{
			double scale = D(h, at);
			if (scale == 0.0 || double.IsNaN(scale) || double.IsInfinity(scale))
			{
				throw new TerraException(Messages.E110("a header whose scale is zero or not a number (every point would land on one spot)", name));
			}
		}
		ref ReadOnlySpan<byte> reference = ref h;
		int num3 = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(94, reference.Length - 94));
		int num4;
		switch (num2)
		{
		case 0:
		case 1:
		case 2:
			num4 = 227;
			break;
		case 3:
			num4 = 235;
			break;
		default:
			num4 = 375;
			break;
		}
		int num5 = num4;
		if (num3 < num5 || h.Length < num3)
		{
			throw new TerraException(Messages.E102(num5, h.Length, $"{name}: LAS header is shorter than the declared {num3} bytes"));
		}
		byte b = h[104];
		int num6 = b & 0x3F;
		if (num6 > 10)
		{
			throw new TerraException(Messages.E110($"LAS point data format {num6}", name));
		}
		reference = ref h;
		long pointCount = BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(107, reference.Length - 107));
		long[] array = new long[15];
		for (int i = 0; i < 5; i++)
		{
			int num7 = i;
			reference = ref h;
			num4 = 111 + 4 * i;
			array[num7] = BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(num4, reference.Length - num4));
		}
		if (num2 >= 4)
		{
			reference = ref h;
			pointCount = (long)BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(247, reference.Length - 247));
			for (int j = 0; j < 15; j++)
			{
				int num8 = j;
				reference = ref h;
				num4 = 255 + 8 * j;
				array[num8] = (long)BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(num4, reference.Length - num4));
			}
		}
		long startOfWaveform;
		if (num2 < 3)
		{
			startOfWaveform = 0L;
		}
		else
		{
			reference = ref h;
			startOfWaveform = (long)BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(227, reference.Length - 227));
		}
		long startOfFirstEvlr;
		if (num2 < 4)
		{
			startOfFirstEvlr = 0L;
		}
		else
		{
			reference = ref h;
			startOfFirstEvlr = (long)BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(235, reference.Length - 235));
		}
		int numberOfEvlrs;
		if (num2 < 4)
		{
			numberOfEvlrs = 0;
		}
		else
		{
			reference = ref h;
			numberOfEvlrs = (int)BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(243, reference.Length - 243));
		}
		return new LasHeader
		{
			VersionMajor = num,
			VersionMinor = num2,
			SystemId = S(h, 26, 32),
			GeneratingSoftware = S(h, 58, 32),
			FileSourceId = BinaryPrimitives.ReadUInt16LittleEndian(h.Slice(4)),
			GlobalEncoding = BinaryPrimitives.ReadUInt16LittleEndian(h.Slice(6)),
			HeaderSize = num3,
			OffsetToPointData = BinaryPrimitives.ReadUInt32LittleEndian(h.Slice(96)),
			NumberOfVlrs = BinaryPrimitives.ReadUInt32LittleEndian(h.Slice(100)),
			PointFormat = num6,
			CompressionFlagInFormat = (b & 0x80) != 0,
			RecordLength = BinaryPrimitives.ReadUInt16LittleEndian(h.Slice(105)),
			PointCount = pointCount,
			PointsByReturn = array,
			ScaleX = D(h, 131),
			ScaleY = D(h, 139),
			ScaleZ = D(h, 147),
			OffsetX = D(h, 155),
			OffsetY = D(h, 163),
			OffsetZ = D(h, 171),
			MaxX = D(h, 179),
			MinX = D(h, 187),
			MaxY = D(h, 195),
			MinY = D(h, 203),
			MaxZ = D(h, 211),
			MinZ = D(h, 219),
			StartOfWaveform = startOfWaveform,
			StartOfFirstEvlr = startOfFirstEvlr,
			NumberOfEvlrs = (uint)numberOfEvlrs,
		};
		static double D(ReadOnlySpan<byte> h, int o)
		{
			return Compat.ReadDoubleLittleEndian(h.Slice(o, h.Length - o));
		}
		static string S(ReadOnlySpan<byte> h, int o, int n)
		{
			return Encoding.ASCII.GetString(h.Slice(o, n)).TrimEnd('\0', ' ');
		}
	}

	public static byte[] Build(int minor, int format, int recordLength, long count, double[] scale, double[] offset, double[] min, double[] max, long offsetToPointData, uint numVlrs, long startEvlr = 0L, uint numEvlrs = 0u, int flagBit = 0)
	{
		int num = ((minor <= 2) ? 227 : ((minor != 3) ? 375 : 235));
		int num2 = num;
		byte[] array = new byte[num2];
		array[0] = 76;
		array[1] = 65;
		array[2] = 83;
		array[3] = 70;
		array[24] = 1;
		array[25] = (byte)minor;
		Encoding.ASCII.GetBytes("TERRA").CopyTo(array, 26);
		Encoding.ASCII.GetBytes("Terrain Builder tests").CopyTo(array, 58);
		BinaryPrimitives.WriteUInt16LittleEndian(array.AsSpan(94), (ushort)num2);
		BinaryPrimitives.WriteUInt32LittleEndian(array.AsSpan(96), (uint)offsetToPointData);
		BinaryPrimitives.WriteUInt32LittleEndian(array.AsSpan(100), numVlrs);
		array[104] = (byte)(format | flagBit);
		BinaryPrimitives.WriteUInt16LittleEndian(array.AsSpan(105), (ushort)recordLength);
		BinaryPrimitives.WriteUInt32LittleEndian(array.AsSpan(107), (uint)((minor < 4 || format < 6) ? count : 0u));
		for (int i = 0; i < 3; i++)
		{
			Compat.WriteDoubleLittleEndian(array.AsSpan(131 + 8 * i), scale[i]);
			Compat.WriteDoubleLittleEndian(array.AsSpan(155 + 8 * i), offset[i]);
			Compat.WriteDoubleLittleEndian(array.AsSpan(179 + 16 * i), max[i]);
			Compat.WriteDoubleLittleEndian(array.AsSpan(187 + 16 * i), min[i]);
		}
		if (minor >= 4)
		{
			BinaryPrimitives.WriteUInt64LittleEndian(array.AsSpan(235), (ulong)startEvlr);
			BinaryPrimitives.WriteUInt32LittleEndian(array.AsSpan(243), numEvlrs);
			BinaryPrimitives.WriteUInt64LittleEndian(array.AsSpan(247), (ulong)count);
		}
		return array;
	}
}
