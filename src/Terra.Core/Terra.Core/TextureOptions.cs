namespace Terra.Core;

public sealed class TextureOptions
{
	public bool IgnImagery { get; set; }

	public double ImageryResolution { get; set; } = 0.5;


	public string ImageryLayer { get; set; } = "ORTHOIMAGERY.ORTHOPHOTOS";


	public bool ImageryOffline { get; set; }

	[JobPath]
	public string ImageryCacheDir { get; set; } = "";


	public string ImageryService { get; set; } = "";


	public PhotoMode Mode { get; set; } = PhotoMode.Replace;


	public double Opacity { get; set; } = 1.0;


	public bool ModulateHillshade { get; set; } = true;


	public bool ExportUv { get; set; } = true;


	public double TexturePixelSize { get; set; }

	public int MaxTextureSize { get; set; } = 4096;


	public long MaxTotalPixels { get; set; } = 64000000L;


	public string TextureFormat { get; set; } = "png";


	public int JpegQuality { get; set; } = 90;


	public TextureOutput Output { get; set; }

	public OverlapPolicy Overlap { get; set; }

	public double FeatherPixels { get; set; } = 16.0;


	public UncoveredPolicy Uncovered { get; set; }

	public int Padding { get; set; } = 2;


	public double MinViewCosine { get; set; } = 0.12;


	public string CameraBlend { get; set; } = "Blend";


	public double CameraBlendPower { get; set; } = 4.0;

}
