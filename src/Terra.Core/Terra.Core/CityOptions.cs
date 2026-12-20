namespace Terra.Core;

/// <summary>How the city module obtains the point classes it works with.</summary>
public enum CityClassMode
{
	/// <summary>Use the classes in the file when it has them, otherwise classify the points itself.</summary>
	Auto,
	/// <summary>Trust the classes in the file (ground 2, building 6, bridge deck 17 ...).</summary>
	UseFile,
	/// <summary>Ignore the classes in the file and classify every point from its shape and height.</summary>
	SelfClassify
}

/// <summary>Level of detail of the buildings (CityGML numbering).</summary>
public enum CityLod
{
	/// <summary>Block model: footprint extruded to a flat roof.</summary>
	Lod1 = 1,
	/// <summary>Real roofs: planes fitted to the roof points (gable, hip, flat, shed, mansard).</summary>
	Lod2 = 2
}

/// <summary>Where the wall bottoms of a building stand.</summary>
public enum CityBaseMode
{
	/// <summary>The lowest ground height along the outline (the building sits on the ground everywhere).</summary>
	Lowest,
	/// <summary>The median ground height along the outline.</summary>
	Median
}

/// <summary>Settings of the city module (buildings and other structures from LiDAR). Every unit is metres and degrees.</summary>
public sealed class CityOptions
{
	/// <summary>Whether the build includes the city step.</summary>
	public bool Enabled { get; set; }

	public CityLod Lod { get; set; } = CityLod.Lod2;

	public CityClassMode ClassMode { get; set; } = CityClassMode.Auto;

	/// <summary>Size of the working grid cell in metres; 0 chooses it from the point density.</summary>
	public double CellSize { get; set; }

	/// <summary>Lowest height above the ground that counts as a building (metres).</summary>
	public double MinHeight { get; set; } = 2.5;

	/// <summary>Smallest plan area of a building (square metres).</summary>
	public double MinArea { get; set; } = 12.0;

	/// <summary>Find sheds and other small buildings (below the shed area).</summary>
	public bool DetectSheds { get; set; } = true;

	/// <summary>Find towers, chimneys and masts.</summary>
	public bool DetectTowers { get; set; } = true;

	/// <summary>Find solid walls.</summary>
	public bool DetectWalls { get; set; } = true;

	/// <summary>Find fences.</summary>
	public bool DetectFences { get; set; } = true;

	/// <summary>Find bridges.</summary>
	public bool DetectBridges { get; set; } = true;

	/// <summary>Straighten outlines: edges that are nearly parallel or square to each other are made exactly so.</summary>
	public bool RegularizeFootprints { get; set; } = true;

	/// <summary>Largest angle (degrees) by which an edge is turned to make it parallel or square.</summary>
	public double SquareAngle { get; set; } = 15.0;

	/// <summary>Distance (metres) within which a roof point belongs to a plane.</summary>
	public double PlaneTolerance { get; set; } = 0.15;

	/// <summary>Smallest roof facet (square metres).</summary>
	public double MinPlaneArea { get; set; } = 3.0;

	/// <summary>Roof slopes below this angle (degrees) are flat.</summary>
	public double FlatSlope { get; set; } = 4.0;

	/// <summary>Two roof facets whose normals differ by less than this angle (degrees) are one facet.</summary>
	public double MergeAngle { get; set; } = 4.0;

	/// <summary>Where wall bottoms stand.</summary>
	public CityBaseMode BaseMode { get; set; } = CityBaseMode.Lowest;

	/// <summary>Largest working memory the run may plan for (megabytes); larger areas are cut into tiles.</summary>
	public double MemoryBudgetMb { get; set; } = 2048.0;

	/// <summary>Tile edge in metres when the area is cut into tiles; 0 lets the advisor choose.</summary>
	public double TileSize { get; set; }

	/// <summary>Least margin (metres) read around each tile; 0 means the standard 60 m. A tile that cuts a building is rebuilt with a larger margin automatically (up to four times this, or the tile size).</summary>
	public double TileMargin { get; set; }

	/// <summary>Keep buildings the user has edited when the city is updated.</summary>
	public bool KeepEdits { get; set; } = true;

	/// <summary>Worker threads for roof fitting (0 = automatic).</summary>
	public int Threads { get; set; }

	/// <summary>Seed of the random sampling of the roof fit (the same seed always gives the same roofs).</summary>
	public int Seed { get; set; } = 1;

	/// <summary>Name of the data provider chosen for an area without own files (empty = files only).</summary>
	public string Provider { get; set; } = "";

	/// <summary>Allow the provider to use the network.</summary>
	public bool OnlineConsent { get; set; }

	/// <summary>Export format used by the export command: obj, gltf, glb, ifc, dxf or cityjson.</summary>
	public string ExportFormat { get; set; } = "cityjson";
}
