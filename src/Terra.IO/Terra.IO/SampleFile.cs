using System;
using System.IO;
using Terra.Core;

namespace Terra.IO;

internal sealed class SampleFile : IDisposable
{
	private readonly FileStream _fs;

	private readonly object _lock = new object();

	public long Length { get; }

	public SampleFile(string path)
	{
		_fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
		Length = _fs.Length;
	}

	public void ReadAt(long offset, byte[] dest, int count)
	{
		if (offset < 0 || offset + count > Length)
		{
			throw new TerraException(Messages.E102(offset + count, Length, _fs.Name));
		}
		lock (_lock)
		{
			_fs.Seek(offset, SeekOrigin.Begin);
			_fs.ReadExactly(dest, 0, count);
		}
	}

	public void Dispose()
	{
		_fs.Dispose();
	}
}
