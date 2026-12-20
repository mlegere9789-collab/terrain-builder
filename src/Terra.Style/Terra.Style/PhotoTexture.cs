using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;

namespace Terra.Style;

public static class PhotoTexture
{
	private sealed class CompositePainter : IPixelPainter
	{
		private readonly OrthoSampler _o;

		private readonly bool _hasOrtho;

		private readonly CameraPainter? _c;

		public CompositePainter(OrthoSampler o, bool hasOrtho, CameraPainter? c)
		{
			_o = o;
			_hasOrtho = hasOrtho;
			_c = c;
		}

		public bool TryColor(double x, double y, double z, int tri, out byte r, out byte g, out byte b)
		{
			r = (g = (b = 0));
			if (_hasOrtho && _o.TrySample(x, y, out r, out g, out b, out var _))
			{
				return true;
			}
			if (_c != null)
			{
				return _c.TryColor(x, y, z, tri, out r, out g, out b);
			}
			return false;
		}
	}

	private static readonly string[] ViewerFormats = new string[5] { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };

	public static PhotoBake Apply(double[] verts, int topVertexCount, int[] triangles, int[] baseColors, IReadOnlyList<GeoImage> images, TextureOptions opt, StyleOptions style, IReadOnlyList<CameraPhoto>? cameras = null)
	{
		IReadOnlyList<CameraPhoto> cameras2 = cameras;
		int[] array = (int[])baseColors.Clone();
		List<string> list = new List<string>();
		if (cameras2 == null)
		{
			cameras2 = Array.Empty<CameraPhoto>();
		}
		if (opt.Mode == PhotoMode.Off || (images.Count == 0 && cameras2.Count == 0))
		{
			return new PhotoBake(array, null, 0L, topVertexCount, null, list);
		}
		double[] array2 = Derivatives.VertexNormals(verts, triangles);
		double num = Math.Max(1E-06, Math.Sin(style.SunAltitude * Math.PI / 180.0));
		double alpha = ((opt.Mode == PhotoMode.Blend) ? Compat.Clamp(opt.Opacity, 0.0, 1.0) : 1.0);
		int j;
		for (j = 0; j < triangles.Length / 3 && triangles[3 * j] < topVertexCount && triangles[3 * j + 1] < topVertexCount && triangles[3 * j + 2] < topVertexCount; j++)
		{
		}
		double[] array3 = new double[topVertexCount];
		for (int k = 0; k < topVertexCount; k++)
		{
			if (!opt.ModulateHillshade)
			{
				array3[k] = 1.0;
				continue;
			}
			double num2 = Derivatives.Hillshade(array2[3 * k], array2[3 * k + 1], array2[3 * k + 2], style.SunAzimuth, style.SunAltitude, style.HillshadeMulti);
			array3[k] = 1.0 - style.HillshadeStrength * (1.0 - Compat.Clamp(num2 / num, 0.0, 1.0));
		}
		OrthoSampler orthoSampler = new OrthoSampler(images, opt.Overlap, opt.FeatherPixels);
		CameraPainter cam = ((cameras2.Count > 0 && j > 0) ? new CameraPainter(cameras2, verts, triangles, j, opt) : null);
		bool[] array4 = new bool[topVertexCount];
		long num3 = 0L;
		double f;
		for (int l = 0; l < topVertexCount; l++)
		{
			double x = verts[3 * l];
			double y = verts[3 * l + 1];
			byte r = 0;
			byte g = 0;
			byte b = 0;
			int first;
			bool flag = images.Count > 0 && orthoSampler.TrySample(x, y, out r, out g, out b, out first);
			if (!flag && cam != null)
			{
				double num4 = array2[3 * l];
				double num5 = array2[3 * l + 1];
				double num6 = array2[3 * l + 2];
				if (num6 < 0.0)
				{
					num4 = -num4;
					num5 = -num5;
					num6 = -num6;
				}
				flag = cam.TryColorNormal(x, y, verts[3 * l + 2], num4, num5, num6, -1, out r, out g, out b);
			}
			if (flag)
			{
				array4[l] = true;
				num3++;
				f = array3[l];
				int num7 = baseColors[l];
				double basec2 = (num7 >> 16) & 0xFF;
				double basec3 = (num7 >> 8) & 0xFF;
				double basec4 = num7 & 0xFF;
				array[l] = -16777216 | (M((int)r, basec2) << 16) | (M((int)g, basec3) << 8) | M((int)b, basec4);
			}
		}
		PhotoReport photoReport = new PhotoReport
		{
			Mode = opt.Mode.ToString(),
			Overlap = ((images.Count > 1) ? opt.Overlap.ToString() : "n/a"),
			Uncovered = opt.Uncovered.ToString()
		};
		double num8 = 0.0;
		double num9 = 0.0;
		double[] array5 = new double[Math.Max(1, images.Count)];
		bool[][] array6 = new bool[images.Count][];
		for (int m = 0; m < images.Count; m++)
		{
			array6[m] = new bool[topVertexCount];
			if (images.Count == 1)
			{
				array6[m] = array4;
				continue;
			}
			for (int n = 0; n < topVertexCount; n++)
			{
				array6[m][n] = images[m].TrySample(verts[3 * n], verts[3 * n + 1], out var _, out var _, out var _);
			}
		}
		for (int num10 = 0; num10 < j; num10++)
		{
			int num11 = triangles[3 * num10];
			int num12 = triangles[3 * num10 + 1];
			int num13 = triangles[3 * num10 + 2];
			double num14 = Math.Abs((verts[3 * num12] - verts[3 * num11]) * (verts[3 * num13 + 1] - verts[3 * num11 + 1]) - (verts[3 * num13] - verts[3 * num11]) * (verts[3 * num12 + 1] - verts[3 * num11 + 1])) / 2.0;
			num8 += num14;
			num9 += num14 * (double)((array4[num11] ? 1 : 0) + (array4[num12] ? 1 : 0) + (array4[num13] ? 1 : 0)) / 3.0;
			for (int num15 = 0; num15 < images.Count; num15++)
			{
				array5[num15] += num14 * (double)((array6[num15][num11] ? 1 : 0) + (array6[num15][num12] ? 1 : 0) + (array6[num15][num13] ? 1 : 0)) / 3.0;
			}
		}
		photoReport.VertexCoveragePercent = ((topVertexCount == 0) ? 0.0 : (100.0 * (double)num3 / (double)topVertexCount));
		photoReport.AreaCoveragePercent = ((num8 == 0.0) ? 0.0 : (100.0 * num9 / num8));
		for (int num16 = 0; num16 < images.Count; num16++)
		{
			GeoImage geoImage = images[num16];
			(double, double)[] source = geoImage.Footprint();
			photoReport.Photos.Add(new PhotoReportEntry
			{
				Name = Path.GetFileName(geoImage.Path),
				Path = geoImage.Path,
				Role = "Ortho",
				Format = geoImage.Format,
				Width = ((geoImage.SourceWidth > 0) ? geoImage.SourceWidth : geoImage.Width),
				Height = ((geoImage.SourceHeight > 0) ? geoImage.SourceHeight : geoImage.Height),
				Georeference = geoImage.Georeference,
				Crs = geoImage.CrsId,
				RmsMetres = geoImage.GeorefRmsMetres,
				GroundPixelSize = geoImage.GroundPixelSize,
				Footprint = source.SelectMany(((double x, double y) p) => new double[2] { p.x, p.y }).ToArray(),
				CoveragePercent = ((num8 == 0.0) ? 0.0 : (100.0 * array5[num16] / num8)),
				Notes = new List<string>(geoImage.Notes)
			});
		}
		foreach (CameraPhoto cp in cameras2)
		{
			List<PhotoReportEntry> photos = photoReport.Photos;
			PhotoReportEntry obj = new PhotoReportEntry
			{
				Name = cp.Name,
				Path = cp.Path,
				Role = "Camera",
				Format = cp.Format,
				Width = cp.Width,
				Height = cp.Height,
				Georeference = cp.Camera.Source,
				Crs = "",
				RmsMetres = null,
				CameraRmsPixels = cp.Camera.RmsPixels
			};
			string obj2 = System.FormattableString.Invariant($"focal {cp.Camera.Fx:0.#} px, position {cp.Camera.C[0]:0.##},{cp.Camera.C[1]:0.##},{cp.Camera.C[2]:0.##}");
			double? rmsPixels = cp.Camera.RmsPixels;
			object obj3;
			if (rmsPixels.HasValue)
			{
				double valueOrDefault = rmsPixels.GetValueOrDefault();
				obj3 = System.FormattableString.Invariant($", reprojection RMS {valueOrDefault:0.###} px over {cp.Camera.ControlPoints} control points");
			}
			else
			{
				obj3 = "";
			}
			obj.Camera = obj2 + (string?)obj3;
			obj.CoveragePercent = 100.0 * (double)Enumerable.Range(0, j).Count((int t) => cam.BestPhoto[t] == cameras2.ToList().IndexOf(cp)) / (double)Math.Max(1, j);
			obj.Notes = new List<string>(cp.Notes);
			photos.Add(obj);
		}
		double[] array7 = null;
		string singleImage = null;
		TextureSet textureSet = null;
		bool flag2 = false;
		if (images.Count == 1 && cameras2.Count == 0 && opt.ExportUv && opt.Output != TextureOutput.Atlas)
		{
			GeoImage geoImage2 = images[0];
			flag2 = opt.Output == TextureOutput.SourceImage || (opt.TexturePixelSize <= 0.0 && geoImage2.IsNorthUpSameCrs && !geoImage2.HasInvalidPixels && geoImage2.Decimation == 1 && ViewerFormats.Contains(Path.GetExtension(geoImage2.Path).ToLowerInvariant()) && File.Exists(geoImage2.Path));
			if (flag2)
			{
				singleImage = geoImage2.Path;
				int num17 = verts.Length / 3;
				array7 = new double[num17 * 2];
				double num18 = geoImage2.XMax - geoImage2.XMin;
				double num19 = geoImage2.YMax - geoImage2.YMin;
				for (int num20 = 0; num20 < num17; num20++)
				{
					array7[2 * num20] = Compat.Clamp((verts[3 * num20] - geoImage2.XMin) / num18, 0.0, 1.0);
					array7[2 * num20 + 1] = Compat.Clamp((verts[3 * num20 + 1] - geoImage2.YMin) / num19, 0.0, 1.0);
				}
				photoReport.TextureKind = "the photo itself (north-up, model CRS), UV from the planar projection of the photo extent";
			}
		}
		if (!flag2 && opt.ExportUv && j > 0)
		{
			IPixelPainter painter = new CompositePainter(orthoSampler, images.Count > 0, cam);
			double autoPixelSize = ((images.Count > 0) ? (from i in images
				where i.GroundPixelSize > 0.0
				select i.GroundPixelSize).DefaultIfEmpty(0.5).Min() : (MedianEdge(verts, triangles, j) * 0.5));
			AtlasResult atlasResult = AtlasBuilder.Build(new AtlasRequest
			{
				Verts = verts,
				TopVertexCount = topVertexCount,
				Triangles = triangles,
				TopTriangleCount = j,
				BaseColors = baseColors,
				Shade = array3,
				Painter = painter,
				Options = opt,
				AutoPixelSize = autoPixelSize
			});
			textureSet = atlasResult.Set;
			photoReport.Notes.AddRange(atlasResult.Notes);
			photoReport.TexelCoveragePercent = 100.0 * atlasResult.Coverage;
			photoReport.TextureTiles = textureSet.Tiles.Count;
			photoReport.TexturePixelSize = textureSet.PixelSize;
			photoReport.TextureKind = $"cropped atlas of {textureSet.Tiles.Count} {textureSet.Format.ToUpperInvariant()} image(s) (planar UV)";
			if (textureSet.Tiles.Count == 1)
			{
				int num21 = verts.Length / 3;
				array7 = new double[num21 * 2];
				TextureTile textureTile = textureSet.Tiles[0];
				for (int num22 = 0; num22 < num21; num22++)
				{
					var (value, value2) = textureTile.Uv(verts[3 * num22], verts[3 * num22 + 1]);
					array7[2 * num22] = Compat.Clamp(value, 0.0, 1.0);
					array7[2 * num22 + 1] = Compat.Clamp(value2, 0.0, 1.0);
				}
			}
			for (int num23 = 0; num23 < photoReport.Photos.Count; num23++)
			{
				textureSet.Sources.Add(new TextureSource
				{
					Path = photoReport.Photos[num23].Name,
					Role = photoReport.Photos[num23].Role,
					Georeference = photoReport.Photos[num23].Georeference,
					Crs = photoReport.Photos[num23].Crs,
					RmsMetres = photoReport.Photos[num23].RmsMetres,
					CoveragePercent = photoReport.Photos[num23].CoveragePercent,
					Width = photoReport.Photos[num23].Width,
					Height = photoReport.Photos[num23].Height,
					Format = photoReport.Photos[num23].Format
				});
			}
			textureSet.CoveragePercent = photoReport.TexelCoveragePercent.GetValueOrDefault();
		}
		else if (!flag2 && images.Count > 1)
		{
			list.Add("Several photos: colours are baked into the vertices; UV coordinates are written only when one photo is used.");
		}
		if (textureSet != null && images.Count > 1)
		{
			list.Add("Several photos: a cropped texture atlas combining them was written.");
		}
		return new PhotoBake(array, array7, num3, topVertexCount, singleImage, list)
		{
			Atlas = textureSet,
			Report = photoReport
		};
		byte M(double photo, double basec)
		{
			return (byte)Compat.Clamp(Math.Round(photo * f * alpha + basec * (1.0 - alpha)), 0.0, 255.0);
		}
	}

	private static double MedianEdge(double[] v, int[] t, int n)
	{
		List<double> list = new List<double>();
		for (int i = 0; i < Math.Min(n, 2000); i++)
		{
			int num = t[3 * i];
			int num2 = t[3 * i + 1];
			list.Add(Math.Sqrt(Math.Pow(v[3 * num] - v[3 * num2], 2.0) + Math.Pow(v[3 * num + 1] - v[3 * num2 + 1], 2.0)));
		}
		list.Sort();
		if (list.Count != 0)
		{
			return Math.Max(0.001, list[list.Count / 2]);
		}
		return 0.5;
	}
}
