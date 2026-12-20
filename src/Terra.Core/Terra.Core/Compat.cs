using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Core;

public static class Compat
{
	public const CompressionLevel SmallestSize = CompressionLevel.SmallestSize;

	public static Encoding Latin1 => Encoding.Latin1;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static byte Clamp(byte value, byte min, byte max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static sbyte Clamp(sbyte value, sbyte min, sbyte max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static short Clamp(short value, short min, short max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ushort Clamp(ushort value, ushort min, ushort max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int Clamp(int value, int min, int max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint Clamp(uint value, uint min, uint max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long Clamp(long value, long min, long max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong Clamp(ulong value, ulong min, ulong max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Clamp(float value, float min, float max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Clamp(double value, double min, double max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static decimal Clamp(decimal value, decimal min, decimal max)
	{
		return Math.Clamp(value, min, max);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(double d)
	{
		return double.IsFinite(d);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(float f)
	{
		return float.IsFinite(f);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int SingleToInt32Bits(float value)
	{
		return BitConverter.SingleToInt32Bits(value);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Int32BitsToSingle(int value)
	{
		return BitConverter.Int32BitsToSingle(value);
	}

	public static double BitIncrement(double x)
	{
		return Math.BitIncrement(x);
	}

	public static float BitIncrement(float x)
	{
		return MathF.BitIncrement(x);
	}

	public static string ToHexString(byte[] bytes)
	{
		return ToHexString((ReadOnlySpan<byte>)bytes);
	}

	public static string ToHexString(ReadOnlySpan<byte> bytes)
	{
		return Convert.ToHexString(bytes);
	}

	public static byte[] Sha256(byte[] data)
	{
		return SHA256.HashData(data);
	}

	public static byte[] Sha256(Stream data)
	{
		return SHA256.HashData(data);
	}

	public static byte[] Md5(byte[] data)
	{
		return MD5.HashData(data);
	}

	public static byte[] Md5(Stream data)
	{
		return MD5.HashData(data);
	}

	public static byte[] FromHexString(string s)
	{
		return Convert.FromHexString(s);
	}

	public static void MoveFile(string source, string dest, bool overwrite)
	{
		File.Move(source, dest, overwrite);
	}

	public static Dictionary<TKey, TValue> Copy<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> source) where TKey : notnull
	{
		Dictionary<TKey, TValue> dictionary = new Dictionary<TKey, TValue>(source.Count);
		foreach (KeyValuePair<TKey, TValue> item in source)
		{
			dictionary.Add(item.Key, item.Value);
		}
		return dictionary;
	}

	public static void Fill<T>(T[] array, T value)
	{
		Array.Fill(array, value);
	}

	public static void Fill<T>(T[] array, T value, int startIndex, int count)
	{
		Array.Fill(array, value, startIndex, count);
	}

	public static bool EnumTryParse(Type enumType, string? value, bool ignoreCase, out object? result)
	{
		return Enum.TryParse(enumType, value, ignoreCase, out result);
	}

	public static string[] SplitTrimmed(string text, char separator, bool removeEmpty)
	{
		return SplitTrimmed(text, new char[1] { separator }, removeEmpty);
	}

	public static string[] SplitTrimmed(string text, char[] separators, bool removeEmpty)
	{
		string[] array = text.Split(separators);
		List<string> list = new List<string>(array.Length);
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string text2 = array2[i].Trim();
			if (!removeEmpty || text2.Length > 0)
			{
				list.Add(text2);
			}
		}
		return list.ToArray();
	}

	public static double Cbrt(double x)
	{
		return Math.Cbrt(x);
	}

	public static double Asinh(double x)
	{
		return Math.Asinh(x);
	}

	public static double Atanh(double x)
	{
		return Math.Atanh(x);
	}

	public static async Task<string> ReadAllTextAsync(string path, CancellationToken ct = default(CancellationToken))
	{
		return await File.ReadAllTextAsync(path, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public static async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken ct = default(CancellationToken))
	{
		return await File.ReadAllBytesAsync(path, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public static uint ZipEntryCrc32(ZipArchiveEntry entry, string zipPath)
	{
		return entry.Crc32;
	}

	internal static void CheckZipCentralDirectory(long cdOff, long cdSize, long count, long fileLength)
	{
		if (cdSize < 0 || cdOff < 0 || count < 0 || cdSize > fileLength || cdOff > fileLength - cdSize || count > cdSize / 46 + 1)
		{
			throw new InvalidDataException($"the central directory ({cdSize:N0} bytes at {cdOff:N0}, {count:N0} entries) does not fit in a file of {fileLength:N0} bytes");
		}
	}

	public static string GetRelativePath(string relativeTo, string path)
	{
		return Path.GetRelativePath(relativeTo, path);
	}

	public static long TotalAvailableMemoryBytes()
	{
		return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
	}

	public static int ParseInt32(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		return int.Parse(s, style, p);
	}

	public static int ParseInt32(ReadOnlySpan<char> s, IFormatProvider? p)
	{
		return int.Parse(s, p);
	}

	public static bool TryParseInt32(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out int result)
	{
		return int.TryParse(s, style, p, out result);
	}

	public static long ParseInt64(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		return long.Parse(s, style, p);
	}

	public static bool TryParseInt64(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out long result)
	{
		return long.TryParse(s, style, p, out result);
	}

	public static double ParseDouble(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		return double.Parse(s, style, p);
	}

	public static bool TryParseDouble(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out double result)
	{
		return double.TryParse(s, style, p, out result);
	}

	public static float ParseSingle(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		return float.Parse(s, style, p);
	}

	public static bool TryParseSingle(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out float result)
	{
		return float.TryParse(s, style, p, out result);
	}

	public static double ReadDoubleLittleEndian(ReadOnlySpan<byte> s)
	{
		return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(s));
	}

	public static double ReadDoubleBigEndian(ReadOnlySpan<byte> s)
	{
		return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(s));
	}

	public static float ReadSingleLittleEndian(ReadOnlySpan<byte> s)
	{
		return Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(s));
	}

	public static float ReadSingleBigEndian(ReadOnlySpan<byte> s)
	{
		return Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(s));
	}

	public static void WriteDoubleLittleEndian(Span<byte> d, double v)
	{
		BinaryPrimitives.WriteInt64LittleEndian(d, BitConverter.DoubleToInt64Bits(v));
	}

	public static void WriteDoubleBigEndian(Span<byte> d, double v)
	{
		BinaryPrimitives.WriteInt64BigEndian(d, BitConverter.DoubleToInt64Bits(v));
	}

	public static void WriteSingleLittleEndian(Span<byte> d, float v)
	{
		BinaryPrimitives.WriteInt32LittleEndian(d, SingleToInt32Bits(v));
	}

	public static void WriteSingleBigEndian(Span<byte> d, float v)
	{
		BinaryPrimitives.WriteInt32BigEndian(d, SingleToInt32Bits(v));
	}

	public static float HalfBitsToSingle(ushort h)
	{
		int num = (h >> 15) & 1;
		int num2 = (h >> 10) & 0x1F;
		int num3 = h & 0x3FF;
		int value;
		switch (num2)
		{
		case 0:
		{
			if (num3 == 0)
			{
				value = num << 31;
				break;
			}
			int num4 = -1;
			do
			{
				num4++;
				num3 <<= 1;
			}
			while ((num3 & 0x400) == 0);
			value = (num << 31) | (113 - num4 - 1 << 23) | ((num3 & 0x3FF) << 13);
			break;
		}
		case 31:
			value = (num << 31) | 0x7F800000 | (num3 << 13) | ((num3 != 0) ? 4194304 : 0);
			break;
		default:
			value = (num << 31) | (num2 + 112 << 23) | (num3 << 13);
			break;
		}
		return Int32BitsToSingle(value);
	}

	public static float ReadHalfLittleEndian(ReadOnlySpan<byte> s)
	{
		return (float)BinaryPrimitives.ReadHalfLittleEndian(s);
	}

	public static float ReadHalfBigEndian(ReadOnlySpan<byte> s)
	{
		return (float)BinaryPrimitives.ReadHalfBigEndian(s);
	}

	public static float UInt16BitsToHalfAsSingle(ushort bits)
	{
		return (float)BitConverter.UInt16BitsToHalf(bits);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int LeadingZeroCount(uint value)
	{
		return BitOperations.LeadingZeroCount(value);
	}

	public static void Clear(Array array)
	{
		if (array == null)
		{
			throw new ArgumentNullException("array");
		}
		Array.Clear(array, array.GetLowerBound(0), array.Length);
	}

	public static T[] Slice<T>(T[] array, int start, int end)
	{
		return array[start..end];
	}

	public static T[] SliceFrom<T>(T[] array, int start)
	{
		return Slice(array, start, array.Length);
	}

	public static T[] SliceTo<T>(T[] array, int end)
	{
		return Slice(array, 0, end);
	}

	public static Vector<float> LoadVector(ReadOnlySpan<float> source)
	{
		return new Vector<float>(source);
	}

	public static bool EnumIsDefined<TEnum>(TEnum value) where TEnum : struct, Enum
	{
		return Enum.IsDefined(value);
	}

	public static string[] EnumGetNames<TEnum>() where TEnum : struct, Enum
	{
		return Enum.GetNames<TEnum>();
	}

	public static TEnum[] EnumGetValues<TEnum>() where TEnum : struct, Enum
	{
		return Enum.GetValues<TEnum>();
	}

	public static TEnum EnumParse<TEnum>(string value, bool ignoreCase = false) where TEnum : struct, Enum
	{
		return Enum.Parse<TEnum>(value, ignoreCase);
	}

	public static bool TryWriteBytes(Span<byte> destination, double value)
	{
		return BitConverter.TryWriteBytes(destination, value);
	}
}
