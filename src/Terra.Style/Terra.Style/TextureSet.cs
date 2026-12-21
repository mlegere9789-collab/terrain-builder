using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Terra.Core;
using Terra.IO.Imaging;

namespace Terra.Style;

public sealed class TextureSet
{
	private sealed class MetaTile
	{
		public int index { get; set; }

		public string file { get; set; } = "";


		public int width { get; set; }

		public int height { get; set; }

		public double x0 { get; set; }

		public double y1 { get; set; }

		public double pixel_size { get; set; }

		public bool alpha { get; set; }

		public int triangles { get; set; }
	}

	private sealed class Meta
	{
		public int version { get; set; } = 1;


		public string software { get; set; } = "Terrain Builder";


		public string crs { get; set; } = "";


		public double pixel_size { get; set; }

		public string format { get; set; } = "png";


		public int jpeg_quality { get; set; }

		public string uv_convention { get; set; } = "";


		public string mode { get; set; } = "";


		public string uncovered_policy { get; set; } = "";


		public double coverage_percent { get; set; }

		public List<MetaTile> tiles { get; set; } = new List<MetaTile>();


		public List<TextureSource> sources { get; set; } = new List<TextureSource>();


		public int[] triangle_tile { get; set; } = Array.Empty<int>();

	}

	private static readonly DateTimeOffset Epoch = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

	public string Crs { get; set; } = "";


	public double PixelSize { get; set; }

	public string Format { get; set; } = "png";


	public int JpegQuality { get; set; } = 90;


	public List<TextureTile> Tiles { get; } = new List<TextureTile>();


	public int[] TriangleTile { get; set; } = Array.Empty<int>();


	public List<TextureSource> Sources { get; } = new List<TextureSource>();


	public string Mode { get; set; } = "Replace";


	public string Uncovered { get; set; } = "ElevationColors";


	public double CoveragePercent { get; set; }

	public string UvConvention => "planar: u=(x-x0)/(width*pixel), v_top=(y1-y)/(height*pixel) of the tile; v_obj=1-v_top";

	public string FileExtension
	{
		get
		{
			if (!(Format == "jpeg"))
			{
				return ".png";
			}
			return ".jpg";
		}
	}

	public byte[] TileBytes(int tile)
	{
		TextureTile textureTile = Tiles[tile];
		if (!(Format == "jpeg"))
		{
			return PngEncoder.Encode(textureTile.Rgba, textureTile.Width, textureTile.Height, textureTile.HasAlpha, new(string, string)[2]
			{
				("Software", "Terrain Builder"),
				("Comment", System.FormattableString.Invariant($"planar texture, tile {tile}, pixel {PixelSize:R} m, origin {textureTile.X0:R},{textureTile.Y1:R} {Crs}"))
			});
		}
		return JpegEncoder.Encode(textureTile.Rgba, textureTile.Width, textureTile.Height, JpegQuality);
	}

	public (double u, double v) CornerUv(int top, double x, double y, VOrigin origin = VOrigin.Bottom)
	{
		return Tiles[TriangleTile[top]].Uv(x, y, origin);
	}

	public IReadOnlyList<string> WriteTiles(string modelPath)
	{
		string path = Path.GetDirectoryName(Path.GetFullPath(modelPath)) ?? ".";
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(modelPath);
		List<string> list = new List<string>();
		for (int i = 0; i < Tiles.Count; i++)
		{
			string text = ((Tiles.Count == 1) ? (fileNameWithoutExtension + "_texture" + FileExtension) : $"{fileNameWithoutExtension}_texture_{i}{FileExtension}");
			File.WriteAllBytes(Path.Combine(path, text), TileBytes(i));
			Tiles[i].FileName = text;
			list.Add(text);
		}
		return list;
	}

	public byte[] Encode()
	{
		Meta meta = new Meta
		{
			crs = Crs,
			pixel_size = PixelSize,
			format = Format,
			jpeg_quality = JpegQuality,
			uv_convention = UvConvention,
			mode = Mode,
			uncovered_policy = Uncovered,
			coverage_percent = Math.Round(CoveragePercent, 4),
			sources = Sources,
			triangle_tile = TriangleTile
		};
		for (int i = 0; i < Tiles.Count; i++)
		{
			TextureTile textureTile = Tiles[i];
			meta.tiles.Add(new MetaTile
			{
				index = i,
				file = $"tile_{i}{FileExtension}",
				width = textureTile.Width,
				height = textureTile.Height,
				x0 = textureTile.X0,
				y1 = textureTile.Y1,
				pixel_size = textureTile.PixelSize,
				alpha = textureTile.HasAlpha,
				triangles = textureTile.TriangleCount
			});
		}
		using MemoryStream memoryStream = new MemoryStream();
		ZipArchive za = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true);
		try
		{
			Add("meta.json", JsonSerializer.SerializeToUtf8Bytes(meta, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
			for (int j = 0; j < Tiles.Count; j++)
			{
				Add(meta.tiles[j].file, TileBytes(j));
			}
		}
		finally
		{
			if (za != null)
			{
				((IDisposable)za).Dispose();
			}
		}
		return memoryStream.ToArray();
		void Add(string name, byte[] data)
		{
			ZipArchiveEntry zipArchiveEntry = za.CreateEntry(name, CompressionLevel.NoCompression);
			zipArchiveEntry.LastWriteTime = Epoch;
			using Stream stream = zipArchiveEntry.Open();
			stream.Write(data);
		}
	}

	public string EncodeBase64()
	{
		return Convert.ToBase64String(Encode());
	}

	public static TextureSet Decode(byte[] payload)
	{
		using ZipArchive zipArchive = new ZipArchive(new MemoryStream(payload), ZipArchiveMode.Read);
		Meta meta;
		using (Stream utf8Json = (zipArchive.GetEntry("meta.json") ?? throw new TerraException(Messages.E102(0L, payload.Length, "texture payload without meta.json"))).Open())
		{
			meta = JsonSerializer.Deserialize<Meta>(utf8Json) ?? throw new TerraException(Messages.E102(0L, payload.Length, "empty texture metadata"));
		}
		TextureSet textureSet = new TextureSet
		{
			Crs = meta.crs,
			PixelSize = meta.pixel_size,
			Format = meta.format,
			JpegQuality = meta.jpeg_quality,
			Mode = meta.mode,
			Uncovered = meta.uncovered_policy,
			CoveragePercent = meta.coverage_percent,
			TriangleTile = meta.triangle_tile
		};
		textureSet.Sources.AddRange(meta.sources);
		foreach (MetaTile tile in meta.tiles)
		{
			ZipArchiveEntry tileEntry = zipArchive.GetEntry(tile.file) ?? throw new TerraException(Messages.E102(0L, payload.Length, "texture payload misses " + tile.file));
			using Stream stream = tileEntry.Open();
			MemoryStream memoryStream = new MemoryStream();
			try
			{
				InflateBudget.CopyLimited(stream, memoryStream, InflateBudget.PartLimit(tileEntry.CompressedLength), "the texture tile " + tile.file);
			}
			catch (InflateLimitException ex)
			{
				throw new TerraException(Messages.E102(0L, payload.Length, ex.Message));
			}
			memoryStream.Position = 0L;
			using IRasterSource s = Raster.Open(memoryStream, tile.file);
			byte[] rgba = Raster.ReadAll(s);
			textureSet.Tiles.Add(new TextureTile
			{
				Index = tile.index,
				Width = tile.width,
				Height = tile.height,
				X0 = tile.x0,
				Y1 = tile.y1,
				PixelSize = tile.pixel_size,
				HasAlpha = tile.alpha,
				Rgba = rgba,
				TriangleCount = tile.triangles,
				FileName = tile.file
			});
		}
		return textureSet;
	}

	public static TextureSet DecodeBase64(string b64)
	{
		return Decode(Convert.FromBase64String(b64));
	}
}
