using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 M-8 and m-3: every dialog scrolls, is clamped to the screen, keeps its buttons outside the scrolling area, and fits a 1366 x 768 screen at 150 % text scale (910 x 512 logical pixels).</summary>
public class UiLayoutTests
{
	private const double ScreenW = 1366 / 1.5;

	private const double ScreenH = 768 / 1.5;

	[Theory]
	[InlineData(1366, 768, 1.5)]
	[InlineData(1280, 720, 1.5)]
	[InlineData(1366, 768, 1.0)]
	[InlineData(1920, 1080, 1.0)]
	[InlineData(3840, 2160, 2.0)]
	public void PictureFit_theFigurePreviewShrinksWithTheWindowAndKeepsItsProportions(int sw, int sh, double scale)
	{
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, sw / scale, sh / scale, 640, 480, 1000, 720);
		PictureFit.Size(r.Width, r.Height, out int w, out int h);
		Assert.InRange(h, PictureFit.MinHeight, PictureFit.FullHeight);
		Assert.True(w <= PictureFit.FullWidth && w > 0);
		Assert.InRange(Math.Abs((double)w / h - (double)PictureFit.FullWidth / PictureFit.FullHeight), 0, 0.01);
		if (h > PictureFit.MinHeight)
		{
			// above the minimum, the picture and everything under it fit in the body of the window, so nothing needs the scroll bar
			Assert.True(h + PictureFit.UnderPictureHeight + PictureFit.FrameHeight <= r.Height, sw + "x" + sh + ": " + h + " in " + r.Height);
		}
		Assert.True(w <= r.Width * PictureFit.MaxWidthShare + 1);
	}

	[Fact]
	public void PictureFit_theSmallScreenGetsASmallerPictureThanTheBigOne_andNeverGrowsPastNaturalSize()
	{
		PictureFit.Size(819, 460, out int sw, out int sh);
		PictureFit.Size(1000, 720, out int bw, out int bh);
		PictureFit.Size(4000, 3000, out int hw, out int hh);
		Assert.True(sh < bh && sw < bw);
		Assert.True(sh < PictureFit.FullHeight);
		Assert.Equal(PictureFit.FullHeight, hh);
		Assert.Equal(PictureFit.FullWidth, hw);
		int prev = 0;
		for (int h = 300; h <= 1400; h += 25)
		{
			PictureFit.Size(1000, h, out _, out int ph);
			Assert.True(ph >= prev);
			prev = ph;
		}
	}

	[Fact]
	public void TheSmallScreenWindowFitsInsideTheScreen_forEveryDialogSizeChoice()
	{
		var choices = new[] { (640, 480, 1000, 720), (760, 520, 1100, 780), (560, 400, 760, 600), (480, 400, 640, 620), (420, 240, 520, 420) };
		foreach (var (minW, minH, defW, defH) in choices)
		{
			WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, ScreenW, ScreenH, minW, minH, defW, defH);
			Assert.True(r.Width <= ScreenW && r.Height <= ScreenH);
			Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
			Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= ScreenW + 1 && r.Y + r.Height <= ScreenH + 1);
		}
	}

	private static readonly string[] DialogFiles =
	{
		"IntentDialog", "EnvDialog", "FigureDialog", "PlantsDialog", "MaterialDialog", "SunDialog", "FloraDialog", "TerrainWizard", "RenderDialog", "RampEditorDialog", "BlockDialog", "ResultDialog", "CityDialog", "SettingsDialog", "PlaceDialog", "CrsChooserDialog",
	};

	private static string Dialog(string name) => SourceTree.Code(SourceTree.Path_("src/Terra.UI/Terra.UI/" + name + ".cs"));

	[Fact]
	public void EveryDialogOfTheUiLibraryIsCovered()
	{
		var found = SourceTree.Files("src/Terra.UI").Where(f => Regex.IsMatch(File.ReadAllText(f), @"class \w+ : Dialog<")).Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(n => n).ToList();
		Assert.Equal(DialogFiles.OrderBy(n => n).ToList(), found);
		foreach (string f in SourceTree.Files("src/Terra.Plugin").Concat(SourceTree.Files("src/Terra.Gh")))
		{
			Assert.False(Regex.IsMatch(File.ReadAllText(f), @"class \w+ : (Dialog|Form)\b"), "a dialog outside Terra.UI is not covered by the layout guard: " + Path.GetFileName(f));
		}
	}

	[Fact]
	public void TheOnlyInlineDialogIsTheNameThisAreaPrompt()
	{
		var found = SourceTree.RhinoLayer().SelectMany(f => Regex.Matches(SourceTree.Code(f), @"new Dialog<\w+>\(\)").Cast<Match>().Select(m => SourceTree.Name(f))).ToList();
		Assert.Equal(new[] { "TerrainWizard.cs" }, found);
	}

	[Fact]
	public void EveryDialogIsClampedToTheScreen_resizable_andScrolls()
	{
		foreach (string d in DialogFiles)
		{
			string text = Dialog(d);
			if (d == "ResultDialog")
			{
				// a small card of three buttons under a short summary; it places itself inside the working area (CardPlacement)
				Assert.Contains("CardPlacement.Position(", text);
				Assert.Contains("WindowPlacement.Rect", text);
				continue;
			}
			// the one fixed-size window of the library is the three-control "name this area" prompt inside the wizard (a label, a text box, two buttons)
			string resizeCheck = d == "TerrainWizard" ? text.Replace("((Window)obj).Resizable = false;", "") : text;
			Assert.DoesNotContain("Resizable = false", resizeCheck);
			Assert.Contains("Resizable = true", text.Replace("(Window)this).Resizable = true", "Resizable = true"));
			Assert.True(text.Contains("WindowPlacement.") || text.Contains("DialogModel.WindowSize("), d + " is not clamped to the working area");
			Assert.True(text.Contains("FormLayout.Scroll(") || text.Contains("new Scrollable"), d + " has no scroll bar");
			Assert.True(text.Contains("MinimumSize"), d + " has no minimum size");
			// a window is never given a fixed size larger than the small screen
			foreach (Match m in Regex.Matches(text, @"(?<![\w.])(?:ClientSize|Size) = new Size\((\d+),\s*(\d+)\)"))
			{
				int w = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
				int h = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
				Assert.True(w <= 600 && h <= 460 || text.Contains("PictureFit") || d == "TerrainWizard" || d == "MaterialDialog" || d == "RampEditorDialog", d + " has a fixed " + w + "x" + h + " control or window");
			}
		}
	}

	[Fact]
	public void FigureDialog_theAdjustPageScrollsOnBothSides_thePictureFollowsTheWindow_andTheButtonRowIsOutsideTheScroll()
	{
		string t = Dialog("FigureDialog");
		Assert.Contains("_leftScroll = new Scrollable", t);
		Assert.Contains("Content = left", t);
		Assert.Contains("PictureFit.Size(", t);
		Assert.Contains("SizeChanged += delegate { FitPicture(); }", t);
		Assert.DoesNotContain("_picture.Size = new Size(340, 440)", t);
		int adjust = t.IndexOf("private void ShowAdjust()", StringComparison.Ordinal);
		int body = t.IndexOf("new TableRow(body) { ScaleHeight = true }", adjust, StringComparison.Ordinal);
		int buttons = t.IndexOf("new TableRow(ButtonsRow(true))", adjust, StringComparison.Ordinal);
		Assert.True(adjust > 0 && body > adjust && buttons > body, "the button row is a separate row under the scrolling body");
		Assert.Contains("fig.ui.exit", t);
		Assert.Contains("fig.ui.back", t);
	}

	[Fact]
	public void MaterialDialog_theButtonsSitBelowTheTabsNotInsideTheScrolledContent()
	{
		string t = Dialog("MaterialDialog");
		int buildMat = t.IndexOf("private Control BuildMaterialTab()", StringComparison.Ordinal);
		int buildSky = t.IndexOf("private Control BuildSkyTab()", StringComparison.Ordinal);
		int fill = t.IndexOf("private void FillList()", StringComparison.Ordinal);
		Assert.True(buildMat > 0 && buildSky > buildMat && fill > buildSky);
		string matTab = t.Substring(buildMat, buildSky - buildMat);
		string skyTab = t.Substring(buildSky, fill - buildSky);
		Assert.DoesNotContain("new TableRow(buttons)", matTab);
		Assert.DoesNotContain("new TableRow(buttons)", skyTab);
		Assert.Contains("_materialButtons = buttons", matTab);
		Assert.Contains("_skyButtons = buttons", skyTab);
		Assert.Contains("new TableRow(_tabs) { ScaleHeight = true }", t);
		Assert.Contains("new TableRow(_buttonHost)", t);
		Assert.Contains("mat.dlg.apply", matTab);
		Assert.Contains("mat.dlg.close", matTab);
		Assert.Contains("mat.dlg.close", skyTab);
	}

	[Fact]
	public void BlockDialog_isClampedAndScrolls()
	{
		string t = Dialog("BlockDialog");
		Assert.Contains("Resizable = true", t);
		Assert.Contains("WindowPlacement.Compute(", t);
		Assert.Contains("FormLayout.Scroll(", t);
		Assert.DoesNotContain("AutoSize = true", t);
	}

	[Fact]
	public void TheModuleDialogsKeepTheirButtonRowOutsideTheScrollingBody_andOfferExit()
	{
		foreach (string d in new[] { "SunDialog", "EnvDialog", "RenderDialog", "PlantsDialog", "FloraDialog", "CityDialog", "IntentDialog" })
		{
			string t = Dialog(d);
			Assert.True(t.Contains("ScaleHeight = true"), d + ": the body must take the free height so the button row keeps its place");
			Assert.Matches(@"(?i)(exit|close|cancel|abort)", t);
		}
	}

	[Fact]
	public void TheMaterialAndBlockDialogsHaveAnAbortButton_soEscIsAWayOut()
	{
		string material = Dialog("MaterialDialog");
		Assert.Contains("_closeButtons", material);
		Assert.Contains("AbortButton = _closeButtons[tab == 1 ? 1 : 0]", material);
		Assert.DoesNotContain("AbortButton = null", material);
		string block = Dialog("BlockDialog");
		Assert.Contains("AbortButton = val3", block);
		Assert.DoesNotContain("AbortButton = null", block);
	}
}
