namespace Terra.Core;

public static class FirstRun
{
	public static bool ShouldOffer(Job j)
	{
		if (j.Sources.Count == 0 && j.Images.Count == 0)
		{
			return j.Aoi == null;
		}
		return false;
	}

	public static string Explain(bool french)
	{
		if (!french)
		{
			return "Terrain Builder turns LiDAR and elevation data of any place on Earth into a verified 3D terrain model in Rhino.";
		}
		return "Terrain Builder transforme des données LiDAR et d'altitude de n'importe quel lieu de la Terre en un modèle 3D de terrain vérifié dans Rhino.";
	}

	/// <summary>One-time hint shown the first time the panel opens: where to start without any file.</summary>
	public static string Hint(bool french)
	{
		if (!french)
		{
			return "New here? Type a place in the box at the top of the panel (for example Utrecht, Netherlands, or 35.0116, 135.7681), press Go, and Terrain Builder lists the data available there. Or use Add files if you already have tiles.";
		}
		return "Première visite ? Tapez un lieu dans la case en haut du panneau (par exemple Kyoto, Japon, ou 35.0116, 135.7681), appuyez sur Aller, et Terrain Builder liste les données disponibles à cet endroit. Ou utilisez Ajouter des fichiers si vous avez déjà des dalles.";
	}

	/// <summary>What the person did at the one-time offer of the tutorial.</summary>
	public enum OfferAnswer
	{
		/// <summary>Chose to run the tutorial.</summary>
		RunTutorial,
		/// <summary>Chose "later" or pressed Enter: go on with the wizard.</summary>
		Later,
		/// <summary>Pressed Esc: they did not answer, they want out.</summary>
		Cancelled
	}

	/// <summary>What the command does after the offer: Esc ends the command (no wizard) and the offer comes back next time, since it was not answered (QC-4 m-6).</summary>
	public readonly record struct OfferOutcome(bool StartTutorial, bool OpenWizard, bool MarkOffered);

	public static OfferOutcome AfterOffer(OfferAnswer answer)
	{
		switch (answer)
		{
		case OfferAnswer.RunTutorial:
			return new OfferOutcome(true, false, true);
		case OfferAnswer.Later:
			return new OfferOutcome(false, true, true);
		default:
			return new OfferOutcome(false, false, false);
		}
	}
}
