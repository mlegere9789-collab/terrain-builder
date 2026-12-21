using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using GeoBox = Terra.AnyPlace.GeoBox;
using Provider = Terra.AnyPlace.Provider;
using ProviderKind = Terra.AnyPlace.ProviderKind;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO.Download;
using Terra.Pipeline;

internal static class ImageryCli
{
	private static string Opt(string[] a, string name, string dflt)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return dflt;
		}
		return a[num + 1];
	}

	private static bool Flag(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static double[] Nums(string s)
	{
		return (from x in s.Split(',', StringSplitOptions.RemoveEmptyEntries)
			select double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
	}

	public static int Run(string[] a)
	{
		string text = Opt(a, "--bbox", "");
		string text2 = Opt(a, "--out", "");
		if (text.Length == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra imagery --bbox xmin,ymin,xmax,ymax --crs EPSG:n|4326 [--provider id] [--out <dir>] [--resolution m_per_px] [--layer NAME] [--service URL] [--offline] [--cache <dir>] [--list]");
			return 2;
		}
		double[] array;
		try
		{
			array = Nums(text);
		}
		catch (FormatException)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + Localization.T("cli.err.bbox4"));
			return 2;
		}
		if (array.Length != 4)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + Localization.T("cli.err.bbox4"));
			return 2;
		}
		double xmin = array[0];
		double ymin = array[1];
		double xmax = array[2];
		double ymax = array[3];
		GeoBox? geoBox = PlaceDownload.BoxOf(Opt(a, "--crs", ""), array, out string boxProblem);
		if (!geoBox.HasValue)
		{
			Console.Error.WriteLine(boxProblem);
			return 2;
		}
		Provider chosen = PlaceDownload.Choose(a, geoBox.Value, ProviderKind.Imagery, out string chooseProblem);
		if (chosen == null)
		{
			Console.Error.WriteLine(chooseProblem);
			return 2;
		}
		if (!PlaceDownload.IsIgnService(chosen))
		{
			return PlaceDownload.Generic(a, chosen, geoBox.Value, ProviderKind.Imagery);
		}
		Console.WriteLine(Localization.F("cli.download.provider", chosen.Id, chosen.Name, chosen.Crs));
		(xmin, ymin, xmax, ymax) = IgnTileIndexClient.BoxFromWgs84(geoBox.Value.South, geoBox.Value.West, geoBox.Value.North, geoBox.Value.East);
		TextureOptions textureOptions = new TextureOptions
		{
			IgnImagery = true
		};
		try
		{
			string text3 = Opt(a, "--resolution", "");
			if (text3 != null && text3.Length > 0)
			{
				textureOptions.ImageryResolution = double.Parse(text3, CultureInfo.InvariantCulture);
			}
			if (!OptionRanges.Check("Texture.ImageryResolution", textureOptions.ImageryResolution, out string _))
			{
				throw new TerraException(JobValidator.E192("Texture.ImageryResolution", textureOptions.ImageryResolution.ToString("R", CultureInfo.InvariantCulture), OptionRanges.For("Texture.ImageryResolution").Describe()));
			}
		}
		catch (FormatException)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + Localization.T("cli.err.resolution"));
			return 2;
		}
		catch (TerraException ex3)
		{
			Console.Error.WriteLine(ex3.Msg);
			return 2;
		}
		string text4 = Opt(a, "--layer", "");
		if (text4 != null && text4.Length > 0)
		{
			textureOptions.ImageryLayer = text4;
		}
		string text5 = Opt(a, "--service", "");
		if (text5 != null && text5.Length > 0)
		{
			textureOptions.ImageryService = text5;
		}
		textureOptions.ImageryOffline = Flag(a, "--offline");
		if (!textureOptions.ImageryOffline && !Flag(a, "--online"))
		{
			Console.Error.WriteLine(NetworkGate.Refused("data.geopf.fr").ToString() + "  (add --online to allow the request, or --offline to use saved copies only)");
			return 2;
		}
		if (!textureOptions.ImageryOffline)
		{
			NetworkGate.SetOnlineDataSource(() => true);
		}
		string text6 = Opt(a, "--cache", text2);
		if (text6.Length > 0)
		{
			textureOptions.ImageryCacheDir = text6;
		}
		IgnImageryOptions ignImageryOptions;
		try
		{
			ignImageryOptions = ImageryStage.OptionsFor(textureOptions);
		}
		catch (TerraException ex4)
		{
			Console.Error.WriteLine(ex4.Msg.ToString());
			return 2;
		}
		ignImageryOptions.AllowInsecureHttp = Flag(a, "--allow-http");
		bool flag2 = Flag(a, "--list") || text2.Length == 0;
		using HttpClient http = SafeHttp.NewClient(TimeSpan.FromSeconds(120.0), (Uri from, Uri to) => NetworkGate.IsIgnEndpoint(to.AbsoluteUri) || SafeHttp.SameSiteHttps(from, to));
		IgnImageryClient ignImageryClient = new IgnImageryClient(http, ignImageryOptions);
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			Console.CancelKeyPress += delegate(object? _, ConsoleCancelEventArgs e)
			{
				e.Cancel = true;
				cts.Cancel();
			};
			try
			{
				IgnImageryClient.GridPlan gridPlan = ignImageryClient.Plan(xmin, ymin, xmax, ymax);
				Console.WriteLine($"{gridPlan.Tiles.Count} request(s), {gridPlan.Width} x {gridPlan.Height} px at {ignImageryOptions.Resolution.ToString("0.###", CultureInfo.InvariantCulture)} m per pixel, layer {ignImageryOptions.Layer}");
				if (flag2)
				{
					foreach (IgnImageryClient.TilePlan tile in gridPlan.Tiles)
					{
						Console.WriteLine(tile.Url);
					}
					if (text2.Length == 0 && !Flag(a, "--list"))
					{
						Console.Error.WriteLine("Nothing downloaded: give --out <dir> to download.");
					}
					return 0;
				}
				ImageryResult result = ignImageryClient.FetchAsync(xmin, ymin, xmax, ymax, delegate(string p)
				{
					Console.Error.Write("\r" + p + "   ");
				}, cts.Token).GetAwaiter().GetResult();
				Console.Error.WriteLine();
				foreach (ImageryImage image in result.Images)
				{
					Console.WriteLine($"{(result.Requests.All((ImageryRequest q) => q.FromCache) ? "cached" : "downloaded"),-10} {image.Path}  {image.Width}x{image.Height}  bbox {image.XMin.ToString("0.###", CultureInfo.InvariantCulture)},{image.YMin.ToString("0.###", CultureInfo.InvariantCulture)},{image.XMax.ToString("0.###", CultureInfo.InvariantCulture)},{image.YMax.ToString("0.###", CultureInfo.InvariantCulture)}  sha256 {image.Sha256}  world file {Path.GetFileName(image.WorldFile)}");
				}
				foreach (Msg message in result.Messages)
				{
					Console.WriteLine(message);
				}
				Console.WriteLine("Data credit: " + result.CreditLine + ".");
				return result.AllBlank ? 5 : 0;
			}
			catch (IgnDownloadException ex4)
			{
				Console.Error.WriteLine();
				Console.Error.WriteLine(ex4.Msg);
				return 2;
			}
			catch (TerraException ex5)
			{
				Console.Error.WriteLine();
				Console.Error.WriteLine(ex5.Msg);
				return 2;
			}
			catch (OperationCanceledException)
			{
				Console.Error.WriteLine("\nCancelled. Pictures already fetched stay in the cache.");
				return 130;
			}
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
	}
}
