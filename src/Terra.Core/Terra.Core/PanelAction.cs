namespace Terra.Core;

public sealed record PanelAction(string Id, string Command, string Group, bool Primary = false, bool Front = false)
{
	public string LabelKey => "panel.a." + Id;

	public string TipKey => "panel.t." + Id;

	public string Script => "_" + Command;

	public string Label => Localization.T(LabelKey);

	public string Tip => Localization.T(TipKey);

	public char Mnemonic => PanelActions.MnemonicOf(Label);
}
