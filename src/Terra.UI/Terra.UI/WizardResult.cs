using Terra.Audit;
using Terra.Core;

namespace Terra.UI;

public sealed class WizardResult
{
	public WizardAction Action { get; set; }

	public Job Job { get; set; } = new Job();


	public AuditReport? Audit { get; set; }

	public DetailChoice Detail { get; set; }
}
