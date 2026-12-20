namespace Terra.Core;

public sealed record ChangedSetting(SettingEntry Entry, string Value, string Default)
{
	public string Path => Entry.Path;

	public string Label(bool french)
	{
		return Entry.Label(french);
	}

	public string ValueText(bool french)
	{
		return WizardModel.PlainValue(Entry, Value, french);
	}

	public string DefaultText(bool french)
	{
		return WizardModel.PlainValue(Entry, Default, french);
	}

	public string Describe(bool french)
	{
		return Label(french) + ": " + ValueText(french) + " (" + (french ? "au lieu de " : "was ") + DefaultText(french) + ")";
	}
}
