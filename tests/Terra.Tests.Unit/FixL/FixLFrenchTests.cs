using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.IO;
using Terra.Tests.FixG;
using Terra.Tests.FixK;
using Xunit;

namespace Terra.Tests.FixL;

/// <summary>
/// Fix round L, finding 8.4d / Y-04: the French output of the command line had English number formats ("110,000 points", "1.8 par mètre carré"), "1 secondes", "1 bâtiment n'ont", "international feet", untranslated class names and a list of topics in English.
/// The sweep runs the command on real fixtures with --lang fr and fails on an English number format or an English word from a list.
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixLFrenchTests
{
	private const string Nbsp = "\u00a0";

	/// <summary>Tokens that hold a dot or a comma between digits for a reason: file names, hashes, versions, coordinate system codes.</summary>
	private static string WithoutMachineTokens(string text)
	{
		text = Regex.Replace(text, @"\S+\.(html|pdf|json|svg|obj|stl|step|dxf|tif|asc|terrajob|csv|las|laz|txt|png|glb|gltf|bin)\b", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\b[0-9a-f]{12,}\b\.*", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\bv?\d+\.\d+\.\d+(\.\d+)?\b", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\b(EPSG|ESRI):\d+(\+\d+)?(@m)?", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\d{4}-\d{2}-\d{2}( \d{2}:\d{2})?", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\bLAS \d\.\d\b|\bformat \d\b|\bglTF \d\.\d\b", " ", RegexOptions.CultureInvariant);
		return text;
	}

	/// <summary>English words that must not appear in French output (a word that is the same in both languages, such as "points", is not on the list).</summary>
	private static readonly Regex EnglishWords = new Regex(@"\b(extent|point cloud|per square|seconds?|buildings?|sheds?|towers?|fences|bridges|international (foot|feet)|US survey|unclassified|classified|vegetation|elevation|weather|climate|soil|hazards|samples|first returns|pulses|withheld|quick|pilot|metres|square metres|cubic metres|ground)\b", RegexOptions.CultureInvariant);

	private static void AssertFrench(string what, string text, bool threeDecimalMetres = false)
	{
		string t = WithoutMachineTokens(text);
		if (threeDecimalMetres)
		{
			// a length of a profile or a section has three decimals ("80,000 m"): a French decimal that looks like an English thousands comma to the check below; the tests of those verbs match its exact shape
			t = Regex.Replace(t, @"(?<![\d,])\d{1,3},\d{3}(?= m\b| à | et )", "0,000", RegexOptions.CultureInvariant);
		}
		foreach (string line in t.Split('\n'))
		{
			Match dot = Regex.Match(line, @"\d\.\d", RegexOptions.CultureInvariant);
			Assert.False(dot.Success, what + ": a decimal point in French output: " + line.Trim());
			// "110,000 points": an English thousands comma (a French decimal in scientific notation such as 1,308E-05 is not one; a French decimal never has a leading digit group of 1 to 3 digits followed by exactly three and a word of a count)
			Match thousands = Regex.Match(line, @"(?<![\d,])[1-9]\d{0,2}(,\d{3})+(?![\d,]|[eE][+-]?\d)", RegexOptions.CultureInvariant);
			Assert.False(thousands.Success, what + ": an English thousands comma in French output: " + line.Trim());
			Match english = EnglishWords.Match(line);
			Assert.False(english.Success, what + ": the English word \"" + english.Value + "\" in French output: " + line.Trim());
			Assert.False(Regex.IsMatch(line, @"\b1 (secondes|bâtiments|fichiers|objets|nœuds|requêtes)\b", RegexOptions.CultureInvariant), what + ": a plural after 1: " + line.Trim());
			Assert.False(Regex.IsMatch(line, @"\(s\)|\[\[|\]\]"), what + ": an unresolved plural mark: " + line.Trim());
		}
	}

	private sealed class Fixtures
	{
		public string Dir = "";
		public string Las = "autzen_trim.las";
		public string Tif = "dém un.tif";
		public string Job = "j.terrajob";
	}

	private static Fixtures Prepare()
	{
		Fixtures f = new Fixtures { Dir = FixLKit.NewFolder("frs") };
		File.Copy(CliHarness.AutzenLas, Path.Combine(f.Dir, f.Las));
		File.Copy(CliHarness.TutorialTif, Path.Combine(f.Dir, f.Tif));
		KTestKit.WriteTile(f.Dir, "tile.asc", 420000.0, 7210000.0);
		File.WriteAllText(Path.Combine(f.Dir, f.Job), KTestKit.JobText("tile.asc", "EPSG:32735", 420000.0, 7210000.0, extra: "\"Solid\":{\"Enabled\":true}"));
		return f;
	}

	private static string Run(Fixtures f, params string[] args)
	{
		return RunWith(f, false, args);
	}

	private static string RunWith(Fixtures f, bool threeDecimalMetres, params string[] args)
	{
		string[] withLang = args.Concat(new[] { "--lang", "fr" }).ToArray();
		var r = FixLKit.Run(f.Dir, withLang);
		// 2 is the code the ingest listing returns for a file that has no coordinate system in it (the same in English)
		Assert.True(r.Code == 0 || r.Code == 2 || r.Code == 3 || r.Code == 4, string.Join(" ", args) + " exited " + r.Code + ": " + r.Out + r.Err);
		string all = r.Out + r.Err;
		AssertFrench(string.Join(" ", args), all, threeDecimalMetres);
		return all;
	}

	[Fact]
	public void EveryFrenchCapableOutputOfTheCommandLineIsFrenchInNumbersAndWords()
	{
		Fixtures f = Prepare();
		try
		{
			string ingest = Run(f, "ingest", f.Las);
			Assert.Contains("110" + Nbsp + "000 points", ingest);
			Assert.Contains("nuage de points LAS 1.2", ingest);
			string tif = Run(f, "ingest", f.Tif);
			Assert.Contains("grille de 32 bits", tif);
			Assert.Contains("1,45 Mo", tif);
			string audit = Run(f, "audit", f.Las);
			Assert.Contains("110" + Nbsp + "000 points", audit);
			Assert.Contains("pied international (0,3048 m)", audit);
			Assert.Contains("83" + Nbsp + "893 (76,3" + Nbsp + "%", audit);
			string points = Run(f, "points", f.Las);
			Assert.Contains("110" + Nbsp + "000 points", points);
			Assert.Contains("193853,34 ; 258755,45", points);
			Assert.Contains("Recensement des classes du nuage de points", points);
			string city = Run(f, "city", f.Las, "--out", "cityo");
			Assert.Contains("Points : 110" + Nbsp + "000 sur 61" + Nbsp + "554 mètres carrés (1,8 par mètre carré)", city);
			Assert.Contains("1 annexe,", city);
			Assert.Contains("1 bâtiment est un bloc", city);
			Assert.Contains("1 bâtiment n'a pas pu recevoir un vrai toit et est montré en bloc", city);
			Assert.Contains("pieds internationaux", city);
			Assert.Contains("(1 unité = 0,3048 m)", city);
			Assert.Contains("1,8 points par mètre carré", city);
			Assert.Contains("110" + Nbsp + "000 points", city);
			Assert.Contains("sol du fichier, reste classé ici : sol 81" + Nbsp + "330, bâtiment 180", city);
			string build = Run(f, "build", f.Job, "--out", "out");
			Assert.Contains("2" + Nbsp + "500 sommets", build);
			string estimate = Run(f, "estimate", f.Job);
			Assert.Contains("rapide (", estimate);
			string sensitivity = Run(f, "sensitivity", f.Job);
			Assert.Contains("Au centre d'une cellule", sensitivity);
			string export = Run(f, "export", f.Job, "--format", "obj,stl", "--out", "ex");
			Assert.Contains("tableau d'aller-retour", export);
			string env = Run(f, "env", "--lat", "-33.05", "--lon", "-71.6", "--offline", "--out", "envo");
			Assert.Contains("W1058", env);
			Assert.Contains("Altitude, Météo, Climat, Sol, Aléas (séismes)", env);
			Assert.DoesNotContain("elevation, weather", env);
			string modes = Run(f, "render", "modes");
			// the estimates are measured on this computer, so the numbers differ from run to run: only the words and the plural are fixed
			Assert.Matches(@"environ \d+ secondes", modes);
			Assert.Matches(@"environ \d+ minutes", modes);
			string image = Run(f, "render", "image", "--out", "r.png", "--lat", "47.37", "--lon", "8.54", "--quality", "draft", "--width", "160");
			Assert.Contains("latitude 47,37, longitude 8,54", image);
			Assert.Contains("environ 1 seconde.", image);
			Assert.DoesNotContain("1 secondes", image);
			Assert.Matches(@"0,\d seconde[^s]", image);
			Assert.Contains("environ 1 Mo", image);
			string scene = Run(f, "render", "export", "--out", "scene.glb", "--lat", "47.37", "--lon", "8.54", "--quality", "draft");
			Assert.Contains("49" + Nbsp + "691 triangles", scene);
			Assert.Contains("en glb", scene);
			Run(f, "do", "give me the site report for Bern");
			Run(f, "do", "exporte le terrain en STL");
			Run(f, "do", "design a garden for pollinators with 12 plants");
		}
		finally
		{
			FixLKit.Delete(f.Dir);
		}
	}

	/// <summary>Fix round Q, finding 3: the derived-geometry verbs (contours, spot, profile, section, curvature, grid, rampcheck and the "wrote" lines) print French numbers and words with --lang fr, and the same English as before without it.</summary>
	[Fact]
	public void TheDerivedGeometryVerbsAreFrenchToo()
	{
		Fixtures f = Prepare();
		try
		{
			string contours = Run(f, "contours", f.Job, "--out", "co", "--interval", "1", "--labels", "--svg");
			Assert.Matches(@"\d+ courbes? de niveau, \d+,\d m de long, équidistance 1 m, courbe maîtresse toutes les \d+, lissage ", contours);
			Assert.Contains("écrit : ", contours);
			Assert.Matches(@"\d+ étiquettes? placées?", contours);
			Assert.DoesNotContain("wrote", contours);
			string spot = Run(f, "spot", f.Job, "--out", "so", "--csv", "--prominence", "0.5");
			Assert.Matches(@"\d+ sommets?, \d+ cuvettes?, \d+ points? de l'utilisateur", spot);
			Assert.Contains("sommet ", spot);
			Assert.Matches(@"z 10\d,\d+", spot);
			Assert.Contains("proéminence ", spot);
			string profile = RunWith(f, true, "profile", f.Job, "--from", "420020,7210060", "--to", "420100,7210060", "--out", "po", "--csv");
			Assert.Matches(@"profil : longueur 80,000 m, z de 10\d,\d{3} à 10\d,\d{3} m, montée \d+,\d{3} m, descente \d+,\d{3} m, longueur sur la surface \d+,\d{3} m, 1 tronçon", profile);
			string section = RunWith(f, true, "section", f.Job, "--plane", "420020,7210060,420100,7210060", "--curve", "420020,7210020;420060,7210060;420100,7210100", "--out", "se");
			Assert.Contains("Plan 1 (plan) : longueur 80,000 m", section);
			Assert.Contains("Courbe 2 (courbe) : longueur ", section);
			Assert.Matches(@"montée \d+,\d{3} m, descente", section);
			string curvature = Run(f, "curvature", f.Job, "--out", "cu", "--kind", "mean");
			Assert.Matches(@"courbure moyenne \(\w+\) 1/m : min -?[\d,]+(E[+-]\d+)? max ", curvature);
			Assert.Contains("moyenne ", curvature);
			Assert.Contains(" nœuds", curvature);
			string grid = Run(f, "grid", f.Job, "--out", "gr", "--grid-interval", "20", "--svg");
			Assert.Matches(@"équidistance de la grille 20 m, \d+ lignes? d'abscisse, \d+ lignes? d'ordonnée", grid);
			string ramp = RunWith(f, true, "rampcheck", "--ramp", "terrain", "--classes", "6");
			Assert.Contains("Rampe « terrain », 6 classes", ramp);
			Assert.Matches(@"min +\d+,\d\d  moyenne +\d+,\d\d  pire paire à", ramp);
			Assert.Contains("Score (pire condition) : ", ramp);
			// a usage error is French too, and its code is 2
			var bad = FixLKit.Run(f.Dir, "section", f.Job, "--plane", "1,2,3", "--lang", "fr");
			Assert.Equal(2, bad.Code);
			Assert.Contains("un plan s'écrit x0,y0,x1,y1", bad.Out + bad.Err);
			var noJob = FixLKit.Run(f.Dir, "contours", "--lang", "fr");
			Assert.Equal(2, noJob.Code);
			Assert.Contains("a besoin d'un fichier de job", noJob.Out + noJob.Err);
			AssertFrench("section usage", bad.Out + bad.Err);
			// the English run keeps the English words and the English numbers
			string en = FixLKit.Run(f.Dir, "contours", f.Job, "--out", "coe", "--interval", "1", "--svg").Out;
			Assert.Matches(@"\d+ contour lines, \d+\.\d m long, interval 1 m, index every \d+, smoothing ", en);
			Assert.Contains("wrote ", en);
			string enSpot = FixLKit.Run(f.Dir, "spot", f.Job, "--out", "soe", "--prominence", "0.5").Out;
			Assert.Matches(@"\d+ peaks, \d+ pits, \d+ user points", enSpot);
			Assert.Matches(@"Peak  \d+\.\d\d \d+\.\d\d z 10\d\.\d+", enSpot);
		}
		finally
		{
			FixLKit.Delete(f.Dir);
		}
	}

	[Fact]
	public void TheEnglishRunsKeepTheirEnglishFormatAndFixTheirOwnPlurals()
	{
		Fixtures f = Prepare();
		try
		{
			string ingest = FixLKit.Run(f.Dir, "ingest", f.Las).Out;
			Assert.Contains("110,000 points", ingest);
			Assert.Contains("(3.74 MB)", ingest);
			Assert.Contains("PointCloud", ingest);
			string city = FixLKit.Run(f.Dir, "city", f.Las, "--out", "cityo").Out;
			Assert.Contains("Points: 110,000 on 61,554 square metres (1.8 per square metre)", city);
			Assert.Contains("1 shed,", city);
			Assert.Contains("1 building is a block", city);
			Assert.Contains("1 building could not be given a real roof and is shown as a block", city);
			Assert.Contains("international feet", city);
			Assert.Contains("0.3048", city);
			string image = FixLKit.Run(f.Dir, "render", "image", "--out", "r.png", "--lat", "47.37", "--lon", "8.54", "--quality", "draft", "--width", "160").Out;
			Assert.Contains("about 1 second.", image);
			Assert.DoesNotMatch(new Regex(@"(?<![\d.,])1 seconds"), image);
			Assert.Contains("latitude 47.37, longitude 8.54", image);
		}
		finally
		{
			FixLKit.Delete(f.Dir);
		}
	}

	// ---- the pieces ---------------------------------------------------------------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData("1 building(s) are", false, "1 building are")]
	[InlineData("3 building(s) [[is|are]] here", false, "3 buildings are here")]
	[InlineData("1 building(s) [[is|are]] here", false, "1 building is here")]
	[InlineData("0 bâtiment(s) [[n'a|n'ont]] pas", true, "0 bâtiment n'a pas")]
	[InlineData("1 bâtiment(s) [[n'a|n'ont]] pas", true, "1 bâtiment n'a pas")]
	[InlineData("2 bâtiment(s) [[n'a|n'ont]] pas", true, "2 bâtiments n'ont pas")]
	[InlineData("1,5 seconde(s)", true, "1,5 seconde")]
	[InlineData("2,5 seconde(s)", true, "2,5 secondes")]
	[InlineData("1,5 second(s)", false, "1,5 seconds")]
	[InlineData("1 second(s)", false, "1 second")]
	[InlineData("12 file(s) [[was|were]] found", false, "12 files were found")]
	public void ThePluralMarksFollowTheNumberBeforeThemInBothLanguages(string text, bool french, string expected)
	{
		Assert.Equal(expected, Plurals.Resolve(text, french));
		Assert.True(Plurals.HasMark(text));
	}

	[Fact]
	public void TheFrenchOfTheKnownEnglishFragmentsKeepsItsNumbers()
	{
		Assert.Equal("pieds internationaux", FrenchPhrases.Translate("international feet"));
		Assert.Equal("pieds américains d'arpentage", FrenchPhrases.Translate("US survey feet"));
		Assert.Equal("mètres", FrenchPhrases.Translate("metres"));
		Assert.Equal("pied international (0,3048 m)", FrenchPhrases.Translate("international foot (0.3048 m)"));
		Assert.Equal("unité de 1,2345 m", FrenchPhrases.Translate("unit of 1.2345 m"));
		Assert.Equal("classes du fichier : sol 1" + Nbsp + "000, bâtiment 2, végétation 3, structure 4, autre 5", FrenchPhrases.Translate("file: ground 1000, building 2, vegetation 3, structure 4, other 5"));
		Assert.Equal("sol du fichier, reste classé ici : sol 81" + Nbsp + "330, bâtiment 180, végétation 13" + Nbsp + "194, structure 147, autre 15" + Nbsp + "149", FrenchPhrases.Translate("file-ground+self: ground 81330, building 180, vegetation 13194, structure 147, other 15149"));
		Assert.Equal("something else", FrenchPhrases.Translate("something else"));
		Assert.Equal("", FrenchPhrases.Translate(""));
		Assert.Null(FrenchPhrases.Translate(null));
	}

	[Fact]
	public void TheNumbersOfAMessageAreWrittenTheFrenchWayInTheFrenchSentence()
	{
		bool before = Localization.French;
		try
		{
			Msg m = Terra.City.CityMessages.LowDensity(1.84);
			Localization.French = false;
			Assert.Contains("1.8 points per square metre", m.ToString());
			Localization.French = true;
			Assert.Contains("1,8 points par mètre carré", m.ToString());
			Msg built = Terra.City.CityMessages.Built(2, 1, 110000);
			Assert.Contains("110" + Nbsp + "000 points", built.ToString());
			Assert.Contains("2 bâtiments et 1 autre structure", built.ToString());
			Msg units = Terra.City.CityMessages.UnitsConverted("international feet", 0.3048);
			Assert.Contains("pieds internationaux", units.ToString());
			Assert.Contains("0,3048", units.ToString());
			Msg blocks = Terra.City.CityMessages.BlockRoofs(1);
			Assert.Contains("1 bâtiment n'a pas pu", blocks.ToString());
			Msg many = Terra.City.CityMessages.BlockRoofs(3);
			Assert.Contains("3 bâtiments n'ont pas pu", many.ToString());
			Localization.French = false;
			Assert.Contains("1 building could not", blocks.ToString());
			Assert.Contains("3 buildings could not", many.ToString());
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Fact]
	public void TheMissingPartsOfTheSiteReportAreNamedInFrenchWithTheirTopicWords()
	{
		Msg partial = Terra.Env.EnvMessages.Partial("elevation, weather, climate, soil, hazards");
		string fr = Terra.Env.EnvMessages.Format(partial, true);
		Assert.Contains("Altitude, Météo, Climat, Sol, Aléas (séismes)", fr);
		Assert.DoesNotContain("elevation", fr);
		string en = Terra.Env.EnvMessages.Format(partial, false);
		Assert.Contains("elevation, weather, climate, soil, hazards", en);
	}

	[Fact]
	public void TheIngestNotesAreFrenchForAPersonAndStayEnglishForTheProgram()
	{
		Assert.Equal("601 x 601, grille de 32 bits", IngestNotes.ForDisplay("601 x 601 32-bit grid", true));
		Assert.Equal("601 x 601 32-bit grid", IngestNotes.ForDisplay("601 x 601 32-bit grid", false));
		Assert.Equal("601 x 601, grille de 32 bits, pivotée (rééchantillonnée vers le nord en haut)", IngestNotes.ForDisplay("601 x 601 32-bit grid, rotated (re-gridded north-up)", true));
		Assert.Equal("4 x 4, raster de 8 bits à 3 bandes (Input.Band choisit la bande d'altitude)", IngestNotes.ForDisplay("4 x 4 8-bit 3-band raster (Input.Band chooses the elevation band)", true));
		Assert.Equal("nuage de points LAS 1.2, format 3, 110" + Nbsp + "000 points, étendue (636002 ; 848935) à (637179 ; 849498)", IngestNotes.ForDisplay("LAS 1.2 point cloud, format 3, 110,000 points, extent 636002,848935 to 637179,849498", true));
		Assert.Equal("grille Esri ASCII", IngestNotes.ForDisplay("Esri ASCII grid", true));
		Assert.Equal("grille d'altitude SANS géoréférence", IngestNotes.ForDisplay("elevation grid WITHOUT georeference", true));
		Assert.Equal("TIFF RVB 10 x 20 (géoréférencé)", IngestNotes.ForDisplay("10 x 20 RGB TIFF (georeferenced)", true));
		Assert.Equal("en-tête de raster (fichier de données a.bil)", IngestNotes.ForDisplay("raster header (data file a.bil)", true));
		Assert.Equal("TIFF inutilisable : raison", IngestNotes.ForDisplay("TIFF that cannot be used: raison", true));
		Assert.Equal("a note nobody knows", IngestNotes.ForDisplay("a note nobody knows", true));
		Assert.Equal("Nuage", IngestNotes.KindName(InputKind.PointCloud, true));
		Assert.Equal("PointCloud", IngestNotes.KindName(InputKind.PointCloud, false));
		foreach (InputKind k in Enum.GetValues(typeof(InputKind)))
		{
			Assert.True(IngestNotes.KindName(k, true).Length >= 4, k.ToString());
		}
		// the program still reads the English note: the real notes of a LAS file and a TIFF are the English ones
		string dir = FixLKit.NewFolder("note");
		try
		{
			File.Copy(CliHarness.AutzenLas, Path.Combine(dir, "a.las"));
			IngestItem item = Ingest.Classify(Path.Combine(dir, "a.las"), "");
			Assert.Contains("point cloud, format", item.Note);
			Assert.Contains("110,000 points", item.Note);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void TheSentencesOfTheLanguageOfTheRunFormatTheirNumbersWithoutTheCultureOfTheComputer()
	{
		CultureInfo before = CultureInfo.CurrentCulture;
		bool french = Localization.French;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("de-DE");
			Localization.French = false;
			string en = Localization.F("render.time.seconds", 2.5);
			Assert.Equal("about 2.5 seconds", en);
			Localization.French = true;
			string fr = Localization.F("render.time.seconds", 2.5);
			Assert.Equal("environ 2,5 secondes", fr);
			Assert.Equal("environ 1 seconde", Localization.F("render.time.seconds", 1));
			Assert.Equal("environ 0,5 seconde", Localization.F("render.time.seconds", 0.5));
			Localization.French = false;
			Assert.Equal("about 1 second", Localization.F("render.time.seconds", 1));
			Assert.Equal("about 0.5 seconds", Localization.F("render.time.seconds", 0.5));
		}
		finally
		{
			CultureInfo.CurrentCulture = before;
			Localization.French = french;
		}
	}

	[Fact]
	public void TheFrenchPluralMarksOfTheCatalogAreWellFormed()
	{
		Regex mark = new Regex(@"\[\[([^\]|]*)\|([^\]]*)\]\]", RegexOptions.CultureInvariant);
		int found = 0;
		foreach (string lang in new[] { "en", "fr" })
		{
			foreach (KeyValuePair<string, string> kv in Localization.Table(lang))
			{
				if (!kv.Value.Contains("[["))
				{
					continue;
				}
				found++;
				Assert.Equal(Regex.Matches(kv.Value, @"\[\[").Count, mark.Matches(kv.Value).Count);
				Assert.True(Regex.IsMatch(kv.Value, @"\d|\{\d\}"), kv.Key + ": a plural mark with no number before it");
				Assert.True(kv.Value.IndexOf("[[", StringComparison.Ordinal) > kv.Value.IndexOf("{", StringComparison.Ordinal) || kv.Value.IndexOf("{", StringComparison.Ordinal) < 0, kv.Key + ": the mark is before the number");
			}
		}
		Assert.True(found >= 30, "plural marks in the catalogs: " + found);
	}
}
