using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO.Imaging;
using Terra.IO.Photos;

namespace Terra.IO;

public static class ImageLoader
{
	public const long MaxPixels = 100000000L;

	public static bool LooksLikeImage(ReadOnlySpan<byte> h)
	{
		return Raster.IsImage(h);
	}

	public static GeoImage Load(string path, (double xmin, double ymin, double xmax, double ymax)? bounds = null, (double xmin, double ymin, double xmax, double ymax)? fitTo = null)
	{
		return Load(path, new ImageLoadOptions
		{
			Bounds = bounds,
			FitTo = fitTo
		});
	}

	public static GeoImage Load(string path, ImageLoadOptions o)
	{
		try
		{
			return LoadCore(path, o);
		}
		catch (Exception ex) when (((ex is InvalidDataException || ex is EndOfStreamException || ex is IndexOutOfRangeException || ex is ArgumentException || ex is OverflowException || ex is InvalidOperationException || ex is NullReferenceException || ex is KeyNotFoundException || ex is FormatException || ex is NotSupportedException || ex is OutOfMemoryException) ? 1 : 0) != 0)
		{
			throw new TerraException(Messages.E102(0L, new FileInfo(path).Length, path + ": " + ex.Message));
		}
	}

	private static GeoImage LoadCore(string path, ImageLoadOptions o)
	{
		string path2 = path;
		using IRasterSource rasterSource = Raster.Open(path2);
		if (rasterSource is TiffReader { LooksLikeElevation: not false })
		{
			throw new TerraException(Messages.E110("this TIFF is an elevation grid, not a photo", path2));
		}
		int width = rasterSource.Width;
		int height = rasterSource.Height;
		List<string> list = new List<string>();
		IPixelMap pixelMap = null;
		string text = "";
		string text2 = "";
		double? georefRmsMetres = null;
		string text3 = null;
		(string? crs, string source) tuple = GeoRefSources.CrsFromSidecars(path2);
		string item = tuple.crs;
		string item2 = tuple.source;
		string text4 = o.WorldFile ?? GeoRefSources.WorldFiles(path2).FirstOrDefault();
		Affine? affine = null;
		string text5 = null;
		GeoTags tags = rasterSource.Tags;
		if (tags != null)
		{
			(Affine? a, string? crs, List<string> notes) tuple2 = GeoRefSources.FromTags(tags, width, height);
			Affine? item3 = tuple2.a;
			string item4 = tuple2.crs;
			List<string> item5 = tuple2.notes;
			affine = item3;
			text5 = item4;
			list.AddRange(item5);
		}
		Affine? affine2 = null;
		string text6 = null;
		string text7 = (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path2)) ?? ".") ? Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(path2)) ?? ".").FirstOrDefault((string f) => string.Equals(Path.GetFileName(f), Path.GetFileName(path2) + ".aux.xml", StringComparison.OrdinalIgnoreCase)) : null);
		if (text7 != null)
		{
			(text6, affine2) = GeoRefSources.ReadAux(text7);
		}
		(double, double, double, double)? bounds = o.Bounds;
		double? rmsOther;
		if (bounds.HasValue)
		{
			(double, double, double, double) valueOrDefault = bounds.GetValueOrDefault();
			if (!(valueOrDefault.Item3 > valueOrDefault.Item1) || !(valueOrDefault.Item4 > valueOrDefault.Item2))
			{
				throw new TerraException(Messages.E201(path2 + ": photo bounds are empty"));
			}
			pixelMap = Affine.FromBounds(valueOrDefault.Item1, valueOrDefault.Item2, valueOrDefault.Item3, valueOrDefault.Item4, width, height);
			text = "manual bounds";
			text2 = ((o.Crs != null) ? (PhotoCrs.Canonical(o.Crs) ?? o.ModelCrs) : o.ModelCrs);
		}
		else
		{
			IReadOnlyList<Gcp> gcps = o.Gcps;
			if (gcps != null && gcps.Count > 0)
			{
				GcpFitResult gcpFitResult = GcpFit.Fit(gcps, o.GcpModel);
				pixelMap = gcpFitResult.Map;
				georefRmsMetres = gcpFitResult.RmsGround;
				text = System.FormattableString.Invariant($"ground control points ({gcpFitResult.Model.ToString().ToLowerInvariant()} fit of {gcps.Count}, RMS {gcpFitResult.RmsGround:0.###} m)");
				text2 = ((o.Crs != null) ? (PhotoCrs.Canonical(o.Crs) ?? o.ModelCrs) : o.ModelCrs);
				rmsOther = gcpFitResult.RmsOther;
				if (rmsOther.HasValue)
				{
					double valueOrDefault2 = rmsOther.GetValueOrDefault();
					list.Add(System.FormattableString.Invariant($"the {((gcpFitResult.Model == GcpModel.Affine) ? "projective" : "affine")} model would give RMS {valueOrDefault2:0.###} m"));
				}
				if (gcpFitResult.RmsGround > 2.0 * Math.Max(1E-09, Math.Abs((gcpFitResult.Map as Affine?)?.PixelWidth ?? 1.0)))
				{
					list.Add(System.FormattableString.Invariant($"control point residuals are large (max {gcpFitResult.MaxResidual:0.###}): check the point pairs"));
				}
			}
			else if (text4 != null)
			{
				Affine affine3 = GeoRefSources.ParseWorldFile(File.ReadAllText(text4), text4);
				pixelMap = affine3;
				text = "world file " + Path.GetFileName(text4);
				text3 = Path.GetFileName(text4);
				text2 = ((o.Crs != null) ? (PhotoCrs.Canonical(o.Crs) ?? "") : (item ?? text5 ?? text6 ?? ""));
				if (affine.HasValue)
				{
					Affine valueOrDefault3 = affine.GetValueOrDefault();
					double num = (double)width / 2.0;
					double row = (double)height / 2.0;
					double col = num;
					(double x, double y) tuple4 = affine3.ToGround(col, row);
					double item6 = tuple4.x;
					double item7 = tuple4.y;
					(double x, double y) tuple5 = valueOrDefault3.ToGround(col, row);
					double item8 = tuple5.x;
					double item9 = tuple5.y;
					double num2 = Math.Sqrt((item6 - item8) * (item6 - item8) + (item7 - item9) * (item7 - item9));
					if (num2 > 0.5 * affine3.PixelWidth)
					{
						list.Add(System.FormattableString.Invariant($"the world file overrides embedded georeferencing that differs by {num2:0.###} ground units at the image centre"));
					}
				}
			}
			else if (affine.HasValue)
			{
				Affine valueOrDefault4 = affine.GetValueOrDefault();
				pixelMap = valueOrDefault4;
				text = (rasterSource.Format.StartsWith("JPEG 2000") ? "GeoJP2/GMLJP2 tags" : "GeoTIFF tags");
				text2 = ((o.Crs != null) ? (PhotoCrs.Canonical(o.Crs) ?? "") : (item ?? text5 ?? text6 ?? ""));
			}
			else if (affine2.HasValue)
			{
				Affine valueOrDefault5 = affine2.GetValueOrDefault();
				pixelMap = valueOrDefault5;
				text = "GDAL .aux.xml";
				text3 = Path.GetFileName(path2) + ".aux.xml";
				text2 = ((o.Crs != null) ? (PhotoCrs.Canonical(o.Crs) ?? "") : (text6 ?? item ?? ""));
			}
			else
			{
				(double, double, double, double) tuple6 = o.FitTo ?? throw new TerraException(new Msg("E210", Severity.Block, "This photo has no known position on the ground.", path2, "Put a world file next to it (same name, .jgw/.pgw/.wld), use a georeferenced GeoTIFF/JPEG 2000, give ground control points or corner coordinates, or tell the plug-in it is an orthophoto of the chosen area."));
				pixelMap = Affine.FromBounds(tuple6.Item1, tuple6.Item2, tuple6.Item3, tuple6.Item4, width, height);
				text = "fitted to the area (assumes a north-up orthophoto of exactly that area)";
				text2 = o.ModelCrs;
			}
		}
		if (text3 == null && item2.Length > 0 && item != null && text2 == item)
		{
			text3 = item2;
		}
		if (string.IsNullOrEmpty(text2))
		{
			bool flag = new(double, double)[2]
			{
				pixelMap.ToGround(-0.5, -0.5),
				pixelMap.ToGround((double)width - 0.5, (double)height - 0.5)
			}.All(((double x, double y) c) => Math.Abs(c.x) <= 180.0 && Math.Abs(c.y) <= 90.0) && pixelMap is Affine { PixelWidth: <0.1 } affine4 && affine4.PixelHeight < 0.1;
			text2 = (flag ? "EPSG:4326" : o.ModelCrs);
			list.Add(flag ? "no CRS declared and the coordinates are degrees: WGS 84 longitude/latitude assumed" : ("no CRS declared: " + o.ModelCrs + " assumed, the model CRS"));
		}
		IPhotoCrs photoCrs = PhotoCrs.TryGet(text2, o.ModelCrs);
		if (photoCrs == null)
		{
			throw new TerraException(new Msg("E212", Severity.Block, "The photo is georeferenced in " + text2 + ", which this build cannot convert to the model coordinate system.", path2, "Re-project the photo to the model coordinate system or WGS 84, or set Job image CRS to a supported system (WGS 84, UTM, Web Mercator, CC42-CC50)."));
		}
		IPhotoCrs photoCrs2 = ((photoCrs == PhotoCrs.Lambert93Crs || PhotoCrs.IsIdentity(photoCrs)) ? null : photoCrs);
		int num3 = 0;
		int num4 = 0;
		int num5 = width;
		int num6 = height;
		bool flag2 = false;
		bounds = o.Area;
		if (bounds.HasValue)
		{
			(double, double, double, double) valueOrDefault6 = bounds.GetValueOrDefault();
			double num7 = double.MaxValue;
			double num8 = double.MaxValue;
			double num9 = double.MinValue;
			double num10 = double.MinValue;
			for (int i = 0; i <= 8; i++)
			{
				for (int j = 0; j <= 8; j++)
				{
					if (i == 0 || j == 0 || i == 8 || j == 8)
					{
						double num11 = valueOrDefault6.Item1 + (valueOrDefault6.Item3 - valueOrDefault6.Item1) * (double)i / 8.0;
						double num12 = valueOrDefault6.Item2 + (valueOrDefault6.Item4 - valueOrDefault6.Item2) * (double)j / 8.0;
						double x;
						double y;
						if (photoCrs2 != null)
						{
							(x, y) = photoCrs2.FromLambert93(num11, num12);
						}
						else
						{
							double num13 = num12;
							y = num13;
							x = num11;
						}
						(double col, double row) tuple8 = pixelMap.ToPixel(x, y);
						double item10 = tuple8.col;
						double item11 = tuple8.row;
						num7 = Math.Min(num7, item10);
						num9 = Math.Max(num9, item10);
						num8 = Math.Min(num8, item11);
						num10 = Math.Max(num10, item11);
					}
				}
			}
			int num14 = Math.Max(1, o.MarginPixels);
			num3 = (int)Math.Max(0.0, Math.Floor(num7) - (double)num14);
			num4 = (int)Math.Max(0.0, Math.Floor(num8) - (double)num14);
			int num15 = (int)Math.Min(width, Math.Ceiling(num9) + (double)num14 + 1.0);
			int num16 = (int)Math.Min(height, Math.Ceiling(num10) + (double)num14 + 1.0);
			num5 = num15 - num3;
			num6 = num16 - num4;
			if (num5 <= 0 || num6 <= 0)
			{
				flag2 = true;
				num5 = (num6 = 0);
			}
		}
		int num17 = 1;
		if ((long)num5 * (long)num6 > o.MaxPixels && num5 > 0)
		{
			num17 = (int)Math.Ceiling(Math.Sqrt((double)num5 * (double)num6 / (double)o.MaxPixels));
		}
		int num18 = num5;
		int num19 = num6;
		IPixelMap pixelMap2 = pixelMap;
		int num20 = num3;
		int winRow = num4;
		int width2 = width;
		int height2 = height;
		byte[] array;
		if (flag2)
		{
			array = Array.Empty<byte>();
		}
		else if (num17 == 1)
		{
			if (rasterSource is TiffReader && (long)num5 * (long)num6 > 1000000)
			{
				byte[] dst = new byte[4];
				rasterSource.ReadRgba(num3, num4, 1, 1, dst);
				rasterSource.ReadRgba(num3 + num5 - 1, num4 + num6 - 1, 1, 1, dst);
			}
			array = new byte[(long)num5 * (long)num6 * 4];
			rasterSource.ReadRgba(num3, num4, num5, num6, array);
		}
		else
		{
			num18 = (num5 + num17 - 1) / num17;
			num19 = (num6 + num17 - 1) / num17;
			array = new byte[(long)num18 * (long)num19 * 4];
			int num21 = num17 * 128;
			byte[] array2 = new byte[(long)num5 * (long)Math.Min(num21, num6) * 4];
			for (int k = 0; k < num6; k += num21)
			{
				int num22 = Math.Min(num21, num6 - k);
				rasterSource.ReadRgba(num3, num4 + k, num5, num22, array2);
				for (int l = 0; l < (num22 + num17 - 1) / num17; l++)
				{
					for (int m = 0; m < num18; m++)
					{
						long num23 = 0L;
						long num24 = 0L;
						long num25 = 0L;
						long num26 = 0L;
						int num27 = 0;
						for (int n = 0; n < num17 && l * num17 + n < num22; n++)
						{
							for (int num28 = 0; num28 < num17 && m * num17 + num28 < num5; num28++)
							{
								long num29 = ((long)(l * num17 + n) * (long)num5 + m * num17 + num28) * 4;
								int num30 = array2[num29 + 3];
								num23 += array2[num29] * num30;
								num24 += array2[num29 + 1] * num30;
								num25 += array2[num29 + 2] * num30;
								num26 += num30;
								num27++;
							}
						}
						long num31 = ((long)(k / num17 + l) * (long)num18 + m) * 4;
						if (num26 > 0)
						{
							array[num31] = (byte)((num23 + num26 / 2) / num26);
							array[num31 + 1] = (byte)((num24 + num26 / 2) / num26);
							array[num31 + 2] = (byte)((num25 + num26 / 2) / num26);
						}
						array[num31 + 3] = (byte)((num26 + num27 / 2) / Math.Max(1, num27));
					}
				}
			}
			pixelMap2 = Compose(pixelMap, num17, (double)num3 + (double)(num17 - 1) / 2.0, (double)num4 + (double)(num17 - 1) / 2.0);
			num20 = 0;
			winRow = 0;
			width2 = num18;
			height2 = num19;
			list.Add(System.FormattableString.Invariant($"the photo window of {num5}x{num6} pixels was reduced by {num17} (box filter) to stay within {o.MaxPixels:N0} pixels"));
		}
		(byte, byte, byte)? noDataColor = o.NoDataColor;
		if (noDataColor.HasValue)
		{
			(byte, byte, byte) valueOrDefault7 = noDataColor.GetValueOrDefault();
			if (array.Length != 0)
			{
				for (int num32 = 0; num32 < array.Length; num32 += 4)
				{
					if (Math.Abs(array[num32] - valueOrDefault7.Item1) <= o.NoDataTolerance && Math.Abs(array[num32 + 1] - valueOrDefault7.Item2) <= o.NoDataTolerance && Math.Abs(array[num32 + 2] - valueOrDefault7.Item3) <= o.NoDataTolerance)
					{
						array[num32 + 3] = 0;
					}
				}
			}
		}
		rmsOther = rasterSource.Tags?.NoData;
		if (rmsOther.HasValue)
		{
			double valueOrDefault8 = rmsOther.GetValueOrDefault();
			if (valueOrDefault8 >= 0.0 && valueOrDefault8 <= 255.0 && array.Length != 0 && !o.NoDataColor.HasValue)
			{
				byte b = (byte)valueOrDefault8;
				bool flag3 = false;
				for (int num33 = 0; num33 < array.Length; num33 += 4)
				{
					if (array[num33] == b && array[num33 + 1] == b && array[num33 + 2] == b)
					{
						array[num33 + 3] = 0;
						flag3 = true;
					}
				}
				if (flag3)
				{
					list.Add($"pixels equal to the file's nodata value {valueOrDefault8} are treated as transparent");
				}
			}
		}
		if (rasterSource is Jp2Reader { Truncated: not false })
		{
			list.Add("the JPEG 2000 codestream is truncated: the decoded image may be incomplete");
		}
		if (pixelMap is Affine affine5)
		{
			_ = affine5.PixelWidth;
		}
		GeoImage obj = new GeoImage
		{
			Path = path2,
			Width = width2,
			Height = height2,
			Rgba = array,
			WinCol0 = ((num20 != 0 || num17 <= 1) ? num20 : 0),
			WinRow0 = winRow,
			WinWidth = num18,
			WinHeight = num19,
			Map = ((pixelMap2 is Affine) ? null : pixelMap2),
			CrsId = photoCrs.Id,
			Crs = photoCrs2,
			Georeference = text,
			GeorefRmsMetres = georefRmsMetres,
			Notes = list,
			Format = rasterSource.Format,
			SourceWidth = width,
			SourceHeight = height,
			Decimation = num17,
			AlphaThreshold = o.AlphaThreshold,
			SidecarUsed = text3,
			X0 = ((pixelMap2 is Affine affine6) ? affine6.C : 0.0),
			Y0 = ((pixelMap2 is Affine affine7) ? affine7.F : 0.0),
			Dx = ((pixelMap2 is Affine affine8) ? affine8.A : 0.0),
			Dy = ((pixelMap2 is Affine affine9) ? affine9.E : 0.0),
			Rx = ((pixelMap2 is Affine affine10) ? affine10.B : 0.0),
			Ry = ((pixelMap2 is Affine affine11) ? affine11.D : 0.0)
		};
		if (obj.Map == null && !((Affine)(object)pixelMap2).IsInvertible)
		{
			throw new TerraException(Messages.E110("singular pixel transform", path2));
		}
		return obj;
	}

	private static IPixelMap Compose(IPixelMap m, int k, double ox, double oy)
	{
		if (m is Affine affine)
		{
			return new Affine(affine.A * (double)k, affine.B * (double)k, affine.A * ox + affine.B * oy + affine.C, affine.D * (double)k, affine.E * (double)k, affine.D * ox + affine.E * oy + affine.F);
		}
		double[] parameters = ((HomographyMap)m).Parameters;
		double[,] array = new double[3, 3]
		{
			{
				parameters[0],
				parameters[1],
				parameters[2]
			},
			{
				parameters[3],
				parameters[4],
				parameters[5]
			},
			{
				parameters[6],
				parameters[7],
				1.0
			}
		};
		double[,] array2 = new double[3, 3]
		{
			{ k, 0.0, ox },
			{ 0.0, k, oy },
			{ 0.0, 0.0, 1.0 }
		};
		double[,] array3 = new double[3, 3];
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				for (int l = 0; l < 3; l++)
				{
					array3[i, j] += array[i, l] * array2[l, j];
				}
			}
		}
		double num = array3[2, 2];
		return new HomographyMap(new double[8]
		{
			array3[0, 0] / num,
			array3[0, 1] / num,
			array3[0, 2] / num,
			array3[1, 0] / num,
			array3[1, 1] / num,
			array3[1, 2] / num,
			array3[2, 0] / num,
			array3[2, 1] / num
		});
	}
}
