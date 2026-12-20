using System;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Env;
using Terra.RhinoBuild;

namespace Terra.RhinoSite;

/// <summary>Keeps the short summary of the site in the Rhino file (text keys, undoable) and adds the optional note to the model (compile-only shell around tested text).</summary>
public static class RhinoEnvStore
{
	public const string KindNote = "env-note";

	public const string NoteLayer = "Terrain::Site";

	public static EnvDocSummary Load(RhinoDoc doc)
	{
		try
		{
			return EnvDocSummary.FromJson(doc.Strings.GetValue(EnvDocSummary.Key));
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	public static void Save(RhinoDoc doc, SiteData d)
	{
		DocStateUndo.Remember(doc, "Terrain Builder site summary", EnvDocSummary.Key, EnvDocSummary.ZoneKey);
		doc.Strings.SetString(EnvDocSummary.Key, EnvDocSummary.From(d).ToJson());
		doc.Strings.SetString(EnvDocSummary.ZoneKey, d.Clock.ZoneId);
	}

	/// <summary>Adds the note as text at the origin of the model, 4 m high whatever the units of the file, on the layer Terrain::Site. Returns the id.</summary>
	public static Guid AddNote(RhinoDoc doc, SiteData d, bool french)
	{
		double unitsPerMetre = RhinoUnits.UnitsPerMetre(doc, out bool assumed);
		StampInfo stamp = StampInfo.Unlinked;
		try
		{
			string job = doc.Strings.GetValue("Terra.LastJob");
			if (!string.IsNullOrEmpty(job))
			{
				stamp = RhinoStamp.FromDocument(doc, job);
			}
		}
		catch (InvalidOperationException)
		{
			stamp = StampInfo.Unlinked;
		}
		ObjectAttributes a = new ObjectAttributes
		{
			LayerIndex = RhinoBuilders.EnsureLayer(doc, NoteLayer, System.Drawing.Color.FromArgb(70, 110, 150)),
			Name = "Site data"
		};
		return RhinoStamp.AddText(doc, EnvDocSummary.NoteText(d, french), Plane.WorldXY, 4.0 * unitsPerMetre, "Arial", TextJustification.BottomLeft, a, stamp, KindNote);
	}
}
