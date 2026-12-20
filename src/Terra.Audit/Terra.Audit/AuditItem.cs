using Terra.Core;

namespace Terra.Audit;

public sealed record AuditItem(string Id, string Name, string Status, string Evidence, Msg? Message = null)
{
	public Severity Severity
	{
		get
		{
			if (!(Status == "BLOCK"))
			{
				if (!(Status == "WARN"))
				{
					return Severity.Info;
				}
				return Severity.Warn;
			}
			return Severity.Block;
		}
	}
}
