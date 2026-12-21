namespace Terra.Core;

/// <summary>Messages 1261 and 1263 (fix round T, QC10-10): a download that did not finish in time, and an answer of a service that cannot be read. The wording is in the message catalog (msg.E1261.*, msg.E1263.*).</summary>
public static class DownloadFailureMessages
{
	/// <summary>E1261: the server did not answer within the time of the HTTP client (the person did not press Esc).</summary>
	public static Msg E1261(string what)
	{
		return CatalogMessage.Make("E1261", Severity.Block, what);
	}

	/// <summary>E1263: the answer of a service for <paramref name="what"/> is not JSON or XML, or the connection failed (<paramref name="why"/>).</summary>
	public static Msg E1263(string what, string why)
	{
		return CatalogMessage.Make("E1263", Severity.Block, what, why);
	}
}
