using Terra.Audit;
using Terra.Core;

namespace Terra.UI;

public sealed class AuditRow
{
	public AuditItem Item { get; init; }

	public bool? Ack { get; set; }

	public WarnPolicy Policy { get; init; }

	public string Id => Item.Id;

	public string Name => Item.Name;

	public string Evidence => Item.Evidence;

	public string Status
	{
		get
		{
			if (!(Item.Status == "WARN") || Policy != WarnPolicy.Block)
			{
				return Item.Status;
			}
			return "BLOCK";
		}
	}

	public bool Tickable => Item.Status == "WARN";
}
