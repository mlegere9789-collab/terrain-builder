using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

/// <summary>
/// What a person reads about each file of an ingest: the note of an <see cref="IngestItem"/> is English text that the program also reads (it looks for "cannot", "WITHOUT georeference"), so it stays English;
/// <see cref="ForDisplay"/> gives the French sentence of the same facts, with French numbers, for every place that shows the note to a person.
/// </summary>
public static class IngestNotes
{
	private static readonly Regex Grid = new Regex("^(\\d+) x (\\d+) (\\d+)-bit grid(, rotated \\(re-gridded north-up\\))?$", RegexOptions.CultureInvariant);

	private static readonly Regex Bands = new Regex("^(\\d+) x (\\d+) (\\d+)-bit (\\d+)-band raster \\(Input\\.Band chooses the elevation band\\)(, rotated \\(re-gridded north-up\\))?$", RegexOptions.CultureInvariant);

	private static readonly Regex Rgb = new Regex("^(\\d+) x (\\d+) RGB TIFF( \\(georeferenced\\))?$", RegexOptions.CultureInvariant);

	private static readonly Regex Las = new Regex("^(\\S+) (\\d+\\.\\d+) point cloud, format (\\d+), ([\\d,]+) points, extent (-?\\d+),(-?\\d+) to (-?\\d+),(-?\\d+)$", RegexOptions.CultureInvariant);

	private static readonly Regex Cloud = new Regex("^(.+), ([\\d,]+) points, extent (-?\\d+),(-?\\d+) to (-?\\d+),(-?\\d+)(, classified|, no classification)$", RegexOptions.CultureInvariant);

	private static readonly Regex Regrid = new Regex("^(.*), re-gridded to (\\d+) x (\\d+) nodes$", RegexOptions.CultureInvariant);

	private static readonly Regex Header = new Regex("^raster header \\((data file (.+)|no data file found beside it)\\)$", RegexOptions.CultureInvariant);

	private static readonly Regex Unusable = new Regex("^(.+) that cannot be (used|read): (.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>The note in the language asked for. An English note, or a note of a shape this method does not know, is returned as it is.</summary>
	public static string ForDisplay(string note, bool french)
	{
		if (!french || string.IsNullOrEmpty(note))
		{
			return note;
		}
		switch (note)
		{
		case "Esri ASCII grid":
			return "grille Esri ASCII";
		case "XYZ text lattice":
			return "grille texte XYZ";
		case "JSON sidecar":
			return "fichier annexe JSON";
		case "world file":
			return "fichier de géoréférencement (world file)";
		case "coordinate system / georeference sidecar":
			return "système de coordonnées / annexe de géoréférencement";
		case "not recognised":
			return "non reconnu";
		case "elevation grid WITHOUT georeference":
			return "grille d'altitude SANS géoréférence";
		case "Erdas spill data (read through the .img that references it)":
			return "données de débordement Erdas (lues par le .img qui y renvoie)";
		case "JPEG 2000 image with world file":
			return "image JPEG 2000 avec fichier de géoréférencement";
		case "JPEG 2000 image (no world file)":
			return "image JPEG 2000 (sans fichier de géoréférencement)";
		case "image with world file":
			return "image avec fichier de géoréférencement";
		case "image (no world file)":
			return "image (sans fichier de géoréférencement)";
		}
		Match m = Grid.Match(note);
		if (m.Success)
		{
			return m.Groups[1].Value + " x " + m.Groups[2].Value + ", grille de " + m.Groups[3].Value + " bits" + (m.Groups[4].Success ? ", pivotée (rééchantillonnée vers le nord en haut)" : "");
		}
		m = Bands.Match(note);
		if (m.Success)
		{
			return m.Groups[1].Value + " x " + m.Groups[2].Value + ", raster de " + m.Groups[3].Value + " bits à " + m.Groups[4].Value + " bandes (Input.Band choisit la bande d'altitude)" + (m.Groups[5].Success ? ", pivoté (rééchantillonné vers le nord en haut)" : "");
		}
		m = Rgb.Match(note);
		if (m.Success)
		{
			return "TIFF RVB " + m.Groups[1].Value + " x " + m.Groups[2].Value + (m.Groups[3].Success ? " (géoréférencé)" : "");
		}
		m = Las.Match(note);
		if (m.Success)
		{
			return "nuage de points " + m.Groups[1].Value + " " + m.Groups[2].Value + ", format " + m.Groups[3].Value + ", " + Number(m.Groups[4].Value) + " points, étendue (" + m.Groups[5].Value + " ; " + m.Groups[6].Value + ") à (" + m.Groups[7].Value + " ; " + m.Groups[8].Value + ")";
		}
		m = Cloud.Match(note);
		if (m.Success)
		{
			return m.Groups[1].Value + ", " + Number(m.Groups[2].Value) + " points, étendue (" + m.Groups[3].Value + " ; " + m.Groups[4].Value + ") à (" + m.Groups[5].Value + " ; " + m.Groups[6].Value + ")" + (m.Groups[7].Value == ", classified" ? ", classé" : ", sans classification");
		}
		m = Regrid.Match(note);
		if (m.Success)
		{
			return ForDisplay(m.Groups[1].Value, true) + ", rééchantillonné en " + m.Groups[2].Value + " x " + m.Groups[3].Value + " nœuds";
		}
		m = Header.Match(note);
		if (m.Success)
		{
			return "en-tête de raster (" + (m.Groups[2].Success ? "fichier de données " + m.Groups[2].Value : "aucun fichier de données trouvé à côté") + ")";
		}
		m = Unusable.Match(note);
		if (m.Success)
		{
			return m.Groups[1].Value + (m.Groups[2].Value == "used" ? " inutilisable : " : " illisible : ") + m.Groups[3].Value;
		}
		if (FileSniff.ReasonOf(note).Length > 0)
		{
			return FileSniff.NoteFr(note);
		}
		return note;
	}

	/// <summary>The French name of a kind of file, as the listing of <c>terra ingest</c> prints it.</summary>
	public static string KindName(InputKind kind, bool french)
	{
		if (!french)
		{
			return kind.ToString();
		}
		switch (kind)
		{
		case InputKind.Elevation:
			return "Altitude";
		case InputKind.PointCloud:
			return "Nuage";
		case InputKind.Photo:
			return "Photo";
		case InputKind.Sidecar:
			return "Annexe";
		case InputKind.WorldFile:
			return "Géoréf.";
		case InputKind.TileIndex:
			return "Index";
		case InputKind.Document:
			return "Document";
		default:
			return "Autre";
		}
	}

	private static string Number(string invariantDigits)
	{
		return long.TryParse(invariantDigits.Replace(",", ""), NumberStyles.None, CultureInfo.InvariantCulture, out long v) ? FrFormat.Count(v) : invariantDigits;
	}
}
