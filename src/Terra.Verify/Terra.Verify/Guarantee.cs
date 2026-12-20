namespace Terra.Verify;

public sealed record Guarantee(string Id, string Name, string Status, string Detail)
{
	public bool Failed => Status == "FAIL";
}
