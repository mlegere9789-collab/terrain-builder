namespace Terra.Core;

public sealed record CheckLine(string Id, string Name, string Status, string Detail)
{
	public bool Failed => Status == "FAIL";
}
