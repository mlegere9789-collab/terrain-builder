using Terra.Core;

namespace Terra.Audit;

public sealed record AuditItem(string Id, string Name, string Status, string Evidence, Msg? Message = null)
{
	/// <summary>The name as a person reads it: the English name, or the French one in a French run. The English name stays the key (acknowledgements are recorded under it).</summary>
	public string ShownName() => Localization.French ? AuditNamesFr.Of(Name) : Name;

	/// <summary>One printed line of the audit: id, status, name, evidence.</summary>
	public string Line() => $"{Id,-6} {Status,-6} {ShownName()}: {Evidence}";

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
