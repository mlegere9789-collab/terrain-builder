using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Terra.Core;
using Terra.IO.Imaging;

namespace Terra.IO;

public static class Ingest
{
	private sealed class ScaledProgress : IProgress<IngestProgress>
	{
		private readonly IProgress<IngestProgress> _outer;

		private readonly int _k;

		private readonly int _n;

		public ScaledProgress(IProgress<IngestProgress> outer, int k, int n)
		{
			_outer = outer;
			_k = k;
			_n = n;
		}

		public void Report(IngestProgress p)
		{
			_outer.Report(p with
			{
				Fraction = ((double)_k + p.Fraction) / (double)_n
			});
		}
	}

	public const long MaxTotalBytes = 68719476736L;

	public const int MaxEntries = 200000;

	public const double MaxRatio = 200.0;

	private static readonly uint[] Crc32Table = BuildCrc();

	public static string DefaultCache => Path.Combine(Path.GetTempPath(), "TerrainBuilder", "ingest");

	public static bool IsZip(string path)
	{
		try
		{
			using FileStream fileStream = File.OpenRead(path);
			byte[] array = new byte[4];
			return fileStream.Read(array, 0, 4) == 4 && array[0] == 80 && array[1] == 75 && (array[2] == 3 || array[2] == 5) && (array[3] == 4 || array[3] == 6);
		}
		catch (IOException)
		{
			return false;
		}
	}

	public static IngestResult Expand(IEnumerable<string> inputs, string? cacheRoot = null, IProgress<IngestProgress>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		return ExpandInto(inputs, cacheRoot, progress, ct, new IngestResult());
	}

	/// <summary>Expand into a result the caller holds: when the reading is cancelled the items read so far stay in it (fix round AF: <see cref="DataIntake.ExpandKeepingPartial"/>).</summary>
	internal static IngestResult ExpandInto(IEnumerable<string> inputs, string? cacheRoot, IProgress<IngestProgress>? progress, CancellationToken ct, IngestResult ingestResult)
	{
		if (cacheRoot == null)
		{
			cacheRoot = DefaultCache;
		}
		using (Cancel.Scope(ct))
		{
			List<string> list = inputs.ToList();
			int num = 0;
			foreach (string item in list)
			{
				ct.ThrowIfCancellationRequested();
				ScaledProgress progress2 = ((progress == null) ? null : new ScaledProgress(progress, num, list.Count));
				if (Directory.Exists(item))
				{
					ScanFolder(item, item, ingestResult, progress2, ct);
				}
				else if (File.Exists(item))
				{
					if (IsZip(item))
					{
						ExtractZip(item, cacheRoot, ingestResult, progress2, ct);
					}
					else
					{
						ingestResult.Items.Add(ClassifySafe(item, Path.GetDirectoryName(item) ?? "", ingestResult));
					}
				}
				else
				{
					ingestResult.Messages.Add(Messages.E101("not found: " + item));
				}
				num++;
				progress?.Report(new IngestProgress("done", Path.GetFileName(item), (double)num / (double)list.Count));
			}
			foreach (IngestItem item2 in ingestResult.Items.Where((IngestItem i) => i.Note.StartsWith("raster header (data file ")).ToList())
			{
				string df = HdrRasterSource.FindDataFile(item2.Path);
				if (df != null && !ingestResult.Items.Any((IngestItem i) => string.Equals(i.Path, df, StringComparison.OrdinalIgnoreCase)))
				{
					ingestResult.Items.Add(ClassifySafe(df, item2.Origin, ingestResult));
				}
			}
			return ingestResult;
		}
	}

	private static void ScanFolder(string root, string origin, IngestResult res, IProgress<IngestProgress>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		List<string> list = EnumerateFilesSafe(root, res).OrderBy<string, string>((string x) => x, StringComparer.Ordinal).ToList();
		int num = 0;
		// how many files there are, as soon as the folder is listed: the wizard shows "Reading 11 files..." (FixZ)
		progress?.Report(new IngestProgress("found", list.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), 0.0));
		foreach (string item in list)
		{
			ct.ThrowIfCancellationRequested();
			progress?.Report(new IngestProgress("reading", Path.GetFileName(item), (double)num / (double)Math.Max(1, list.Count)));
			res.Items.Add(ClassifySafe(item, origin, res));
			num++;
		}
	}

	/// <summary>
	/// <see cref="Classify"/> that never throws for one bad file (FixZ): a file that is locked, unreadable, truncated or of a shape the readers did not expect becomes an item of kind Other whose note says why, instead of
	/// making the whole folder fail with one message. Only a cancellation passes through.
	/// </summary>
	/// <summary>All the files under a folder; a sub-folder that cannot be opened (no permission, a broken link) does not stop the scan: it becomes an item of kind Other that says so.</summary>
	internal static List<string> EnumerateFilesSafe(string root, IngestResult res)
	{
		List<string> files = new List<string>();
		Stack<string> pending = new Stack<string>();
		pending.Push(root);
		while (pending.Count > 0)
		{
			string dir = pending.Pop();
			try
			{
				files.AddRange(Directory.EnumerateFiles(dir));
				foreach (string sub in Directory.EnumerateDirectories(dir))
				{
					pending.Push(sub);
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				res.Items.Add(new IngestItem(dir, InputKind.Other, "folder that cannot be opened" + CodeText(ex) + ": " + PlainReason.Of(ex), root, 0L));
			}
		}
		return files;
	}

	/// <summary>" (locked)" for an exception whose cause has its own message and next step, "" otherwise.</summary>
	private static string CodeText(Exception ex)
	{
		string code = PlainReason.CodeOf(ex);
		return code.Length > 0 ? " (" + code + ")" : "";
	}

	public static IngestItem ClassifySafe(string path, string origin, IngestResult? res = null)
	{
		try
		{
			return Classify(path, origin, res);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			long length = 0L;
			try
			{
				length = new FileInfo(path).Length;
			}
			catch (Exception ex2) when (ex2 is IOException || ex2 is UnauthorizedAccessException || ex2 is NotSupportedException || ex2 is ArgumentException)
			{
			}
			string why = ex is TerraException te ? te.Msg.Text : PlainReason.Of(ex);
			return new IngestItem(path, InputKind.Other, "file that cannot be read" + (ex is TerraException ? "" : CodeText(ex)) + ": " + why, origin, length);
		}
	}

	public static IngestItem Classify(string path, string origin, IngestResult? res = null)
	{
		long length = new FileInfo(path).Length;
		if (length == 0L)
		{
			return new IngestItem(path, InputKind.Other, "file that cannot be read (empty): the file has 0 bytes", origin, 0L);
		}
		byte[] array = new byte[512];
		int num;
		using (FileStream fileStream = File.OpenRead(path))
		{
			num = fileStream.Read(array, 0, array.Length);
		}
		Span<byte> span = array.AsSpan(0, num);
		FileKind fileKind = FileDetect.Detect(span, path);
		IngestItem? jp2Item = Jp2Ingest.TryClassify(path, origin, length, span, fileKind);
		if (jp2Item != null)
		{
			return jp2Item;
		}
		string text = Path.GetExtension(path).ToLowerInvariant();
		bool flag;
		if ((uint)(fileKind - 1) <= 3u)
		{
			try
			{
				using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
				RasterHeader item = GeoTiffSource.ParseHeader(fs, allowRgb: true).Item1;
				int samplesPerPixel = item.SamplesPerPixel;
				flag = (uint)(samplesPerPixel - 3) <= 1u;
				if (!flag || item.Bits != 8 || item.SampleFormat != 1 || (item.BandNames != null && item.BandNames.Any((string n) => Regex.IsMatch(n, "elev|height|dem|dtm|dsm", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))))
				{
					return new IngestItem(path, InputKind.Elevation, item.HasGeoref ? ($"{item.Width} x {item.Height} {item.Bits}-bit {((item.SamplesPerPixel == 1) ? "grid" : (item.SamplesPerPixel + "-band raster (Input.Band chooses the elevation band)"))}" + ((item.Affine != null) ? ", rotated (re-gridded north-up)" : "")) : "elevation grid WITHOUT georeference", origin, length);
				}
				return new IngestItem(path, InputKind.Photo, $"{item.Width} x {item.Height} RGB TIFF" + (item.HasGeoref ? " (georeferenced)" : ""), origin, length);
			}
			catch (TerraException ex)
			{
				return new IngestItem(path, InputKind.Other, "TIFF that cannot be used: " + ex.Msg.Text, origin, length);
			}
		}
		switch (fileKind)
		{
		case FileKind.EsriAscii:
			return new IngestItem(path, InputKind.Elevation, "Esri ASCII grid", origin, length);
		case FileKind.Xyz:
			return new IngestItem(path, InputKind.Elevation, "XYZ text lattice", origin, length);
		case FileKind.Las:
			return ClassifyPointCloud(path, origin, length);
		case FileKind.XyzPoints:
		case FileKind.Ply:
		case FileKind.Pcd:
		case FileKind.E57:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return ClassifyOtherPointCloud(path, fileKind, origin, length);
		}
		if ((uint)(fileKind - 12) <= 3u)
		{
			return new IngestItem(path, InputKind.Elevation, RasterOpener.Describe(path, fileKind), origin, length);
		}
		if (num >= 25 && Encoding.ASCII.GetString(array, 0, 25) == "ERDAS_IMG_EXTERNAL_RASTER")
		{
			return new IngestItem(path, InputKind.WorldFile, "Erdas spill data (read through the .img that references it)", origin, length);
		}
		if (fileKind == FileKind.HdrHeader)
		{
			string text2 = HdrRasterSource.FindDataFile(path);
			return new IngestItem(path, InputKind.WorldFile, "raster header (" + ((text2 != null) ? ("data file " + Path.GetFileName(text2)) : "no data file found beside it") + ")", origin, length);
		}
		if (ImageLoader.LooksLikeImage(span))
		{
			string text3 = Raster.Detect(span);
			flag = ((text3 == "jp2" || text3 == "j2k") ? true : false);
			return new IngestItem(path, InputKind.Photo, (flag ? "JPEG 2000 image" : "image") + (WorldFile.Candidates(path).Any() ? " with world file" : " (no world file)"), origin, length);
		}
		FileSniff.Answer sniffed = FileSniff.Of(path, span);
		if (sniffed != null)
		{
			return new IngestItem(path, sniffed.Kind, sniffed.Note, origin, length, sniffed.Info);
		}
		if (text == ".json" || (num > 0 && array[0] == 123))
		{
			return new IngestItem(path, InputKind.Sidecar, "JSON sidecar", origin, length);
		}
		if (text != null)
		{
			int samplesPerPixel = text.Length;
			if (samplesPerPixel != 4)
			{
				if (samplesPerPixel == 5)
				{
					char c = text[1];
					if ((uint)c <= 103u)
					{
						if (c != 'b')
						{
							if (c == 'g' && text == ".gifw")
							{
								goto IL_0596;
							}
						}
						else if (text == ".bmpw")
						{
							goto IL_0596;
						}
					}
					else if (c != 'j')
					{
						if (c != 'p')
						{
							if (c == 't' && text == ".tifw")
							{
								goto IL_0596;
							}
						}
						else if (text == ".pngw")
						{
							goto IL_0596;
						}
					}
					else if (text == ".jpgw" || text == ".jp2w")
					{
						goto IL_0596;
					}
				}
			}
			else
			{
				char c = text[1];
				if ((uint)c <= 106u)
				{
					if (c != 'b')
					{
						if (c != 'g')
						{
							if (c == 'j' && (text == ".jgw" || text == ".j2w"))
							{
								goto IL_0596;
							}
						}
						else if (text == ".gfw")
						{
							goto IL_0596;
						}
					}
					else if (text == ".bpw")
					{
						goto IL_0596;
					}
				}
				else if (c != 'p')
				{
					if (c != 't')
					{
						if (c == 'w' && text == ".wld")
						{
							goto IL_0596;
						}
					}
					else if (text == ".tfw")
					{
						goto IL_0596;
					}
				}
				else if (text == ".pgw")
				{
					goto IL_0596;
				}
			}
		}
		flag = false;
		goto IL_059e;
		IL_0596:
		flag = true;
		goto IL_059e;
		IL_059e:
		if (flag)
		{
			return new IngestItem(path, InputKind.WorldFile, "world file", origin, length);
		}
		if (text == ".prj" || path.EndsWith(".aux.xml", StringComparison.OrdinalIgnoreCase))
		{
			return new IngestItem(path, InputKind.WorldFile, "coordinate system / georeference sidecar", origin, length);
		}
		return new IngestItem(path, InputKind.Other, "not recognised", origin, length);
	}

	private static IngestItem ClassifyPointCloud(string path, string origin, long len)
	{
		try
		{
			using PointCloudFile pointCloudFile = PointCloudFile.Open(path);
			LasHeader header = pointCloudFile.Header;
			pointCloudFile.MeasureBoundsIfSuspect();
			string value = (pointCloudFile.IsCopc ? "COPC" : (pointCloudFile.IsCompressed ? "LAZ" : "LAS"));
			return new IngestItem(path, InputKind.PointCloud, System.FormattableString.Invariant($"{value} {header.VersionMajor}.{header.VersionMinor} point cloud, format {header.PointFormat}, {header.PointCount:N0} points, extent {pointCloudFile.Bounds.MinX:F0},{pointCloudFile.Bounds.MinY:F0} to {pointCloudFile.Bounds.MaxX:F0},{pointCloudFile.Bounds.MaxY:F0}"), origin, len);
		}
		catch (TerraException ex) when (len < 227L)
		{
			return new IngestItem(path, InputKind.PointCloud, $"LAS/LAZ point cloud that cannot be read (cut): the file is only {len} bytes, shorter than the header of a LAS file", origin, len);
		}
		catch (TerraException ex)
		{
			return new IngestItem(path, InputKind.PointCloud, $"LAS/LAZ point cloud that cannot be read: {ex.Msg.Text} ({ex.Msg.Evidence})", origin, len);
		}
	}

	private static IngestItem ClassifyOtherPointCloud(string path, FileKind kind, string origin, long len)
	{
		try
		{
			using IPointCloudSource pointCloudSource = PointCloudReaders.Open(path, new InputFormatOptions());
			PointBounds bounds = pointCloudSource.Bounds;
			return new IngestItem(path, InputKind.PointCloud, System.FormattableString.Invariant($"{pointCloudSource.FormatName}, {pointCloudSource.PointCount:N0} points, extent {bounds.MinX:F0},{bounds.MinY:F0} to {bounds.MaxX:F0},{bounds.MaxY:F0}{(pointCloudSource.HasClassification ? ", classified" : ", no classification")}"), origin, len);
		}
		catch (TerraException ex)
		{
			return new IngestItem(path, InputKind.PointCloud, $"{kind} point cloud that cannot be read: {ex.Msg.Text} ({ex.Msg.Evidence})", origin, len);
		}
	}

	public static void ExtractZip(string zipPath, string cacheRoot, IngestResult res, IProgress<IngestProgress>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		IProgress<IngestProgress> progress2 = progress;
		using (Cancel.Scope(ct))
		{
			string zipName = Path.GetFileName(zipPath);
			progress2?.Report(new IngestProgress("hashing the archive", zipName, 0.0));
			string text = Hashing.Sha256File(zipPath, delegate(double f)
			{
				progress2?.Report(new IngestProgress("hashing the archive", zipName, 0.2 * f));
			});
			string text2 = Path.Combine(cacheRoot, text.Substring(0, 16));
			string path = Path.Combine(text2, ".complete");
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			long num6 = 0L;
			long num7 = 0L;
			long length = new FileInfo(zipPath).Length;
			ZipArchive zipArchive;
			try
			{
				zipArchive = ZipFile.OpenRead(zipPath);
			}
			catch (Exception ex) when (((ex is InvalidDataException || ex is IOException || ex is NotSupportedException) ? 1 : 0) != 0)
			{
				res.Messages.Add(Messages.E102(0L, length, zipPath + ": not a readable ZIP (" + ex.Message + ")"));
				return;
			}
			using (zipArchive)
			{
				if (zipArchive.Entries.Count > 200000)
				{
					res.Messages.Add(new Msg("E220", Severity.Block, System.FormattableString.Invariant($"The archive has {zipArchive.Entries.Count:N0} entries (limit {200000:N0})."), zipPath, "Use a smaller archive."));
					return;
				}
				long num8 = zipArchive.Entries.Sum((ZipArchiveEntry e) => e.Length);
				if (num8 > 68719476736L)
				{
					res.Messages.Add(new Msg("E221", Severity.Block, System.FormattableString.Invariant($"The archive would expand to {(double)num8 / 1000000000.0:F1} GB (limit {68.719476736:F0} GB)."), zipPath, "Extract only the tiles you need."));
					return;
				}
				bool flag = File.Exists(path);
				Directory.CreateDirectory(text2);
				string value = Path.GetFullPath(text2) + Path.DirectorySeparatorChar;
				long num9 = 0L;
				long num10 = Math.Max(1L, num8);
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					ct.ThrowIfCancellationRequested();
					progress2?.Report(new IngestProgress("extracting", entry.FullName, 0.2 + 0.8 * (double)num9 / (double)num10));
					num9 += entry.Length;
					if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
					{
						num2++;
						continue;
					}
					num++;
					string fullPath = Path.GetFullPath(Path.Combine(text2, entry.FullName.Replace('\\', '/')));
					if (!fullPath.StartsWith(value, StringComparison.Ordinal) || Path.IsPathRooted(entry.FullName) || entry.FullName.Split('/', '\\').Contains(".."))
					{
						num3++;
						res.Messages.Add(new Msg("E222", Severity.Block, "An archive entry tries to write outside the extraction folder and was skipped.", entry.FullName, "Do not trust this archive."));
						continue;
					}
					if (entry.Length > 104857600 && entry.CompressedLength > 0 && (double)entry.Length / (double)entry.CompressedLength > 200.0)
					{
						num3++;
						res.Messages.Add(new Msg("E223", Severity.Block, "An archive entry has an absurd compression ratio (possible zip bomb) and was skipped.", System.FormattableString.Invariant($"{entry.FullName}: {(double)entry.Length / 1000000.0:F0} MB from {(double)entry.CompressedLength / 1000.0:F0} KB"), "Do not trust this archive."));
						continue;
					}
					bool flag2;
					switch (Path.GetExtension(entry.FullName).ToLowerInvariant())
					{
					case ".zip":
					case ".7z":
					case ".rar":
					case ".gz":
					case ".tar":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					if (flag2)
					{
						num5++;
						res.Messages.Add(new Msg("W320", Severity.Warn, "A nested archive was not opened.", entry.FullName, "Extract it yourself and add the result."));
						continue;
					}
					num6 += entry.Length;
					Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
					if (!flag || !File.Exists(fullPath) || new FileInfo(fullPath).Length != entry.Length)
					{
						bool flag3;
						long written;
						uint crc;
						using (Stream src = entry.Open())
						{
							using FileStream dst = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
							flag3 = !CopyBounded(src, dst, entry.Length, 68719476736L - num7, out written, out crc);
						}
						if (flag3)
						{
							try
							{
								File.Delete(fullPath);
							}
							catch (IOException)
							{
							}
							num4++;
							res.Messages.Add(Messages.E102(entry.Length, written, entry.FullName + ": the data expands beyond the length the archive directory declares (possible zip bomb)"));
							continue;
						}
						if (written != entry.Length || crc != Compat.ZipEntryCrc32(entry, zipPath))
						{
							num4++;
							res.Messages.Add(Messages.E102(entry.Length, written, entry.FullName + ": size or CRC-32 does not match the archive directory"));
							try
							{
								File.Delete(fullPath);
							}
							catch (IOException)
							{
							}
							continue;
						}
					}
					num7 += entry.Length;
					IngestItem ingestItem = ClassifySafe(fullPath, zipPath, res);
					res.Items.Add(ingestItem with
					{
						Note = ingestItem.Note
					});
				}
				if (num3 == 0 && num4 == 0)
				{
					File.WriteAllText(path, text);
				}
			}
			res.Zips.Add(new ZipReport(zipPath, text, length, num6, num, num2, num3, num4, num5, text2));
		}
	}

	internal static bool CopyBounded(Stream src, Stream dst, long declared, long budget, out long written, out uint crc)
	{
		uint num = uint.MaxValue;
		written = 0L;
		byte[] array = new byte[65536];
		bool result = true;
		int num2;
		while ((num2 = src.Read(array, 0, array.Length)) > 0)
		{
			Cancel.Poll();
			if (written + num2 > declared || written + num2 > budget)
			{
				result = false;
				num2 = (int)Math.Max(0L, Math.Min(declared, budget) - written);
				if (num2 > 0)
				{
					for (int i = 0; i < num2; i++)
					{
						num = Crc32Table[(num ^ array[i]) & 0xFF] ^ (num >> 8);
					}
					dst.Write(array, 0, num2);
					written += num2;
				}
				break;
			}
			written += num2;
			for (int j = 0; j < num2; j++)
			{
				num = Crc32Table[(num ^ array[j]) & 0xFF] ^ (num >> 8);
			}
			dst.Write(array, 0, num2);
		}
		crc = num ^ 0xFFFFFFFFu;
		return result;
	}

	private static uint[] BuildCrc()
	{
		uint[] array = new uint[256];
		for (uint num = 0u; num < 256; num++)
		{
			uint num2 = num;
			for (int i = 0; i < 8; i++)
			{
				num2 = (((num2 & (true ? 1u : 0u)) != 0) ? (0xEDB88320u ^ (num2 >> 1)) : (num2 >> 1));
			}
			array[num] = num2;
		}
		return array;
	}

	public static List<(string Status, string Name, string Evidence)> Inventory(IngestResult r)
	{
		IngestResult r2 = r;
		List<(string, string, string)> list = new List<(string, string, string)>();
		foreach (ZipReport zip in r2.Zips)
		{
			list.Add(((zip.Unsafe + zip.Corrupt == 0) ? "PASS" : "BLOCK", "Archive " + Path.GetFileName(zip.Path), Bi.T(System.FormattableString.Invariant($"{zip.Entries:N0} files in {zip.Directories:N0} folders, {(double)zip.CompressedBytes / 1000000.0:F1} MB compressed, {(double)zip.UncompressedBytes / 1000000.0:F1} MB expanded; unsafe entries {zip.Unsafe}, corrupt entries {zip.Corrupt}, nested archives {zip.NestedArchives}; SHA-256 {zip.Sha256.Substring(0, 16)}..."), Terra.Core.FrFormat.Invariant($"{zip.Entries:N0} fichiers dans {zip.Directories:N0} dossiers, {(double)zip.CompressedBytes / 1000000.0:F1} Mo compressés, {(double)zip.UncompressedBytes / 1000000.0:F1} Mo décompressés ; entrées dangereuses {zip.Unsafe}, entrées corrompues {zip.Corrupt}, archives imbriquées {zip.NestedArchives} ; SHA-256 {zip.Sha256.Substring(0, 16)}..."))));
		}
		Dictionary<InputKind, int> by = (from i in r2.Items
			group i by i.Kind).ToDictionary((IGrouping<InputKind, IngestItem> g) => g.Key, (IGrouping<InputKind, IngestItem> g) => g.Count());
		list.Add(("INFO", "Package contents", Bi.T($"elevation grids {C(InputKind.Elevation)}, photos {C(InputKind.Photo)}, JSON sidecars {C(InputKind.Sidecar)}, world files {C(InputKind.WorldFile)}, point clouds {C(InputKind.PointCloud)}, unrecognised {C(InputKind.Other)}", Terra.Core.FrFormat.Invariant($"grilles d'altitude {C(InputKind.Elevation)}, photos {C(InputKind.Photo)}, fichiers annexes JSON {C(InputKind.Sidecar)}, fichiers de géoréférencement {C(InputKind.WorldFile)}, nuages de points {C(InputKind.PointCloud)}, non reconnus {C(InputKind.Other)}"))));
		List<IGrouping<string, IngestItem>> source = (from i in r2.Items
			group i by Path.GetDirectoryName(i.Path) ?? "").ToList();
		int num = source.Count((IGrouping<string, IngestItem> g) => g.Count((IngestItem i) => i.Kind == InputKind.Elevation) == 1 && g.Count((IngestItem i) => i.Kind == InputKind.Sidecar) == 1 && g.Count() == 2);
		if (r2.Elevation.Any())
		{
			list.Add(((num == source.Count((IGrouping<string, IngestItem> g) => g.Any((IngestItem i) => i.Kind == InputKind.Elevation))) ? "PASS" : "INFO", "Layout", Bi.T($"{source.Count((IGrouping<string, IngestItem> g) => g.Any((IngestItem i) => i.Kind == InputKind.Elevation))} folders hold elevation data; {num} hold exactly one data file and one JSON sidecar", Terra.Core.FrFormat.Invariant($"{source.Count((IGrouping<string, IngestItem> g) => g.Any((IngestItem i) => i.Kind == InputKind.Elevation))} dossiers contiennent des altitudes ; {num} contiennent exactement un fichier de données et un fichier annexe JSON"))));
		}
		List<IngestItem> list2 = r2.Items.Where((IngestItem i) => i.Kind == InputKind.Other).ToList();
		if (list2.Count > 0)
		{
			list.Add(("WARN", "Files that will not be used", string.Join("; ", from s in list2.Take(8)
				select Path.GetFileName(s.Path) + ": " + s.Note) + ((list2.Count > 8) ? Bi.T($"; and {list2.Count - 8} more", Terra.Core.FrFormat.Invariant($" ; et {list2.Count - 8} autres")) : "")));
		}
		List<IngestItem> list3 = r2.Elevation.Where((IngestItem e) => !r2.Items.Any((IngestItem i) => i.Kind == InputKind.Sidecar && Path.GetDirectoryName(i.Path) == Path.GetDirectoryName(e.Path))).ToList();
		if (list3.Count > 0 && r2.Items.Any((IngestItem i) => i.Kind == InputKind.Sidecar))
		{
			list.Add(("WARN", "Elevation grids without a sidecar", string.Join(", ", from s in list3.Take(6)
				select Path.GetFileName(s.Path))));
		}
		List<string> list4 = (from e in r2.Elevation
			group e by Path.GetFileName(e.Path) into g
			where g.Count() > 1
			select g.Key).ToList();
		if (list4.Count > 0)
		{
			list.Add(("WARN", "Duplicate file names", string.Join(", ", list4)));
		}
		List<IngestItem> list5 = r2.Photos.Where((IngestItem p) => p.Note.Contains("no world file")).ToList();
		if (list5.Count > 0)
		{
			list.Add(("WARN", "Photos without a known position", $"{list5.Count} photo(s) have no world file: give their corner coordinates, or mark them as orthophotos of the chosen area"));
		}
		if (!r2.Elevation.Any() && !r2.Items.Any((IngestItem i) => i.Kind == InputKind.PointCloud))
		{
			list.Add(("BLOCK", "No elevation data", "nothing in the package is an elevation grid the plug-in can read"));
		}
		foreach (Msg message in r2.Messages)
		{
			list.Add(((message.Severity == Severity.Block) ? "BLOCK" : "WARN", message.Code + " " + message.Text, message.Evidence));
		}
		return list;
		string C(InputKind k)
		{
			if (!by.TryGetValue(k, out var value))
			{
				return "0";
			}
			return value.ToString();
		}
	}
}
