using System;

namespace Terra.Materials;

public enum MaterialCategory
{
	Ground,
	Water,
	Masonry,
	Roof,
	Wood,
	Metal,
	Glass,
	Paving,
	Finish
}

/// <summary>What a material is meant to cover; used to suggest a material for a surface.</summary>
[Flags]
public enum SurfaceUse
{
	None = 0,
	Ground = 1,
	Wall = 2,
	Roof = 4,
	Water = 8,
	Glass = 16,
	Floor = 32,
	Any = 63
}

/// <summary>The procedural generator that draws the pattern of a material.</summary>
public enum PatternKind
{
	Blotch,
	Bricks,
	Planks,
	Stones,
	RoofTiles,
	Waves,
	Grass,
	Speckle,
	Marble,
	Brushed,
	Ribs,
	Glass,
	Weave
}

/// <summary>
/// Parameters of a pattern generator. Which fields a generator reads is documented at <see cref="PatternSampler"/>;
/// the rest are ignored. Cols and Rows are whole numbers of repeats in one tile, which is what keeps the tile seamless.
/// </summary>
public sealed class PatternSpec
{
	public PatternKind Kind { get; set; }

	/// <summary>Repeats along the tile's width (bricks per row, planks per row, cells across, waves ...).</summary>
	public int Cols { get; set; } = 8;

	/// <summary>Repeats along the tile's height (courses, planks across ...). Staggered patterns need an even number.</summary>
	public int Rows { get; set; } = 16;

	/// <summary>Width of mortar, grout or joints as a fraction of the cell height (0..0.5).</summary>
	public double Gap { get; set; } = 0.08;

	/// <summary>Shift of every second row, in cell widths (0 = aligned, 0.5 = running bond).</summary>
	public double Stagger { get; set; } = 0.5;

	/// <summary>Width over height of one cell, for correct bevels of bricks and tiles.</summary>
	public double Aspect { get; set; } = 3.0;

	/// <summary>Base frequency of the blotchy noise, in lattice cells per tile.</summary>
	public int Freq { get; set; } = 6;

	public int Octaves { get; set; } = 5;

	/// <summary>How strongly the lightness varies (0 none ... 1 strong).</summary>
	public double Contrast { get; set; } = 0.5;

	/// <summary>Amount of fine grain (0..1).</summary>
	public double Detail { get; set; } = 0.4;

	/// <summary>How far cell centres wander from a regular grid (0..1).</summary>
	public double Jitter { get; set; } = 1.0;

	/// <summary>Roundness of cells (0 flat tops ... 1 domed).</summary>
	public double Dome { get; set; } = 0.5;

	/// <summary>Generator specific amount (curvature of tiles, ridge depth, crack amount, vein warp ...).</summary>
	public double Aux { get; set; }

	/// <summary>Second generator specific amount.</summary>
	public double Aux2 { get; set; }

	/// <summary>Swap the direction of the pattern (vertical boards, vertical ribs).</summary>
	public bool Vertical { get; set; }

	public PatternSpec Clone()
	{
		return (PatternSpec)MemberwiseClone();
	}
}

/// <summary>One physically based material of the library, with the data needed to bake its textures and to describe it to a renderer.</summary>
public sealed class PbrMaterial
{
	public string Id { get; set; } = "";

	public MaterialCategory Category { get; set; }

	public string NameEn { get; set; } = "";

	public string NameFr { get; set; } = "";

	public SurfaceUse Uses { get; set; } = SurfaceUse.Any;

	public PatternSpec Pattern { get; set; } = new PatternSpec();

	/// <summary>Main colour (sRGB).</summary>
	public Rgb Color { get; set; }

	/// <summary>Second colour mixed in cell by cell (brick tone, stone tone).</summary>
	public Rgb Color2 { get; set; }

	/// <summary>Colour of mortar, grout or joints.</summary>
	public Rgb GapColor { get; set; }

	/// <summary>How much of Color2 the individual cells take on (0..1).</summary>
	public double ColorVariation { get; set; } = 0.3;

	/// <summary>Strength of the lightness variation inside a cell (0..1).</summary>
	public double ToneVariation { get; set; } = 0.25;

	/// <summary>Average roughness (0 = mirror, 1 = fully diffuse).</summary>
	public double Roughness { get; set; } = 0.7;

	/// <summary>How much the roughness follows the relief (0..1).</summary>
	public double RoughnessVariation { get; set; } = 0.15;

	public double Metallic { get; set; }

	/// <summary>0 = opaque, 1 = fully transparent.</summary>
	public double Transparency { get; set; }

	/// <summary>Index of refraction (1 for opaque materials).</summary>
	public double Ior { get; set; } = 1.5;

	/// <summary>Relief strength used for the normal map (1 = as designed).</summary>
	public double Relief { get; set; } = 1.0;

	/// <summary>Real-world width of one texture tile, in metres.</summary>
	public double TileWidthM { get; set; } = 1.0;

	/// <summary>Real-world height of one texture tile, in metres.</summary>
	public double TileHeightM { get; set; } = 1.0;

	public string[] KeywordsEn { get; set; } = new string[0];

	public string[] KeywordsFr { get; set; } = new string[0];

	public string Name(bool french)
	{
		return french ? NameFr : NameEn;
	}

	public PbrMaterial Clone()
	{
		PbrMaterial m = (PbrMaterial)MemberwiseClone();
		m.Pattern = Pattern.Clone();
		return m;
	}
}
