namespace Terra.Core;

public sealed record SearchHit(SettingEntry Entry, double Score)
{
	public string Path => Entry.Path;

	public WizardStep Step => Entry.Step;

	public ModelSection Section => Entry.Section;

	public string StepKey => Entry.StepKey;
}
