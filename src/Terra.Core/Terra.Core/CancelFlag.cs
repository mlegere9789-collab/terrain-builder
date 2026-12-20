namespace Terra.Core;

public sealed class CancelFlag
{
	private volatile bool _set;

	public bool IsRequested => _set;

	public void Request()
	{
		_set = true;
	}
}
