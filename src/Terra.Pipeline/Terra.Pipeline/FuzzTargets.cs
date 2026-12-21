using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Terra.IO;

namespace Terra.Pipeline;

public static class FuzzTargets
{
	public const int HdrSeedDataBytes = 6724;

	/// <summary>
	/// The model system the footprint and area readers are given while they are fuzzed. No coordinate system is assumed any more, so without one these readers refuse every
	/// position at once (E201) and the fuzz would never get past that first line; a metre grid (any UTM zone will do: it is only a label here) lets valid seeds through to the real parsing.
	/// </summary>
	public const string FuzzModelCrs = "EPSG:32631";

	public static IReadOnlyList<FuzzTarget> All { get; } = new FuzzTarget[40]
	{
		new FuzzTarget("las", ".las", Points, new string[1] { ".las" }),
		new FuzzTarget("laz", ".laz", Points, new string[1] { ".laz" }),
		new FuzzTarget("copc", ".copc.laz", Points, new string[1] { ".copc.laz" }),
		new FuzzTarget("jpeg", ".jpg", Image, new string[2] { ".jpg", ".jpeg" }),
		new FuzzTarget("png", ".png", Image, new string[1] { ".png" }),
		new FuzzTarget("bmp", ".bmp", Image, new string[1] { ".bmp" }),
		new FuzzTarget("gif", ".gif", Image, new string[1] { ".gif" }),
		new FuzzTarget("tiff-photo", ".tif", Image, new string[2] { ".tif", ".tiff" }),
		new FuzzTarget("jp2", ".jp2", Image, new string[2] { ".jp2", ".j2k" }),
		new FuzzTarget("geotiff", ".tif", delegate(string p)
		{
			using GeoTiffSource s = new GeoTiffSource(p);
			ReadWindow(s);
		}, new string[1] { ".tif" }),
		new FuzzTarget("asc", ".asc", delegate(string p)
		{
			ReadWindow(new AsciiGridSource(p));
		}, new string[1] { ".asc" }),
		new FuzzTarget("xyz", ".xyz", delegate(string p)
		{
			ReadWindow(new XyzGridSource(p, new XyzOptions()));
		}, new string[3] { ".xyz", ".txt", ".csv" }),
		new FuzzTarget("shp", ".shp", delegate(string p)
		{
			AoiImport.Load(p, null, FuzzModelCrs);
		}, new string[1] { ".shp" }),
		new FuzzTarget("footprint-shp", ".shp", delegate(string p)
		{
			FootprintReader.Read(p, FuzzModelCrs);
		}, new string[1] { ".shp" }),
		new FuzzTarget("geojson", ".geojson", delegate(string p)
		{
			FootprintReader.Read(p, FuzzModelCrs);
			AoiImport.Load(p, null, FuzzModelCrs);
		}, new string[2] { ".geojson", ".json" }),
		new FuzzTarget("breaklines", ".csv", delegate(string p)
		{
			BreakLineIO.Read(p);
		}, new string[1] { ".csv" }),
		new FuzzTarget("step", ".stp", delegate(string p)
		{
			StepFormat.Read(p);
		}, new string[2] { ".stp", ".step" }),
		new FuzzTarget("iges", ".igs", delegate(string p)
		{
			IgesFormat.Read(p);
		}, new string[2] { ".igs", ".iges" }),
		new FuzzTarget("3mf", ".3mf", delegate(string p)
		{
			ThreeMfFormat.Read(p);
		}, new string[1] { ".3mf" }),
		new FuzzTarget("fbx", ".fbx", delegate(string p)
		{
			FbxFormat.Read(p);
		}, new string[1] { ".fbx" }),
		new FuzzTarget("obj", ".obj", delegate(string p)
		{
			MeshFormats.ReadObj(p);
		}, new string[1] { ".obj" }),
		new FuzzTarget("ply", ".ply", delegate(string p)
		{
			MeshFormats.ReadPly(p);
		}, new string[1] { ".ply" }),
		new FuzzTarget("stl", ".stl", delegate(string p)
		{
			MeshFormats.ReadStl(p);
		}, new string[1] { ".stl" }),
		new FuzzTarget("dxf", ".dxf", delegate(string p)
		{
			MeshFormats.ReadDxf(p);
		}, new string[1] { ".dxf" }),
		new FuzzTarget("dxf-acis", ".dxf", delegate(string p)
		{
			DxfAcis.Read(p, out DxfAcis.DxfInfo _, out SatReport _);
		}, new string[1] { ".dxf" }),
		new FuzzTarget("terrajob", ".terrajob", delegate(string p)
		{
			try
			{
				Job.FromJson(File.ReadAllText(p));
			}
			catch (JsonException ex)
			{
				throw new TerraException(Messages.E104("job file", ex.Message));
			}
		}, new string[2] { ".terrajob", ".json" }),
		new FuzzTarget("sidecar", ".json", delegate(string p)
		{
			Sidecar.Parse(File.ReadAllText(p));
		}, new string[1] { ".json" }),
		new FuzzTarget("ply-points", ".ply", delegate(string p)
		{
			Scanned(new PlyPointCloud(p));
		}, new string[1] { ".ply" }),
		new FuzzTarget("pcd", ".pcd", delegate(string p)
		{
			Scanned(new PcdPointCloud(p));
		}, new string[1] { ".pcd" }),
		new FuzzTarget("e57", ".e57", delegate(string p)
		{
			Scanned(new E57PointCloud(p));
		}, new string[1] { ".e57" }),
		new FuzzTarget("text-points", ".txt", delegate(string p)
		{
			Scanned(new TextPointCloud(p));
		}, new string[4] { ".txt", ".csv", ".pts", ".xyz" }),
		new FuzzTarget("surfer", ".grd", delegate(string p)
		{
			string p7 = p;
			Raster(() => new SurferGridSource(p7, "EPSG:2154", "EPSG:5720"));
		}, new string[1] { ".grd" }),
		new FuzzTarget("hgt", ".hgt", delegate(string p)
		{
			string p6 = p;
			Raster(() => new HgtSource(p6, new InputFormatOptions
			{
				HgtWestLon = 6.0,
				HgtSouthLat = 45.0
			}));
		}, new string[1] { ".hgt" }),
		new FuzzTarget("erdas-img", ".img", delegate(string p)
		{
			string p5 = p;
			Raster(() => new HfaSource(p5, new InputFormatOptions(), "EPSG:2154", "EPSG:5720"));
		}, new string[1] { ".img" }),
		new FuzzTarget("hdr-raster", ".hdr", HdrRaster, new string[1] { ".hdr" }),
		new FuzzTarget("lerc-tiff", ".tif", delegate(string p)
		{
			string p4 = p;
			Raster(() => new GeoTiffSource(p4));
		}, new string[1] { ".tif" }),
		new FuzzTarget("zstd-tiff", ".tif", delegate(string p)
		{
			string p3 = p;
			Raster(() => new GeoTiffSource(p3));
		}, new string[1] { ".tif" }),
		new FuzzTarget("jpeg-tiff", ".tif", delegate(string p)
		{
			string p2 = p;
			Raster(() => new GeoTiffSource(p2));
		}, new string[1] { ".tif" }),
		new FuzzTarget("lerc-blob", ".lerc", LercBlob, new string[1] { ".lerc" }),
		new FuzzTarget("zstd-frame", ".zst", ZstdFrame, new string[1] { ".zst" })
	};


	private static void ReadWindow(IElevationSource s)
	{
		GridInfo info = s.Info;
		int num = Math.Min(info.Cols, 64);
		int num2 = Math.Min(info.Rows, 64);
		if (num > 0 && num2 > 0)
		{
			float[] array = new float[num * num2];
			s.Read(new GridWindow(0, 0, num, num2), array);
			_ = s.Provenance.Sha256.Count;
		}
	}

	private static void Image(string p)
	{
		ImageLoader.Load(p, new ImageLoadOptions
		{
			FitTo = (1059000.0, 6305900.0, 1059100.0, 6306000.0),
			MaxPixels = 4000000L
		});
	}

	private static void Scanned(IPointCloudSource f)
	{
		using (f)
		{
			_ = f.Census().Total;
			f.Read(new PointQuery
			{
				MaxPoints = 20000L
			});
		}
	}

	private static void Points(string p)
	{
		Scanned(PointCloudFile.Open(p));
	}

	private static void Raster(Func<IElevationSource> open)
	{
		IElevationSource elevationSource = open();
		try
		{
			ReadWindow(elevationSource);
		}
		finally
		{
			(elevationSource as IDisposable)?.Dispose();
		}
	}

	private static void HdrRaster(string header)
	{
		string data = Path.ChangeExtension(header, ".dat");
		if (!File.Exists(data))
		{
			byte[] array = new byte[6724];
			for (int i = 0; i < 1681; i++)
			{
				BitConverter.GetBytes(100f + (float)i * 0.01f).CopyTo(array, i * 4);
			}
			File.WriteAllBytes(data, array);
		}
		Raster(() => new HdrRasterSource(data, new InputFormatOptions(), "EPSG:2154", "EPSG:5720"));
	}

	private static void LercBlob(string p)
	{
		string p2 = p;
		ReaderGuard.Run("LERC blob", p2, delegate
		{
			byte[] b = File.ReadAllBytes(p2);
			LercDecoder.ValuesPerPixel(b);
			LercDecoder.Decode(b, out LercDecoder.Header _);
		});
	}

	private static void ZstdFrame(string p)
	{
		string p2 = p;
		ReaderGuard.Run("Zstandard frame", p2, delegate
		{
			byte[] dst = new byte[1048576];
			ZstdDecoder.Decode(File.ReadAllBytes(p2), dst);
		});
	}

	public static FuzzTarget Get(string name)
	{
		string name2 = name;
		return All.FirstOrDefault((FuzzTarget t) => t.Name == name2) ?? throw new ArgumentException("unknown reader " + name2);
	}
}
