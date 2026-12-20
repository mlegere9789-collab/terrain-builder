using System.Threading;

namespace Terra.Core;

public sealed class AsyncTicket
{
	public int Generation { get; }

	public string Key { get; }

	public CancellationToken Token { get; }

	internal AsyncTicket(int generation, string key, CancellationToken token)
	{
		Generation = generation;
		Key = key;
		Token = token;
	}
}
