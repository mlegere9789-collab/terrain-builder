using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Terra.Core;

/// <summary>
/// The small file written next to every file the data finder downloads (name + ".provenance.json"): where it came from, under what licence,
/// with which credit and checksum. The credit of a build is read from these files, never assumed.
/// </summary>
public sealed class ProvenanceFile
{
	public const string Suffix = ".provenance.json";

	public int Schema { get; set; } = 1;

	public string Provider { get; set; } = "";

	public string Credit { get; set; } = "";

	public string Licence { get; set; } = "";

	public string LicenceUrl { get; set; } = "";

	public string Url { get; set; } = "";

	public string Sha256 { get; set; } = "";

	/// <summary>True when the provider published this checksum and it matched; false when it was only computed after the download.</summary>
	public bool ChecksumPublished { get; set; }

	public long Bytes { get; set; }

	public string DownloadedUtc { get; set; } = "";

	/// <summary>The provider record's own "checked" note when the file was fetched: when and how the endpoint, licence and credit were last compared with the provider. Empty = written from documentation, not verified.</summary>
	public string RecordChecked { get; set; } = "";

	/// <summary>True when the provider record this credit came from was compared with the provider.</summary>
	public bool CreditVerified => !string.IsNullOrWhiteSpace(RecordChecked);

	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions { WriteIndented = true, PropertyNameCaseInsensitive = true };

	public static string PathFor(string dataFile)
	{
		return dataFile + Suffix;
	}

	public void Write(string dataFile)
	{
		File.WriteAllText(PathFor(dataFile), JsonSerializer.Serialize(this, Opts) + "\n", new UTF8Encoding(false));
	}

	public static ProvenanceFile TryRead(string dataFile)
	{
		string p = PathFor(dataFile);
		try
		{
			if (!File.Exists(p))
			{
				return null;
			}
			return JsonSerializer.Deserialize<ProvenanceFile>(File.ReadAllText(p, Encoding.UTF8), Opts);
		}
		catch (JsonException)
		{
			return null;
		}
		catch (IOException)
		{
			return null;
		}
		catch (UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>
	/// The distinct credits recorded beside a set of data files, each flagged "(credit not verified)" when the provider record it came from was not
	/// fetched from the provider. Empty when nothing was recorded. Always computed from the files, never from an earlier result.
	/// </summary>
	public static List<string> CreditsFor(IEnumerable<string> dataFiles)
	{
		List<string> credits = new List<string>();
		foreach (string f in dataFiles)
		{
			ProvenanceFile pf = TryRead(f);
			if (pf != null && !string.IsNullOrWhiteSpace(pf.Credit))
			{
				string c = pf.Credit.Trim();
				if (!pf.CreditVerified)
				{
					c += " " + Terra.Core.Credit.NotVerifiedText;
				}
				if (!credits.Contains(c))
				{
					credits.Add(c);
				}
			}
		}
		return credits;
	}

	/// <summary>The credit line for a set of data files: the distinct credits recorded beside them, joined with "; "; "" when none was recorded.</summary>
	public static string CreditFor(IEnumerable<string> dataFiles)
	{
		return string.Join("; ", CreditsFor(dataFiles));
	}
}
