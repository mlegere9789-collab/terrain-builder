#if NETFRAMEWORK
using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Core;

public static class Compat
{
	[StructLayout(LayoutKind.Explicit)]
	private struct FloatBits
	{
		[FieldOffset(0)]
		public float F;

		[FieldOffset(0)]
		public int I;
	}

	private struct MemoryStatusEx
	{
		public uint dwLength;

		public uint dwMemoryLoad;

		public ulong ullTotalPhys;

		public ulong ullAvailPhys;

		public ulong ullTotalPageFile;

		public ulong ullAvailPageFile;

		public ulong ullTotalVirtual;

		public ulong ullAvailVirtual;

		public ulong ullAvailExtendedVirtual;
	}

	public const CompressionLevel SmallestSize = CompressionLevel.Optimal;

	private static readonly ConcurrentDictionary<string, Dictionary<string, uint>> ZipCrcCache = new ConcurrentDictionary<string, Dictionary<string, uint>>();

	public static Encoding Latin1 => Encoding.GetEncoding(28591);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static byte Clamp(byte value, byte min, byte max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static sbyte Clamp(sbyte value, sbyte min, sbyte max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static short Clamp(short value, short min, short max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ushort Clamp(ushort value, ushort min, ushort max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int Clamp(int value, int min, int max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint Clamp(uint value, uint min, uint max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long Clamp(long value, long min, long max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong Clamp(ulong value, ulong min, ulong max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value >= min)
		{
			if (value <= max)
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Clamp(float value, float min, float max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value < min)
		{
			return min;
		}
		if (value > max)
		{
			return max;
		}
		return value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Clamp(double value, double min, double max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (value < min)
		{
			return min;
		}
		if (value > max)
		{
			return max;
		}
		return value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static decimal Clamp(decimal value, decimal min, decimal max)
	{
		if (min > max)
		{
			throw new ArgumentException($"min ({min}) must be less than or equal to max ({max}).");
		}
		if (!(value < min))
		{
			if (!(value > max))
			{
				return value;
			}
			return max;
		}
		return min;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(double d)
	{
		return (BitConverter.DoubleToInt64Bits(d) & 0x7FFFFFFFFFFFFFFFL) < 9218868437227405312L;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsFinite(float f)
	{
		return (SingleToInt32Bits(f) & 0x7FFFFFFF) < 2139095040;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int SingleToInt32Bits(float value)
	{
		FloatBits floatBits = default(FloatBits);
		floatBits.F = value;
		return floatBits.I;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float Int32BitsToSingle(int value)
	{
		FloatBits floatBits = default(FloatBits);
		floatBits.I = value;
		return floatBits.F;
	}

	public static double BitIncrement(double x)
	{
		long num = BitConverter.DoubleToInt64Bits(x);
		if ((num & 0x7FF0000000000000L) >= 9218868437227405312L)
		{
			if (num != -4503599627370496L)
			{
				return x;
			}
			return double.MinValue;
		}
		if (num == long.MinValue)
		{
			return double.Epsilon;
		}
		num += ((num >= 0) ? 1 : (-1));
		return BitConverter.Int64BitsToDouble(num);
	}

	public static float BitIncrement(float x)
	{
		int num = SingleToInt32Bits(x);
		if ((num & 0x7F800000) >= 2139095040)
		{
			if (num != -8388608)
			{
				return x;
			}
			return float.MinValue;
		}
		if (num == int.MinValue)
		{
			return float.Epsilon;
		}
		num += ((num >= 0) ? 1 : (-1));
		return Int32BitsToSingle(num);
	}

	public static string ToHexString(byte[] bytes)
	{
		return ToHexString((ReadOnlySpan<byte>)bytes);
	}

	public static string ToHexString(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length == 0)
		{
			return string.Empty;
		}
		char[] array = new char[bytes.Length * 2];
		for (int i = 0; i < bytes.Length; i++)
		{
			byte num = bytes[i];
			int num2 = num >> 4;
			int num3 = num & 0xF;
			array[2 * i] = (char)((num2 < 10) ? (48 + num2) : (65 + num2 - 10));
			array[2 * i + 1] = (char)((num3 < 10) ? (48 + num3) : (65 + num3 - 10));
		}
		return new string(array);
	}

	public static byte[] Sha256(byte[] data)
	{
		using SHA256 sHA = SHA256.Create();
		return sHA.ComputeHash(data);
	}

	public static byte[] Sha256(Stream data)
	{
		using SHA256 sHA = SHA256.Create();
		return sHA.ComputeHash(data);
	}

	public static byte[] Md5(byte[] data)
	{
		using MD5 mD = MD5.Create();
		return mD.ComputeHash(data);
	}

	public static byte[] Md5(Stream data)
	{
		using MD5 mD = MD5.Create();
		return mD.ComputeHash(data);
	}

	public static byte[] FromHexString(string s)
	{
		if (s == null)
		{
			throw new ArgumentNullException("s");
		}
		if (((uint)s.Length & (true ? 1u : 0u)) != 0)
		{
			throw new FormatException("The input is not a valid hex string as its length is not a multiple of 2.");
		}
		byte[] array = new byte[s.Length / 2];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (byte)((HexVal(s[2 * i]) << 4) | HexVal(s[2 * i + 1]));
		}
		return array;
	}

	private static int HexVal(char c)
	{
		if (c < '0' || c > '9')
		{
			if (c < 'A' || c > 'F')
			{
				if (c < 'a' || c > 'f')
				{
					throw new FormatException("The input is not a valid hex string as it contains a non-hex character.");
				}
				return c - 97 + 10;
			}
			return c - 65 + 10;
		}
		return c - 48;
	}

	public static void MoveFile(string source, string dest, bool overwrite)
	{
		if (overwrite && File.Exists(dest))
		{
			try
			{
				File.Replace(source, dest, null);
				return;
			}
			catch (IOException) when (File.Exists(source))
			{
				File.Copy(source, dest, overwrite: true);
				File.Delete(source);
				return;
			}
		}
		File.Move(source, dest);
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
		if (array == null)
		{
			throw new ArgumentNullException("array");
		}
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = value;
		}
	}

	public static void Fill<T>(T[] array, T value, int startIndex, int count)
	{
		if (array == null)
		{
			throw new ArgumentNullException("array");
		}
		if (startIndex < 0 || startIndex > array.Length)
		{
			throw new ArgumentOutOfRangeException("startIndex");
		}
		if (count < 0 || startIndex > array.Length - count)
		{
			throw new ArgumentOutOfRangeException("count");
		}
		for (int i = startIndex; i < startIndex + count; i++)
		{
			array[i] = value;
		}
	}

	public static bool EnumTryParse(Type enumType, string? value, bool ignoreCase, out object? result)
	{
		result = null;
		if (enumType == null)
		{
			throw new ArgumentNullException("enumType");
		}
		if (!enumType.IsEnum)
		{
			throw new ArgumentException("Type provided must be an Enum.", "enumType");
		}
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		try
		{
			result = Enum.Parse(enumType, value, ignoreCase);
			return true;
		}
		catch (ArgumentException)
		{
			return false;
		}
		catch (OverflowException)
		{
			return false;
		}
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
		long num = BitConverter.DoubleToInt64Bits(x);
		uint num2 = (uint)(num >> 32);
		uint num3 = (uint)num;
		uint num4 = num2 & 0x80000000u;
		num2 ^= num4;
		if (num2 >= 2146435072)
		{
			return x + x;
		}
		double num5;
		if (num2 < 1048576)
		{
			if ((num2 | num3) == 0)
			{
				return x;
			}
			num5 = BitConverter.Int64BitsToDouble(4850376798678024192L);
			num5 *= x;
			uint num6 = (uint)(BitConverter.DoubleToInt64Bits(num5) >> 32);
			num5 = BitConverter.Int64BitsToDouble((long)((ulong)(num4 | ((num6 & 0x7FFFFFFF) / 3 + 696219795)) << 32));
		}
		else
		{
			num5 = BitConverter.Int64BitsToDouble((long)((ulong)(num4 | (num2 / 3 + 715094163)) << 32));
		}
		double num7 = num5 * num5 * (num5 / x);
		num5 *= 1.87595182427177 + num7 * (-1.8849797954337717 + num7 * 1.6214297201053545) + num7 * num7 * num7 * (-0.758397934778766 + num7 * 0.14599619288661245);
		num5 = BitConverter.Int64BitsToDouble((BitConverter.DoubleToInt64Bits(num5) + 2147483648u) & -1073741824);
		double num8 = num5 * num5;
		num7 = x / num8;
		double num9 = num5 + num5;
		num7 = (num7 - num5) / (num9 + num7);
		return num5 + num5 * num7;
	}

	private static double Log1P(double x)
	{
		double num = 1.0 + x;
		if (num == 1.0)
		{
			return x;
		}
		if (double.IsInfinity(num))
		{
			return Math.Log(num);
		}
		return Math.Log(num) * x / (num - 1.0);
	}

	public static double Asinh(double x)
	{
		if (double.IsNaN(x) || double.IsInfinity(x))
		{
			return x;
		}
		double num = Math.Abs(x);
		if (num < 3.725290298461914E-09)
		{
			return x;
		}
		double num2;
		if (num > 268435456.0)
		{
			num2 = Math.Log(num) + 0.6931471805599453;
		}
		else if (num > 2.0)
		{
			num2 = Math.Log(2.0 * num + 1.0 / (Math.Sqrt(num * num + 1.0) + num));
		}
		else
		{
			double num3 = num * num;
			num2 = Log1P(num + num3 / (1.0 + Math.Sqrt(1.0 + num3)));
		}
		if (!(x < 0.0))
		{
			return num2;
		}
		return 0.0 - num2;
	}

	public static double Atanh(double x)
	{
		if (double.IsNaN(x) || x > 1.0 || x < -1.0)
		{
			return double.NaN;
		}
		double num = Math.Abs(x);
		if (num == 1.0)
		{
			if (!(x > 0.0))
			{
				return double.NegativeInfinity;
			}
			return double.PositiveInfinity;
		}
		if (num < 3.725290298461914E-09)
		{
			return x;
		}
		double num2;
		if (num < 0.5)
		{
			num2 = num + num;
			num2 = 0.5 * Log1P(num2 + num2 * num / (1.0 - num));
		}
		else
		{
			num2 = 0.5 * Log1P((num + num) / (1.0 - num));
		}
		if (!(x < 0.0))
		{
			return num2;
		}
		return 0.0 - num2;
	}

	public static async Task<string> ReadAllTextAsync(string path, CancellationToken ct = default(CancellationToken))
	{
		ct.ThrowIfCancellationRequested();
		using StreamReader sr = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
		string result = await sr.ReadToEndAsync().ConfigureAwait(continueOnCapturedContext: false);
		ct.ThrowIfCancellationRequested();
		return result;
	}

	public static async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken ct = default(CancellationToken))
	{
		ct.ThrowIfCancellationRequested();
		using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
		byte[] buf = new byte[fs.Length];
		int num;
		for (int done = 0; done < buf.Length; done += num)
		{
			num = await fs.ReadAsync(buf, done, buf.Length - done, ct).ConfigureAwait(continueOnCapturedContext: false);
			if (num <= 0)
			{
				break;
			}
		}
		return buf;
	}

	public static uint ZipEntryCrc32(ZipArchiveEntry entry, string zipPath)
	{
		if (ZipCrcCache.GetOrAdd(Path.GetFullPath(zipPath), ReadZipCentralDirectoryCrcs).TryGetValue(entry.FullName, out var value))
		{
			return value;
		}
		throw new InvalidDataException(entry.FullName + ": not found in the central directory of " + zipPath);
	}

	internal static void CheckZipCentralDirectory(long cdOff, long cdSize, long count, long fileLength)
	{
		if (cdSize < 0 || cdOff < 0 || count < 0 || cdSize > fileLength || cdOff > fileLength - cdSize || count > cdSize / 46 + 1)
		{
			throw new InvalidDataException(System.FormattableString.Invariant($"the central directory ({cdSize:N0} bytes at {cdOff:N0}, {count:N0} entries) does not fit in a file of {fileLength:N0} bytes"));
		}
	}

	private static Dictionary<string, uint> ReadZipCentralDirectoryCrcs(string path)
	{
		using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		long length = fileStream.Length;
		int num = (int)Math.Min(length, 65557L);
		byte[] array = new byte[num];
		fileStream.Position = length - num;
		TerraNetFxExtensions.ReadExactly(fileStream, array);
		int num2 = -1;
		for (int num3 = num - 22; num3 >= 0; num3--)
		{
			if (array[num3] == 80 && array[num3 + 1] == 75 && array[num3 + 2] == 5 && array[num3 + 3] == 6)
			{
				num2 = num3;
				break;
			}
		}
		if (num2 < 0)
		{
			throw new InvalidDataException("no end of central directory record");
		}
		long num4 = BitConverter.ToUInt16(array, num2 + 10);
		long num5 = BitConverter.ToUInt32(array, num2 + 12);
		long num6 = BitConverter.ToUInt32(array, num2 + 16);
		if (num4 == 65535 || num5 == uint.MaxValue || num6 == uint.MaxValue)
		{
			long position = length - num + num2 - 20;
			byte[] array2 = new byte[20];
			fileStream.Position = position;
			TerraNetFxExtensions.ReadExactly(fileStream, array2);
			if (BitConverter.ToUInt32(array2, 0) != 117853008)
			{
				throw new InvalidDataException("missing ZIP64 end of central directory locator");
			}
			long position2 = BitConverter.ToInt64(array2, 8);
			byte[] array3 = new byte[56];
			fileStream.Position = position2;
			TerraNetFxExtensions.ReadExactly(fileStream, array3);
			if (BitConverter.ToUInt32(array3, 0) != 101075792)
			{
				throw new InvalidDataException("bad ZIP64 end of central directory record");
			}
			num4 = BitConverter.ToInt64(array3, 32);
			num5 = BitConverter.ToInt64(array3, 40);
			num6 = BitConverter.ToInt64(array3, 48);
		}
		CheckZipCentralDirectory(num6, num5, num4, length);
		byte[] array4 = new byte[num5];
		fileStream.Position = num6;
		TerraNetFxExtensions.ReadExactly(fileStream, array4);
		Dictionary<string, uint> dictionary = new Dictionary<string, uint>(StringComparer.Ordinal);
		int num7 = 0;
		for (long num8 = 0L; num8 < num4; num8++)
		{
			if (num7 + 46 > array4.Length)
			{
				break;
			}
			if (BitConverter.ToUInt32(array4, num7) != 33639248)
			{
				throw new InvalidDataException("bad central directory entry");
			}
			ushort num9 = BitConverter.ToUInt16(array4, num7 + 8);
			uint value = BitConverter.ToUInt32(array4, num7 + 16);
			int num10 = BitConverter.ToUInt16(array4, num7 + 28);
			int num11 = BitConverter.ToUInt16(array4, num7 + 30);
			int num12 = BitConverter.ToUInt16(array4, num7 + 32);
			string @string = (((num9 & 0x800u) != 0) ? Encoding.UTF8 : Encoding.Default).GetString(array4, num7 + 46, num10);
			if (!dictionary.ContainsKey(@string))
			{
				dictionary[@string] = value;
			}
			num7 += 46 + num10 + num11 + num12;
		}
		return dictionary;
	}

	public static string GetRelativePath(string relativeTo, string path)
	{
		if (relativeTo == null)
		{
			throw new ArgumentNullException("relativeTo");
		}
		if (path == null)
		{
			throw new ArgumentNullException("path");
		}
		if (relativeTo.Length == 0)
		{
			throw new ArgumentException("The path is empty.", "relativeTo");
		}
		if (path.Length == 0)
		{
			throw new ArgumentException("The path is empty.", "path");
		}
		relativeTo = Path.GetFullPath(relativeTo);
		path = Path.GetFullPath(path);
		StringComparison comparisonType = ((Path.DirectorySeparatorChar == '\\') ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		if (!string.Equals(Path.GetPathRoot(relativeTo), Path.GetPathRoot(path), comparisonType))
		{
			return path;
		}
		char directorySeparatorChar = Path.DirectorySeparatorChar;
		string[] array = relativeTo.TrimEnd(new char[1] { directorySeparatorChar }).Split(new char[1] { directorySeparatorChar });
		string[] array2 = path.TrimEnd(new char[1] { directorySeparatorChar }).Split(new char[1] { directorySeparatorChar });
		int i;
		for (i = 0; i < array.Length && i < array2.Length && string.Equals(array[i], array2[i], comparisonType); i++)
		{
		}
		if (i == array.Length && i == array2.Length)
		{
			return ".";
		}
		List<string> list = new List<string>();
		for (int j = i; j < array.Length; j++)
		{
			list.Add("..");
		}
		for (int k = i; k < array2.Length; k++)
		{
			list.Add(array2[k]);
		}
		return string.Join(directorySeparatorChar.ToString(), list);
	}

	public static long TotalAvailableMemoryBytes()
	{
		try
		{
			MemoryStatusEx memoryStatusEx = default(MemoryStatusEx);
			memoryStatusEx.dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
			MemoryStatusEx lpBuffer = memoryStatusEx;
			if (GlobalMemoryStatusEx(ref lpBuffer))
			{
				return (long)Math.Min(lpBuffer.ullTotalPhys, lpBuffer.ullTotalVirtual);
			}
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is MarshalDirectiveException) ? 1 : 0) != 0)
		{
		}
		return 0L;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

	public static int ParseInt32(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		return int.Parse(s.ToString(), style, p);
	}

	public static int ParseInt32(ReadOnlySpan<char> s, IFormatProvider? p)
	{
		return int.Parse(s.ToString(), p);
	}

	public static bool TryParseInt32(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out int result)
	{
		return int.TryParse(s.ToString(), style, p, out result);
	}

	public static long ParseInt64(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		return long.Parse(s.ToString(), style, p);
	}

	public static bool TryParseInt64(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out long result)
	{
		return long.TryParse(s.ToString(), style, p, out result);
	}

	public static double ParseDouble(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		string text = s.ToString();
		try
		{
			return double.Parse(text, style, p);
		}
		catch (OverflowException)
		{
			return OverflowInfinity(text, p);
		}
	}

	public static bool TryParseDouble(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out double result)
	{
		string text = s.ToString();
		if (double.TryParse(text, style, p, out result))
		{
			return true;
		}
		if (!MayOverflow(text))
		{
			return false;
		}
		try
		{
			result = double.Parse(text, style, p);
			return true;
		}
		catch (OverflowException)
		{
			result = OverflowInfinity(text, p);
			return true;
		}
		catch (FormatException)
		{
			result = 0.0;
			return false;
		}
		catch (ArgumentException)
		{
			result = 0.0;
			return false;
		}
	}

	public static float ParseSingle(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p)
	{
		string text = s.ToString();
		try
		{
			return float.Parse(text, style, p);
		}
		catch (OverflowException)
		{
			return (float)OverflowInfinity(text, p);
		}
	}

	public static bool TryParseSingle(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? p, out float result)
	{
		string text = s.ToString();
		if (float.TryParse(text, style, p, out result))
		{
			return true;
		}
		if (!MayOverflow(text))
		{
			return false;
		}
		try
		{
			result = float.Parse(text, style, p);
			return true;
		}
		catch (OverflowException)
		{
			result = (float)OverflowInfinity(text, p);
			return true;
		}
		catch (FormatException)
		{
			result = 0f;
			return false;
		}
		catch (ArgumentException)
		{
			result = 0f;
			return false;
		}
	}

	private static bool MayOverflow(string t)
	{
		if (t.Length <= 300 && t.IndexOf('e') < 0)
		{
			return t.IndexOf('E') >= 0;
		}
		return true;
	}

	private static double OverflowInfinity(string t, IFormatProvider? p)
	{
		NumberFormatInfo instance = NumberFormatInfo.GetInstance(p);
		string text = t.Trim();
		if (!text.StartsWith(instance.NegativeSign, StringComparison.Ordinal) && (!text.StartsWith("(", StringComparison.Ordinal) || !text.EndsWith(")", StringComparison.Ordinal)))
		{
			return double.PositiveInfinity;
		}
		return double.NegativeInfinity;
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
		return HalfBitsToSingle(BinaryPrimitives.ReadUInt16LittleEndian(s));
	}

	public static float ReadHalfBigEndian(ReadOnlySpan<byte> s)
	{
		return HalfBitsToSingle(BinaryPrimitives.ReadUInt16BigEndian(s));
	}

	public static float UInt16BitsToHalfAsSingle(ushort bits)
	{
		return HalfBitsToSingle(bits);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int LeadingZeroCount(uint value)
	{
		if (value == 0)
		{
			return 32;
		}
		int num = 0;
		if ((value & 0xFFFF0000u) == 0)
		{
			num += 16;
			value <<= 16;
		}
		if ((value & 0xFF000000u) == 0)
		{
			num += 8;
			value <<= 8;
		}
		if ((value & 0xF0000000u) == 0)
		{
			num += 4;
			value <<= 4;
		}
		if ((value & 0xC0000000u) == 0)
		{
			num += 2;
			value <<= 2;
		}
		if ((value & 0x80000000u) == 0)
		{
			num++;
		}
		return num;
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
		if (array == null)
		{
			throw new ArgumentNullException("array");
		}
		if (start < 0 || end > array.Length || start > end)
		{
			throw new ArgumentOutOfRangeException("end");
		}
		if (start == end)
		{
			return Array.Empty<T>();
		}
		T[] array2 = new T[end - start];
		Array.Copy(array, start, array2, 0, array2.Length);
		return array2;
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
		return MemoryMarshal.Read<Vector<float>>(MemoryMarshal.AsBytes(source));
	}

	public static bool EnumIsDefined<TEnum>(TEnum value) where TEnum : struct, Enum
	{
		return Enum.IsDefined(typeof(TEnum), value);
	}

	public static string[] EnumGetNames<TEnum>() where TEnum : struct, Enum
	{
		return Enum.GetNames(typeof(TEnum));
	}

	public static TEnum[] EnumGetValues<TEnum>() where TEnum : struct, Enum
	{
		return (TEnum[])Enum.GetValues(typeof(TEnum));
	}

	public static TEnum EnumParse<TEnum>(string value, bool ignoreCase = false) where TEnum : struct, Enum
	{
		return (TEnum)Enum.Parse(typeof(TEnum), value, ignoreCase);
	}

	public static bool TryWriteBytes(Span<byte> destination, double value)
	{
		if (destination.Length < 8)
		{
			return false;
		}
		BinaryPrimitives.WriteInt64LittleEndian(destination, BitConverter.DoubleToInt64Bits(value));
		return true;
	}
}

#else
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
			throw new InvalidDataException(System.FormattableString.Invariant($"the central directory ({cdSize:N0} bytes at {cdOff:N0}, {count:N0} entries) does not fit in a file of {fileLength:N0} bytes"));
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

#endif
