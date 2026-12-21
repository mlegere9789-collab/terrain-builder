using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class GeoTiffWriter
{
	public static void Write(string path, IElevationSource src, GridWindow w, bool pixelIsArea = true, int rowsPerStrip = 0, string? credit = null)
	{
		GridInfo info = src.Info;
		int cols = w.Cols;
		int rows = w.Rows;
		if (rowsPerStrip <= 0)
		{
			rowsPerStrip = Math.Max(1, Math.Min(rows, 1048576 / Math.Max(1, cols * 4)));
		}
		int num = (rows + rowsPerStrip - 1) / rowsPerStrip;
		List<(ushort, ushort, uint, byte[])> list = new List<(ushort, ushort, uint, byte[])>();
		double num2 = info.X(w.Col0);
		double num3 = info.Y(w.Row0);
		double num4 = (pixelIsArea ? 0.5 : 0.0);
		double num5 = num2 - num4 * info.Dx;
		double num6 = num3 - num4 * info.Dy;
		int result;
		int item = (int.TryParse(info.Horizontal.Replace("EPSG:", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out result) ? result : 0);
		List<int> list2 = new List<int>
		{
			1,
			1,
			0,
			3,
			1024,
			0,
			1,
			1,
			1025,
			0,
			1,
			pixelIsArea ? 1 : 2,
			3072,
			0,
			1,
			item
		};
		// a coordinate system without an EPSG code of its own (a definition read from a file's WKT, the metre equivalent of a foot-based one ...) is written as user-defined GeoKeys, never as "no coordinate system"
		Terra.Geodesy.GeoKeyCrs.GeoKeyBlock custom = item == 0 ? Terra.Geodesy.GeoKeyCrs.Encode(info.Horizontal, pixelIsArea ? 1 : 2) : null;
		// the height system the heights are in (VerticalCSTypeGeoKey): a model in NAP, N2000 or NAVD88 metres is delivered saying so
		int verticalCode = Terra.Geodesy.GeoKeyCrs.VerticalCode(info.Vertical);
		if (verticalCode > 0)
		{
			list2[3] = 4;
			list2.AddRange(new[] { 4096, 0, 1, verticalCode });
		}
		byte[] bytes = Encoding.ASCII.GetBytes(info.NoData.ToString("0.###", CultureInfo.InvariantCulture) + "\0");
		list.Add((256, 4, 1u, U32(new long[1] { cols })));
		list.Add((257, 4, 1u, U32(new long[1] { rows })));
		list.Add((258, 3, 1u, U16(new int[1] { 32 })));
		list.Add((259, 3, 1u, U16(new int[1] { 1 })));
		list.Add((262, 3, 1u, U16(new int[1] { 1 })));
		if (credit != null)
		{
			byte[] bytes2 = Encoding.ASCII.GetBytes(Credit.Ascii(credit) + "\0");
			list.Add((270, 2, (uint)bytes2.Length, bytes2));
		}
		int count = list.Count;
		list.Add((273, 4, (uint)num, new byte[num * 4]));
		list.Add((277, 3, 1u, U16(new int[1] { 1 })));
		list.Add((278, 4, 1u, U32(new long[1] { rowsPerStrip })));
		int count2 = list.Count;
		list.Add((279, 4, (uint)num, new byte[num * 4]));
		list.Add((284, 3, 1u, U16(new int[1] { 1 })));
		list.Add((339, 3, 1u, U16(new int[1] { 3 })));
		list.Add((33550, 12, 3u, F64(new double[3]
		{
			info.Dx,
			-info.Dy,
			0.0
		})));
		list.Add((33922, 12, 6u, F64(new double[6] { 0.0, 0.0, 0.0, num5, num6, 0.0 })));
		if (custom != null)
		{
			List<int> directory = new List<int>(custom.Directory);
			if (verticalCode > 0 && directory.Count >= 4)
			{
				directory[3] = directory[3] + 1;
				directory.AddRange(new[] { 4096, 0, 1, verticalCode });
			}
			list.Add((34735, 3, (uint)directory.Count, U16(directory.ToArray())));
			list.Add((34736, 12, (uint)custom.Doubles.Count, F64(System.Linq.Enumerable.ToArray(custom.Doubles))));
			byte[] citationBytes = Encoding.ASCII.GetBytes(custom.Ascii + "\0");
			list.Add((34737, 2, (uint)citationBytes.Length, citationBytes));
		}
		else
		{
			list.Add((34735, 3, (uint)list2.Count, U16(list2.ToArray())));
		}
		list.Add((42113, 2, (uint)bytes.Length, bytes));
		long num7 = 2 + list.Count * 12 + 4;
		long num8 = 8 + num7;
		long[] array = new long[list.Count];
		long num9 = num8;
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Item4.Length > 4)
			{
				array[i] = num9;
				num9 += list[i].Item4.Length + (list[i].Item4.Length & 1);
			}
		}
		long num10 = num9;
		long[] array2 = new long[num];
		long[] array3 = new long[num];
		for (int j = 0; j < num; j++)
		{
			int num11 = Math.Min(rowsPerStrip, rows - j * rowsPerStrip);
			array3[j] = (long)num11 * (long)cols * 4;
			array2[j] = num10 + ((j == 0) ? 0 : (array2[j - 1] - num10 + array3[j - 1]));
		}
		list[count] = (273, 4, (uint)num, U32(array2));
		list[count2] = (279, 4, (uint)num, U32(array3));
		num9 = num8;
		for (int k = 0; k < list.Count; k++)
		{
			if (list[k].Item4.Length > 4)
			{
				array[k] = num9;
				num9 += list[k].Item4.Length + (list[k].Item4.Length & 1);
			}
		}
		if (num9 != num10)
		{
			num10 = num9;
			for (int l = 0; l < num; l++)
			{
				array2[l] = num10 + ((l == 0) ? 0 : (array2[l - 1] - num10 + array3[l - 1]));
			}
			list[count] = (273, 4, (uint)num, U32(array2));
		}
		using (FileStream output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
		{
			using BinaryWriter binaryWriter = new BinaryWriter(output);
			binaryWriter.Write((byte)73);
			binaryWriter.Write((byte)73);
			binaryWriter.Write((ushort)42);
			binaryWriter.Write(8u);
			binaryWriter.Write((ushort)list.Count);
			for (int m = 0; m < list.Count; m++)
			{
				var (value, value2, value3, array4) = list[m];
				binaryWriter.Write(value);
				binaryWriter.Write(value2);
				binaryWriter.Write(value3);
				if (array4.Length <= 4)
				{
					byte[] array5 = new byte[4];
					array4.CopyTo(array5, 0);
					binaryWriter.Write(array5);
				}
				else
				{
					binaryWriter.Write((uint)array[m]);
				}
			}
			binaryWriter.Write(0u);
			for (int n = 0; n < list.Count; n++)
			{
				if (list[n].Item4.Length > 4)
				{
					binaryWriter.Write(list[n].Item4);
					if (((uint)list[n].Item4.Length & (true ? 1u : 0u)) != 0)
					{
						binaryWriter.Write((byte)0);
					}
				}
			}
			_ = new float[cols];
			float[] array6 = new float[(long)cols * (long)rowsPerStrip];
			for (int num12 = 0; num12 < num; num12++)
			{
				int num13 = Math.Min(rowsPerStrip, rows - num12 * rowsPerStrip);
				src.Read(new GridWindow(w.Col0, w.Row0 + num12 * rowsPerStrip, cols, num13), array6);
				Span<byte> span = MemoryMarshal.AsBytes(array6.AsSpan(0, num13 * cols));
				if (!BitConverter.IsLittleEndian)
				{
					throw new PlatformNotSupportedException("big-endian host");
				}
				binaryWriter.Write(span);
			}
		}
		static byte[] F64(double[] v)
		{
			byte[] array7 = new byte[v.Length * 8];
			for (int num14 = 0; num14 < v.Length; num14++)
			{
				BinaryPrimitives.WriteInt64LittleEndian(array7.AsSpan(num14 * 8), BitConverter.DoubleToInt64Bits(v[num14]));
			}
			return array7;
		}
		static byte[] U16(int[] v)
		{
			byte[] array8 = new byte[v.Length * 2];
			for (int num15 = 0; num15 < v.Length; num15++)
			{
				BinaryPrimitives.WriteUInt16LittleEndian(array8.AsSpan(num15 * 2), (ushort)v[num15]);
			}
			return array8;
		}
		static byte[] U32(long[] v)
		{
			byte[] array9 = new byte[v.Length * 4];
			for (int num16 = 0; num16 < v.Length; num16++)
			{
				BinaryPrimitives.WriteUInt32LittleEndian(array9.AsSpan(num16 * 4), (uint)v[num16]);
			}
			return array9;
		}
	}
}
