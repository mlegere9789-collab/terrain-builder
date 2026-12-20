using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Terra.Style;

public sealed class PhotoReport
{
	public List<PhotoReportEntry> Photos { get; } = new List<PhotoReportEntry>();


	public string Mode { get; set; } = "";


	public string Overlap { get; set; } = "";


	public string Uncovered { get; set; } = "";


	public double VertexCoveragePercent { get; set; }

	public double AreaCoveragePercent { get; set; }

	public double? TexelCoveragePercent { get; set; }

	public int TextureTiles { get; set; }

	public double TexturePixelSize { get; set; }

	public string TextureKind { get; set; } = "vertex colours only";


	public List<string> Notes { get; } = new List<string>();


	public string UncoveredPolicyText
	{
		get
		{
			string uncovered = Uncovered;
			if (!(uncovered == "Transparent"))
			{
				if (uncovered == "Grey")
				{
					return "uncovered terrain is neutral grey";
				}
				return "uncovered terrain keeps the elevation colours (ramp and hillshade)";
			}
			return "uncovered terrain is transparent in the texture";
		}
	}

	public IEnumerable<string> ToLines()
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		foreach (PhotoReportEntry photo in Photos)
		{
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(62, 12);
			defaultInterpolatedStringHandler.AppendFormatted(photo.Name);
			defaultInterpolatedStringHandler.AppendLiteral(" [");
			defaultInterpolatedStringHandler.AppendFormatted(photo.Role);
			defaultInterpolatedStringHandler.AppendLiteral("] ");
			defaultInterpolatedStringHandler.AppendFormatted(photo.Format);
			defaultInterpolatedStringHandler.AppendLiteral(" ");
			defaultInterpolatedStringHandler.AppendFormatted(photo.Width);
			defaultInterpolatedStringHandler.AppendLiteral("x");
			defaultInterpolatedStringHandler.AppendFormatted(photo.Height);
			defaultInterpolatedStringHandler.AppendLiteral(", placement from ");
			defaultInterpolatedStringHandler.AppendFormatted(photo.Georeference);
			double? rmsMetres = photo.RmsMetres;
			defaultInterpolatedStringHandler.AppendFormatted((!rmsMetres.HasValue) ? "" : (", RMS " + rmsMetres.GetValueOrDefault().ToString("0.###", inv) + " m"));
			defaultInterpolatedStringHandler.AppendLiteral(", CRS ");
			defaultInterpolatedStringHandler.AppendFormatted(photo.Crs);
			defaultInterpolatedStringHandler.AppendLiteral(", ");
			defaultInterpolatedStringHandler.AppendFormatted(photo.GroundPixelSize.ToString("0.###", inv));
			defaultInterpolatedStringHandler.AppendLiteral(" m/px, covers ");
			defaultInterpolatedStringHandler.AppendFormatted(photo.CoveragePercent.ToString("0.0", inv));
			defaultInterpolatedStringHandler.AppendLiteral(" % of the terrain");
			defaultInterpolatedStringHandler.AppendFormatted((photo.Sha256.Length >= 12) ? ("; sha256 " + photo.Sha256.Substring(0, 12)) : "");
			defaultInterpolatedStringHandler.AppendFormatted((photo.Camera.Length > 0) ? ("; camera: " + photo.Camera) : "");
			yield return defaultInterpolatedStringHandler.ToStringAndClear();
		}
		yield return $"mode {Mode}, overlap {Overlap}; {AreaCoveragePercent.ToString("0.0", inv)} % of the terrain area ({VertexCoveragePercent.ToString("0.0", inv)} % of the vertices) is covered; {UncoveredPolicyText}";
		string textureKind = TextureKind;
		object obj;
		if (TextureTiles <= 0)
		{
			obj = "";
		}
		else
		{
			string obj2 = $", {TextureTiles} image(s) at {TexturePixelSize.ToString("0.###", inv)} m/texel";
			double? rmsMetres = TexelCoveragePercent;
			obj = obj2 + ((!rmsMetres.HasValue) ? "" : (", " + rmsMetres.GetValueOrDefault().ToString("0.0", inv) + " % of texels from photos"));
		}
		yield return "texture: " + textureKind + (string?)obj;
		foreach (string note in Notes)
		{
			yield return note;
		}
	}
}
