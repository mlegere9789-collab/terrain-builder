namespace Terra.Core;

/// <summary>
/// Settings of the material and sky tools (TerrainMaterial, TerrainSky). Every value has a safe default;
/// the library clamps anything out of range, so a hand-edited job can never produce a broken texture.
/// </summary>
public sealed class MaterialOptions
{
	/// <summary>Id of the material from the library (for example "brick-red").</summary>
	public string Material { get; set; } = "brick-red";

	/// <summary>Size of the texture pattern relative to real life: 1 = true size, 2 = twice as big.</summary>
	public double PatternScale { get; set; } = 1.0;

	/// <summary>Turns the pattern on the surface, in degrees.</summary>
	public double Rotation { get; set; }

	/// <summary>Colour tint as #RRGGBB, or empty for none.</summary>
	public string Tint { get; set; } = "";

	/// <summary>How strongly the tint is mixed in, 0 to 1.</summary>
	public double TintStrength { get; set; } = 0.5;

	/// <summary>Added to the roughness of the material (-0.5 shinier ... +0.5 duller).</summary>
	public double RoughnessShift { get; set; }

	/// <summary>Strength of the relief (bump / normal map), 0 = flat, 1 = as designed, 3 = strong.</summary>
	public double Relief { get; set; } = 1.0;

	/// <summary>Pixels per side of the baked textures.</summary>
	public MaterialTextureSize TextureSize { get; set; } = MaterialTextureSize.Px1024;

	/// <summary>Different objects get a different start of the pattern so neighbours do not repeat exactly.</summary>
	public bool VaryPerObject { get; set; } = true;

	/// <summary>Pick the material from the orientation of each selected surface (wall, roof, ground, water).</summary>
	public bool AutoPick { get; set; }

	/// <summary>When a face of a polysurface is selected, split it off so only that face gets the material.</summary>
	public bool SplitPickedFaces { get; set; } = true;

	/// <summary>Seed of the procedural patterns; the same seed always gives the same pixels.</summary>
	public int Seed { get; set; } = 1;

	/// <summary>Id of the sky from the sky set (for example "clear-noon").</summary>
	public string Sky { get; set; } = "clear-noon";

	/// <summary>Width in pixels of the baked sky image (the height is half).</summary>
	public int SkyWidth { get; set; } = 1024;

	/// <summary>Brightness multiplier of the sky.</summary>
	public double SkyExposure { get; set; } = 1.0;

	/// <summary>Also use the sky as the lighting of the Rhino document.</summary>
	public bool SkyLighting { get; set; } = true;
}
