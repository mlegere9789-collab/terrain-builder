using System;
using System.Buffers;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Terra.IO;

public sealed class RasterByteSource : IDisposable
{
	private readonly SafeFileHandle _handle;

	private readonly MemoryMappedFile? _mmf;

	private readonly MemoryMappedViewAccessor? _view;

	public long BytesRead;

	public long Reads;

	public long Length { get; }

	public bool MemoryMapped => _view != null;

	public RasterByteSource(FileStream fs, bool preferMap = true)
	{
		_handle = fs.SafeFileHandle;
		Length = fs.Length;
		if (preferMap && Length > 0)
		{
			try
			{
				_mmf = MemoryMappedFile.CreateFromFile(fs, null, 0L, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: true);
				_view = _mmf.CreateViewAccessor(0L, 0L, MemoryMappedFileAccess.Read);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException || ex is OutOfMemoryException) ? 1 : 0) != 0)
			{
				_view?.Dispose();
				_mmf?.Dispose();
				_view = null;
				_mmf = null;
			}
		}
	}

	public void ReadAt(long offset, Span<byte> dst)
	{
		if (offset < 0 || offset + dst.Length > Length)
		{
			throw new EndOfStreamException($"read of {dst.Length} bytes at {offset} is outside the file ({Length} bytes)");
		}
		Interlocked.Add(ref BytesRead, dst.Length);
		Interlocked.Increment(ref Reads);
		if (_view != null)
		{
			byte[] array = ArrayPool<byte>.Shared.Rent(dst.Length);
			try
			{
				_view.ReadArray(offset, array, 0, dst.Length);
				array.AsSpan(0, dst.Length).CopyTo(dst);
				return;
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(array);
			}
		}
		int num2;
		for (int i = 0; i < dst.Length; i += num2)
		{
			SafeFileHandle handle = _handle;
			int num = i;
			num2 = RandomAccess.Read(handle, dst.Slice(num, dst.Length - num), offset + i);
			if (num2 <= 0)
			{
				throw new EndOfStreamException("unexpected end of file");
			}
		}
	}

	public void Dispose()
	{
		_view?.Dispose();
		_mmf?.Dispose();
	}
}
