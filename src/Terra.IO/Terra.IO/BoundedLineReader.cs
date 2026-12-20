using System;
using System.IO;
using System.Text;
using Terra.Core;

namespace Terra.IO;

internal sealed class BoundedLineReader : IDisposable
{
	private readonly StreamReader _r;

	private readonly string _path;

	private readonly char[] _buf = new char[65536];

	private int _pos;

	private int _len;

	private readonly StringBuilder _sb = new StringBuilder();

	public BoundedLineReader(StreamReader r, string path)
	{
		_r = r;
		_path = path;
	}

	public string? ReadLine()
	{
		_sb.Clear();
		bool flag = false;
		int i;
		while (true)
		{
			if (_pos >= _len)
			{
				_len = _r.Read(_buf, 0, _buf.Length);
				_pos = 0;
				if (_len <= 0)
				{
					_len = 0;
					if (!flag)
					{
						return null;
					}
					return _sb.ToString();
				}
			}
			flag = true;
			for (i = _pos; i < _len && _buf[i] != '\n' && _buf[i] != '\r'; i++)
			{
			}
			_sb.Append(_buf, _pos, i - _pos);
			if (_sb.Length > 1048576)
			{
				throw new TerraException(Messages.E101(System.FormattableString.Invariant($"{_path}: a line is longer than {1048576:N0} characters; this is not a point-cloud text file")));
			}
			if (i < _len)
			{
				break;
			}
			_pos = _len;
		}
		char num = _buf[i];
		_pos = i + 1;
		if (num == '\r')
		{
			if (_pos >= _len)
			{
				_len = _r.Read(_buf, 0, _buf.Length);
				_pos = 0;
				if (_len <= 0)
				{
					_len = 0;
				}
			}
			if (_pos < _len && _buf[_pos] == '\n')
			{
				_pos++;
			}
		}
		return _sb.ToString();
	}

	public void Dispose()
	{
		_r.Dispose();
	}
}
