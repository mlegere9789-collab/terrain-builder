#if NETFRAMEWORK
using System;
using System.Buffers;
using System.IO;
using System.Security.Cryptography;

public static class TerraNetFxExtensions
{
	public static void AppendData(this IncrementalHash hash, ReadOnlySpan<byte> data)
	{
		if (data.IsEmpty)
		{
			return;
		}
		byte[] array = ArrayPool<byte>.Shared.Rent(data.Length);
		try
		{
			data.CopyTo(array);
			hash.AppendData(array, 0, data.Length);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	public static void Write(this Stream s, ReadOnlySpan<byte> data)
	{
		if (data.IsEmpty)
		{
			return;
		}
		byte[] array = ArrayPool<byte>.Shared.Rent(data.Length);
		try
		{
			data.CopyTo(array);
			s.Write(array, 0, data.Length);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	public static int Read(this Stream s, Span<byte> buffer)
	{
		if (buffer.IsEmpty)
		{
			return 0;
		}
		byte[] array = ArrayPool<byte>.Shared.Rent(buffer.Length);
		try
		{
			int num = s.Read(array, 0, buffer.Length);
			MemoryExtensions.AsSpan(array, 0, num).CopyTo(buffer);
			return num;
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	public static void ReadExactly(this Stream s, byte[] buffer)
	{
		ReadExactly(s, buffer, 0, buffer.Length);
	}

	public static void ReadExactly(this Stream s, byte[] buffer, int offset, int count)
	{
		int num;
		for (int i = 0; i < count; i += num)
		{
			num = s.Read(buffer, offset + i, count - i);
			if (num <= 0)
			{
				throw new EndOfStreamException("Unable to read beyond the end of the stream.");
			}
		}
	}

	public static void ReadExactly(this Stream s, Span<byte> buffer)
	{
		byte[] array = ArrayPool<byte>.Shared.Rent(buffer.Length);
		try
		{
			ReadExactly(s, array, 0, buffer.Length);
			MemoryExtensions.AsSpan(array, 0, buffer.Length).CopyTo(buffer);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	public static void Sort<T>(this Span<T> span)
	{
		if (span.Length >= 2)
		{
			T[] array = span.ToArray();
			Array.Sort(array);
			MemoryExtensions.AsSpan(array).CopyTo(span);
		}
	}

	public static void Write(this BinaryWriter w, ReadOnlySpan<byte> data)
	{
		if (!data.IsEmpty)
		{
			w.Write(data.ToArray());
		}
	}
}

#endif
