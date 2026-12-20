namespace Terra.Core;

public static class WizardLevels
{
	public const string SettingKey = "wizardLevel";

	public static WizardLevel Parse(string? text, WizardLevel fallback = WizardLevel.Beginner)
	{
		switch ((text ?? "").Trim().ToLowerInvariant())
		{
		case "beginner":
		case "débutant":
		case "debutant":
			return WizardLevel.Beginner;
		case "standard":
			return WizardLevel.Standard;
		case "expert":
			return WizardLevel.Expert;
		default:
			return fallback;
		}
	}

	public static string Format(WizardLevel l)
	{
		return l.ToString().ToLowerInvariant();
	}

	public static bool ShowsSteps(WizardLevel l)
	{
		return l != WizardLevel.Beginner;
	}

	public static bool ExpandsModelSections(WizardLevel l)
	{
		return l == WizardLevel.Expert;
	}

	public static SearchStyle SearchFor(WizardLevel l)
	{
		return l switch
		{
			WizardLevel.Beginner => SearchStyle.Link, 
			WizardLevel.Standard => SearchStyle.Box, 
			_ => SearchStyle.Prominent, 
		};
	}

	public static string Title(WizardLevel l, bool french)
	{
		switch (l)
		{
		case WizardLevel.Beginner:
			if (!french)
			{
				return "Beginner";
			}
			return "Débutant";
		case WizardLevel.Standard:
			if (!french)
			{
				return "Standard";
			}
			return "Standard";
		case WizardLevel.Expert:
			if (french)
			{
				break;
			}
			return "Expert";
		}
		return "Expert";
	}

	public static string Hint(WizardLevel l, bool french)
	{
		switch (l)
		{
		case WizardLevel.Beginner:
			if (!french)
			{
				return "The quick screen only: your data, your area, what you want, Build.";
			}
			return "L'écran rapide seulement : vos données, votre zone, ce que vous voulez, Construire.";
		case WizardLevel.Standard:
			if (!french)
			{
				return "The quick screen and the three steps.";
			}
			return "L'écran rapide et les trois étapes.";
		case WizardLevel.Expert:
			if (french)
			{
				break;
			}
			return "Everything open, with the settings search up front.";
		}
		return "Tout est ouvert, avec la recherche de réglages en avant.";
	}
}
