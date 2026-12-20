using System;
using System.Linq;
using Terra.Core;

namespace Terra.City;

/// <summary>How the local metres of a city become coordinates of a Rhino document (all decisions headless; the shell only calls <see cref="ToDocument"/>).</summary>
public sealed class CityPlacement
{
	public enum Mode
	{
		/// <summary>The points came from the document: add the origin back and scale to model units.</summary>
		FromDocument,
		/// <summary>The document holds a terrain with a model transform of the same CRS: the city sits on it.</summary>
		OnTerrain,
		/// <summary>No terrain to match: the city starts at the document origin (the origin stays in the model for export).</summary>
		Local
	}

	public Mode How { get; set; } = Mode.Local;

	public double ModelUnitsPerMetre { get; set; } = 1.0;

	public ModelTransform Transform { get; set; }

	/// <summary>Why the terrain was not used (empty when it was or when there was none).</summary>
	public string Note { get; set; } = "";

	public static string NormalizeCrs(string crs)
	{
		if (string.IsNullOrWhiteSpace(crs))
		{
			return "";
		}
		string s = crs.Trim();
		if (s.Length > 0 && s.All(char.IsDigit))
		{
			s = "EPSG:" + s;
		}
		return s.ToUpperInvariant();
	}

	/// <summary>Chooses the placement for a model: on the terrain when the document names the same CRS and holds a transform.</summary>
	public static CityPlacement Choose(CityModel m, bool fromDocument, string documentCrs, ModelTransform terrainTransform, double modelUnitsPerMetre)
	{
		CityPlacement p = new CityPlacement
		{
			ModelUnitsPerMetre = modelUnitsPerMetre
		};
		if (fromDocument)
		{
			p.How = Mode.FromDocument;
			return p;
		}
		bool hasTransform = terrainTransform != null && (terrainTransform.OriginX != 0.0 || terrainTransform.OriginY != 0.0);
		if (hasTransform && NormalizeCrs(documentCrs).Length > 0 && NormalizeCrs(documentCrs) == NormalizeCrs(m.Crs))
		{
			p.How = Mode.OnTerrain;
			p.Transform = terrainTransform;
		}
		else if (hasTransform)
		{
			p.Note = "crs";
		}
		return p;
	}

	/// <summary>A point of the city in the coordinates of the document, in model units.</summary>
	public void ToDocument(CityModel m, double lx, double ly, double lz, out double x, out double y, out double z)
	{
		switch (How)
		{
		case Mode.FromDocument:
			x = (lx + m.OriginX) * ModelUnitsPerMetre;
			y = (ly + m.OriginY) * ModelUnitsPerMetre;
			z = (lz + m.OriginZ) * ModelUnitsPerMetre;
			break;
		case Mode.OnTerrain:
		{
			(double X, double Y, double Z) t = Transform.Apply(m.ToSourceX(lx), m.ToSourceY(ly), m.ToSourceZ(lz));
			x = t.X;
			y = t.Y;
			z = t.Z;
			break;
		}
		default:
			x = lx * ModelUnitsPerMetre;
			y = ly * ModelUnitsPerMetre;
			z = lz * ModelUnitsPerMetre;
			break;
		}
	}

	/// <summary>The inverse for points of the document (used when the points come from the document).</summary>
	public static void FromDocumentPoint(double x, double y, double z, double modelUnitsPerMetre, out double mx, out double my, out double mz)
	{
		mx = x / modelUnitsPerMetre;
		my = y / modelUnitsPerMetre;
		mz = z / modelUnitsPerMetre;
	}
}
