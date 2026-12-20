using System.Globalization;
using Terra.Core;

namespace Terra.Materials;

/// <summary>Messages of the material and sky tools (codes 1300 to 1319, English here, French in the string catalog).</summary>
public static class MaterialMessages
{
	public static Msg E1300(string id, string suggestions)
	{
		return new Msg("E1300", Severity.Block, "There is no material with the id '" + id + "'.", suggestions, "Run TerrainMaterial and pick a material from the list, or type a few words such as \"red brick\".");
	}

	public static Msg E1301(string kind)
	{
		return new Msg("E1301", Severity.Block, "This object has no surface to put a material on.", kind, "Select surfaces, polysurfaces, meshes, extrusions or SubD objects.");
	}

	public static Msg E1302(string id, int size, string reason)
	{
		return new Msg("E1302", Severity.Block, "The textures of '" + id + "' could not be baked.", size.ToString(CultureInfo.InvariantCulture) + " px, " + reason, "Choose a smaller texture size in the settings (\"Texture quality (pixels)\") or close other programs to free memory.");
	}

	public static Msg E1303(string id, string suggestions)
	{
		return new Msg("E1303", Severity.Block, "There is no sky with the id '" + id + "'.", suggestions, "Run TerrainSky and pick a sky from the list.");
	}

	public static Msg W1304(int faces)
	{
		return new Msg("W1304", Severity.Warn, "A face of a polysurface was picked, but the material was applied to the whole object.", faces.ToString(CultureInfo.InvariantCulture), "Switch on \"Split off a picked face\" to split the picked faces off, or extract the faces first with ExtractSrf.");
	}

	public static Msg W1305(double megabytes)
	{
		return new Msg("W1305", Severity.Warn, "The textures embedded in the document make it larger.", megabytes.ToString("0.#", CultureInfo.InvariantCulture) + " MB", "Use a smaller texture size (\"Texture quality (pixels)\") or reuse one material on several objects.");
	}

	public static Msg W1306(string previous)
	{
		return new Msg("W1306", Severity.Warn, "The material the object had before was replaced.", previous, "Run TerrainMaterial with the option Undo (or Rhino's Undo) to bring it back.");
	}

	public static Msg W1307(string unit)
	{
		return new Msg("W1307", Severity.Warn, "The model has no usable length unit, so metres were assumed.", unit, "Set the model units in Rhino (Document Properties, Units) so the texture has its real size.");
	}

	public static Msg I1308(string material, int objects, string orientation)
	{
		return new Msg("I1308", Severity.Info, "Applied the material " + material + " to " + objects.ToString(CultureInfo.InvariantCulture) + " object(s).", orientation, "");
	}

	public static Msg W1309(string choices)
	{
		return new Msg("W1309", Severity.Warn, "The request could mean several things, so nothing was changed.", choices, "Say which one you mean, for example \"red brick\".");
	}

	public static Msg I1310(string sky)
	{
		return new Msg("I1310", Severity.Info, "The sky " + sky + " was set as the environment of the document.", "", "");
	}

	public static Msg E1311(string path, string reason)
	{
		return new Msg("E1311", Severity.Block, "The sky image could not be saved.", path + ": " + reason, "Check that the folder exists and is writable, or free some disk space.");
	}

	public static Msg W1312(int count)
	{
		return new Msg("W1312", Severity.Warn, "Some selected objects were skipped.", count.ToString(CultureInfo.InvariantCulture), "Select surfaces, polysurfaces or meshes.");
	}

	public static Msg I1313(int objects)
	{
		return new Msg("I1313", Severity.Info, "Restored the previous materials of " + objects.ToString(CultureInfo.InvariantCulture) + " object(s).", "", "");
	}

	public static Msg W1314()
	{
		return new Msg("W1314", Severity.Warn, "There is nothing to undo: the selected objects carry no Terrain Builder material.", "", "Apply a material first with TerrainMaterial.");
	}
}
