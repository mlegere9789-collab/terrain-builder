namespace Terra.Core;

/// <summary>
/// The order of the blocks of the Terrain Builder panel and the rules for its texts, as plain data so that a test can hold them without Rhino: Where, Current terrain, Actions, What do you want to do, More tools, Quick settings.
/// Each block has one heading (the keys below), a thin line above it, and no paragraph: a hint is one sentence of at most <see cref="MaxHintChars"/> characters, a longer explanation goes into a tool tip.
/// </summary>
public static class PanelLayout
{
	/// <summary>The string-table keys of the headings, from the top of the panel to its bottom.</summary>
	public static readonly string[] HeadingKeys = { "place.title", "panel.job", "panel.actions", "tools.title", "panel.more", "panel.settings" };

	/// <summary>The longest text a label, a hint or a status line of the panel may show (the panel is narrow: the rest belongs to a tool tip).</summary>
	public const int MaxHintChars = 140;

	/// <summary>The keys of the texts that the panel shows as plain labels (not as tool tips); each is held to <see cref="MaxHintChars"/> in both languages.</summary>
	public static readonly string[] ShortTextKeys = { "place.box.hint", "panel.none", "tools.pickFirst", "place.which", "place.online", "place.onlinedata", "place.go", "place.use", "place.find", "place.side", "panel.apply" };
}
