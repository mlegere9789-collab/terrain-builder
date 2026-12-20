#if NETFRAMEWORK
using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Win32.SafeHandles;

namespace Terra.Polyfills;

internal static class RandomAccess
{
	private static readonly ConditionalWeakTable<SafeFileHandle, FileStream> Streams = new ConditionalWeakTable<SafeFileHandle, FileStream>();

	internal static void Register(SafeFileHandle h, FileStream fs)
	{
		Streams.Add(h, fs);
	}

	private static FileStream For(SafeFileHandle h)
	{
		return Streams.GetValue(h, (SafeFileHandle k) => new FileStream(k, FileAccess.Read, 1, isAsync: false));
	}

	public static long GetLength(SafeFileHandle handle)
	{
		FileStream fileStream = For(handle);
		lock (fileStream)
		{
			return fileStream.Length;
		}
	}

	public static int Read(SafeFileHandle handle, Span<byte> buffer, long fileOffset)
	{
		if (fileOffset < 0)
		{
			throw new ArgumentOutOfRangeException("fileOffset");
		}
		if (buffer.IsEmpty)
		{
			return 0;
		}
		FileStream fileStream = For(handle);
		byte[] array = ArrayPool<byte>.Shared.Rent(buffer.Length);
		try
		{
			int num;
			lock (fileStream)
			{
				fileStream.Position = fileOffset;
				num = fileStream.Read(array, 0, buffer.Length);
			}
			MemoryExtensions.AsSpan(array, 0, num).CopyTo(buffer);
			return num;
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}
}

#endif
