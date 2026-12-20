using System;
using Terra.Core;

namespace Terra.IO.Download;

public sealed class IgnDownloadException : Exception
{
	public Msg Msg { get; }

	public IgnDownloadException(Msg m, Exception? inner = null)
		: base(m.ToString(), inner)
	{
		Msg = m;
	}
}
