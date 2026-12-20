using System;

namespace Terra.Geodesy;

public sealed class GeocoderException : Exception
{
	public int Status { get; }

	public GeocoderException(string message, int status = 0)
		: base(message)
	{
		Status = status;
	}
}
