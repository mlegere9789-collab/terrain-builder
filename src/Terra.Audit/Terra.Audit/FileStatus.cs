namespace Terra.Audit;

public sealed record FileStatus(string Level, string Summary, string Product, string Crs, string Evidence)
{
	public bool IsUsable
	{
		get
		{
			string level = Level;
			if (level == "PASS" || level == "WARN")
			{
				return true;
			}
			return false;
		}
	}
}
