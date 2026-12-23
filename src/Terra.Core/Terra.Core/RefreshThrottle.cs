namespace Terra.Core;

/// <summary>
/// Decides when the data list is rebuilt while many files are being checked (fix round AF). The wizard rebuilt the whole list, its counts and its details once per finished file, which is quadratic in the number of
/// files and freezes the window with hundreds of files. Stub of the behaviour before the fix: always rebuild.
/// </summary>
public sealed class RefreshThrottle
{
	public bool ShouldRefresh(long nowMs, int remaining)
	{
		return true;
	}
}
