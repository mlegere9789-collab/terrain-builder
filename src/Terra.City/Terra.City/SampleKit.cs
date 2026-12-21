using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO;

namespace Terra.City;

/// <summary>One file that <see cref="SampleKit.Write"/> puts in the folder of samples, with the steps of docs/RHINO_VERIFICATION.md that use it.</summary>
public sealed class SampleItem
{
	/// <summary>The path inside the folder of samples, with "/" as separator.</summary>
	public string Path = "";

	/// <summary>True when the data is invented for the samples (everything except the real COPC file and the real tutorial tile).</summary>
	public bool Synthetic = true;

	public string En = "";

	public string Fr = "";

	/// <summary>The steps that name this file, for example "CO-75".</summary>
	public string Steps = "";
}

/// <summary>
/// The sample data of Terrain Builder, written to a folder by <c>terra sample</c> (QC12-07): the files that a person with no data of their own needs for the steps of docs/RHINO_VERIFICATION.md that name a special case
/// (two tiles with a gap, a seam, two coordinate systems, a coordinate system in feet, heights in a stated height system, a surface with buildings, an old job file, LiDAR points of a city, a real COPC file).
/// Everything is INVENTED (synthetic: a smooth surface and a scene of invented buildings) except the 73 KB COPC file, which is a real piece of IGN LiDAR HD data (France) that the plug-in carries for its self-test,
/// and which states no coordinate system (the job written beside it names EPSG:2154). Deterministic: the same bytes every time.
/// </summary>
public static class SampleKit
{
	/// <summary>The places of the synthetic city LiDAR files (labelled fixtures of the test matrix: one per continent and kind of system).</summary>
	public static readonly string[] CityPlaces = { "nl-utrecht", "cl-valparaiso", "ke-nairobi", "jp-kyoto", "us-austin" };

	private const string CopcName = "Terra.Probe.copc_small.copc.laz";

	private static readonly string[] TutorialNames = { "Synthetic_UTM35S_metres.tif", "Synthetic_Albers_metres.tif" };

	/// <summary>Every file of the kit (without writing anything), in the order they are written.</summary>
	public static IReadOnlyList<SampleItem> Items(bool cities = true)
	{
		List<SampleItem> l = new List<SampleItem>
		{
			new SampleItem { Path = "tiles-with-a-gap/gap-A.tif", En = "Elevation tile A (EPSG:32737, 1 m, 100 x 100 nodes).", Fr = "Dalle d'altitude A (EPSG:32737, 1 m, 100 x 100 nœuds).", Steps = "CO-75" },
			new SampleItem { Path = "tiles-with-a-gap/gap-B.tif", En = "Tile B of the same grid, cut ONE node apart from A (one column of nodes is missing between them).", Fr = "Dalle B de la même grille, séparée de A d'UN nœud (une colonne de nœuds manque entre elles).", Steps = "CO-75" },
			new SampleItem { Path = "tiles-with-a-seam/seam-A.tif", En = "Elevation tile A (EPSG:32737, 1 m, 100 x 100 nodes).", Fr = "Dalle d'altitude A (EPSG:32737, 1 m, 100 x 100 nœuds).", Steps = "CO-75" },
			new SampleItem { Path = "tiles-with-a-seam/seam-B-step-3m.tif", En = "Tile B touching A, raised by 3 m (a cliff at the join).", Fr = "Dalle B contre A, relevée de 3 m (une falaise au raccord).", Steps = "CO-75" },
			new SampleItem { Path = "tiles-with-a-seam/seam-B-flat.tif", En = "The same tile B without the 3 m step (use it instead of seam-B-step-3m.tif).", Fr = "La même dalle B sans la marche de 3 m (à utiliser à la place de seam-B-step-3m.tif).", Steps = "CO-75" },
			new SampleItem { Path = "tiles-in-two-systems/zone31.tif", En = "A tile in EPSG:32631 (WGS 84 / UTM zone 31N).", Fr = "Une dalle en EPSG:32631 (WGS 84 / UTM zone 31N).", Steps = "CO-75" },
			new SampleItem { Path = "tiles-in-two-systems/zone32.tif", En = "A tile in EPSG:32632 (WGS 84 / UTM zone 32N).", Fr = "Une dalle en EPSG:32632 (WGS 84 / UTM zone 32N).", Steps = "CO-75" },
			new SampleItem { Path = "heights-in-a-height-system/nap-heights.tif", En = "A tile in EPSG:28992 whose heights are stated in the NAP height system (EPSG:5709).", Fr = "Une dalle en EPSG:28992 dont les hauteurs sont données dans le système NAP (EPSG:5709).", Steps = "CO-92" },
			new SampleItem { Path = "area-in-feet/texas-feet.tif", En = "A tile of a system counted in US survey feet (EPSG:2277, Texas Central): type the limits of the area in feet.", Fr = "Une dalle d'un système compté en pieds US (EPSG:2277, Texas Central) : tapez les limites de la zone en pieds.", Steps = "CO-91" },
			new SampleItem { Path = "surface-with-buildings/Synthetic_UTM35S_metres.tif", En = "A surface model with three invented buildings (5, 8 and 11 m) standing out of the ground as steps (EPSG:32735).", Fr = "Un modèle de surface avec trois bâtiments inventés (5, 8 et 11 m) qui sortent du sol en marches (EPSG:32735).", Steps = "CO-92, CO-8" },
			new SampleItem { Path = "surface-with-buildings/Synthetic_Albers_metres.tif", En = "The same kind of surface on an Albers equal-area grid (EPSG:3577): a place in Australia, for the height methods of CO-71.", Fr = "Le même genre de surface sur une grille conique équivalente d'Albers (EPSG:3577) : un lieu d'Australie, pour les méthodes de hauteurs de CO-71.", Steps = "CO-71, CO-8" },
			new SampleItem { Path = "old-job/old-height-mode.terrajob", En = "A job file as an earlier version wrote it (the height mode is called Ign69ToEllipsoidal): open it with terra build.", Fr = "Un fichier de projet tel qu'une version antérieure l'écrivait (le mode de hauteur s'appelle Ign69ToEllipsoidal) : ouvrez-le avec terra build.", Steps = "CO-90" },
			new SampleItem { Path = "real-lidar-france/sample-copc.copc.laz", Synthetic = false, En = "REAL LiDAR: 4,600 points on 128 m of a coast in France (IGN LiDAR HD, Licence Ouverte); the file states no coordinate system.", Fr = "LiDAR RÉEL : 4 600 points sur 128 m d'une côte de France (IGN LiDAR HD, Licence Ouverte) ; le fichier n'indique aucun système de coordonnées.", Steps = "CY-1, CO-81" },
			new SampleItem { Path = "real-lidar-france/sample-copc.terrajob", Synthetic = false, En = "A job for that file that names EPSG:2154 (Lambert-93), the system of the data.", Fr = "Un projet pour ce fichier qui nomme EPSG:2154 (Lambert-93), le système des données.", Steps = "CY-1, CO-81" },
			new SampleItem { Path = "README.txt", En = "This list.", Fr = "Cette liste.", Steps = "" }
		};
		if (cities)
		{
			foreach (string id in CityPlaces)
			{
				PlaceFixture p = CityFixtures.Places.First(x => x.Id == id);
				l.Insert(l.Count - 1, new SampleItem { Path = "city-lidar/" + id + ".las", En = "INVENTED city LiDAR (not a real place; named only as a test case): " + p.Name + ", " + p.Country + ", " + p.Crs + (p.UnitToMetre != 1.0 ? " (feet)" : "") + (p.Classified ? ", classified points" : ", unclassified points") + ".", Fr = "LiDAR de ville INVENTÉ (ce n'est pas un vrai lieu ; il ne sert que de cas d'essai) : " + p.Name + ", " + p.Country + ", " + p.Crs + (p.UnitToMetre != 1.0 ? " (pieds)" : "") + (p.Classified ? ", points classés" : ", points non classés") + ".", Steps = "CY-1 to CY-17, CO-91" });
			}
		}
		return l;
	}

	/// <summary>The bytes of the real COPC file (an embedded resource of this library).</summary>
	public static byte[] CopcBytes()
	{
		return Resource(CopcName);
	}

	private static byte[] Resource(string name)
	{
		using (Stream s = typeof(SampleKit).Assembly.GetManifestResourceStream(name))
		{
			if (s == null)
			{
				throw new InvalidOperationException("the sample file " + name + " is not embedded");
			}
			using (MemoryStream ms = new MemoryStream())
			{
				s.CopyTo(ms);
				return ms.ToArray();
			}
		}
	}

	private static double Surface(double x, double y)
	{
		return 120.0 + 12.0 * Math.Sin(x * 0.045) * Math.Cos(y * 0.037) + 4.0 * Math.Sin((x + y) * 0.11);
	}

	private static void WriteTile(string path, double x0, double yTop, double step, int cols, int rows, string horizontal, string vertical, Func<double, double, double> z)
	{
		GridInfo info = new GridInfo(x0, yTop, step, -step, cols, rows, -9999f, horizontal, vertical);
		float[] data = new float[(long)cols * rows];
		for (int r = 0; r < rows; r++)
		{
			for (int c = 0; c < cols; c++)
			{
				data[(long)r * cols + c] = (float)z(info.X(c), info.Y(r));
			}
		}
		Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
		GeoTiffWriter.Write(path, new ArraySource(info, data), info.Full);
	}

	/// <summary>
	/// Writes every sample into <paramref name="folder"/> (made if needed) and returns the paths written, relative to the folder. <paramref name="cities"/> false leaves the city LiDAR files out (they are about 12 MB together).
	/// </summary>
	public static IReadOnlyList<string> Write(string folder, bool french, bool cities = true, Action<string> progress = null)
	{
		Directory.CreateDirectory(folder);
		List<string> written = new List<string>();
		string P(string rel) => System.IO.Path.Combine(folder, rel.Replace('/', System.IO.Path.DirectorySeparatorChar));
		void Done(string rel)
		{
			written.Add(rel);
			progress?.Invoke(rel);
		}
		// the gap: tile B starts TWO steps after the last node of A (one node of the grid is missing); the seam: B starts one step after it, so that the nodes join; the same smooth surface for both
		const string nairobi = "EPSG:32737";
		Func<double, double, double> flat = (x, y) => Surface(x - 258000.0, y - 9857000.0);
		WriteTile(P("tiles-with-a-gap/gap-A.tif"), 258000.0, 9857100.0, 1.0, 100, 100, nairobi, "", flat);
		Done("tiles-with-a-gap/gap-A.tif");
		WriteTile(P("tiles-with-a-gap/gap-B.tif"), 258000.0 + 101.0, 9857100.0, 1.0, 100, 100, nairobi, "", flat);
		Done("tiles-with-a-gap/gap-B.tif");
		WriteTile(P("tiles-with-a-seam/seam-A.tif"), 258000.0, 9857100.0, 1.0, 100, 100, nairobi, "", flat);
		Done("tiles-with-a-seam/seam-A.tif");
		WriteTile(P("tiles-with-a-seam/seam-B-step-3m.tif"), 258000.0 + 100.0, 9857100.0, 1.0, 100, 100, nairobi, "", (x, y) => flat(x, y) + 3.0);
		Done("tiles-with-a-seam/seam-B-step-3m.tif");
		WriteTile(P("tiles-with-a-seam/seam-B-flat.tif"), 258000.0 + 100.0, 9857100.0, 1.0, 100, 100, nairobi, "", flat);
		Done("tiles-with-a-seam/seam-B-flat.tif");
		WriteTile(P("tiles-in-two-systems/zone31.tif"), 700000.0 - 200.0, 5200100.0, 1.0, 100, 100, "EPSG:32631", "", (x, y) => Surface(x - 699800.0, y - 5200000.0));
		Done("tiles-in-two-systems/zone31.tif");
		WriteTile(P("tiles-in-two-systems/zone32.tif"), 300000.0 + 100.0, 5200100.0, 1.0, 100, 100, "EPSG:32632", "", (x, y) => Surface(x - 300100.0, y - 5200000.0));
		Done("tiles-in-two-systems/zone32.tif");
		WriteTile(P("heights-in-a-height-system/nap-heights.tif"), 136400.0, 456300.0, 1.0, 100, 100, "EPSG:28992", "EPSG:5709", (x, y) => 2.0 + 0.04 * Surface(x - 136400.0, y - 456200.0));
		Done("heights-in-a-height-system/nap-heights.tif");
		// US survey feet: the nodes are 3 ft apart (about 0.9 m); the corner is the one of the Austin fixture of the test matrix
		WriteTile(P("area-in-feet/texas-feet.tif"), 3110000.0, 10070300.0, 3.0, 100, 100, "EPSG:2277", "", (x, y) => 150.0 + 0.3 * Surface((x - 3110000.0) * 0.3048006, (y - 10070000.0) * 0.3048006));
		Done("area-in-feet/texas-feet.tif");
		foreach (string name in TutorialNames)
		{
			string rel = "surface-with-buildings/" + name;
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(P(rel)));
			File.WriteAllBytes(P(rel), Resource("Terra.Tutorial." + name));
			Done(rel);
		}
		// the old job: the file of an earlier version, naming the first synthetic surface and the old name of the height mode
		string tile = P("surface-with-buildings/" + TutorialNames[0]);
		Job old = new Job();
		old.Sources.Add(new JobSource { Path = tile });
		old.Aoi = Aoi.Rect(420020.0, 7210020.0, 420100.0, 7210100.0);   // inside the tile, so that terra build can run it as it is
		old.AcknowledgeAllWarnings = true;                               // the invented surface states no height system and no licence
		old.Height.Mode = HeightMode.GeoidToEllipsoidal;
		string json = old.ToJson();
		json = ReplaceMode(json, "GeoidToEllipsoidal", "Ign69ToEllipsoidal");
		Directory.CreateDirectory(System.IO.Path.GetDirectoryName(P("old-job/old-height-mode.terrajob")));
		File.WriteAllText(P("old-job/old-height-mode.terrajob"), json, new UTF8Encoding(false));
		Done("old-job/old-height-mode.terrajob");
		// the real COPC and its job
		Directory.CreateDirectory(System.IO.Path.GetDirectoryName(P("real-lidar-france/sample-copc.copc.laz")));
		File.WriteAllBytes(P("real-lidar-france/sample-copc.copc.laz"), CopcBytes());
		Done("real-lidar-france/sample-copc.copc.laz");
		Job real = new Job();
		real.Sources.Add(new JobSource { Path = P("real-lidar-france/sample-copc.copc.laz") });
		real.Place.Crs = "EPSG:2154";
		File.WriteAllText(P("real-lidar-france/sample-copc.terrajob"), real.ToJson(), new UTF8Encoding(false));
		Done("real-lidar-france/sample-copc.terrajob");
		if (cities)
		{
			foreach (string id in CityPlaces)
			{
				PlaceFixture p = CityFixtures.Places.First(x => x.Id == id);
				SynthScene scene;
				CityCloud cloud = CityFixtures.PlaceCloud(p, out scene);
				PointSet ps = CityFixtures.ToFilePoints(cloud, p);
				string rel = "city-lidar/" + id + ".las";
				Directory.CreateDirectory(System.IO.Path.GetDirectoryName(P(rel)));
				LasWriter.Write(P(rel), ps, int.Parse(p.Crs.Substring("EPSG:".Length), CultureInfo.InvariantCulture));
				Done(rel);
			}
		}
		File.WriteAllText(P("README.txt"), Readme(french, cities), new UTF8Encoding(false));
		Done("README.txt");
		return written;
	}

	private static string ReplaceMode(string json, string current, string old)
	{
		int i = json.IndexOf("\"" + current + "\"", StringComparison.Ordinal);
		if (i < 0)
		{
			throw new InvalidOperationException("the height mode is not in the job text");
		}
		return json.Substring(0, i) + "\"" + old + "\"" + json.Substring(i + current.Length + 2);
	}

	/// <summary>The text of README.txt: what each file is and which step uses it, in the language asked.</summary>
	public static string Readme(bool french, bool cities = true)
	{
		StringBuilder sb = new StringBuilder();
		sb.AppendLine(french ? "Données d'exemple de Terrain Builder" : "Terrain Builder sample data");
		sb.AppendLine();
		sb.AppendLine(french
			? "Tout est INVENTÉ (des surfaces lisses et des villes d'immeubles inventés : ce ne sont pas de vrais lieux) sauf un fichier : real-lidar-france/sample-copc.copc.laz, un vrai morceau de LiDAR HD de l'IGN (France, Licence Ouverte), livré avec le plug-in. Rien ici ne sert à autre chose qu'aux essais de docs/RHINO_VERIFICATION.fr.md ; pour votre propre lieu, utilisez vos données."
			: "Everything is INVENTED (smooth surfaces and cities of invented buildings: they are not real places) except one file: real-lidar-france/sample-copc.copc.laz, a real piece of IGN LiDAR HD (France, Licence Ouverte) that ships with the plug-in. Nothing here is for anything but the tests of docs/RHINO_VERIFICATION.md; for your own place use your own data.");
		sb.AppendLine();
		foreach (SampleItem it in Items(cities))
		{
			sb.Append(it.Path).Append(it.Synthetic ? "" : (french ? "   [RÉEL]" : "   [REAL]")).AppendLine(it.Steps.Length > 0 ? "   (" + it.Steps + ")" : "");
			sb.Append("    ").AppendLine(french ? it.Fr : it.En);
		}
		return sb.ToString();
	}
}

/// <summary>A small writer of LAS 1.2 files (point format 0) that names its coordinate system with a GeoTIFF key record: what the sample cities need.</summary>
internal static class LasWriter
{
	public static void Write(string path, PointSet ps, int epsg, double scale = 0.001)
	{
		double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
		for (int i = 0; i < ps.Count; i++)
		{
			minX = Math.Min(minX, ps.X[i]);
			maxX = Math.Max(maxX, ps.X[i]);
			minY = Math.Min(minY, ps.Y[i]);
			maxY = Math.Max(maxY, ps.Y[i]);
			minZ = Math.Min(minZ, ps.Z[i]);
			maxZ = Math.Max(maxZ, ps.Z[i]);
		}
		double ox = Math.Floor(minX);
		double oy = Math.Floor(minY);
		double oz = Math.Floor(minZ);
		byte[] keys;
		using (MemoryStream ms = new MemoryStream())
		using (BinaryWriter w = new BinaryWriter(ms))
		{
			w.Write((ushort)1);
			w.Write((ushort)1);
			w.Write((ushort)0);
			w.Write((ushort)1);
			w.Write((ushort)3072);   // ProjectedCSTypeGeoKey
			w.Write((ushort)0);
			w.Write((ushort)1);
			w.Write((ushort)epsg);
			keys = ms.ToArray();
		}
		byte[] vlr;
		using (MemoryStream ms = new MemoryStream())
		using (BinaryWriter w = new BinaryWriter(ms))
		{
			w.Write((ushort)0);
			w.Write(Pad("LASF_Projection", 16));
			w.Write((ushort)34735);
			w.Write((ushort)keys.Length);
			w.Write(Pad("GeoKeyDirectoryTag", 32));
			w.Write(keys);
			vlr = ms.ToArray();
		}
		using (FileStream fs = File.Create(path))
		using (BinaryWriter w = new BinaryWriter(fs))
		{
			w.Write(Encoding.ASCII.GetBytes("LASF"));
			w.Write((ushort)0);
			w.Write((ushort)0);
			w.Write(new byte[16]);
			w.Write((byte)1);
			w.Write((byte)2);
			w.Write(Pad("Terrain Builder sample", 32));
			w.Write(Pad("Terrain Builder sample", 32));
			w.Write((ushort)1);
			w.Write((ushort)2026);
			w.Write((ushort)227);
			w.Write((uint)(227 + vlr.Length));
			w.Write((uint)1);
			w.Write((byte)0);
			w.Write((ushort)20);
			w.Write((uint)ps.Count);
			for (int i = 0; i < 5; i++)
			{
				w.Write((uint)(i == 0 ? ps.Count : 0));
			}
			w.Write(scale);
			w.Write(scale);
			w.Write(scale);
			w.Write(ox);
			w.Write(oy);
			w.Write(oz);
			w.Write(maxX);
			w.Write(minX);
			w.Write(maxY);
			w.Write(minY);
			w.Write(maxZ);
			w.Write(minZ);
			w.Write(vlr);
			for (int i = 0; i < ps.Count; i++)
			{
				w.Write((int)Math.Round((ps.X[i] - ox) / scale));
				w.Write((int)Math.Round((ps.Y[i] - oy) / scale));
				w.Write((int)Math.Round((ps.Z[i] - oz) / scale));
				w.Write(ps.Intensity[i]);
				w.Write((byte)((ps.ReturnNumber[i] & 7) | ((ps.NumberOfReturns[i] & 7) << 3)));
				w.Write(ps.Class[i]);
				w.Write((sbyte)0);
				w.Write((byte)0);
				w.Write((ushort)0);
			}
		}
	}

	private static byte[] Pad(string s, int n)
	{
		byte[] b = new byte[n];
		Encoding.ASCII.GetBytes(s).CopyTo(b, 0);
		return b;
	}
}
