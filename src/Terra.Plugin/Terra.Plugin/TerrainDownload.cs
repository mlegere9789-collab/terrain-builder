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
		return DownloadCore(doc);
	}

	internal static Result DownloadCore(RhinoDoc doc)
	{
		Job job = TerraPlugin.Instance.LoadDefaults();
		if (job.Aoi == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.3"));
			return (Result)3;
		}
		// the product first: it says which kind of data is wanted, and the PLACE decides the provider (the registry, or the one the job names); only a provider that the dedicated downloader below serves goes to it
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainDownload.1"));
		((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Product"), CmdOpt.List((IEnumerable<string>)new string[5] { "MNT", "MNS", "MNH", "PointCloud", "Imagery" }), 0);
		((GetBaseClass)val).AcceptNothing(true);
		GetResult val2 = val.Get();
		if ((int)val2 == 1)
		{
			return (Result)1;
		}
		int num = (((int)val2 == 3) ? ((GetBaseClass)val).Option().CurrentListOptionIndex : 0);
		Terra.AnyPlace.ProviderKind kind = num == 4 ? Terra.AnyPlace.ProviderKind.Imagery : (num == 3 ? Terra.AnyPlace.ProviderKind.Lidar : Terra.AnyPlace.ProviderKind.Dem);
		Terra.AnyPlace.GeoBox? area = Terra.AnyPlace.DownloadRouting.AreaOf(job, out Msg areaProblem);
		if (!area.HasValue)
		{
			RhinoApp.WriteLine(areaProblem.ToString());
			return (Result)3;
		}
		Terra.AnyPlace.Provider provider = Terra.AnyPlace.DownloadRouting.ProviderFor(job, area.Value, kind);
		if (provider == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cli.download.noprovider", area.Value.CenterLon.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture), area.Value.CenterLat.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));
			return (Result)3;
		}
		if (!Terra.AnyPlace.DownloadRouting.IsIgnService(provider))
		{
			return GenericCore(job, area.Value, provider, kind);
		}
		// the area first, then the gate: a person whose area is outside what this service covers is told that, not told to switch the internet on for a service that cannot help (QC-4 M-4);
		// the area is read in its own coordinate system
		if (!IgnAccess.TryBox(job, out double ignX0, out double ignY0, out double ignX1, out double ignY1, out Msg ignProblem))
		{
			RhinoApp.WriteLine(ignProblem.ToString());
			return (Result)3;
		}
		if (DataStartModel.IgnDownloadStep(job, NetworkGate.IsOpen(NetPurpose.Download)) == DataStartModel.IgnStep.RefuseOffline)
		{
			RhinoApp.WriteLine(NetworkGate.Refused(NetworkGate.IgnHost).ToString());
			return (Result)3;
		}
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
					NetworkGate.Record(NetPurpose.Download, NetworkGate.IgnHost); // logged when the request is about to be made, not before the person has chosen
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
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.4"));
					return (Result)1;
				}
				finally
				{
					RhinoApp.EscapeKeyPressed -= OnQueryEsc;
				}
				foreach (IgnTile item in tiles)
				{
					string sizeText = item.Size.HasValue ? Terra.Core.Localization.F("cmd.dl.sizeMb", (double)item.Size.Value / 1000000.0) : Terra.Core.Localization.T("cmd.dl.sizeUnknown");
					string checksumText = (item.Sha256 != null) ? Terra.Core.Localization.T("cmd.dl.checksumPublished") : Terra.Core.Localization.T("cmd.dl.noChecksumPublished");
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.dl.tileLine", item.Name, sizeText, checksumText));
				}
				RhinoApp.WriteLine(DownloadMessages.I607(tiles.Count, tiles.Sum((IgnTile t) => t.Size.GetValueOrDefault())).ToString());
				if (tiles.Count == 0)
				{
					return (Result)0;
				}
				string dlDir = Ui.PickFolder(Terra.Core.Localization.T("cmd.dlg.download.folder"));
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
							dlText = p.Name + " " + p.Phase + " " + Terra.Core.Localization.F("cmd.dl.sizeMb", (double)p.Bytes / 1000000.0);
						}, cts.Token));
						while (!task2.IsCompleted)
						{
							RhinoApp.Wait();
							Thread.Sleep(50);
							if (dlText != text)
							{
								text = dlText;
								RhinoApp.SetCommandPrompt(text); // the live prompt line (QC-4 m-7)
							}
						}
					}
					finally
					{
						RhinoApp.EscapeKeyPressed -= OnEsc;
						RhinoApp.SetCommandPrompt("");
					}
					if (task2.IsFaulted)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainDownload.5", task2.Exception.GetBaseException().Message));
						return (Result)3;
					}
					if (task2.IsCanceled)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.6"));
						return (Result)1;
					}
					int num2 = 0;
					foreach (DownloadResult item2 in task2.Result)
					{
						RhinoApp.WriteLine($"{Terra.Core.Localization.T("cmd.dl.status." + item2.Status.ToString()),-14} {item2.Tile.Name}  {Terra.Core.Localization.T(item2.ChecksumVerified ? "cmd.dl.checksumok" : "cmd.dl.checksumno")}");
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
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.7"));
						return (Result)3;
					}
					if (num2 > 0)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainDownload.8", num2));
					}
					new RecentStore().Touch(dlDir, RecentKind.Folder);
					TerraPlugin.Instance.LastDownloadFolder = dlDir;
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.9"));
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

	/// <summary>
	/// The tiles of any registered provider for the area of the model: found by the finder of the provider (names computed offline, or its public index, with the Online switch), then downloaded into a folder with their checksums and credit.
	/// The same selection and download as `terra download` and `terra tiles` (Terra.AnyPlace.DownloadRouting); this shell only waits for them and prints (compile-only: docs/RHINO_VERIFICATION.md CO-72).
	/// </summary>
	private static Result GenericCore(Job job, Terra.AnyPlace.GeoBox area, Terra.AnyPlace.Provider provider, Terra.AnyPlace.ProviderKind kind)
	{
		bool online = NetworkGate.IsOpen(NetPurpose.Download);
		RhinoApp.WriteLine(Terra.Core.Localization.F("cli.download.provider", provider.Id, provider.Name, provider.Crs));
		string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TerrainBuilder", "tile-index");
		CancellationTokenSource cts = new CancellationTokenSource();
		EventHandler onEsc = (object? s, EventArgs e) => cts.Cancel();
		try
		{
			RhinoApp.EscapeKeyPressed += onEsc;
			Terra.AnyPlace.TileSelection sel;
			try
			{
				Task<Terra.AnyPlace.TileSelection> find = Terra.AnyPlace.DownloadRouting.SelectAsync(provider, area, kind, online, cache, cts.Token);
				while (!find.IsCompleted)
				{
					RhinoApp.Wait();
					Thread.Sleep(50);
				}
				sel = find.GetAwaiter().GetResult();
			}
			catch (OperationCanceledException)
			{
				// Esc is a cancel; a timeout of the HTTP client is also an OperationCanceledException and is said to be one (QC10-10)
				RhinoApp.WriteLine(cts.IsCancellationRequested ? Terra.Core.Localization.T("cmd.TerrainDownload.4") : DownloadFailureMessages.E1261(provider.Id).ToString());
				return cts.IsCancellationRequested ? (Result)1 : (Result)3;
			}
			catch (TerraException ex)
			{
				RhinoApp.WriteLine(ex.Msg.ToString());
				return (Result)3;
			}
			catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is System.Xml.XmlException || ex is System.Net.Http.HttpRequestException || ex is IOException)
			{
				// an index answer that is not JSON or XML, or a connection that failed: a message, not an exception out of the command
				RhinoApp.WriteLine(DownloadFailureMessages.E1263(provider.Id, ex.Message).ToString());
				return (Result)3;
			}
			foreach (Msg w in sel.Warnings)
			{
				RhinoApp.WriteLine(w.ToString());
			}
			RhinoApp.WriteLine(Terra.AnyPlace.PlaceWorkflow.DescribeSelection(sel, Terra.Core.Localization.French));
			foreach (Terra.AnyPlace.TileRef t in sel.Tiles)
			{
				RhinoApp.WriteLine(t.Id + "  " + (t.SizeBytes >= 0 ? (t.SizeBytes / 1000000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB" : "?") + "  " + t.Url);
			}
			if (sel.Tiles.Count == 0)
			{
				if (!string.IsNullOrEmpty(sel.PortalUrl))
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cli.download.pageonly", sel.PortalUrl));
				}
				return (Result)0;
			}
			if (!online)
			{
				RhinoApp.WriteLine(NetworkGate.Refused(provider.Id).ToString());
				return (Result)3;
			}
			string dir = Ui.PickFolder(Terra.Core.Localization.T("cmd.dlg.download.folder"));
			if (dir == null)
			{
				return (Result)1;
			}
			string line = "";
			Task<IReadOnlyList<Terra.AnyPlace.DownloadOutcome>> get = Terra.AnyPlace.DownloadRouting.DownloadAsync(sel.Tiles, dir, online, text => line = text, cts.Token);
			string shown = "";
			while (!get.IsCompleted)
			{
				RhinoApp.Wait();
				Thread.Sleep(50);
				if (line != shown)
				{
					shown = line;
					RhinoApp.SetCommandPrompt(shown);
				}
			}
			RhinoApp.SetCommandPrompt("");
			IReadOnlyList<Terra.AnyPlace.DownloadOutcome> outcomes;
			try
			{
				outcomes = get.GetAwaiter().GetResult();
			}
			catch (OperationCanceledException)
			{
				if (!cts.IsCancellationRequested)
				{
					RhinoApp.WriteLine(DownloadFailureMessages.E1261(provider.Id).ToString());
					return (Result)3;
				}
				RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.6"));
				return (Result)1;
			}
			catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is System.Xml.XmlException || ex is System.Net.Http.HttpRequestException || ex is IOException)
			{
				RhinoApp.WriteLine(DownloadFailureMessages.E1263(provider.Id, ex.Message).ToString());
				return (Result)3;
			}
			int failed = 0;
			foreach (Terra.AnyPlace.DownloadOutcome o in outcomes)
			{
				RhinoApp.WriteLine(o.State.ToString() + "  " + Terra.AnyPlace.TileDownloader.StoreName(o.Tile) + (o.Sha256.Length > 0 ? "  " + Terra.Core.Localization.F("cmd.dl.sha256", o.Sha256) : "") + (o.Problem != null ? "  " + o.Problem : ""));
				if (o.Problem != null)
				{
					failed++;
				}
			}
			RhinoApp.WriteLine(Terra.Core.Localization.F("cli.download.credit", provider.Credit, provider.Licence));
			new RecentStore().Touch(dir, RecentKind.Folder);
			TerraPlugin.Instance.LastDownloadFolder = dir;
			return failed > 0 && failed == outcomes.Count ? (Result)3 : (Result)0;
		}
		finally
		{
			RhinoApp.EscapeKeyPressed -= onEsc;
			cts.Dispose();
		}
	}

	private static Result ImageryCore(Job job, double ignX0, double ignY0, double ignX1, double ignY1)
	{
		Aoi a = job.Aoi;
		GetNumber val = new GetNumber();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainDownload.2"));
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
		string text2 = Ui.PickFolder(Terra.Core.Localization.T("cmd.dlg.imagery.folder"));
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
					NetworkGate.Record(NetPurpose.Imagery, NetworkGate.IgnHost); // logged when the request is about to be made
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
							RhinoApp.SetCommandPrompt(text3); // the live prompt line (QC-4 m-7)
						}
					}
				}
				finally
				{
					RhinoApp.EscapeKeyPressed -= OnEsc;
						RhinoApp.SetCommandPrompt("");
				}
				if (task.IsCanceled)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.10"));
					return (Result)1;
				}
				if (task.IsFaulted)
				{
					Exception baseException = task.Exception.GetBaseException();
					if (baseException is OperationCanceledException)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainDownload.11"));
						return (Result)1;
					}
					RhinoApp.WriteLine((baseException is IgnDownloadException ex) ? ("\n" + ex.Msg) : ("\n" + Terra.Core.Localization.F("cmd.dl.imgfail", baseException.Message)));
					return (Result)3;
				}
				ImageryResult result = task.Result;
				foreach (ImageryImage image in result.Images)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainDownload.12", Path.GetFileName(image.Path), image.Width, image.Height, image.Sha256));
				}
				foreach (Msg message in result.Messages)
				{
					RhinoApp.WriteLine(message.ToString());
				}
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainDownload.13", result.CreditLine));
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
