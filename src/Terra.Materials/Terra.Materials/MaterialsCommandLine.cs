using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.Materials;

/// <summary>
/// The `terra materials` command line: list, search, bake and export materials, bake skies, and test requests in words.
/// Kept in the library (not in the CLI project) so it can be tested; the CLI only forwards its arguments.
/// </summary>
public static class MaterialsCommandLine
{
	public const string Usage = "terra materials list [--lang fr|en] [--category Roof] [--search words]\n" + "terra materials bake <id> (<folder> | --out folder) [--size 256|512|1024|2048] [--seed n] [--tint #RRGGBB] [--tint-strength 0..1] [--relief 0..3] [--shine -0.5..0.5]\n" + "terra materials ask \"<request>\" [--lang fr|en]\n" + "terra materials skies [--lang fr|en]\n" + "terra materials sky <id> (<file.hdr> | --out file.hdr) [--width 2048] [--exposure 1] [--preview file.png]";

	private static string Opt(IList<string> a, string name, string fallback)
	{
		int i = a.IndexOf(name);
		return i < 0 || i + 1 >= a.Count ? fallback : a[i + 1];
	}

	/// <summary>
	/// The folder or file an output goes to: <c>--out</c> when it is given, otherwise the positional argument at <paramref name="index"/>. A positional value that begins with two hyphens is an option that was
	/// put in the place of a name; it is refused instead of becoming a folder called "--out" (fix round U, QC-7 m-9).
	/// </summary>
	internal static string OutputArg(IList<string> a, int index, string verb)
	{
		int i = a.IndexOf("--out");
		if (i >= 0 && i + 1 < a.Count && !a[i + 1].StartsWith("--", StringComparison.Ordinal))
		{
			return a[i + 1];
		}
		if (index < a.Count && !a[index].StartsWith("--", StringComparison.Ordinal))
		{
			return a[index];
		}
		if (index < a.Count)
		{
			throw new TerraException(CliUsageMessages.E1281(a[index], "materials " + verb));
		}
		throw new ArgumentException("Usage: terra materials " + verb + " <id> " + (verb == "bake" ? "<folder>" : "<file.hdr>"));
	}

	private static double D(string s, string name)
	{
		double v;
		if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || !Mx.Finite(v))
		{
			throw new ArgumentException("The value of " + name + " is not a number: " + s);
		}
		return v;
	}

	public static int Run(string[] args, TextWriter output, TextWriter error)
	{
		List<string> a = args.ToList();
		if (a.Count > 0 && a[0] == "materials")
		{
			a.RemoveAt(0);
		}
		string cmd = a.Count > 0 ? a[0] : "";
		bool french = Opt(a, "--lang", "en") == "fr";
		try
		{
			switch (cmd)
			{
			case "list":
				return List(a, output, french);
			case "bake":
				return Bake(a, output);
			case "ask":
				return Ask(a, output, french);
			case "skies":
				foreach (SkySpec s in SkyLibrary.All)
				{
					output.WriteLine(s.Id + "\t" + s.Name(french) + "\tsun " + Mx.Inv(s.SunElevationDeg, "0.#") + " deg\tclouds " + Mx.Inv(s.CloudCover * 100.0, "0") + " %");
				}
				return 0;
			case "sky":
				return Sky(a, output);
			default:
				error.WriteLine(Usage);
				return 2;
			}
		}
		catch (ArgumentException ex)
		{
			error.WriteLine(ex.Message);
			return 2;
		}
	}

	private static int List(List<string> a, TextWriter o, bool fr)
	{
		MaterialCategory? cat = null;
		string c = Opt(a, "--category", "");
		if (c.Length > 0)
		{
			MaterialCategory parsed;
			if (!Enum.TryParse(c, true, out parsed))
			{
				throw new ArgumentException("Unknown category " + c + "; use " + string.Join(", ", MaterialPicker.Categories));
			}
			cat = parsed;
		}
		foreach (PbrMaterial m in MaterialPicker.Visible(cat, Opt(a, "--search", ""), fr))
		{
			o.WriteLine(m.Id + "\t" + m.Name(fr) + "\t" + m.Category + "\t" + Mx.Inv(m.TileWidthM, "0.##") + " x " + Mx.Inv(m.TileHeightM, "0.##") + " m");
		}
		return 0;
	}

	private static int Bake(List<string> a, TextWriter o)
	{
		if (a.Count < 2)
		{
			throw new ArgumentException("Usage: terra materials bake <id> <folder>");
		}
		string folder = OutputArg(a, 2, "bake");
		PbrMaterial m = MaterialLibrary.Find(a[1]);
		if (m == null)
		{
			throw new TerraException(MaterialMessages.E1300(a[1], string.Join(", ", MaterialSearch.Search(a[1], 3).Select(h => h.Material.Id))));
		}
		MaterialStyle st = new MaterialStyle
		{
			Size = (int)D(Opt(a, "--size", "1024"), "--size"),
			Seed = (int)D(Opt(a, "--seed", "1"), "--seed"),
			Tint = Opt(a, "--tint", ""),
			TintStrength = D(Opt(a, "--tint-strength", "0.5"), "--tint-strength"),
			Relief = D(Opt(a, "--relief", "1"), "--relief"),
			RoughnessShift = D(Opt(a, "--shine", "0"), "--shine")
		};
		if (st.Tint.Length > 0)
		{
			Rgb ignored;
			if (!Rgb.TryParse(st.Tint, out ignored))
			{
				throw new ArgumentException("The tint must be #RRGGBB: " + st.Tint);
			}
		}
		BakedMaterial b = TextureBaker.Bake(m, st);
		foreach (string f in PbrPack.Write(b, folder))
		{
			o.WriteLine(f);
		}
		o.WriteLine("fingerprint " + b.Fingerprint());
		return 0;
	}

	private static int Ask(List<string> a, TextWriter o, bool fr)
	{
		if (a.Count < 2)
		{
			throw new ArgumentException("Usage: terra materials ask \"<request>\"");
		}
		MaterialIntent it = MaterialNl.Parse(a[1], fr);
		o.WriteLine("operation " + it.Op);
		o.WriteLine("confidence " + Mx.Inv(it.Confidence, "0.00"));
		o.WriteLine("scope " + it.Scope);
		o.WriteLine("material " + (it.MaterialId ?? ""));
		o.WriteLine("sky " + (it.SkyId ?? ""));
		o.WriteLine("tint " + (it.Tint ?? ""));
		o.WriteLine("scale " + Mx.Inv(it.ScaleFactor));
		o.WriteLine("rotation " + Mx.Inv(it.RotationDeg));
		o.WriteLine("shine " + Mx.Inv(it.RoughnessShift));
		o.WriteLine("relief " + (it.ReliefOff ? "off" : Mx.Inv(it.ReliefFactor)));
		o.WriteLine("candidates " + string.Join(",", it.Candidates));
		if (it.Question.Length > 0)
		{
			o.WriteLine("question " + it.Question);
		}
		return it.Op == MaterialOp.Clarify || it.Op == MaterialOp.None ? 3 : 0;
	}

	private static int Sky(List<string> a, TextWriter o)
	{
		if (a.Count < 2)
		{
			throw new ArgumentException("Usage: terra materials sky <id> <file.hdr>");
		}
		string file = OutputArg(a, 2, "sky");
		SkySpec s = SkyLibrary.Find(a[1]);
		if (s == null)
		{
			throw new TerraException(MaterialMessages.E1303(a[1], string.Join(", ", MaterialSearch.SearchSky(a[1], 3).Select(k => k.Key.Id))));
		}
		SkySpec c = s.Clone();
		c.Exposure = D(Opt(a, "--exposure", "1"), "--exposure");
		SkyImage img = SkyBaker.Bake(c, (int)D(Opt(a, "--width", "2048"), "--width"));
		string dir = Path.GetDirectoryName(Path.GetFullPath(file));
		Directory.CreateDirectory(dir);
		File.WriteAllBytes(file, img.ToRadianceHdr());
		o.WriteLine(file);
		string preview = Opt(a, "--preview", "");
		if (preview.Length > 0)
		{
			File.WriteAllBytes(preview, img.PreviewPng(1024));
			o.WriteLine(preview);
		}
		o.WriteLine("image " + img.Width.ToString(CultureInfo.InvariantCulture) + " x " + img.Height.ToString(CultureInfo.InvariantCulture) + ", peak " + Mx.Inv(img.MaxValue, "0.##"));
		return 0;
	}
}
