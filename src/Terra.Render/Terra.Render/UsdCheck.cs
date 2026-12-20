using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Render;

/// <summary>An independent reader of the USD text this module writes: brackets balance, prims referenced exist, mesh arrays agree with each other, material subsets cover every face once, image files exist.</summary>
public static class UsdCheck
{
	private static readonly Regex Num = new Regex(@"-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?", RegexOptions.CultureInvariant);

	private static List<string> Arr(string body, string name)
	{
		Match m = Regex.Match(body, @"\b" + Regex.Escape(name) + @"\s*=\s*\[(.*?)\]", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		return m.Success ? new List<string>(Num.Matches(m.Groups[1].Value).Cast<Match>().Select(x => x.Value)) : null;
	}

	/// <summary>Number of triple or pair entries of an array of tuples such as point3f[] points.</summary>
	private static int Tuples(string body, string name)
	{
		Match m = Regex.Match(body, @"\b" + Regex.Escape(name) + @"\s*=\s*\[(.*?)\]\s*(?:\(|\r?\n)", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (!m.Success)
		{
			return -1;
		}
		return Regex.Matches(m.Groups[1].Value, @"\(", RegexOptions.CultureInvariant).Count;
	}

	public static string CheckPackage(byte[] zip)
	{
		List<KeyValuePair<string, byte[]>> files;
		try
		{
			files = ZipStore.Read(zip, true);
		}
		catch (InvalidDataException ex)
		{
			return ex.Message;
		}
		if (files.Count == 0 || files[0].Key != "scene.usda")
		{
			return "the first file of a USDZ package must be the scene";
		}
		return Check(Encoding.UTF8.GetString(files[0].Value), files.Skip(1).Select(f => f.Key));
	}

	public static string Check(string usda, IEnumerable<string> imageFiles)
	{
		if (!usda.StartsWith("#usda 1.0", StringComparison.Ordinal))
		{
			return "the header #usda 1.0 is missing";
		}
		int depthB = 0, depthP = 0, depthK = 0;
		bool inString = false;
		bool inAsset = false;
		foreach (char c in usda)
		{
			if (c == '"' && !inAsset)
			{
				inString = !inString;
			}
			else if (c == '@' && !inString)
			{
				inAsset = !inAsset;
			}
			if (inString || inAsset)
			{
				continue;
			}
			switch (c)
			{
				case '{': depthB++; break;
				case '}': depthB--; break;
				case '(': depthP++; break;
				case ')': depthP--; break;
				case '[': depthK++; break;
				case ']': depthK--; break;
			}
			if (depthB < 0 || depthP < 0 || depthK < 0)
			{
				return "brackets do not match";
			}
		}
		if (depthB != 0 || depthP != 0 || depthK != 0 || inString || inAsset)
		{
			return "brackets or quotes are not closed";
		}
		HashSet<string> prims = new HashSet<string>(StringComparer.Ordinal);
		List<string> stack = new List<string>();
		foreach (string raw in usda.Split('\n'))
		{
			string line = raw.TrimEnd('\r');
			int indent = line.Length - line.TrimStart().Length;
			Match d = Regex.Match(line, @"^\s*def\s+(?:\w+\s+)?""([^""]+)""", RegexOptions.CultureInvariant);
			if (d.Success)
			{
				int level = indent / 4;
				while (stack.Count > level)
				{
					stack.RemoveAt(stack.Count - 1);
				}
				stack.Add(d.Groups[1].Value);
				prims.Add("/" + string.Join("/", stack));
			}
		}
		if (!prims.Contains("/World"))
		{
			return "the default prim /World is missing";
		}
		HashSet<string> images = new HashSet<string>(imageFiles ?? new string[0], StringComparer.Ordinal);
		foreach (Match a in Regex.Matches(usda, @"@([^@]+)@", RegexOptions.CultureInvariant))
		{
			string f = a.Groups[1].Value;
			if (f.StartsWith("./", StringComparison.Ordinal))
			{
				f = f.Substring(2);
			}
			if (!images.Contains(f))
			{
				return "the image " + f + " is not in the package";
			}
		}
		foreach (Match r in Regex.Matches(usda, @"(?:references\s*=|rel\s+material:binding\s*=)\s*<([^>]+)>", RegexOptions.CultureInvariant))
		{
			if (!prims.Contains(r.Groups[1].Value))
			{
				return "the prim " + r.Groups[1].Value + " is referenced but not defined";
			}
		}
		foreach (Match c in Regex.Matches(usda, @"\.connect\s*=\s*<([^>]+)>", RegexOptions.CultureInvariant))
		{
			string target = c.Groups[1].Value;
			int dot = target.LastIndexOf(".outputs:", StringComparison.Ordinal);
			if (dot < 0 || !prims.Contains(target.Substring(0, dot)))
			{
				return "the connection to " + target + " does not reach a defined shader";
			}
		}
		// meshes
		MatchCollection meshes = Regex.Matches(usda, @"def Mesh ""geo""", RegexOptions.CultureInvariant);
		int pos = 0;
		foreach (Match m in meshes)
		{
			int start = usda.IndexOf("{\n", m.Index, StringComparison.Ordinal);
			int depth = 0, end = start;
			for (int i = start; i < usda.Length; i++)
			{
				if (usda[i] == '{')
				{
					depth++;
				}
				else if (usda[i] == '}')
				{
					depth--;
					if (depth == 0)
					{
						end = i;
						break;
					}
				}
			}
			string body = usda.Substring(start, end - start);
			List<string> counts = Arr(body, "faceVertexCounts");
			List<string> idx = Arr(body, "faceVertexIndices");
			int np = Tuples(body, "points");
			int nn = Tuples(body, "normals");
			int ns = Tuples(body, "primvars:st");
			if (counts == null || idx == null || np < 0)
			{
				return "mesh " + pos.ToString(CultureInfo.InvariantCulture) + " lacks faces or points";
			}
			if (counts.Any(x => x != "3") || idx.Count != counts.Count * 3)
			{
				return "mesh " + pos.ToString(CultureInfo.InvariantCulture) + " has face counts that do not match its indices";
			}
			if (idx.Any(x => int.Parse(x, CultureInfo.InvariantCulture) >= np))
			{
				return "mesh " + pos.ToString(CultureInfo.InvariantCulture) + " has an index outside its points";
			}
			if ((nn >= 0 && nn != np) || (ns >= 0 && ns != np))
			{
				return "mesh " + pos.ToString(CultureInfo.InvariantCulture) + " has normals or texture coordinates that do not match its points";
			}
			MatchCollection subs = Regex.Matches(body, @"def GeomSubset", RegexOptions.CultureInvariant);
			if (subs.Count > 0)
			{
				int[] seen = new int[counts.Count];
				foreach (Match sm in Regex.Matches(body, @"uniform token elementType = ""face""\s*uniform token familyName = ""materialBind""\s*int\[\] indices = \[(.*?)\]", RegexOptions.Singleline | RegexOptions.CultureInvariant))
				{
					foreach (Match n in Num.Matches(sm.Groups[1].Value))
					{
						int f = int.Parse(n.Value, CultureInfo.InvariantCulture);
						if (f < 0 || f >= seen.Length)
						{
							return "a material subset names a face that does not exist";
						}
						seen[f]++;
					}
				}
				if (seen.Any(v => v != 1))
				{
					return "the material subsets of mesh " + pos.ToString(CultureInfo.InvariantCulture) + " do not cover every face exactly once";
				}
			}
			else if (!Regex.IsMatch(body, @"rel material:binding", RegexOptions.CultureInvariant))
			{
				return "mesh " + pos.ToString(CultureInfo.InvariantCulture) + " has no material";
			}
			pos++;
		}
		return null;
	}
}
