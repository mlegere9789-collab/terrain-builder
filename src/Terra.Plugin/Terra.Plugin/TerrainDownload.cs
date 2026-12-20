using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.IO.Download;
using Terra.Pipeline;

namespace Terra.Plugin;

public sealed class TerrainDownload : TerraCommand
{
	public override string EnglishName => "TerrainDownload";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		return DownloadCore(doc);
	}

	internal static Result DownloadCore(RhinoDoc doc)
	{
		//IL_01bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Expected O, but got Unknown
		//IL_0083: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Invalid comparison between Unknown and I4
		//IL_060c: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0091: Invalid comparison between Unknown and I4
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_0326: Unknown result type (might be due to invalid IL or missing references)
		//IL_0346: Unknown result type (might be due to invalid IL or missing references)
		//IL_0443: Unknown result type (might be due to invalid IL or missing references)
		//IL_045e: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_056b: Unknown result type (might be due to invalid IL or missing references)
		Job job = TerraPlugin.Instance.LoadDefaults();
		if (job.Aoi == null)
		{
			RhinoApp.WriteLine("Choose an area first (Terrain, TerrainPickArea or TerrainLocate).");
			return (Result)3;
		}
		// one gate for everything that goes online: the Online data switch, and the area read in its own coordinate system
		if (!NetworkGate.IsOpen(NetPurpose.Download))
		{
			RhinoApp.WriteLine(NetworkGate.Refused("data.geopf.fr").ToString());
			return (Result)3;
		}
		if (!IgnAccess.TryBox(job, out double ignX0, out double ignY0, out double ignX1, out double ignY1, out Msg ignProblem))
		{
			RhinoApp.WriteLine(ignProblem.ToString());
			return (Result)3;
		}
		NetworkGate.Record(NetPurpose.Download, "data.geopf.fr");
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt("Product");
		((GetBaseClass)val).AddOptionList("Product", (IEnumerable<string>)new string[5] { "MNT", "MNS", "MNH", "PointCloud", "Imagery" }, 0);
		((GetBaseClass)val).AcceptNothing(true);
		GetResult val2 = val.Get();
		if ((int)val2 == 1)
		{
			return (Result)1;
		}
		int num = (((int)val2 == 3) ? ((GetBaseClass)val).Option().CurrentListOptionIndex : 0);
		if (num == 4)
		{
			return ImageryCore(job, ignX0, ignY0, ignX1, ignY1);
		}
		IgnProduct product = (new IgnProduct[4]
		{
			IgnProduct.Mnt,
			IgnProduct.Mns,
			IgnProduct.Mnh,
			IgnProduct.PointCloud
		})[num];
		CancellationTokenSource qcts;
		CancellationTokenSource cts;
		using (HttpClient http = SafeHttp.NewClient(TimeSpan.FromSeconds(120.0), (Uri from, Uri to) => NetworkGate.IsIgnEndpoint(to.AbsoluteUri) || SafeHttp.SameSiteHttps(from, to)))
		{
			IgnServiceOptions options = new IgnServiceOptions();
			string cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TerrainBuilder", "tile-index");
			RequestThrottle throttle = new RequestThrottle(new DownloadOptions().MaxRequestsPerSecond);
			IgnTileIndexClient index = new IgnTileIndexClient(http, options, throttle)
			{
				CacheDir = cacheDir
			};
			qcts = new CancellationTokenSource();
			try
			{
				RhinoApp.EscapeKeyPressed += OnQueryEsc;
				IReadOnlyList<IgnTile> tiles;
				try
				{
					Task<IReadOnlyList<IgnTile>> task = Task.Run(() => index.QueryAsync(product, ignX0, ignY0, ignX1, ignY1, qcts.Token));
					while (!task.IsCompleted)
					{
						RhinoApp.Wait();
						Thread.Sleep(50);
					}
					tiles = task.GetAwaiter().GetResult();
				}
				catch (IgnDownloadException ex)
				{
					RhinoApp.WriteLine(ex.Msg.ToString());
					return (Result)3;
				}
				catch (OperationCanceledException)
				{
					RhinoApp.WriteLine("Tile search cancelled.");
					return (Result)1;
				}
				finally
				{
					RhinoApp.EscapeKeyPressed -= OnQueryEsc;
				}
				foreach (IgnTile item in tiles)
				{
					DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(4, 3);
					defaultInterpolatedStringHandler.AppendFormatted(item.Name);
					defaultInterpolatedStringHandler.AppendLiteral("  ");
					long? size = item.Size;
					object value;
					if (size.HasValue)
					{
						long valueOrDefault = size.GetValueOrDefault();
						value = $"{(double)valueOrDefault / 1000000.0:F1} MB";
					}
					else
					{
						value = "size unknown";
					}
					defaultInterpolatedStringHandler.AppendFormatted((string?)value);
					defaultInterpolatedStringHandler.AppendLiteral("  ");
					defaultInterpolatedStringHandler.AppendFormatted((item.Sha256 != null) ? "checksum published" : "no published checksum");
					RhinoApp.WriteLine(defaultInterpolatedStringHandler.ToStringAndClear());
				}
				RhinoApp.WriteLine(DownloadMessages.I607(tiles.Count, tiles.Sum((IgnTile t) => t.Size.GetValueOrDefault())).ToString());
				if (tiles.Count == 0)
				{
					return (Result)0;
				}
				string dlDir = Ui.PickFolder("Download the tiles into this folder");
				if (dlDir == null)
				{
					return (Result)1;
				}
				cts = new CancellationTokenSource();
				try
				{
					RhinoApp.EscapeKeyPressed += OnEsc;
					IgnDownloader dl = new IgnDownloader(http, new DownloadOptions(), null, null, throttle);
					Task<IReadOnlyList<DownloadResult>> task2;
					try
					{
						string dlText = "";
						string text = "";
						task2 = Task.Run(() => dl.DownloadAsync(tiles, dlDir, delegate(DownloadProgress p)
						{
							dlText = $"{p.Name} {p.Phase} {(double)p.Bytes / 1000000.0:F1} MB";
						}, cts.Token));
						while (!task2.IsCompleted)
						{
							RhinoApp.Wait();
							Thread.Sleep(50);
							if (dlText != text)
							{
								text = dlText;
								((TextWriter)(object)RhinoApp.CommandLineOut).Write("\r" + text + "   ");
							}
						}
					}
					finally
					{
						RhinoApp.EscapeKeyPressed -= OnEsc;
					}
					if (task2.IsFaulted)
					{
						RhinoApp.WriteLine("\nThe download failed: " + task2.Exception.GetBaseException().Message + " Partial files are kept and resume next time.");
						return (Result)3;
					}
					if (task2.IsCanceled)
					{
						RhinoApp.WriteLine("\nDownload stopped; partial files are kept and resume next time.");
						return (Result)1;
					}
					int num2 = 0;
					foreach (DownloadResult item2 in task2.Result)
					{
						RhinoApp.WriteLine($"{item2.Status,-14} {item2.Tile.Name}  {(item2.ChecksumVerified ? "checksum verified" : "checksum not verified")}");
						if (item2.Status == DownloadStatus.Failed)
						{
							num2++;
							if (item2.Message != null)
							{
								RhinoApp.WriteLine("  " + item2.Message);
							}
						}
					}
					if (num2 > 0 && num2 == task2.Result.Count)
					{
						RhinoApp.WriteLine("No tile could be downloaded. Check the network (a proxy that needs a password is a common cause); partial files are kept and resume next time.");
						return (Result)3;
					}
					if (num2 > 0)
					{
						RhinoApp.WriteLine($"{num2} tile(s) failed; run the command again to resume.");
					}
					new RecentStore().Touch(dlDir, RecentKind.Folder);
					TerraPlugin.Instance.LastDownloadFolder = dlDir;
					RhinoApp.WriteLine("Data credit: IGN - Programme LiDAR HD, Licence Ouverte / Etalab 2.0. Add the folder in the wizard or with TerrainBuild Folder.");
					return (Result)0;
				}
				finally
				{
					if (cts != null)
					{
						((IDisposable)cts).Dispose();
					}
				}
			}
			finally
			{
				if (qcts != null)
				{
					((IDisposable)qcts).Dispose();
				}
			}
		}
		void OnEsc(object? s, EventArgs e)
		{
			cts.Cancel();
		}
		void OnQueryEsc(object? s, EventArgs e)
		{
			qcts.Cancel();
		}
	}

	private static Result ImageryCore(Job job, double ignX0, double ignY0, double ignX1, double ignY1)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Expected O, but got Unknown
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Invalid comparison between Unknown and I4
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Invalid comparison between Unknown and I4
		//IL_01ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_0200: Unknown result type (might be due to invalid IL or missing references)
		//IL_024a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0388: Unknown result type (might be due to invalid IL or missing references)
		Aoi a = job.Aoi;
		GetNumber val = new GetNumber();
		((GetBaseClass)val).SetCommandPrompt("Ground resolution in metres per pixel (0.05 to 10; the source images are 0.2 m)");
		val.SetLowerLimit(0.05, false);
		val.SetUpperLimit(10.0, false);
		((GetBaseClass)val).SetDefaultNumber(job.Texture.ImageryResolution);
		((GetBaseClass)val).AcceptNothing(true);
		GetResult val2 = val.Get();
		if ((int)val2 == 1)
		{
			return (Result)1;
		}
		double imageryResolution = (((int)val2 == 4) ? ((GetBaseClass)val).Number() : job.Texture.ImageryResolution);
		string text2 = Ui.PickFolder("Download the orthophotographs into this folder (it is also their cache)");
		if (text2 == null)
		{
			return (Result)1;
		}
		TextureOptions t = new TextureOptions
		{
			IgnImagery = true,
			ImageryResolution = imageryResolution,
			ImageryLayer = job.Texture.ImageryLayer,
			ImageryCacheDir = text2,
			ImageryService = job.Texture.ImageryService
		};
		CancellationTokenSource cts;
		using (HttpClient http = SafeHttp.NewClient(TimeSpan.FromSeconds(120.0), (Uri from, Uri to) => NetworkGate.IsIgnEndpoint(to.AbsoluteUri) || SafeHttp.SameSiteHttps(from, to)))
		{
			IgnImageryClient client = new IgnImageryClient(http, ImageryStage.OptionsFor(t));
			cts = new CancellationTokenSource();
			try
			{
				RhinoApp.EscapeKeyPressed += OnEsc;
				string text = "";
				string text3 = "";
				Task<ImageryResult> task;
				try
				{
					task = Task.Run(() => client.FetchAsync(ignX0, ignY0, ignX1, ignY1, delegate(string p)
					{
						text = p;
					}, cts.Token));
					while (!task.IsCompleted)
					{
						RhinoApp.Wait();
						Thread.Sleep(50);
						if (text != text3)
						{
							text3 = text;
							((TextWriter)(object)RhinoApp.CommandLineOut).Write("\r" + text3 + "   ");
						}
					}
				}
				finally
				{
					RhinoApp.EscapeKeyPressed -= OnEsc;
				}
				if (task.IsCanceled)
				{
					RhinoApp.WriteLine("\nImagery download stopped; the pictures already fetched stay in the folder.");
					return (Result)1;
				}
				if (task.IsFaulted)
				{
					Exception baseException = task.Exception.GetBaseException();
					if (baseException is OperationCanceledException)
					{
						RhinoApp.WriteLine("\nImagery download stopped.");
						return (Result)1;
					}
					RhinoApp.WriteLine((baseException is IgnDownloadException ex) ? ("\n" + ex.Msg) : ("\nThe imagery download failed: " + baseException.Message));
					return (Result)3;
				}
				ImageryResult result = task.Result;
				foreach (ImageryImage image in result.Images)
				{
					RhinoApp.WriteLine($"{Path.GetFileName(image.Path)}  {image.Width} x {image.Height}  sha256 {image.Sha256}");
				}
				foreach (Msg message in result.Messages)
				{
					RhinoApp.WriteLine(message.ToString());
				}
				RhinoApp.WriteLine("Data credit: " + result.CreditLine + ". To drape it, tick \"IGN imagery\" on the Photos page of the wizard (the folder is the cache), or add the pictures as photos.");
				new RecentStore().Touch(text2, RecentKind.Folder);
				job.Texture.ImageryCacheDir = text2;
				TerraPlugin.Instance.SaveDefaults(job);
				return (Result)0;
			}
			finally
			{
				if (cts != null)
				{
					((IDisposable)cts).Dispose();
				}
			}
		}
		void OnEsc(object? s, EventArgs e)
		{
			cts.Cancel();
		}
	}
}
