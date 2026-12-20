using System;

namespace Terra.Geodesy;

public sealed class CrsException : Exception
{
	public CrsException(string message)
		: base(message)
	{
	}

	public CrsException(string message, Exception inner)
		: base(message, inner)
	{
	}
}
