using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Terra.Core;

namespace Terra.Pipeline;

public static class Reproducibility
{
	public const string HashFileFormat = "terra-hash-1";

	public static string CanonicalHash(ModelPart part)
	{
		return GeometryFingerprint.Canonical(part.Vertices, part.Triangles);
	}

	public static string HashFilePath(string exportPath)
	{
		return exportPath + ".terrahash.json";
	}

	public static string Machine()
	{
		return $"{RuntimeInformation.OSDescription.Trim()} / {RuntimeInformation.OSArchitecture} / {RuntimeInformation.FrameworkDescription} / {Environment.ProcessorCount} logical processors";
	}

	public static HashFile MakeHashFile(PipelineResult res, ModelPart part)
	{
		return new HashFile("terra-hash-1", "SHA-256 over: ASCII tag 'TERRA-GEOM-CANON-1\\n', int64 vertex count, int64 triangle count, vertices (used only, identical coordinates welded, sorted by x then y then z; each coordinate as an IEEE-754 binary64 little-endian value with -0 folded to +0), triangles (int32 little-endian vertex numbers in the sorted vertex order, each triangle rotated to start at its smallest number keeping orientation, triangles sorted lexicographically).", part.Name, part.LayerName, part.Verification?.GeometryHash ?? Hashing.GeometryHash(part.Vertices, part.Triangles), CanonicalHash(part), part.Vertices.Length / 3, part.Triangles.Length / 3, GeometryFingerprint.JobHash(res.Job), res.Job.Plugin, RuntimeInformation.OSDescription.Trim(), RuntimeInformation.FrameworkDescription, RuntimeInformation.OSArchitecture.ToString(), res.Source.Provenance.Sha256.ToArray());
	}

	public static string WriteHashFile(string exportPath, PipelineResult res, ModelPart part)
	{
		string text = HashFilePath(exportPath);
		File.WriteAllText(text, JsonSerializer.Serialize(MakeHashFile(res, part), new JsonSerializerOptions
		{
			WriteIndented = true
		}) + "\n");
		return text;
	}

	public static HashFile? ReadHashFile(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		HashFile hashFile = JsonSerializer.Deserialize<HashFile>(File.ReadAllText(path));
		if ((object)hashFile == null || !(hashFile.Format == "terra-hash-1"))
		{
			return null;
		}
		return hashFile;
	}

	public static void StoreHashes(Job job, PipelineResult res)
	{
		job.ExpectedHashes = res.Parts.ToDictionary((ModelPart p) => p.Name, (ModelPart p) => p.Verification?.GeometryHash ?? Hashing.GeometryHash(p.Vertices, p.Triangles));
	}

	public static RebuildCompareReport RebuildAndCompare(Job job, IReadOnlyDictionary<string, string>? stored = null, string? hashFile = null, IReadOnlyDictionary<string, string>? storedCanonical = null, Progress? progress = null)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		IReadOnlyDictionary<string, string> readOnlyDictionary = stored;
		string reference;
		if (readOnlyDictionary != null)
		{
			reference = "hashes supplied by the caller";
		}
		else
		{
			Dictionary<string, string> expectedHashes = job.ExpectedHashes;
			if (expectedHashes != null && expectedHashes.Count > 0)
			{
				readOnlyDictionary = job.ExpectedHashes;
				reference = "hashes stored in the job file";
			}
			else
			{
				if (hashFile != null)
				{
					HashFile hashFile2 = ReadHashFile(hashFile);
					if ((object)hashFile2 != null)
					{
						readOnlyDictionary = new Dictionary<string, string> { [hashFile2.Part] = hashFile2.GeometryHash };
						storedCanonical = new Dictionary<string, string> { [hashFile2.Part] = hashFile2.CanonicalHash };
						reference = "hash file " + Path.GetFileName(hashFile);
						goto IL_00a0;
					}
				}
				reference = "none stored: the job was built twice and the two runs compared";
			}
		}
		goto IL_00a0;
		IL_00a0:
		List<string> list = new List<string>();
		foreach (JobSource source in job.Sources)
		{
			if (source.Sha256.Length > 0 && File.Exists(source.Path))
			{
				string text = Hashing.Sha256File(source.Path);
				if (!string.Equals(text, source.Sha256, StringComparison.OrdinalIgnoreCase))
				{
					list.Add($"{Path.GetFileName(source.Path)}: stored {source.Sha256.Substring(0, 12)}..., now {text.Substring(0, 12)}...");
				}
			}
			else if (source.Sha256.Length > 0)
			{
				list.Add(Path.GetFileName(source.Path) + ": file not found at " + source.Path);
			}
		}
		List<PartCompare> list2 = new List<PartCompare>();
		if (list.Count > 0)
		{
			return new RebuildCompareReport("SOURCES CHANGED - the stored result cannot be reproduced from the current files", Same: false, list2, list, GeometryFingerprint.JobHash(job), Machine(), job.Plugin, stopwatch.Elapsed.TotalSeconds, reference);
		}
		try
		{
			using PipelineResult pipelineResult = PipelineRunner.Run(job, progress);
			Dictionary<string, (string hash, string canon)> h1 = pipelineResult.Parts.ToDictionary((ModelPart p) => p.Name, (ModelPart p) => (hash: p.Verification?.GeometryHash ?? Hashing.GeometryHash(p.Vertices, p.Triangles), canon: CanonicalHash(p)));
			if (readOnlyDictionary != null)
			{
				foreach (ModelPart part2 in pipelineResult.Parts)
				{
					var (text2, text3) = h1[part2.Name];
					if (!readOnlyDictionary.TryGetValue(part2.Name, out var value))
					{
						list2.Add(new PartCompare(part2.Name, null, text2, null, text3, "NO-REFERENCE", "no stored hash for this part"));
						continue;
					}
					string value2;
					string text4 = ((storedCanonical != null && storedCanonical.TryGetValue(part2.Name, out value2)) ? value2 : null);
					bool flag = string.Equals(value, text2, StringComparison.OrdinalIgnoreCase);
					string detail = (flag ? "identical bytes" : ((text4 != null && text4 == text3) ? "arrays differ in vertex or triangle order but the geometry is identical (canonical hash equal)" : "geometry differs"));
					list2.Add(new PartCompare(part2.Name, value, text2, text4, text3, flag ? "SAME" : "DIFFERENT", detail));
				}
				foreach (string item3 in readOnlyDictionary.Keys.Where((string k) => !h1.ContainsKey(k)))
				{
					list2.Add(new PartCompare(item3, readOnlyDictionary[item3], "-", null, "-", "MISSING", "the stored part is not produced by this job any more"));
				}
			}
			else
			{
				using PipelineResult pipelineResult2 = PipelineRunner.Run(job, progress);
				foreach (ModelPart p2 in pipelineResult.Parts)
				{
					ModelPart modelPart = pipelineResult2.Parts.FirstOrDefault((ModelPart x) => x.Name == p2.Name);
					(string hash, string canon) tuple2 = h1[p2.Name];
					string item = tuple2.hash;
					string item2 = tuple2.canon;
					string text5 = modelPart?.Verification?.GeometryHash ?? ((modelPart == null) ? "-" : Hashing.GeometryHash(modelPart.Vertices, modelPart.Triangles));
					bool flag2 = item == text5;
					list2.Add(new PartCompare(p2.Name, text5, item, null, item2, flag2 ? "SAME" : "DIFFERENT", flag2 ? "two builds, identical bytes" : "two builds gave different geometry"));
				}
			}
		}
		catch (TerraException)
		{
			throw;
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			throw new TerraException(FormatMessages.E435(job.Sources.FirstOrDefault()?.Path ?? "", ex2.Message));
		}
		bool flag3 = list2.Count > 0 && list2.All((PartCompare p) => p.Status == "SAME") && list.Count == 0;
		return new RebuildCompareReport((list.Count > 0) ? "SOURCES CHANGED - the stored result cannot be reproduced from the current files" : ((!flag3) ? ((list2.Any((PartCompare p) => p.Status == "NO-REFERENCE") && !list2.Any(delegate(PartCompare p)
		{
			string status = p.Status;
			return (status == "DIFFERENT" || status == "MISSING") ? true : false;
		})) ? "NO REFERENCE for some parts" : "DIFFERENT - the geometry hash changed") : ((readOnlyDictionary == null) ? "SAME (two builds agree; no stored hash existed to compare with)" : "SAME - identical geometry hash")), flag3, list2, list, GeometryFingerprint.JobHash(job), Machine(), job.Plugin, stopwatch.Elapsed.TotalSeconds, reference);
	}
}
