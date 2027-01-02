using System.IO;
using Xunit;
using static Terra.Tests.FixAM.AmKit;

namespace Terra.Tests.FixAM;

/// <summary>Lane AM-1: stereo pictures from the command line. Library level: no headset, no Rhino.</summary>
public sealed class AmStereoTests
{
	[Fact]
	public void ImageIsSideBySide_TheEyesDiffer_AndNoEyeDistanceMakesThemTheSame()
	{
		string d = Dir();
		try
		{
			string f = Path.Combine(d, "s.png");
			Assert.True(Run(out string t, Demo("15:00", "image", "--width", "64", "--view", "street", "--stereo", "--ipd", "0.5", "--out", f)) == 0, t);
			var p = ReadPng(f);
			Assert.Equal((128, 36), (p.W, p.H));
			Assert.NotEqual(Cut(p, 0, 0, 64, 36), Cut(p, 64, 0, 64, 36));
			Assert.True(Run(out t, Demo("15:00", "image", "--width", "64", "--view", "street", "--stereo", "--ipd", "0", "--out", f)) == 0, t);
			p = ReadPng(f);
			Assert.Equal(Cut(p, 0, 0, 64, 36), Cut(p, 64, 0, 64, 36));
			// without an eye distance each half is the ordinary picture
			string mono = Path.Combine(d, "m.png");
			Assert.True(Run(out t, Demo("15:00", "image", "--width", "64", "--view", "street", "--out", mono)) == 0, t);
			Assert.Equal(ReadPng(mono).Px, Cut(p, 0, 0, 64, 36));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void PanoramaIsOverAndUnder_TheEyesDiffer_AndNoEyeDistanceMakesThemTheSame()
	{
		string d = Dir();
		try
		{
			string f = Path.Combine(d, "s.png");
			// without --ipd the eyes are 64 mm apart
			Assert.True(Run(out string t, Demo("15:00", "panorama", "--width", "64", "--stereo", "--out", f)) == 0, t);
			var p = ReadPng(f);
			Assert.Equal((64, 64), (p.W, p.H));
			Assert.NotEqual(Cut(p, 0, 0, 64, 32), Cut(p, 0, 32, 64, 32));
			Assert.True(Run(out t, Demo("15:00", "panorama", "--width", "64", "--stereo", "--ipd", "0", "--out", f)) == 0, t);
			p = ReadPng(f);
			Assert.Equal(Cut(p, 0, 0, 64, 32), Cut(p, 0, 32, 64, 32));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void APanoramaViewOfTheImageCommandIsOverAndUnderToo()
	{
		string d = Dir();
		try
		{
			string f = Path.Combine(d, "s.png");
			Assert.True(Run(out string t, Demo("15:00", "image", "--width", "64", "--aspect", "2:1", "--view", "panorama", "--stereo", "--out", f)) == 0, t);
			var p = ReadPng(f);
			Assert.Equal((64, 64), (p.W, p.H));
			Assert.Equal(2, Run(out t, Demo("15:00", "image", "--width", "64", "--view", "panorama", "--flare", "--out", f)));
			Assert.Contains("--flare", t);
		}
		finally { Directory.Delete(d, true); }
	}

	[Theory]
	[InlineData("-0.064")]
	[InlineData("64")]
	public void AnEyeDistanceOutOfRangeIsRefused(string ipd)
	{
		string d = Dir();
		try
		{
			string f = Path.Combine(d, "s.png");
			Assert.Equal(3, Run(out string t, Demo("15:00", "image", "--width", "64", "--stereo", "--ipd", ipd, "--out", f)));
			Assert.Contains("E1225", t);
			Assert.False(File.Exists(f));
		}
		finally { Directory.Delete(d, true); }
	}

	[Theory]
	[InlineData("image", "--ipd", "0.064")]
	[InlineData("panorama", "--stereo", "--cube")]
	[InlineData("batch", "--stereo", "")]
	[InlineData("export", "--stereo", "")]
	public void OptionsThatCannotWorkAreRefused(string command, string option, string extra)
	{
		string d = Dir();
		try
		{
			string f = Path.Combine(d, "s.png");
			string[] more = option == "--ipd" ? new[] { command, option, extra, "--out", f } : extra == "--cube" ? new[] { command, option, extra, Path.Combine(d, "cube") } : new[] { command, option, "--views", f, "--out", f };
			Assert.Equal(2, Run(out string t, Demo("15:00", more)));
			Assert.Contains("--stereo", t);
			Assert.DoesNotContain("Unknown option", t);
			Assert.Empty(Directory.GetFiles(d));
		}
		finally { Directory.Delete(d, true); }
	}
}
