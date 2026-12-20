using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.AppControl;

namespace Terra.Install;

/// <summary>
/// The signing record of a package: for every program file this project builds, whether an Authenticode signature block is attached. It is computed from the files themselves
/// (the build script's word is never taken), written into the package as signing.json and checked again when the package is checked. "signed" means a signature block is
/// attached; whether it is valid and trusted by an App Control policy is something only the signing tool's verify step and the policy can say.
/// </summary>
public static class PackageSigning
{
	public const string EntryName = "signing.json";

	public const string Signed = "signed";

	public const string Unsigned = "unsigned";

	public sealed class Record
	{
		public string Path { get; set; } = "";

		public string Sha256 { get; set; } = "";

		public string State { get; set; } = Unsigned;
	}

	/// <summary>The records of the Terra program files among the entries (path in the package to bytes).</summary>
	public static List<Record> Inspect(IEnumerable<KeyValuePair<string, byte[]>> files)
	{
		List<Record> list = new List<Record>();
		foreach (KeyValuePair<string, byte[]> f in files.OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			if (!PeSignature.IsTerraBinary(f.Key))
			{
				continue;
			}
			list.Add(new Record { Path = f.Key, Sha256 = PackageBuilder.Sha256(f.Value), State = PeSignature.Inspect(f.Value) == SignatureState.Signed ? Signed : Unsigned });
		}
		return list;
	}

	public static string Meaning => "signed = an Authenticode signature block is attached to the file. This record does not say that the signature is valid or that a Windows App Control policy trusts it: run the signing tool's verify step (for example signtool verify /pa) and ask the policy owner. unsigned = no signature is attached, so a computer that only runs signed code will refuse the file.";

	/// <summary>Deterministic JSON (sorted, LF, fixed layout).</summary>
	public static string ToJson(IReadOnlyList<Record> records)
	{
		int signed = records.Count(r => r.State == Signed);
		StringBuilder sb = new StringBuilder();
		sb.Append("{\n");
		sb.Append("  \"format\": 1,\n");
		sb.Append("  \"meaning\": ").Append(Quote(Meaning)).Append(",\n");
		sb.Append("  \"signedCount\": ").Append(signed.ToString(CultureInfo.InvariantCulture)).Append(",\n");
		sb.Append("  \"unsignedCount\": ").Append((records.Count - signed).ToString(CultureInfo.InvariantCulture)).Append(",\n");
		sb.Append("  \"files\": [");
		for (int i = 0; i < records.Count; i++)
		{
			sb.Append(i == 0 ? "\n" : ",\n");
			sb.Append("    {\"path\": ").Append(Quote(records[i].Path)).Append(", \"sha256\": \"").Append(records[i].Sha256).Append("\", \"state\": \"").Append(records[i].State).Append("\"}");
		}
		sb.Append(records.Count == 0 ? "]\n" : "\n  ]\n");
		sb.Append("}\n");
		return sb.ToString();
	}

	/// <summary>Reads what <see cref="ToJson"/> wrote. Returns null when the text is not that format.</summary>
	public static List<Record> Parse(string json)
	{
		try
		{
			using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(json))
			{
				List<Record> list = new List<Record>();
				foreach (System.Text.Json.JsonElement e in doc.RootElement.GetProperty("files").EnumerateArray())
				{
					list.Add(new Record { Path = e.GetProperty("path").GetString() ?? "", Sha256 = e.GetProperty("sha256").GetString() ?? "", State = e.GetProperty("state").GetString() ?? "" });
				}
				return list;
			}
		}
		catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException)
		{
			return null;
		}
	}

	/// <summary>The start-up report (the one the plug-in writes) for a folder of Terrain Builder files, made from the files on disk: which carry a signature, where to look in Event Viewer, what to ask IT for. For a computer where Rhino could not load the plug-in at all.</summary>
	public static string DiagnoseFolder(string folder, bool french)
	{
		return LoadDiagnostic.Report(folder, null, LoadDiagnostic.Inspect(folder), french, DateTime.UtcNow, Terra.Core.ProductVersion.Full);
	}

	/// <summary>The sentence a person should read about a package's signing state (one language per call).</summary>
	public static string Summary(IReadOnlyList<Record> records, bool french)
	{
		int signed = records.Count(r => r.State == Signed);
		int total = records.Count;
		if (total == 0)
		{
			return french ? "aucun fichier programme de Terrain Builder trouvé" : "no Terrain Builder program file found";
		}
		if (signed == total)
		{
			return french
				? "les " + total.ToString(CultureInfo.InvariantCulture) + " fichiers programme portent une signature Authenticode (sa validité et la confiance de votre stratégie ne sont pas vérifiées ici)"
				: "all " + total.ToString(CultureInfo.InvariantCulture) + " program files carry an Authenticode signature (its validity and your policy's trust are not checked here)";
		}
		return french
			? (total - signed).ToString(CultureInfo.InvariantCulture) + " fichier(s) programme sur " + total.ToString(CultureInfo.InvariantCulture) + " ne sont pas signés : un ordinateur où App Control for Business n'autorise que du code signé les refusera (voir docs/APP_CONTROL.md)"
			: (total - signed).ToString(CultureInfo.InvariantCulture) + " of " + total.ToString(CultureInfo.InvariantCulture) + " program files are not signed: a computer where App Control for Business allows only signed code will refuse them (see docs/APP_CONTROL.md)";
	}

	private static string Quote(string s)
	{
		StringBuilder sb = new StringBuilder("\"");
		foreach (char c in s)
		{
			switch (c)
			{
			case '"': sb.Append("\\\""); break;
			case '\\': sb.Append("\\\\"); break;
			case '\n': sb.Append("\\n"); break;
			case '\r': sb.Append("\\r"); break;
			case '\t': sb.Append("\\t"); break;
			default:
				if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
				else sb.Append(c);
				break;
			}
		}
		return sb.Append('"').ToString();
	}
}
