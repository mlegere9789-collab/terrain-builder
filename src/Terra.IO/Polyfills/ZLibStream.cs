#if NETFRAMEWORK
using System;
using System.IO;
using System.IO.Compression;

namespace Terra.Polyfills;

internal sealed class ZLibStream : Stream
{
	private sealed class TailStream : Stream
	{
		private readonly Stream _s;

		private byte[] _chunk = new byte[0];

		private int _chunkLen;

		public override bool CanRead => true;

		public override bool CanSeek => false;

		public override bool CanWrite => false;

		public override long Length
		{
			get
			{
				throw new NotSupportedException();
			}
		}

		public override long Position
		{
			get
			{
				throw new NotSupportedException();
			}
			set
			{
				throw new NotSupportedException();
			}
		}

		public TailStream(Stream s)
		{
			_s = s;
		}

		public override void Flush()
		{
		}

		public override long Seek(long o, SeekOrigin so)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long v)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] b, int o, int c)
		{
			throw new NotSupportedException();
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			int num = _s.Read(buffer, offset, count);
			if (num > 0)
			{
				if (_chunk.Length < num)
				{
					_chunk = new byte[Math.Max(num, 8192)];
				}
				Buffer.BlockCopy(buffer, offset, _chunk, 0, num);
				_chunkLen = num;
			}
			return num;
		}

		public bool TrailerMatches(uint want)
		{
			if (Scan(_chunk, _chunkLen, want))
			{
				return true;
			}
			int num = Math.Min(3, _chunkLen);
			byte[] array = new byte[num + 4];
			Buffer.BlockCopy(_chunk, _chunkLen - num, array, 0, num);
			int i;
			int num2;
			for (i = 0; i < 4; i += num2)
			{
				num2 = _s.Read(array, num + i, 4 - i);
				if (num2 <= 0)
				{
					break;
				}
			}
			return Scan(array, num + i, want);
		}

		private static bool Scan(byte[] b, int len, uint want)
		{
			for (int i = 0; i + 4 <= len; i++)
			{
				if (((b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3]) == (int)want)
				{
					return true;
				}
			}
			return false;
		}
	}

	private readonly Stream _inner;

	private readonly bool _leaveOpen;

	private readonly bool _compress;

	private DeflateStream? _deflate;

	private uint _a = 1u;

	private uint _b;

	private bool _headerDone;

	private bool _finished;

	private bool _trailerChecked;

	private TailStream? _tail;

	private uint _ra = 1u;

	private uint _rb;

	private readonly CompressionLevel _level;

	private int _peek = -1;

	private bool _eof;

	private readonly byte[] _one = new byte[1];

	public override bool CanRead => !_compress;

	public override bool CanWrite => _compress;

	public override bool CanSeek => false;

	public override long Length
	{
		get
		{
			throw new NotSupportedException();
		}
	}

	public override long Position
	{
		get
		{
			throw new NotSupportedException();
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	public ZLibStream(Stream stream, CompressionMode mode)
		: this(stream, mode, leaveOpen: false)
	{
	}

	public ZLibStream(Stream stream, CompressionMode mode, bool leaveOpen)
	{
		_inner = stream ?? throw new ArgumentNullException("stream");
		_leaveOpen = leaveOpen;
		_compress = mode == CompressionMode.Compress;
		if (mode != CompressionMode.Compress && mode != 0)
		{
			throw new ArgumentException("Enum value was out of legal range.", "mode");
		}
	}

	public ZLibStream(Stream stream, CompressionLevel compressionLevel)
		: this(stream, compressionLevel, leaveOpen: false)
	{
	}

	public ZLibStream(Stream stream, CompressionLevel compressionLevel, bool leaveOpen)
	{
		_inner = stream ?? throw new ArgumentNullException("stream");
		_leaveOpen = leaveOpen;
		_compress = true;
		_level = compressionLevel;
	}

	public override long Seek(long offset, SeekOrigin origin)
	{
		throw new NotSupportedException();
	}

	public override void SetLength(long value)
	{
		throw new NotSupportedException();
	}

	private void EnsureWriter()
	{
		if (_deflate == null)
		{
			int num = ((_level != CompressionLevel.Fastest) ? ((_level != CompressionLevel.NoCompression) ? 2 : 0) : 0);
			int num2 = 120;
			int num3 = num << 6;
			num3 += 31 - ((num2 << 8) + num3) % 31;
			_inner.WriteByte((byte)num2);
			_inner.WriteByte((byte)num3);
			_headerDone = true;
			_deflate = new DeflateStream(_inner, _level, leaveOpen: true);
		}
	}

	public override void Write(byte[] buffer, int offset, int count)
	{
		if (!_compress)
		{
			throw new NotSupportedException();
		}
		EnsureWriter();
		_deflate.Write(buffer, offset, count);
		uint num = _a;
		uint num2 = _b;
		for (int i = offset; i < offset + count; i++)
		{
			num = (num + buffer[i]) % 65521;
			num2 = (num2 + num) % 65521;
		}
		_a = num;
		_b = num2;
	}

	public override void Flush()
	{
		_deflate?.Flush();
		_inner.Flush();
	}

	private void Finish()
	{
		if (!_finished && _compress)
		{
			_finished = true;
			EnsureWriter();
			_deflate.Dispose();
			_deflate = null;
			uint num = (_b << 16) | _a;
			_inner.WriteByte((byte)(num >> 24));
			_inner.WriteByte((byte)(num >> 16));
			_inner.WriteByte((byte)(num >> 8));
			_inner.WriteByte((byte)num);
		}
	}

	public override int Read(byte[] buffer, int offset, int count)
	{
		if (_compress)
		{
			throw new NotSupportedException();
		}
		if (count == 0)
		{
			return 0;
		}
		if (!_headerDone)
		{
			int num = _inner.ReadByte();
			int num2 = _inner.ReadByte();
			if (num < 0 || num2 < 0)
			{
				return 0;
			}
			if ((num & 0xF) != 8 || ((num << 8) | num2) % 31 != 0 || ((uint)num2 & 0x20u) != 0)
			{
				throw new InvalidDataException("The archive entry was compressed using an unsupported compression method.");
			}
			_headerDone = true;
			_tail = new TailStream(_inner);
			_deflate = new DeflateStream(_tail, CompressionMode.Decompress, leaveOpen: true);
		}
		int num3 = 0;
		if (_peek >= 0)
		{
			buffer[offset] = (byte)_peek;
			_peek = -1;
			num3 = 1;
		}
		if (num3 < count && !_eof)
		{
			int num4 = _deflate.Read(buffer, offset + num3, count - num3);
			if (num4 == 0)
			{
				_eof = true;
			}
			num3 += num4;
		}
		if (num3 > 0)
		{
			uint num5 = _ra;
			uint num6 = _rb;
			for (int i = offset; i < offset + num3; i++)
			{
				num5 = (num5 + buffer[i]) % 65521;
				num6 = (num6 + num5) % 65521;
			}
			_ra = num5;
			_rb = num6;
			if (!_eof)
			{
				if (_deflate.Read(_one, 0, 1) == 1)
				{
					_peek = _one[0];
				}
				else
				{
					_eof = true;
				}
			}
		}
		if (_eof && !_trailerChecked)
		{
			_trailerChecked = true;
			if (!_tail.TrailerMatches((_rb << 16) | _ra))
			{
				throw new InvalidDataException("The zlib stream's Adler-32 checksum does not match the data.");
			}
		}
		return num3;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			try
			{
				Finish();
				_deflate?.Dispose();
			}
			finally
			{
				if (!_leaveOpen)
				{
					_inner.Dispose();
				}
			}
		}
		base.Dispose(disposing);
	}
}

#endif
