using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.IO.Download;

namespace Terra.Pipeline;

public static class ImageryStage
{
	public const string Origin = "IGN imagery";

	private const string PhotoCrsId = "EPSG:2154";

	public static Func<HttpClient>? ClientFactory { get; set; }

	public static string DefaultCacheDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TerrainBuilder", "imagery");

	public static IgnImageryOptions OptionsFor(TextureOptions t)
	{
		if (t.ImageryService.Length > 0 && !NetworkGate.IsIgnEndpoint(t.ImageryService))
		{
			throw new TerraException(ImageryMessages.E1121(t.ImageryService));
		}
		return new IgnImageryOptions
		{
			Resolution = t.ImageryResolution,
			Layer = ((t.ImageryLayer.Length > 0) ? t.ImageryLayer : new IgnImageryOptions().Layer),
			Offline = t.ImageryOffline,
			CacheDir = ((t.ImageryCacheDir.Length > 0) ? t.ImageryCacheDir : DefaultCacheDir),
			WmsUrl = ((t.ImageryService.Length > 0) ? t.ImageryService : new IgnImageryOptions().WmsUrl),
			AllowInsecureHttp = false
		};
	}

	public static bool Wanted(Job job)
	{
		if (job.Texture.IgnImagery)
		{
			return job.Texture.Mode != PhotoMode.Off;
		}
		return false;
	}

	public static IEnumerable<JobImage> AllImages(Job job, PipelineResult res)
	{
		if (res.Imagery != null)
		{
			return job.Images.Concat(res.Imagery.Images);
		}
		return job.Images;
	}

	public static bool HasPhotos(Job job, PipelineResult res)
	{
		if (job.Images.Count <= 0)
		{
			return (res.Imagery?.Images.Count ?? 0) > 0;
		}
		return true;
	}

	public static void SyncCredit(Job job, bool used)
	{
		string credit = "IGN - BD ORTHO (Geoplateforme)";
		bool flag = job.Verify.DerivedCredits().Contains(credit);
		if (used && !flag)
		{
			job.Verify.DerivedCredits().Add(credit);
		}
		else if (!used && flag)
		{
			job.Verify.DerivedCredits().RemoveAll((string c) => c == credit);
		}
	}

	public static void Resolve(PipelineResult res, Progress? progress = null)
	{
		Progress progress2 = progress;
		Job job = res.Job;
		if (!Wanted(job))
		{
			SyncCredit(job, used: false);
			return;
		}
		if (!job.Texture.ImageryOffline)
		{
			NetworkGate.Require(NetPurpose.Imagery, new Uri(OptionsFor(job.Texture).WmsUrl).Host);
		}
		string text = res.Source.Info.Horizontal ?? "";
		if (text.Length == 0 || !IsLambert93(text))
		{
			// the service answers in Lambert-93 only; an unknown coordinate system is never assumed to be it
			throw new TerraException(ImageryMessages.E629(text.Length == 0 ? "not known" : text));
		}
		Aoi aoi = job.Aoi ?? throw new TerraException(Messages.E130("no area of interest in the job"));
		double num = Math.Max(0.0, job.DataOps.BufferMeters);
		IgnImageryOptions options = OptionsFor(job.Texture);
		CancellationToken? cancellationToken = progress2?.Token;
		CancellationToken cancellationToken2;
		if (cancellationToken.HasValue)
		{
			CancellationToken valueOrDefault = cancellationToken.GetValueOrDefault();
			if (valueOrDefault.CanBeCanceled)
			{
				cancellationToken2 = valueOrDefault;
				goto IL_00e9;
			}
		}
		cancellationToken2 = Cancel.Token;
		goto IL_00e9;
		IL_00e9:
		CancellationToken ct = cancellationToken2;
		HttpClient httpClient = null;
		ImageryResult result;
		try
		{
			object obj = ClientFactory?.Invoke();
			if (obj == null)
			{
				obj = SafeHttp.NewClient(TimeSpan.FromSeconds(120.0), (Uri from, Uri to) => NetworkGate.IsIgnEndpoint(to.AbsoluteUri));
				httpClient = (HttpClient)obj;
			}
			HttpClient http = (HttpClient)obj;
			IgnImageryClient client = new IgnImageryClient(http, options);
			double x0 = aoi.XMin - num;
			double y0 = aoi.YMin - num;
			double x1 = aoi.XMax + num;
			double y1 = aoi.YMax + num;
			result = Task.Run(() => client.FetchAsync(x0, y0, x1, y1, delegate(string p)
			{
				progress2?.Report?.Invoke(p, 0.12);
			}, ct), ct).GetAwaiter().GetResult();
		}
		catch (IgnDownloadException ex)
		{
			throw new TerraException(ex.Msg);
		}
		finally
		{
			httpClient?.Dispose();
		}
		foreach (Msg message in result.Messages)
		{
			if (message.Severity != 0)
			{
				res.Messages.Add(message);
			}
			res.Log.Add("imagery", message.ToString());
		}
		if (result.AllBlank)
		{
			SyncCredit(job, used: false);
			return;
		}
		ImageryOutcome imageryOutcome = new ImageryOutcome
		{
			Result = result
		};
		foreach (ImageryImage image in result.Images)
		{
			imageryOutcome.Images.Add(new JobImage
			{
				Path = image.Path,
				Sha256 = image.Sha256,
				Origin = "IGN imagery",
				Crs = "EPSG:2154",
				Role = "Ortho"
			});
		}
		res.Imagery = imageryOutcome;
		SyncCredit(job, used: true);
		res.Log.Add("imagery", $"layer {result.Layer} at {result.Resolution.ToString("0.###", CultureInfo.InvariantCulture)} m per pixel, {result.Images.Count} picture(s) {string.Join(", ", result.Images.Select((ImageryImage i) => $"{Path.GetFileName(i.Path)} {i.Width}x{i.Height} sha256 {i.Sha256.Substring(0, 12)}"))}; credit {result.CreditLine}");
	}

	private static bool IsLambert93(string crs)
	{
		string text = crs.Trim().ToUpperInvariant();
		if (!(text == "EPSG:2154") && !(text == "2154") && !text.Contains("LAMBERT-93") && !text.Contains("LAMBERT93") && !text.Contains("LAMBERT 93") && !text.Contains("RGF93 / LAMBERT"))
		{
			return text.EndsWith("/2154");
		}
		return true;
	}
}
