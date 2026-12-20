namespace Terra.Verify;

public sealed record ReadinessFinding(string Id, string Status, string Title, string Detail, string Suggestion, double Value = 0.0, double Limit = 0.0)
{
	public bool IsProblem
	{
		get
		{
			string status = Status;
			if (status == "FAIL" || status == "WARN")
			{
				return true;
			}
			return false;
		}
	}
}
