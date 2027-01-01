namespace Terra.Core;

/// <summary>The three ready-made quality levels (mirrors Terra.Render.QualityPreset).</summary>
public enum RenderQuality
{
	Draft,
	Good,
	Best,
}

/// <summary>Where the picture is taken from (mirrors Terra.Render.ViewKind, plus the camera of the active view).</summary>
public enum RenderView
{
	/// <summary>The camera of the Rhino view that is active when the command runs.</summary>
	Current,
	Aerial,
	Top,
	Street,
	Panorama,
}

/// <summary>What moves in an animation (mirrors Terra.Render.AnimationKind).</summary>
public enum RenderAnimation
{
	Turntable,
	Year,
	Day,
}

/// <summary>The 3D file formats of TerrainExportScene (mirrors Terra.Render.SceneExporter.Formats).</summary>
public enum RenderExportFormat
{
	Glb,
	Gltf,
	Usdz,
	Usda,
}

/// <summary>How the real-time look is shown in the viewport.</summary>
public enum RenderLookMode
{
	Rendered,
	Raytraced,
}

/// <summary>Settings of the render commands (TerrainRenderImage, TerrainRenderAnimation, TerrainExportScene, TerrainLook, TerrainLodView). Place, date and time come from the Sun settings.</summary>
public sealed class RenderOptions
{
	public RenderQuality Quality { get; set; } = RenderQuality.Good;

	/// <summary>Width of the picture in pixels.</summary>
	public int ImageWidth { get; set; } = 1280;

	/// <summary>Height of the picture in pixels; 0 keeps the shape of the view.</summary>
	public int ImageHeight { get; set; }

	public RenderView View { get; set; } = RenderView.Current;

	/// <summary>Direction the camera stands in for the ready-made views, degrees clockwise from north (215 is south-west).</summary>
	public double ViewAzimuthDeg { get; set; } = 215.0;

	/// <summary>Atmospheric turbidity: 2 very clear, 10 hazy.</summary>
	public double Turbidity { get; set; } = 2.5;

	/// <summary>0 cloudless, 1 completely overcast.</summary>
	public double CloudCover { get; set; }

	/// <summary>Show snow where the place, the date and the height make it likely.</summary>
	public bool Snow { get; set; } = true;

	/// <summary>Turn the grass yellow and brown when it is dormant at the place and date.</summary>
	public bool SeasonalGrass { get; set; } = true;

	/// <summary>Use the picture textures of the materials (off draws flat colours, much faster).</summary>
	public bool Textures { get; set; } = true;

	/// <summary>Smooth the noise of the picture; recommended for Draft and Good.</summary>
	public bool Denoise { get; set; } = true;

	/// <summary>Extend the ground to the horizon beyond the model.</summary>
	public bool GroundPlane { get; set; } = true;

	/// <summary>Seed of the random numbers: the same seed gives the same picture every time.</summary>
	public int Seed { get; set; } = 1;

	/// <summary>Number of processor threads; 0 uses all of them.</summary>
	public int Threads { get; set; }

	/// <summary>Stops added to the automatic exposure (positive is brighter).</summary>
	public double ExposureEv { get; set; }

	/// <summary>Radius of the camera lens in metres for blur of what is out of focus; 0 keeps everything sharp.</summary>
	public double LensRadiusM { get; set; }

	/// <summary>Distance in metres of what is sharp when the lens blurs; 0 takes the middle of the view.</summary>
	public double FocusDistanceM { get; set; }

	/// <summary>Colour temperature in kelvin of the light shown as neutral grey; 0 leaves the colours as they are.</summary>
	public double WhiteBalanceK { get; set; }

	/// <summary>Glare around bright things, 0 to 1.</summary>
	public double Bloom { get; set; }

	/// <summary>Darkening towards the corners, 0 to 1.</summary>
	public double Vignette { get; set; }

	/// <summary>Visibility in fog in metres; 0 = no fog.</summary>
	public double FogVisibilityM { get; set; }

	/// <summary>Procedural clouds in the sky, 0 to 1.</summary>
	public double Clouds { get; set; }

	/// <summary>Folder for pictures and files; empty uses a folder named TerrainBuilder-render next to the Rhino file.</summary>
	[JobPath]
	public string OutputFolder { get; set; } = "";

	/// <summary>Open the finished picture in the program of the computer.</summary>
	public bool OpenWhenDone { get; set; } = true;

	public RenderAnimation AnimationKind { get; set; }

	public int AnimationFrames { get; set; } = 48;

	public double AnimationFps { get; set; } = 24.0;

	public RenderExportFormat ExportFormat { get; set; }

	/// <summary>Replace far objects by simpler ones in the exported file (smaller file, faster viewers).</summary>
	public bool ExportLod { get; set; }

	/// <summary>Write the camera orbit or the sun path of the chosen animation into the exported file.</summary>
	public bool ExportAnimation { get; set; }

	/// <summary>Largest number of triangles in millions; 0 takes the limit of the quality level.</summary>
	public double TriangleBudgetMillions { get; set; }

	public RenderLookMode LookMode { get; set; }

	/// <summary>Move the Rhino sun to the chosen place and moment when the look is set.</summary>
	public bool LookSun { get; set; } = true;

	/// <summary>Use a sky of the same time and weather as the background and the lighting of the view.</summary>
	public bool LookSky { get; set; } = true;
}
