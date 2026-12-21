using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Terra.Core;

namespace Terra.Geodesy;

public static class GridTiff
{
	public static GridRaster Read(string path)
	{
		using FileStream stream = File.OpenRead(path);
		return Read(stream);
	}

	public static GridRaster Read(Stream stream)
	{
		MemoryStream memoryStream = new MemoryStream();
		stream.CopyTo(memoryStream);
		byte[] b = memoryStream.ToArray();
		if (b.Length < 8)
		{
			throw new CrsException("Not a TIFF file (too short).");
		}
		bool le = b[0] == 73 && b[1] == 73;
		if (!le && (b[0] != 77 || b[1] != 77))
		{
			throw new CrsException("Not a TIFF file (bad byte-order mark).");
		}
		Dictionary<int, (int type, long count, long dataOff)> tags;
		switch (U16(2L))
		{
		case 43:
			throw new CrsException("BigTIFF grids are not supported; convert to a classic GeoTIFF.");
		default:
			throw new CrsException("Not a TIFF file (bad magic).");
		case 42:
		{
			long num = U32(4L);
			int num2 = U16(num);
			tags = new Dictionary<int, (int, long, long)>();
			for (int i = 0; i < num2; i++)
			{
				long num3 = num + 2 + (long)i * 12L;
				int key = U16(num3);
				int num4 = U16(num3 + 2);
				long num5 = U32(num3 + 4);
				int num6;
				switch (num4)
				{
				case 1:
				case 2:
				case 6:
				case 7:
					num6 = 1;
					break;
				case 3:
				case 8:
					num6 = 2;
					break;
				case 4:
				case 9:
				case 11:
					num6 = 4;
					break;
				case 5:
				case 10:
				case 12:
					num6 = 8;
					break;
				case 16:
				case 17:
				case 18:
					num6 = 8;
					break;
				default:
					num6 = 1;
					break;
				}
				int num7 = num6;
				long item = ((num5 * num7 <= 4) ? (num3 + 8) : U32(num3 + 8));
				tags[key] = (num4, num5, item);
			}
			int num8 = (int)Longs(256)[0];
			int num9 = (int)Longs(257)[0];
			int num10 = (int)((!tags.ContainsKey(258)) ? 1 : Longs(258)[0]);
			int num11 = (int)((!tags.ContainsKey(259)) ? 1 : Longs(259)[0]);
			int num12 = (int)((!tags.ContainsKey(277)) ? 1 : Longs(277)[0]);
			int num13 = (int)((!tags.ContainsKey(284)) ? 1 : Longs(284)[0]);
			int num14 = (int)((!tags.ContainsKey(317)) ? 1 : Longs(317)[0]);
			int num15 = (int)((!tags.ContainsKey(339)) ? 1 : Longs(339)[0]);
			if ((num11 != 1 && num11 != 8 && num11 != 32946) || 1 == 0)
			{
				throw new CrsException($"TIFF compression {num11} is not supported for grids (use none or deflate).");
			}
			int num16 = num10 / 8;
			bool flag = tags.ContainsKey(322);
			int num17 = (int)(flag ? Longs(322)[0] : num8);
			int num18 = (int)(flag ? Longs(323)[0] : (tags.ContainsKey(278) ? Math.Min(Longs(278)[0], num9) : num9));
			long[] array = Longs(flag ? 324 : 273);
			long[] array2 = Longs(flag ? 325 : 279);
			// sizes that come from the file are counted against what a file of this size may inflate to BEFORE anything is allocated (QC10-05)
			InflateBudget budget = new InflateBudget(b.Length, "the grid file");
			long cellCount = (long)num8 * (long)num9 * num12;
			if (num8 <= 0 || num9 <= 0 || num12 <= 0 || cellCount > int.MaxValue)
			{
				throw new CrsException($"TIFF grid of {num8} x {num9} x {num12} samples is not a size this reader can hold.");
			}
			if (!budget.TryTake(cellCount * 4L))
			{
				throw new CrsException(budget.Refusal(cellCount * 4L, $"the grid of {num8} x {num9} x {num12} samples"));
			}
			float[] array3 = new float[cellCount];
			int num19 = (num8 + num17 - 1) / num17;
			int num20 = array.Length;
			int num21 = ((num13 == 2) ? 1 : num12);
			int num22 = ((num13 == 2) ? (num20 / num12) : num20);
			for (int j = 0; j < num20; j++)
			{
				int num23 = ((num13 == 2) ? (j / num22) : 0);
				int num24 = ((num13 == 2) ? (j % num22) : j);
				int num25 = (flag ? (num24 % num19) : 0);
				int num26 = (flag ? (num24 / num19) : num24);
				int num27 = (flag ? num18 : Math.Min(num18, num9 - num26 * num18));
				long tileBytes = (long)num17 * num27 * num21 * num16;
				if (num17 <= 0 || num27 <= 0 || tileBytes > int.MaxValue || !budget.TryTake(tileBytes))
				{
					throw new CrsException(budget.Refusal(tileBytes, "a strip or tile of the grid"));
				}
				int num28 = (int)tileBytes;
				byte[] array4;
				if (num11 == 1)
				{
					array4 = b.AsSpan((int)array[j], (int)Math.Min(array2[j], num28)).ToArray();
				}
				else
				{
					using MemoryStream stream2 = new MemoryStream(b, (int)array[j] + 2, (int)array2[j] - 2);
					using DeflateStream deflateStream = new DeflateStream(stream2, CompressionMode.Decompress);
					array4 = new byte[num28];
					int num29;
					for (int k = 0; k < num28; k += num29)
					{
						if ((num29 = deflateStream.Read(array4, k, num28 - k)) <= 0)
						{
							break;
						}
					}
				}
				if (array4.Length < num28)
				{
					Array.Resize(ref array4, num28);
				}
				int num30 = num17 * num21 * num16;
				for (int l = 0; l < num27; l++)
				{
					Span<byte> s = array4.AsSpan(l * num30, num30);
					switch (num14)
					{
					case 2:
						switch (num16)
						{
						case 1:
						{
							for (int num34 = num21; num34 < num30; num34++)
							{
								s[num34] += s[num34 - num21];
							}
							break;
						}
						case 2:
						{
							for (int num35 = num21; num35 < num17 * num21; num35++)
							{
								ushort v2 = (ushort)(Rd16(s, num35, le) + Rd16(s, num35 - num21, le));
								Wr16(s, num35, v2, le);
							}
							break;
						}
						case 4:
						{
							for (int num33 = num21; num33 < num17 * num21; num33++)
							{
								uint v = Rd32(s, num33, le) + Rd32(s, num33 - num21, le);
								Wr32(s, num33, v, le);
							}
							break;
						}
						}
						break;
					case 3:
					{
						for (int m = num21; m < num30; m++)
						{
							s[m] += s[m - num21];
						}
						byte[] array5 = s.ToArray();
						int num31 = num17 * num21;
						for (int n = 0; n < num31; n++)
						{
							for (int num32 = 0; num32 < num16; num32++)
							{
								s[num16 * n + num32] = (le ? array5[(num16 - num32 - 1) * num31 + n] : array5[num32 * num31 + n]);
							}
						}
						break;
					}
					default:
						throw new CrsException($"TIFF predictor {num14} is not supported.");
					case 1:
						break;
					}
				}
				for (int num36 = 0; num36 < num27; num36++)
				{
					int num37 = num26 * num18 + num36;
					if (num37 >= num9)
					{
						break;
					}
					for (int num38 = 0; num38 < num17; num38++)
					{
						int num39 = num25 * num17 + num38;
						if (num39 >= num8)
						{
							break;
						}
						for (int num40 = 0; num40 < num21; num40++)
						{
							int num41 = ((num36 * num17 + num38) * num21 + num40) * num16;
							float num42 = num15 switch
							{
								3 => (num16 == 4) ? Compat.Int32BitsToSingle(le ? BinaryPrimitives.ReadInt32LittleEndian(array4.AsSpan(num41)) : BinaryPrimitives.ReadInt32BigEndian(array4.AsSpan(num41))) : ((float)BitConverter.Int64BitsToDouble(le ? BinaryPrimitives.ReadInt64LittleEndian(array4.AsSpan(num41)) : BinaryPrimitives.ReadInt64BigEndian(array4.AsSpan(num41)))), 
								2 => num16 switch
								{
									4 => le ? BinaryPrimitives.ReadInt32LittleEndian(array4.AsSpan(num41)) : BinaryPrimitives.ReadInt32BigEndian(array4.AsSpan(num41)), 
									2 => le ? BinaryPrimitives.ReadInt16LittleEndian(array4.AsSpan(num41)) : BinaryPrimitives.ReadInt16BigEndian(array4.AsSpan(num41)), 
									_ => (sbyte)array4[num41], 
								}, 
								_ => num16 switch
								{
									2 => le ? BinaryPrimitives.ReadUInt16LittleEndian(array4.AsSpan(num41)) : BinaryPrimitives.ReadUInt16BigEndian(array4.AsSpan(num41)), 
									1 => array4[num41], 
									_ => le ? BinaryPrimitives.ReadUInt32LittleEndian(array4.AsSpan(num41)) : BinaryPrimitives.ReadUInt32BigEndian(array4.AsSpan(num41)), 
								}, 
							};
							array3[((long)num37 * (long)num8 + num39) * num12 + ((num13 == 2) ? num23 : num40)] = num42;
						}
					}
				}
			}
			double[] array6 = Doubles(33550);
			double[] array7 = Doubles(33922);
			double[] array8 = Doubles(34264);
			double num43;
			double num44;
			double x;
			double y;
			if (array8.Length >= 16)
			{
				num43 = array8[0];
				num44 = array8[5];
				x = array8[3];
				y = array8[7];
			}
			else
			{
				if (array6.Length < 2 || array7.Length < 6)
				{
					throw new CrsException("The GeoTIFF has no georeferencing (ModelPixelScale / ModelTiepoint).");
				}
				num43 = array6[0];
				num44 = -array6[1];
				x = array7[3] - array7[0] * num43;
				y = array7[4] - array7[1] * num44;
			}
			bool pixelIsPoint = false;
			int geographicCrsEpsg = 0;
			long[] array9 = Longs(34735);
			for (int num45 = 4; num45 + 3 < array9.Length; num45 += 4)
			{
				if (array9[num45] == 1025)
				{
					pixelIsPoint = array9[num45 + 3] == 2;
				}
				if (array9[num45] == 2048 || array9[num45] == 4096)
				{
					geographicCrsEpsg = (int)array9[num45 + 3];
				}
			}
			float? noData = null;
			string text = Ascii(42113);
			if (text.Length > 0 && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				noData = result;
			}
			return new GridRaster
			{
				Cols = num8,
				Rows = num9,
				Bands = num12,
				X0 = x,
				Y0 = y,
				Dx = num43,
				Dy = num44,
				Data = array3,
				PixelIsPoint = pixelIsPoint,
				NoData = noData,
				Description = Ascii(270),
				Copyright = Ascii(33432),
				Metadata = Ascii(42112),
				GeographicCrsEpsg = geographicCrsEpsg
			};
		}
		}
		string Ascii(int tag)
		{
			if (!tags.TryGetValue(tag, out (int, long, long) value))
			{
				return "";
			}
			return Encoding.UTF8.GetString(b, (int)value.Item3, (int)value.Item2).TrimEnd('\0');
		}
		double[] Doubles(int tag)
		{
			if (!tags.TryGetValue(tag, out (int, long, long) value2))
			{
				return Array.Empty<double>();
			}
			double[] array10 = new double[value2.Item2];
			for (int num46 = 0; num46 < array10.Length; num46++)
			{
				array10[num46] = F64(value2.Item3 + 8L * (long)num46);
			}
			return array10;
		}
		double F64(long o)
		{
			return BitConverter.Int64BitsToDouble(le ? BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan((int)o)) : BinaryPrimitives.ReadInt64BigEndian(b.AsSpan((int)o)));
		}
		long[] Longs(int tag)
		{
			if (!tags.TryGetValue(tag, out (int, long, long) value3))
			{
				return Array.Empty<long>();
			}
			long[] array11 = new long[value3.Item2];
			for (int num47 = 0; num47 < array11.Length; num47++)
			{
				long[] array12 = array11;
				int num48 = num47;
				array12[num48] = value3.Item1 switch
				{
					3 => U16(value3.Item3 + 2L * (long)num47), 
					4 => U32(value3.Item3 + 4L * (long)num47), 
					16 => (long)(le ? BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan((int)(value3.Item3 + 8L * (long)num47))) : BinaryPrimitives.ReadUInt64BigEndian(b.AsSpan((int)(value3.Item3 + 8L * (long)num47)))), 
					_ => b[value3.Item3 + num47], 
				};
			}
			return array11;
		}
		ushort U16(long o)
		{
			if (!le)
			{
				return BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan((int)o));
			}
			return BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan((int)o));
		}
		uint U32(long o)
		{
			if (!le)
			{
				return BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan((int)o));
			}
			return BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)o));
		}
	}

	private static ushort Rd16(Span<byte> s, int i, bool le)
	{
		ref Span<byte> reference = ref s;
		int num;
		if (!le)
		{
			num = 2 * i;
			return BinaryPrimitives.ReadUInt16BigEndian(reference.Slice(num, reference.Length - num));
		}
		num = 2 * i;
		return BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(num, reference.Length - num));
	}

	private static void Wr16(Span<byte> s, int i, ushort v, bool le)
	{
		if (le)
		{
			ref Span<byte> reference = ref s;
			int num = 2 * i;
			BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(num, reference.Length - num), v);
		}
		else
		{
			ref Span<byte> reference = ref s;
			int num = 2 * i;
			BinaryPrimitives.WriteUInt16BigEndian(reference.Slice(num, reference.Length - num), v);
		}
	}

	private static uint Rd32(Span<byte> s, int i, bool le)
	{
		ref Span<byte> reference = ref s;
		int num;
		if (!le)
		{
			num = 4 * i;
			return BinaryPrimitives.ReadUInt32BigEndian(reference.Slice(num, reference.Length - num));
		}
		num = 4 * i;
		return BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(num, reference.Length - num));
	}

	private static void Wr32(Span<byte> s, int i, uint v, bool le)
	{
		if (le)
		{
			ref Span<byte> reference = ref s;
			int num = 4 * i;
			BinaryPrimitives.WriteUInt32LittleEndian(reference.Slice(num, reference.Length - num), v);
		}
		else
		{
			ref Span<byte> reference = ref s;
			int num = 4 * i;
			BinaryPrimitives.WriteUInt32BigEndian(reference.Slice(num, reference.Length - num), v);
		}
	}
}
