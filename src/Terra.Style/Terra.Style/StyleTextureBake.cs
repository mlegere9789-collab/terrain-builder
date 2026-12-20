using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Terra.Core;

namespace Terra.Style;

public static class StyleTextureBake
{
	private sealed class StylePainter : IPixelPainter
	{
		private readonly double[] _v;

		private readonly double[] _n;

		private readonly int[] _t;

		private readonly StyleOptions _o;

		private readonly ColorMode _m;

		private readonly ColorRamp _ramp;

		private readonly ColorRamp? _slope;

		private readonly double _zmin;

		private readonly bool _supported;

		private readonly string _cv;

		public StylePainter(double[] v, int[] t, double[] n, StyleOptions o, ColorMode m, ColorRamp ramp, ColorRamp? slope, double zmin, bool supported)
		{
			_v = v;
			_t = t;
			_n = n;
			_o = o;
			_m = m;
			_ramp = ramp;
			_slope = slope;
			_zmin = zmin;
			_supported = supported;
			_cv = ColorVision.Effective(o);
		}

		public bool TryColor(double x, double y, double z, int tri, out byte r, out byte g, out byte b)
		{
			r = (g = (b = 0));
			if (!_supported)
			{
				return false;
			}
			int num = _t[3 * tri];
			int num2 = _t[3 * tri + 1];
			int num3 = _t[3 * tri + 2];
			double num4 = _v[3 * num];
			double num5 = _v[3 * num + 1];
			double num6 = _v[3 * num2];
			double num7 = _v[3 * num2 + 1];
			double num8 = _v[3 * num3];
			double num9 = _v[3 * num3 + 1];
			double num10 = (num6 - num4) * (num9 - num5) - (num8 - num4) * (num7 - num5);
			if (Math.Abs(num10) < 1E-18)
			{
				return false;
			}
			double num11 = ((x - num4) * (num9 - num5) - (num8 - num4) * (y - num5)) / num10;
			double num12 = ((num6 - num4) * (y - num5) - (x - num4) * (num7 - num5)) / num10;
			double num13 = Compat.Clamp(1.0 - num11 - num12, 0.0, 1.0);
			num11 = Compat.Clamp(num11, 0.0, 1.0);
			num12 = Compat.Clamp(num12, 0.0, 1.0);
			double num14 = num13 + num11 + num12;
			double num15 = num13 / num14;
			num11 /= num14;
			num12 /= num14;
			double num16 = num15 * _n[3 * num] + num11 * _n[3 * num2] + num12 * _n[3 * num3];
			double num17 = num15 * _n[3 * num + 1] + num11 * _n[3 * num2 + 1] + num12 * _n[3 * num3 + 1];
			double num18 = num15 * _n[3 * num + 2] + num11 * _n[3 * num2 + 2] + num12 * _n[3 * num3 + 2];
			double num19 = Math.Sqrt(num16 * num16 + num17 * num17 + num18 * num18);
			if (num19 > 0.0)
			{
				num16 /= num19;
				num17 /= num19;
				num18 /= num19;
			}
			Rgb rgb = ColorVision.Apply(VertexColors.Shade(_o, _m, _ramp, _slope, z, num16, num17, num18, _zmin), _cv);
			r = rgb.R;
			g = rgb.G;
			b = rgb.B;
			return true;
		}
	}

	public static bool Supports(ColorMode mode)
	{
		if ((uint)mode <= 4u)
		{
			return true;
		}
		return false;
	}

	public static StyleBake Bake(double[] verts, int topVertexCount, int[] tris, int[] baseColors, StyleOptions style, ColorMode mode, ColorRamp ramp, double zmin, TextureOptions tex)
	{
		int i;
		for (i = 0; i < tris.Length / 3 && tris[3 * i] < topVertexCount && tris[3 * i + 1] < topVertexCount && tris[3 * i + 2] < topVertexCount; i++)
		{
		}
		if (i == 0)
		{
			throw new TerraException(Messages.E130("the terrain has no triangles to texture"));
		}
		double[] n = Derivatives.VertexNormals(verts, tris);
		StylePainter painter = new StylePainter(verts, tris, n, style, mode, ramp, SlopeStyling.RampFor(style), zmin, Supports(mode));
		TextureOptions options = new TextureOptions
		{
			Mode = PhotoMode.Replace,
			Opacity = 1.0,
			ModulateHillshade = false,
			ExportUv = true,
			TexturePixelSize = tex.TexturePixelSize,
			MaxTextureSize = tex.MaxTextureSize,
			MaxTotalPixels = tex.MaxTotalPixels,
			TextureFormat = tex.TextureFormat,
			JpegQuality = tex.JpegQuality,
			Output = TextureOutput.Atlas,
			Uncovered = UncoveredPolicy.ElevationColors,
			Padding = tex.Padding
		};
		AtlasResult atlasResult = AtlasBuilder.Build(new AtlasRequest
		{
			Verts = verts,
			TopVertexCount = topVertexCount,
			Triangles = tris,
			TopTriangleCount = i,
			BaseColors = baseColors,
			Painter = painter,
			Options = options,
			AutoPixelSize = MedianEdge(verts, tris, i) * 0.5
		});
		TextureSet set = atlasResult.Set;
		set.Mode = "StyleBake";
		set.CoveragePercent = 100.0 * atlasResult.Coverage;
		set.Sources.Add(new TextureSource
		{
			Path = "style:" + mode,
			Role = "Style",
			Georeference = "computed from the surface",
			Crs = set.Crs,
			CoveragePercent = set.CoveragePercent
		});
		double[] array = null;
		if (set.Tiles.Count == 1)
		{
			int num = verts.Length / 3;
			array = new double[num * 2];
			TextureTile textureTile = set.Tiles[0];
			for (int j = 0; j < num; j++)
			{
				var (value, value2) = textureTile.Uv(verts[3 * j], verts[3 * j + 1]);
				array[2 * j] = Compat.Clamp(value, 0.0, 1.0);
				array[2 * j + 1] = Compat.Clamp(value2, 0.0, 1.0);
			}
		}
		List<string> list = new List<string>(atlasResult.Notes);
		List<string> list2 = list;
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(50, 5);
		defaultInterpolatedStringHandler.AppendLiteral("colouring (");
		defaultInterpolatedStringHandler.AppendFormatted(mode);
		bool flag = style.HillshadeMulti;
		if (flag)
		{
			bool flag2 = (uint)(mode - 3) <= 1u;
			flag = flag2;
		}
		defaultInterpolatedStringHandler.AppendFormatted(flag ? ", multi-directional" : "");
		defaultInterpolatedStringHandler.AppendLiteral(") baked into ");
		defaultInterpolatedStringHandler.AppendFormatted(set.Tiles.Count);
		defaultInterpolatedStringHandler.AppendLiteral(" ");
		defaultInterpolatedStringHandler.AppendFormatted(set.Format.ToUpperInvariant());
		defaultInterpolatedStringHandler.AppendLiteral(" image(s) of ");
		defaultInterpolatedStringHandler.AppendFormatted(set.PixelSize, "0.###");
		defaultInterpolatedStringHandler.AppendLiteral(" m per texel");
		list2.Add(defaultInterpolatedStringHandler.ToStringAndClear() + (Supports(mode) ? "" : "; this mode keeps interpolated vertex colours"));
		List<string> notes = list;
		return new StyleBake(set, array, atlasResult, notes);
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
