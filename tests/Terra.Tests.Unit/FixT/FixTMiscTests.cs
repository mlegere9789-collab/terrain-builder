using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.Geodesy;
using Terra.Intent;
using Terra.Render;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixT;

/// <summary>Fix round T (QC-10): the live picture's bytes, the rebuild policy, the messages, the layer host, the grid store and the French output of the height commands.</summary>
[Collection("Localization")]
public sealed class FixTMiscTests
{
	private static string Repo(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	// ---- QC10-06: the colour order and the row order of the live picture ------------------------------------------------------------------------------------------------------

	/// <summary>2 x 2 picture: red, green / blue, white (RGB bytes, top row first).</summary>
	private static readonly byte[] Quad = { 255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255 };

	[Fact]
	public void ARgbBitmapGetsTheBytesInTheOrderOfThePicture()
	{
		byte[] dst = new byte[2 * 2 * 3];
		FrameBytes.Fill(Quad, 2, 2, ChannelOrder.Rgb, 6, false, dst);
		Assert.Equal(Quad, dst);
	}

	[Fact]
	public void ABgrBitmapOfWindowsGetsBlueFirstSoTheSkyIsBlueAndNotOrange()
	{
		byte[] dst = new byte[2 * 2 * 3];
		FrameBytes.Fill(Quad, 2, 2, ChannelOrder.Bgr, 6, false, dst);
		// red pixel: memory B, G, R = 0, 0, 255; green: 0, 255, 0; blue: 255, 0, 0
		Assert.Equal(new byte[] { 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255 }, dst);
		// a sky (100, 150, 235): blue is the first byte in memory
		byte[] sky = new byte[3];
		FrameBytes.Fill(new byte[] { 100, 150, 235 }, 1, 1, ChannelOrder.Bgr, 3, false, sky);
		Assert.Equal(new byte[] { 235, 150, 100 }, sky);
	}

	[Fact]
	public void ABitmapKeptUpsideDownByThePlatformGetsTheFirstRowLast()
	{
		byte[] dst = new byte[2 * 2 * 3];
		FrameBytes.Fill(Quad, 2, 2, ChannelOrder.Rgb, 6, true, dst);
		Assert.Equal(new byte[] { 0, 0, 255, 255, 255, 255, 255, 0, 0, 0, 255, 0 }, dst);
	}

	[Fact]
	public void ARowThatIsLongerThanItsPixelsKeepsItsPaddingAndAFourByteBitmapGetsAnOpaqueFourthByte()
	{
		byte[] padded = Enumerable.Repeat((byte)7, 8 * 2).ToArray();
		FrameBytes.Fill(Quad, 2, 2, ChannelOrder.Rgb, 8, false, padded);
		Assert.Equal(new byte[] { 7, 7 }, new[] { padded[6], padded[7] });
		Assert.Equal(new byte[] { 7, 7 }, new[] { padded[14], padded[15] });
		Assert.Equal(new byte[] { 0, 0, 255 }, padded.Skip(8).Take(3).ToArray());
		// 32 bits, blue green red alpha in memory (WPF, GDI+)
		ChannelOrder bgra = new ChannelOrder(4, 2, 1, 0);
		byte[] four = new byte[2 * 2 * 4];
		FrameBytes.Fill(Quad, 2, 2, bgra, 8, false, four);
		Assert.Equal(new byte[] { 0, 0, 255, 255, 0, 255, 0, 255 }, four.Take(8).ToArray());
		// alpha first (ARGB in memory)
		byte[] argb = new byte[2 * 2 * 4];
		FrameBytes.Fill(Quad, 2, 2, new ChannelOrder(4, 1, 2, 3), 8, false, argb);
		Assert.Equal(new byte[] { 255, 255, 0, 0, 255, 0, 255, 0 }, argb.Take(8).ToArray());
	}

	[Theory]
	[InlineData(0x000000FF, 0x0000FF00, 0x00FF0000, 0, 3, 0, 1, 2)]            // 24 bits R G B in memory
	[InlineData(0x00FF0000, 0x0000FF00, 0x000000FF, 0, 3, 2, 1, 0)]            // 24 bits B G R
	[InlineData(unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00), unchecked((int)0xFF0000FF), unchecked((int)0xFF000000), 4, 2, 1, 0)]   // 32 bits B G R A
	[InlineData(unchecked((int)0xFF0000FF), unchecked((int)0xFF00FF00), unchecked((int)0xFFFF0000), unchecked((int)0xFF000000), 4, 0, 1, 2)]   // 32 bits R G B A
	public void TheOrderIsReadFromWhatThePlatformTranslatesForPureRedGreenBlueAndBlack(int red, int green, int blue, int black, int bpp, int r, int g, int b)
	{
		Assert.True(ChannelOrder.TryFromTranslated(red, green, blue, black, bpp, out ChannelOrder o));
		Assert.Equal((bpp, r, g, b), (o.BytesPerPixel, o.R, o.G, o.B));
	}

	[Fact]
	public void ProbesThatDoNotShowThreeDifferentBytesGiveNoOrderSoThePixelsAreSetOneByOne()
	{
		Assert.False(ChannelOrder.TryFromTranslated(0x1, 0x1, 0x1, 0, 3, out _));
		Assert.False(ChannelOrder.TryFromTranslated(0x0000FF00, 0x0000FF00, 0x00FF0000, 0, 3, out _));
		Assert.False(ChannelOrder.TryFromTranslated(0x00007F00, 0x0000FF00, 0x00FF0000, 0, 3, out _));
		Assert.False(ChannelOrder.TryFromTranslated(0xFF, 0xFF00, 0xFF0000, 0, 2, out _));
	}

	[Fact]
	public void FillRefusesAPictureOrADestinationThatIsTooSmall()
	{
		Assert.Throws<ArgumentException>(() => FrameBytes.Fill(new byte[5], 2, 2, ChannelOrder.Rgb, 6, false, new byte[12]));
		Assert.Throws<ArgumentException>(() => FrameBytes.Fill(Quad, 2, 2, ChannelOrder.Rgb, 6, false, new byte[11]));
		Assert.Throws<ArgumentException>(() => FrameBytes.Fill(Quad, 2, 2, ChannelOrder.Rgb, 5, false, new byte[12]));
		Assert.Throws<ArgumentException>(() => FrameBytes.Fill(Quad, 2, 2, new ChannelOrder(3, 0, 0, 1), 6, false, new byte[12]));
	}

	[Fact]
	public void TheWindowBuildsItsBitmapThroughTheTestedConversionAndNeverCopiesTheBytesBlindly()
	{
		string src = Repo("src/Terra.UI/Terra.UI/LiveRenderWindow.cs");
		Assert.Contains("TranslateArgbToData", src);
		Assert.Contains("FrameBytes.Fill", src);
		Assert.Contains("data.Flipped", src);
		Assert.DoesNotContain("Marshal.Copy(f.Srgb8", src);
	}

	// ---- QC10-08: what the worker and the window share ---------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheWindowReadsNoStateOfTheSessionThatTheWorkerIsChanging()
	{
		string src = Repo("src/Terra.UI/Terra.UI/LiveRenderWindow.cs");
		// Save uses the last picture the worker finished, never the session (whose sums the worker resets)
		Assert.DoesNotContain("_session?.Current()", src);
		Assert.DoesNotContain("_session.Current()", src);
		Assert.Contains("private volatile ProgressiveFrame _last;", src);
		Assert.Contains("private volatile ProgressiveSession _session;", src);
		// the worker does not end silently on an exception of any kind
		int worker = src.IndexOf("private void WorkLoop()", StringComparison.Ordinal);
		string body = src.Substring(worker, src.IndexOf("private void Show(", StringComparison.Ordinal) - worker);
		Assert.Matches(@"catch \(Exception ex\)\s*\{", body);
		Assert.DoesNotContain("when (ex is InvalidOperationException || ex is ArgumentException || ex is OutOfMemoryException)", body);
		// a frame queued before the window closed is not drawn after it
		int show = src.IndexOf("private void Show(", StringComparison.Ordinal);
		Assert.Contains("_closing.IsCancellationRequested", src.Substring(show, 400));
		Assert.Contains("private volatile ProgressiveState _state;", Repo("src/Terra.Render/Terra.Render/Progressive.cs"));
	}

	// ---- QC10-09: the rebuild of the scene -----------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheSceneIsRebuiltOnlyAfterTheDocumentHasBeenQuietForAWhileThatGrowsWithTheCostOfTheLastRebuild()
	{
		Assert.True(LiveRebuildPolicy.ShouldRebuild(false, false, 0, 0));          // there is no scene yet: build it
		Assert.False(LiveRebuildPolicy.ShouldRebuild(true, false, 99999, 0));      // nothing changed
		Assert.False(LiveRebuildPolicy.ShouldRebuild(true, true, 400, 0));         // an edit 0.4 s ago
		Assert.True(LiveRebuildPolicy.ShouldRebuild(true, true, 600, 0));          // quiet for 0.6 s, rebuilds are cheap
		Assert.False(LiveRebuildPolicy.ShouldRebuild(true, true, 6000, 4000));     // the last rebuild took 4 s: wait 8 s
		Assert.True(LiveRebuildPolicy.ShouldRebuild(true, true, 8100, 4000));
		Assert.Equal(15000.0, LiveRebuildPolicy.QuietMs(60000.0));                  // never more than 15 s
		Assert.Equal(500.0, LiveRebuildPolicy.QuietMs(-5.0));
		// three quick edits and nothing else: one rebuild, a moment after the last (a counter of the polls that would rebuild)
		int rebuilds = 0;
		double last = 1500.0;
		bool dirty = false;
		double sinceChange = 0;
		foreach (int t in Enumerable.Range(0, 200))
		{
			if (t == 5 || t == 9 || t == 12) { dirty = true; sinceChange = 0; }
			else { sinceChange += 200; }
			if (LiveRebuildPolicy.ShouldRebuild(true, dirty, sinceChange, last)) { rebuilds++; dirty = false; }
		}
		Assert.Equal(1, rebuilds);
	}

	[Fact]
	public void TheHostFiltersTheDocumentEventsByItsDocumentAndRebuildsInTheBackground()
	{
		string src = Repo("src/Terra.Plugin/Terra.Plugin/LiveRender.cs");
		Assert.Contains("e.TheObject.Document == _doc", src);
		Assert.Matches(@"e\.Document == _doc", src);
		Assert.Contains("LiveRebuildPolicy.ShouldRebuild", src);
		Assert.Contains("background: true", src);
		Assert.Contains("RhinoRenderScene.Finish", src);
		string scene = Repo("src/Terra.Rhino/Terra.RhinoRender/RhinoRenderScene.cs");
		Assert.Contains("public static PendingCollect Begin(", scene);
		Assert.Contains("System.Threading.Tasks.Task.Run(() => MeshAll(copies, mp))", scene);
		// the blocking Collect is Begin and Finish: one body, not two
		Assert.Contains("PendingCollect p = Begin(doc, objects, o, place, plan, background: false);", scene);
	}

	// ---- QC10-18: the layer that cannot be hidden ---------------------------------------------------------------------------------------------------------------------------

	private sealed class LayerHost : IIntentHost, ILayerIntentHostDetail
	{
		public bool CurrentLayerIsInTheGroup;

		public T Service<T>() where T : class => this as T;
		public void BeginPlan(string title) { }
		public void EndPlan() { }
		public bool UndoPlan() => true;
		public void Report(string text) { }

		public int SetVisible(string group, bool visible) => 3;

		public int SetVisible(string group, bool visible, IList<LayerSkip> notChanged)
		{
			if (CurrentLayerIsInTheGroup && !visible)
			{
				notChanged.Add(new LayerSkip("Terrain::Contours", true));
				return 2;
			}
			return 3;
		}
	}

	private static PlanOutcome Hide(LayerHost host, string phrase, Lang lang)
	{
		IntentEngine engine = new IntentEngine(OperationRegistry.CreateFull());
		IntentContext c = IntentEval.Context("none", lang);
		ParseResult r = engine.Parse(phrase, c);
		Assert.Equal(Decision.Act, r.Decision);
		PlanBuild b = engine.BuildPlan(r, c);
		b.Plan.Preview(r.Language);
		b.Plan.Confirm();
		return b.Plan.Apply(host);
	}

	[Fact]
	public void HidingTheCurrentLayerSaysWhichLayerWasNotHiddenAndWhyInBothLanguages()
	{
		PlanOutcome en = Hide(new LayerHost { CurrentLayerIsInTheGroup = true }, "hide the contours", Lang.En);
		Assert.True(en.Ok);
		string text = en.Messages.Select(m => m.En).First(t => t.Contains("hidden"));
		Assert.Contains("2 layer(s) hidden", text);
		Assert.Contains("Not hidden: Terrain::Contours", text);
		Assert.Contains("current layer cannot be hidden", text);
		PlanOutcome fr = Hide(new LayerHost { CurrentLayerIsInTheGroup = true }, "masque les courbes de niveau", Lang.Fr);
		string textFr = fr.Messages.Select(m => m.Fr).First(t => t.Contains("masqué"));
		Assert.Contains("Non masqué : Terrain::Contours", textFr);
		Assert.Contains("calque courant", textFr);
		// nothing to say when every layer changed
		string plain = Hide(new LayerHost(), "hide the contours", Lang.En).Messages.Select(m => m.En).First(t => t.Contains("hidden"));
		Assert.DoesNotContain("Not hidden", plain);
	}

	[Fact]
	public void TheRhinoHostReportsTheLayersThatLayersModifyRefused()
	{
		string src = Repo("src/Terra.Plugin/Terra.Plugin/IntentHosts.cs");
		Assert.Contains("class LayerIntentHost : ILayerIntentHostDetail", src);
		Assert.Contains("notChanged.Add(new LayerSkip(change.Path, !change.Visible && index == current));", src);
		Assert.Contains("_doc.Layers.CurrentLayerIndex", src);
	}

	// ---- QC10-04 / QC10-10: the messages --------------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheNewMessagesHaveTheirTextsInBothLanguagesWithTheirNumbers()
	{
		bool old = Localization.French;
		try
		{
			Msg[] msgs = { GeodesyMessages.W1260("tokyogeoid"), DownloadFailureMessages.E1261("jp_gsi_gsigeo2011.tif"), DownloadFailureMessages.E1263("OpenTopography", "Unexpected character") };
			Assert.Equal(new[] { "W1260", "E1261", "E1263" }, msgs.Select(m => m.Code));
			foreach (Msg m in msgs)
			{
				Localization.French = false;
				string en = m.ToString();
				Localization.French = true;
				string fr = m.ToString();
				Assert.NotEqual(en, fr);
				Assert.DoesNotContain("{", fr);
				Assert.DoesNotContain("{", en);
				Assert.Contains("[" + m.Code + " ", fr);
				Assert.InRange(int.Parse(m.Code.Substring(1), CultureInfo.InvariantCulture), 1260, 1279);
			}
			Localization.French = false;
			Assert.Contains("unknown vertical system", msgs[0].ToString());
			Assert.Contains("tokyogeoid", msgs[0].ToString());
			Localization.French = true;
			Assert.Contains("système vertical inconnu", msgs[0].ToString());
			Assert.Contains("n'a pas abouti", msgs[1].ToString());
			Assert.Contains("illisible", msgs[2].ToString());
		}
		finally
		{
			Localization.French = old;
		}
	}

	[Fact]
	public void AHeightConversionWithAGridOfUnknownSystemCarriesTheWarningW1260ButAKnownOneDoesNot()
	{
		string folder = Path.Combine(Path.GetTempPath(), "terra-fixt-w1260-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		string file = Path.Combine(folder, "tokyogeoid.txt");
		File.WriteAllText(file, "139.0 140.5 35.0 36.5 0.25 0.25\n" + string.Join("\n", Enumerable.Repeat("37 37 37 37 37 37 37", 7)) + "\n");
		try
		{
			(double x, double y) = ModelCrs.FromLonLat("EPSG:32654", 139.7, 35.7);
			var info = new GridInfo(x, y + 20.0, 2.0, -2.0, 11, 11, -9999f, "EPSG:32654", "");
			var o = new HeightOptions { Mode = (HeightMode)1, Grid = file };
			HeightHandling.Applied a = HeightHandling.Apply(o, new ArraySource(info, Enumerable.Repeat(100f, 121).ToArray()), Aoi.Rect(x + 4, y + 4, x + 16, y + 16));
			Assert.Contains(a.Messages, m => m.Code == "W1260");
			Assert.Contains("unknown vertical system", a.Description);
			// the data state their system: nothing is unknown
			var stated = new GridInfo(x, y + 20.0, 2.0, -2.0, 11, 11, -9999f, "EPSG:32654", "EPSG:6695");
			HeightHandling.Applied b = HeightHandling.Apply(o, new ArraySource(stated, Enumerable.Repeat(100f, 121).ToArray()), Aoi.Rect(x + 4, y + 4, x + 16, y + 16));
			Assert.DoesNotContain(b.Messages, m => m.Code == "W1260");
			Assert.DoesNotContain("unknown vertical system", b.Description);
		}
		finally
		{
			try { Directory.Delete(folder, true); } catch (IOException) { }
		}
	}

	// ---- QC10-10: the grid store -----------------------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheHttpFetchReportsHowManyBytesHaveArrivedAndTheCommandsWireEscAndTheTimeoutMessage()
	{
		Assert.Contains("public long BytesReceived", Repo("src/Terra.Geodesy/Terra.Geodesy/GeoidStore.cs"));
		string heights = Repo("src/Terra.Plugin/Terra.Plugin/TerrainHeights.cs");
		Assert.Contains("RhinoApp.EscapeKeyPressed += onEsc;", heights);
		Assert.Contains("RhinoApp.EscapeKeyPressed -= onEsc;", heights);
		Assert.Contains("heights.method.progress", heights);
		Assert.Contains("fetch.BytesReceived", heights);
		Assert.Contains("cts.IsCancellationRequested ?", heights);
		Assert.Contains("DownloadFailureMessages.E1261", heights);
		string dl = Repo("src/Terra.Plugin/Terra.Plugin/TerrainDownload.cs");
		Assert.Contains("DownloadFailureMessages.E1261(provider.Id)", dl);
		Assert.Contains("DownloadFailureMessages.E1263(provider.Id, ex.Message)", dl);
		Assert.Contains("ex is System.Text.Json.JsonException || ex is System.Xml.XmlException", dl);
		// a timeout is not reported as a cancel by the person
		Assert.Contains("cts.IsCancellationRequested ? Terra.Core.Localization.T(\"cmd.TerrainDownload.4\")", dl);
	}

	// ---- QC10-12: French output of terra height and terra grids ---------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheFrenchListOfHeightMethodsUsesFrenchNumbersCountriesAndNames()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixt-grids-cli-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			// the Netherlands: a national grid that needs a download, sizes with a decimal comma, the country and the system in French
			var fr = Terra.Tests.FixK.KTestKit.RunTerra(dir, "grids", "list", "--lon", "5.12", "--lat", "52.09", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			string all = fr.Out;
			Assert.Matches(@"\d+,\d Mo", all);
			Assert.DoesNotMatch(@"\d+\.\d Mo", all);
			Assert.Contains("(Pays-Bas)", all);
			Assert.Contains("altitude NAP", all);
			Assert.DoesNotContain("(Netherlands)", all);
			Assert.DoesNotContain("NAP height", all);
			var en = Terra.Tests.FixK.KTestKit.RunTerra(dir, "grids", "list", "--lon", "5.12", "--lat", "52.09");
			Assert.Equal(0, en.Code);
			Assert.Contains("(Netherlands)", en.Out);
			Assert.Contains("NAP height", en.Out);
			Assert.Matches(@"\d+\.\d MB", en.Out);
		}
		finally
		{
			try { Directory.Delete(dir, true); } catch (IOException) { }
		}
	}

	[Fact]
	public void TheNamesOfTheHeightSystemsAreWrittenTheFrenchWay()
	{
		HeightMethod m = new HeightMethod { VerticalName = "JGD2011 (vertical) height" };
		Assert.Equal("altitude JGD2011 (vertical)", m.VerticalNameIn(true));
		Assert.Equal("JGD2011 (vertical) height", m.VerticalNameIn(false));
		Assert.Equal("profondeur Sea floor", new HeightMethod { VerticalName = "Sea floor depth" }.VerticalNameIn(true));
		Assert.Equal("Baltic 1977", new HeightMethod { VerticalName = "Baltic 1977" }.VerticalNameIn(true));
		Assert.Equal("", new HeightMethod().VerticalNameIn(true));
		Assert.Equal("height", new HeightMethod { VerticalName = "height" }.VerticalNameIn(true));
	}

	[Fact]
	public void TheHeightCommandTextsAreInTheStringTablesInBothLanguages()
	{
		Assert.Contains("cli.height.result.up", Localization.Table("en").Keys);
		foreach (string key in new[] { "cli.height.result.up", "cli.height.result.down", "cli.height.outside", "cli.height.unknownsystem", "heights.method.progress", "heights.method.cancelled" })
		{
			Assert.NotEqual(Localization.Table("en")[key], Localization.Table("fr")[key]);
		}
		string cli = Repo("src/Terra.Cli/GeoCli.cs");
		Assert.DoesNotContain("The point is outside the grid.", cli);
		Assert.DoesNotContain("heightModel = HeightGrid.FromFile(text, modelId.Length > 0 ? modelId : \"EPSG:5720\");", cli);
		Assert.Contains("FrFormat.RunCulture", cli);
	}

	[Fact]
	public void TerraHeightWithAGridOfUnknownSystemSaysSoInBothLanguagesAndNeverIgn69()
	{
		string folder = Path.Combine(Path.GetTempPath(), "terra-fixt-cli-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		string file = Path.Combine(folder, "tokyogeoid.txt");
		File.WriteAllText(file, "139.0 140.5 35.0 36.5 0.25 0.25\n" + string.Join("\n", Enumerable.Repeat("37 37 37 37 37 37 37", 7)) + "\n");
		try
		{
			var en = Terra.Tests.FixK.KTestKit.RunTerra(folder, "height", "139.7", "35.7", "100", "--grid", file);
			Assert.Equal(0, en.Code);
			Assert.Contains("unknown vertical system", en.Out);
			Assert.DoesNotContain("5720", en.Out);
			Assert.Contains("zeta (tokyogeoid) = 37.0000 m; H = h - zeta = 63.0000 m", en.Out);
			var fr = Terra.Tests.FixK.KTestKit.RunTerra(folder, "height", "139.7", "35.7", "100.5", "--grid", file, "--lang", "fr");
			Assert.Equal(0, fr.Code);
			Assert.Contains("système vertical inconnu", fr.Out);
			Assert.Contains("zêta (tokyogeoid) = 37,0000 m ; H = h - zêta = 63,5000 m", fr.Out);
			var outside = Terra.Tests.FixK.KTestKit.RunTerra(folder, "height", "10", "10", "100", "--grid", file, "--lang", "fr");
			Assert.Equal(2, outside.Code);
			Assert.Contains("hors de la grille", outside.Err);
		}
		finally
		{
			try { Directory.Delete(folder, true); } catch (IOException) { }
		}
	}
}

[Xunit.Collection("Localization")]
internal sealed class FixTFetch : IGridFetch
{
	public byte[] Bytes;
	public int Calls;
	public Exception Throw;
	public TaskCompletionSource<bool> Gate;

	public async Task<byte[]> GetBytesAsync(Uri url, long maxBytes, CancellationToken ct)
	{
		Interlocked.Increment(ref Calls);
		if (Gate != null)
		{
			await Gate.Task.ConfigureAwait(false);
		}
		ct.ThrowIfCancellationRequested();
		if (Throw != null)
		{
			throw Throw;
		}
		return Bytes;
	}
}

[Collection("NetworkGate")]
public sealed class FixTGridStoreTests : IDisposable
{
	private readonly string _grids = Path.Combine(Path.GetTempPath(), "terra-fixt-store-" + Guid.NewGuid().ToString("N"));
	private readonly string _old;

	public FixTGridStoreTests()
	{
		Directory.CreateDirectory(_grids);
		_old = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _grids);
		GeoidStore.ForgetLoaded();
		NetworkGate.SetOnlineDataSource(() => true);
	}

	public void Dispose()
	{
		NetworkGate.SetOnlineDataSource(null);
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _old);
		GeoidStore.ForgetLoaded();
		try { Directory.Delete(_grids, true); } catch (IOException) { }
	}

	private static byte[] Jp() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "national_grids", "jp_gsi_gsigeo2011.tif"));

	[Fact]
	public async Task TwoDownloadsOfTheSameGridAtOnceDoNotShareAPartFileAndBothSucceed()
	{
		GeoidGrid g = GeoidCatalog.ByFile("jp_gsi_gsigeo2011.tif");
		byte[] bytes = Jp();
		// the race is a matter of a few microseconds: many rounds, each in an empty folder (the first version, which deleted a file to make room for its own, failed about one round in five)
		for (int round = 0; round < 40; round++)
		{
			string folder = Path.Combine(_grids, "r" + round);
			Directory.CreateDirectory(folder);
			Environment.SetEnvironmentVariable("TERRA_GRID_DIR", folder);
			GeoidStore.ForgetLoaded();
			var gate = new TaskCompletionSource<bool>();
			var fetch = new FixTFetch { Bytes = bytes, Gate = gate };
			Task<HeightGrid> a = Task.Run(() => GeoidStore.DownloadAsync(g, true, fetch));
			Task<HeightGrid> b = Task.Run(() => GeoidStore.DownloadAsync(g, true, fetch));
			while (Volatile.Read(ref fetch.Calls) < 2)
			{
				await Task.Delay(1);
			}
			gate.SetResult(true);
			HeightGrid ga = await a;
			HeightGrid gb = await b;
			Assert.NotNull(ga);
			Assert.NotNull(gb);
			Assert.True(GeoidStore.IsCached(g));
			Assert.Empty(Directory.GetFiles(folder, "*.part"));
			Assert.Equal(new[] { "jp_gsi_gsigeo2011.tif" }, Directory.GetFiles(folder).Select(Path.GetFileName).ToArray());
		}
	}

	[Fact]
	public async Task ADamagedFileOfTheNameOfAGridIsReplacedByTheCheckedDownload()
	{
		GeoidGrid g = GeoidCatalog.ByFile("jp_gsi_gsigeo2011.tif");
		byte[] bytes = Jp();
		byte[] damaged = (byte[])bytes.Clone();
		damaged[damaged.Length / 2] ^= 0x5A;
		File.WriteAllBytes(GeoidStore.PathOf(g), damaged);
		GeoidStore.ForgetLoaded();
		Assert.Null(GeoidStore.TryLoad(g));
		HeightGrid hg = await GeoidStore.DownloadAsync(g, true, new FixTFetch { Bytes = bytes });
		Assert.NotNull(hg);
		Assert.Equal(bytes, File.ReadAllBytes(GeoidStore.PathOf(g)));
		Assert.Empty(Directory.GetFiles(_grids, "*.part"));
	}

	[Fact]
	public async Task ACancelledOrFailedDownloadLeavesNoPartFileAndNoGrid()
	{
		GeoidGrid g = GeoidCatalog.ByFile("jp_gsi_gsigeo2011.tif");
		var cts = new CancellationTokenSource();
		cts.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GeoidStore.DownloadAsync(g, true, new FixTFetch { Bytes = Jp() }, cts.Token));
		await Assert.ThrowsAsync<TimeoutException>(() => GeoidStore.DownloadAsync(g, true, new FixTFetch { Throw = new TimeoutException("slow") }));
		Assert.Empty(Directory.GetFiles(_grids));
		Assert.False(GeoidStore.IsCached(g));
	}
}
