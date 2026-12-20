using System;

namespace Terra.Core;

public sealed class TerraException : Exception
{
	public Msg Msg { get; }

	public TerraException(Msg m)
		: base(m.ToString())
	{
		Msg = m;
	}
}
