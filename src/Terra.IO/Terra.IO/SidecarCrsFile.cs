using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Terra.Geodesy;

namespace Terra.IO;

/// <summary>
/// The coordinate system written beside a file that cannot state one itself (a text point cloud, an ASCII grid, an XYZ lattice): a .prj file, or the SRS of a GDAL .aux.xml (fix round AH).
/// </summary>
/// <param name="FileName">The name of the side file.</param>
/// <param name="Kind">".prj" or ".aux.xml".</param>
/// <param name="Crs">The system it names, as an id the library resolves; "" when the file cannot be read or names none the library knows.</param>
public sealed record SidecarCrsFile(string FileName, string Kind, string Crs)
{
	private const long MaxBytes = 262144L;

	public bool Readable => Crs.Length > 0;

	/// <summary>The basis text of a source that took its system from this file.</summary>
	public string Basis => Kind + " sidecar";

	/// <summary>The first side file that names a known system; else the first one that is there and does not; else null.</summary>
	public static SidecarCrsFile? Find(string dataPath)
	{
		SidecarCrsFile? bad = null;
		foreach (string path in new[] { Path.ChangeExtension(dataPath, ".prj"), dataPath + ".prj", dataPath + ".aux.xml", Path.ChangeExtension(dataPath, ".aux.xml") })
		{
			if (!File.Exists(path))
			{
				continue;
			}
			bool aux = path.EndsWith(".aux.xml", StringComparison.OrdinalIgnoreCase);
			string crs = "";
			try
			{
				if (new FileInfo(path).Length <= MaxBytes)
				{
					string text = File.ReadAllText(path);
					if (aux)
					{
						XElement? srs = XDocument.Parse(text).Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "SRS");
						if (srs == null)
						{
							// statistics only: this file says nothing about the system
							continue;
						}
						text = srs.Value;
					}
					crs = Resolve(text);
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is ArgumentException || ex is FormatException || ex is InvalidOperationException || ex is CrsException || ex is NotSupportedException)
			{
			}
			SidecarCrsFile found = new SidecarCrsFile(Path.GetFileName(path), aux ? ".aux.xml" : ".prj", crs);
			if (found.Readable)
			{
				return found;
			}
			bad ??= found;
		}
		return bad;
	}

	private static string Resolve(string text)
	{
		string crs = CrsText.ToEpsg(text);
		if (crs.Length == 0)
		{
			// ESRI files carry no authority code: the system is recognised from its projection and datum
			CrsIdentification? found = CrsIdentify.FromWkt(text.Trim());
			crs = found != null && found.Matched ? found.Crs : "";
		}
		return crs.Length > 0 && ModelCrs.TryResolve(crs) != null ? crs : "";
	}
}
