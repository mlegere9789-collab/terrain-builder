using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.IO.Imaging;

namespace Terra.IO.Download;

public sealed class IgnImageryClient
{
	public sealed record TilePlan(int Col, int Row, int Width, int Height, double XMin, double YMin, double XMax, double YMax, string Url);

	public sealed record GridPlan(double XMin, double YMin, double XMax, double YMax, int Width, int Height, int TileSize, IReadOnlyList<TilePlan> Tiles);

	private sealed record TileMeta(string Url, string Sha256, long Bytes, string ContentType, string FetchedUtc, int Width, int Height, bool Blank, string RateLimit);

	private readonly HttpClient _http;

	private readonly IgnImageryOptions _opt;

	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	private readonly Func<DateTime> _now;

	private DateTime _lastRequest = DateTime.MinValue;

	private double _rate;

	private string Ext
	{
		get
		{
			switch (_opt.Format.ToLowerInvariant())
			{
			case "image/jpeg":
			case "image/jpg":
				return ".jpg";
			case "image/tiff":
			case "image/geotiff":
				return ".tif";
			default:
				return ".png";
			}
		}
	}

	public IgnImageryClient(HttpClient http, IgnImageryOptions options, Func<TimeSpan, CancellationToken, Task>? delay = null, Func<DateTime>? now = null)
	{
		_http = http;
		_opt = options;
		_delay = delay ?? ((Func<TimeSpan, CancellationToken, Task>)((TimeSpan t, CancellationToken ct) => Task.Delay(t, ct)));
		_now = now ?? ((Func<DateTime>)(() => DateTime.UtcNow));
		_rate = options.MaxRequestsPerSecond;
	}

	private static string Num(double v)
	{
		return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
	}

	public string BuildUrl(double xmin, double ymin, double xmax, double ymax, int width, int height)
	{
		return _opt.WmsUrl + ((!_opt.WmsUrl.Contains('?')) ? "?" : ((_opt.WmsUrl.EndsWith("?") || _opt.WmsUrl.EndsWith("&")) ? "" : "&")) + $"SERVICE=WMS&VERSION={_opt.Version}&REQUEST=GetMap&LAYERS={Uri.EscapeDataString(_opt.Layer)}&STYLES={Uri.EscapeDataString(_opt.Style)}&CRS={Uri.EscapeDataString(_opt.Crs)}" + $"&BBOX={Num(xmin)},{Num(ymin)},{Num(xmax)},{Num(ymax)}&WIDTH={width}&HEIGHT={height}&FORMAT={Uri.EscapeDataString(_opt.Format)}";
	}

	public GridPlan Plan(double xmin, double ymin, double xmax, double ymax, int? serviceMax = null)
	{
		double resolution = _opt.Resolution;
		if (!(resolution > 0.0) || !Compat.IsFinite(resolution))
		{
			throw new TerraException(Messages.E130("the imagery resolution must be a positive number"));
		}
		if (!(xmax > xmin) || !(ymax > ymin) || !Compat.IsFinite(xmin + ymin + xmax + ymax))
		{
			throw new TerraException(Messages.E130("empty imagery rectangle"));
		}
		long num = (long)Math.Floor(xmin / resolution + 1E-09) - _opt.MarginPixels;
		long num2 = (long)Math.Ceiling(xmax / resolution - 1E-09) + _opt.MarginPixels;
		long num3 = (long)Math.Floor(ymin / resolution + 1E-09) - _opt.MarginPixels;
		long num4 = (long)Math.Ceiling(ymax / resolution - 1E-09) + _opt.MarginPixels;
		long num5 = num2 - num;
		long num6 = num4 - num3;
		int num7 = Math.Max(16, (!serviceMax.HasValue) ? _opt.MaxTileSize : Math.Min(val2: serviceMax.GetValueOrDefault(), val1: _opt.MaxTileSize));
		long num8 = (num5 + num7 - 1) / num7;
		long num9 = (num6 + num7 - 1) / num7;
		if (num8 * num9 > _opt.MaxRequests)
		{
			throw new IgnDownloadException(ImageryMessages.E624(num8 * num9, _opt.MaxRequests));
		}
		List<TilePlan> list = new List<TilePlan>();
		for (int i = 0; i < num9; i++)
		{
			for (int j = 0; j < num8; j++)
			{
				int num10 = (int)Math.Min(num7, num5 - (long)j * (long)num7);
				int num11 = (int)Math.Min(num7, num6 - (long)i * (long)num7);
				double num12 = (double)(num + (long)j * (long)num7) * resolution;
				double num13 = (double)(num + (long)j * (long)num7 + num10) * resolution;
				double num14 = (double)(num4 - (long)i * (long)num7) * resolution;
				double num15 = (double)(num4 - (long)i * (long)num7 - num11) * resolution;
				list.Add(new TilePlan(j, i, num10, num11, Math.Round(num12, 6), Math.Round(num15, 6), Math.Round(num13, 6), Math.Round(num14, 6), BuildUrl(num12, num15, num13, num14, num10, num11)));
			}
		}
		return new GridPlan(Math.Round((double)num * resolution, 6), Math.Round((double)num3 * resolution, 6), Math.Round((double)num2 * resolution, 6), Math.Round((double)num4 * resolution, 6), (int)num5, (int)num6, num7, list);
	}

	private static string Hex(string text, int n)
	{
		return Compat.ToHexString(Compat.Sha256(Encoding.UTF8.GetBytes(text))).Substring(0, n).ToLowerInvariant();
	}

	public string TileFileName(string url)
	{
		return "ign-orthophoto-" + Hex(url, 20) + Ext;
	}

	private string CachePath(string file)
	{
		return Path.Combine(_opt.CacheDir, file);
	}

	private string CapsPath()
	{
		return Path.Combine(_opt.CacheDir, "ign-wms-capabilities-" + Hex(_opt.WmsUrl, 12) + ".xml");
	}

	private static void WriteAtomic(string path, byte[] data)
	{
		string text = path + ".tmp";
		File.WriteAllBytes(text, data);
		Compat.MoveFile(text, path, overwrite: true);
	}

	private static void WriteIfChanged(string path, byte[] data)
	{
		try
		{
			if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(data))
			{
				return;
			}
		}
		catch (IOException)
		{
		}
		WriteAtomic(path, data);
	}

	private static string Sha256Of(string path)
	{
		using FileStream data = File.OpenRead(path);
		return Compat.ToHexString(Compat.Sha256(data)).ToLowerInvariant();
	}

	private ImageryRequest? FromCache(TilePlan t)
	{
		string file = TileFileName(t.Url);
		string text = CachePath(file);
		string path = text + ".json";
		if (!File.Exists(text) || !File.Exists(path))
		{
			return null;
		}
		try
		{
			TileMeta tileMeta = JsonSerializer.Deserialize<TileMeta>(File.ReadAllText(path));
			if (tileMeta == null || tileMeta.Url != t.Url)
			{
				return null;
			}
			string text2 = Sha256Of(text);
			if (!string.Equals(text2, tileMeta.Sha256, StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			return new ImageryRequest(t.Url, file, text2, new FileInfo(text).Length, FromCache: true, tileMeta.Blank, tileMeta.Width, tileMeta.Height, tileMeta.FetchedUtc, tileMeta.ContentType);
		}
		catch (Exception ex) when (((ex is JsonException || ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private void CheckUrl(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result) || (!(result.Scheme == Uri.UriSchemeHttps) && (!_opt.AllowInsecureHttp || !(result.Scheme == Uri.UriSchemeHttp))))
		{
			throw new IgnDownloadException(ImageryMessages.E623(url));
		}
	}

	private async Task ThrottleAsync(CancellationToken ct)
	{
		if (!(_rate <= 0.0))
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(1.0 / _rate);
			TimeSpan timeSpan2 = _now() - _lastRequest;
			if (timeSpan2 < timeSpan)
			{
				await _delay(timeSpan - timeSpan2, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			_lastRequest = _now();
		}
	}

	private void LearnRate(HttpResponseMessage resp)
	{
		if (resp.Headers.TryGetValues("x-ratelimit-limit-second", out IEnumerable<string> values) && double.TryParse(values.FirstOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && result > 0.0)
		{
			_rate = ((_rate > 0.0) ? Math.Min(_rate, 0.8 * result) : (0.8 * result));
		}
	}

	private static string RateText(HttpResponseMessage resp)
	{
		List<string> list = new List<string>();
		string[] array = new string[2] { "x-ratelimit-limit-second", "ratelimit-limit" };
		foreach (string text in array)
		{
			if (resp.Headers.TryGetValues(text, out IEnumerable<string> values))
			{
				list.Add(text + ": " + string.Join(",", values));
			}
		}
		return string.Join("; ", list);
	}

	private async Task<(byte[] body, string contentType, string rate)> GetAsync(string url, string what, CancellationToken ct)
	{
		CheckUrl(url);
		Msg last = null;
		for (int attempt = 1; attempt <= _opt.MaxAttempts; attempt++)
		{
			ct.ThrowIfCancellationRequested();
			TimeSpan? retryAfter = null;
			try
			{
				await ThrottleAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
				req.Headers.UserAgent.ParseAdd(_opt.UserAgent);
				using HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(continueOnCapturedContext: false);
				LearnRate(resp);
				int code = (int)resp.StatusCode;
				byte[] array = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(continueOnCapturedContext: false);
				string text = resp.Content.Headers.ContentType?.MediaType ?? "";
				if (resp.IsSuccessStatusCode)
				{
					return (body: array, contentType: text, rate: RateText(resp));
				}
				string @string = Encoding.UTF8.GetString(array, 0, Math.Min(array.Length, 4000));
				if (code == 400 || code == 404 || (text.Contains("xml") && WmsCapabilities.ServiceException(@string) != null))
				{
					throw new IgnDownloadException(ImageryMessages.E621(WmsCapabilities.ServiceException(@string) ?? $"HTTP {code}", what));
				}
				last = ImageryMessages.E620($"HTTP {code}", what);
				if (code >= 400 && code < 500 && code != 408 && code != 429)
				{
					break;
				}
				RetryConditionHeaderValue retryAfter2 = resp.Headers.RetryAfter;
				if (retryAfter2 != null)
				{
					retryAfter = retryAfter2.Delta ?? (retryAfter2.Date.HasValue ? new TimeSpan?(retryAfter2.Date.Value - new DateTimeOffset(_now())) : null);
				}
				if (retryAfter < TimeSpan.Zero)
				{
					retryAfter = TimeSpan.Zero;
				}
				goto IL_04ca;
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				throw;
			}
			catch (HttpRequestException ex2)
			{
				last = ImageryMessages.E620(ex2.Message, what);
				goto IL_04ca;
			}
			catch (OperationCanceledException)
			{
				last = ImageryMessages.E620("timeout", what);
				goto IL_04ca;
			}
			IL_04ca:
			if (attempt < _opt.MaxAttempts)
			{
				TimeSpan arg = retryAfter ?? TimeSpan.FromSeconds(Math.Min(_opt.BackoffMax.TotalSeconds, _opt.BackoffBase.TotalSeconds * Math.Pow(2.0, attempt - 1)));
				await _delay(arg, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
		throw new IgnDownloadException(last ?? ImageryMessages.E620("no answer", what));
	}

	private async Task<WmsCapabilities?> CapabilitiesAsync(CancellationToken ct)
	{
		if (!_opt.UseCapabilities)
		{
			return null;
		}
		string path = CapsPath();
		try
		{
			if (File.Exists(path) && (_opt.Offline || _now() - File.GetLastWriteTimeUtc(path) < TimeSpan.FromDays(30.0)))
			{
				return WmsCapabilities.Parse(File.ReadAllText(path));
			}
		}
		catch (Exception ex) when (((ex is IgnDownloadException || ex is IOException) ? 1 : 0) != 0)
		{
		}
		if (_opt.Offline)
		{
			return null;
		}
		string url = _opt.WmsUrl + ((!_opt.WmsUrl.Contains('?')) ? "?" : ((_opt.WmsUrl.EndsWith("?") || _opt.WmsUrl.EndsWith("&")) ? "" : "&")) + "SERVICE=WMS&REQUEST=GetCapabilities&VERSION=" + _opt.Version;
		try
		{
			byte[] item = (await GetAsync(url, "GetCapabilities", ct).ConfigureAwait(continueOnCapturedContext: false)).Item1;
			WmsCapabilities result = WmsCapabilities.Parse(Encoding.UTF8.GetString(item));
			try
			{
				Directory.CreateDirectory(_opt.CacheDir);
				WriteAtomic(path, item);
			}
			catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
			}
			return result;
		}
		catch (IgnDownloadException ex3) when (ex3.Msg.Code == "E620")
		{
			return null;
		}
	}

	public async Task<ImageryResult> FetchAsync(double xmin, double ymin, double xmax, double ymax, Action<string>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrEmpty(_opt.CacheDir))
		{
			throw new TerraException(Messages.E130("the imagery cache folder is not set"));
		}
		CheckUrl(_opt.WmsUrl);
		if (!_opt.Crs.Equals("EPSG:2154", StringComparison.OrdinalIgnoreCase))
		{
			throw new TerraException(Messages.E130("only EPSG:2154 imagery requests are supported"));
		}
		WmsCapabilities caps = await CapabilitiesAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		List<Msg> msgs = new List<Msg>();
		if (caps != null)
		{
			WmsLayerInfo wmsLayerInfo = caps.Find(_opt.Layer);
			if (wmsLayerInfo == null)
			{
				IReadOnlyList<string> readOnlyList = caps.Similar(_opt.Layer);
				throw new IgnDownloadException(ImageryMessages.E621("the layer '" + _opt.Layer + "' does not exist on this service", (readOnlyList.Count > 0) ? ("similar layers: " + string.Join(", ", readOnlyList)) : "see the service's GetCapabilities"));
			}
			if (!wmsLayerInfo.Crs.Contains<string>(_opt.Crs, StringComparer.OrdinalIgnoreCase))
			{
				throw new IgnDownloadException(ImageryMessages.E621("the layer '" + _opt.Layer + "' is not offered in " + _opt.Crs, string.Join(", ", wmsLayerInfo.Crs.Take(8))));
			}
			if (caps.GetMapFormats.Count > 0 && !caps.GetMapFormats.Contains<string>(_opt.Format, StringComparer.OrdinalIgnoreCase))
			{
				throw new IgnDownloadException(ImageryMessages.E621("the format '" + _opt.Format + "' is not offered", string.Join(", ", caps.GetMapFormats)));
			}
		}
		int? num = caps?.MaxWidth;
		int? obj;
		if (num.HasValue)
		{
			int mw = num.GetValueOrDefault();
			num = caps.MaxHeight;
			if (num.HasValue)
			{
				int mh = num.GetValueOrDefault();
				obj = Math.Min(mw, mh);
				goto IL_02dc;
			}
		}
		obj = null;
		goto IL_02dc;
		IL_02dc:
		int? serviceMax = obj;
		if (_opt.Resolution < 0.199999999)
		{
			msgs.Add(ImageryMessages.W627(_opt.Resolution.ToString("0.###", CultureInfo.InvariantCulture), "0.2"));
		}
		GridPlan plan = Plan(xmin, ymin, xmax, ymax, serviceMax);
		Directory.CreateDirectory(_opt.CacheDir);
		List<ImageryRequest> reqs = new List<ImageryRequest>();
		int i = 0;
		foreach (TilePlan tile in plan.Tiles)
		{
			ct.ThrowIfCancellationRequested();
			i++;
			ImageryRequest imageryRequest = FromCache(tile);
			if (imageryRequest != null)
			{
				reqs.Add(imageryRequest);
				progress?.Invoke($"imagery {i}/{plan.Tiles.Count} (cache)");
				continue;
			}
			if (_opt.Offline)
			{
				throw new IgnDownloadException(ImageryMessages.E622($"request {i} of {plan.Tiles.Count}: bbox {Num(tile.XMin)},{Num(tile.YMin)},{Num(tile.XMax)},{Num(tile.YMax)}, {tile.Width} x {tile.Height} px, layer {_opt.Layer}"));
			}
			progress?.Invoke($"imagery {i}/{plan.Tiles.Count}");
			List<ImageryRequest> list = reqs;
			list.Add(await FetchTileAsync(tile, ct).ConfigureAwait(continueOnCapturedContext: false));
		}
		long pixels;
		List<ImageryImage> list2 = Assemble(plan, reqs, out pixels);
		bool flag = reqs.Count > 0 && reqs.All((ImageryRequest r) => r.Blank);
		if (flag)
		{
			msgs.Add(ImageryMessages.W626());
		}
		ImageryResult imageryResult = new ImageryResult
		{
			Images = list2,
			Requests = reqs,
			Service = _opt.WmsUrl,
			Layer = _opt.Layer,
			Crs = _opt.Crs,
			Format = _opt.Format,
			Resolution = _opt.Resolution,
			Attribution = _opt.Attribution,
			Licence = _opt.Licence,
			ServiceTerms = (caps?.AccessConstraints ?? ""),
			Pixels = pixels,
			AllBlank = flag,
			Offline = _opt.Offline
		};
		imageryResult.Messages.AddRange(msgs);
		imageryResult.Messages.Add(ImageryMessages.I628(reqs.Count, reqs.Count((ImageryRequest r) => r.FromCache), pixels));
		foreach (ImageryImage item in list2)
		{
			WriteSidecar(item, imageryResult);
		}
		return imageryResult;
	}

	private async Task<ImageryRequest> FetchTileAsync(TilePlan t, CancellationToken ct)
	{
		string what = $"GetMap {Num(t.XMin)},{Num(t.YMin)},{Num(t.XMax)},{Num(t.YMax)} {t.Width}x{t.Height}";
		var (array, text, rateLimit) = await GetAsync(t.Url, what, ct).ConfigureAwait(continueOnCapturedContext: false);
		if (text.Length > 0 && !text.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = WmsCapabilities.ServiceException(Encoding.UTF8.GetString(array, 0, Math.Min(array.Length, 4000)));
			throw new IgnDownloadException((text2 != null) ? ImageryMessages.E621(text2, what) : ImageryMessages.E625("content type " + text, what));
		}
		if (!Raster.IsImage(array.AsSpan(0, Math.Min(16, array.Length))))
		{
			throw new IgnDownloadException(ImageryMessages.E625("not an image", what));
		}
		int width;
		int height;
		bool blank;
		try
		{
			using IRasterSource rasterSource = Raster.Open(new MemoryStream(array, writable: false), "imagery");
			width = rasterSource.Width;
			height = rasterSource.Height;
			if (width != t.Width || height != t.Height)
			{
				throw new IgnDownloadException(ImageryMessages.E625($"size {width} x {height} instead of {t.Width} x {t.Height}", what));
			}
			blank = IsBlank(rasterSource);
		}
		catch (TerraException ex)
		{
			throw new IgnDownloadException(ImageryMessages.E625("the picture cannot be read", what + ": " + ex.Msg.Text), ex);
		}
		string file = TileFileName(t.Url);
		string text3 = CachePath(file);
		string sha = Compat.ToHexString(Compat.Sha256(array)).ToLowerInvariant();
		string fetchedUtc = _now().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
		WriteAtomic(text3, array);
		WriteAtomic(text3 + ".json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new TileMeta(t.Url, sha, array.Length, text, fetchedUtc, width, height, blank, rateLimit), new JsonSerializerOptions
		{
			WriteIndented = true
		})));
		return new ImageryRequest(t.Url, file, sha, array.Length, FromCache: false, blank, width, height, fetchedUtc, text);
	}

	private static bool IsBlank(IRasterSource src)
	{
		byte[] array = new byte[(long)src.Width * 4L * 64];
		if (src.Width == 0 || src.Height == 0)
		{
			return true;
		}
		for (int i = 0; i < src.Height; i += 64)
		{
			int num = Math.Min(64, src.Height - i);
			src.ReadRgba(0, i, src.Width, num, array);
			for (int j = 0; j < src.Width * num * 4; j += 4)
			{
				if (array[j] != byte.MaxValue || array[j + 1] != byte.MaxValue || array[j + 2] != byte.MaxValue)
				{
					return false;
				}
			}
		}
		return true;
	}

	private static string WorldFileFor(string imagePath)
	{
		string text = Path.GetExtension(imagePath).TrimStart('.').ToLowerInvariant();
		string extension = ((text.Length >= 3) ? $"{text[0]}{text[text.Length - 1]}w" : "wld");
		return Path.ChangeExtension(imagePath, extension);
	}

	public static string WorldFileText(double xmin, double ymax, double res)
	{
		return string.Join("\n", F(res), "0", "0", F(0.0 - res), F(xmin + res / 2.0), F(ymax - res / 2.0)) + "\n";
		static string F(double v)
		{
			return v.ToString("0.0###########", CultureInfo.InvariantCulture);
		}
	}

	private List<ImageryImage> Assemble(GridPlan plan, List<ImageryRequest> reqs, out long pixels)
	{
		pixels = (long)plan.Width * (long)plan.Height;
		List<ImageryImage> list = new List<ImageryImage>();
		double resolution = _opt.Resolution;
		if (plan.Tiles.Count <= 1 || pixels > _opt.AssembleMaxPixels)
		{
			for (int i = 0; i < plan.Tiles.Count; i++)
			{
				TilePlan tilePlan = plan.Tiles[i];
				ImageryRequest imageryRequest = reqs[i];
				string text = CachePath(imageryRequest.File);
				string text2 = WorldFileFor(text);
				WriteIfChanged(text2, Encoding.ASCII.GetBytes(WorldFileText(tilePlan.XMin, tilePlan.YMax, resolution)));
				list.Add(new ImageryImage(text, text2, imageryRequest.Sha256, tilePlan.Width, tilePlan.Height, tilePlan.XMin, tilePlan.YMin, tilePlan.XMax, tilePlan.YMax, resolution, Assembled: false, new string[1] { tilePlan.Url }));
			}
			return list;
		}
		string text3 = Hex(string.Join("\n", plan.Tiles.Select((TilePlan t) => t.Url)), 20);
		string text4 = CachePath("ign-orthophoto-asm-" + text3 + ".png");
		bool flag = File.Exists(text4) && File.Exists(text4 + ".sha256");
		if (flag)
		{
			try
			{
				flag = string.Equals(Sha256Of(text4), File.ReadAllText(text4 + ".sha256").Trim(), StringComparison.OrdinalIgnoreCase);
			}
			catch (IOException)
			{
				flag = false;
			}
		}
		if (!flag)
		{
			byte[] array = new byte[(long)plan.Width * (long)plan.Height * 4];
			for (int j = 0; j < plan.Tiles.Count; j++)
			{
				TilePlan tilePlan2 = plan.Tiles[j];
				using IRasterSource s = Raster.Open(CachePath(reqs[j].File));
				byte[] src = Raster.ReadAll(s);
				int num = tilePlan2.Col * plan.TileSize;
				int num2 = tilePlan2.Row * plan.TileSize;
				for (int k = 0; k < tilePlan2.Height; k++)
				{
					Buffer.BlockCopy(src, k * tilePlan2.Width * 4, array, ((num2 + k) * plan.Width + num) * 4, tilePlan2.Width * 4);
				}
			}
			byte[] data = PngEncoder.Encode(array, plan.Width, plan.Height, alpha: false);
			WriteAtomic(text4, data);
			File.WriteAllText(text4 + ".sha256", Compat.ToHexString(Compat.Sha256(data)).ToLowerInvariant());
		}
		string text5 = WorldFileFor(text4);
		WriteIfChanged(text5, Encoding.ASCII.GetBytes(WorldFileText(plan.XMin, plan.YMax, resolution)));
		list.Add(new ImageryImage(text4, text5, Sha256Of(text4), plan.Width, plan.Height, plan.XMin, plan.YMin, plan.XMax, plan.YMax, resolution, Assembled: true, plan.Tiles.Select((TilePlan t) => t.Url).ToList()));
		return list;
	}

	private void WriteSidecar(ImageryImage im, ImageryResult r)
	{
		ImageryImage im2 = im;
		var requests = (from q in r.Requests
			where im2.RequestUrls.Contains(q.Url)
			select new
			{
				url = q.Url,
				sha256 = q.Sha256,
				bytes = q.Bytes,
				from_cache = q.FromCache,
				blank = q.Blank,
				fetched_utc = q.FetchedUtc,
				content_type = q.ContentType
			}).ToArray();
		var value = new
		{
			attribution = r.Attribution,
			licence = r.Licence,
			service = r.Service,
			service_terms = r.ServiceTerms,
			layer = r.Layer,
			crs = r.Crs,
			format = r.Format,
			resolution_m_per_pixel = r.Resolution,
			file = Path.GetFileName(im2.Path),
			sha256 = im2.Sha256,
			width = im2.Width,
			height = im2.Height,
			assembled = im2.Assembled,
			bbox = new double[4] { im2.XMin, im2.YMin, im2.XMax, im2.YMax },
			world_file = Path.GetFileName(im2.WorldFile),
			requests = requests,
			note = "Orthophotographs of the IGN (Geoplateforme). Credit this source when you publish; see the licence above."
		};
		try
		{
			WriteAtomic(im2.Path + ".imagery.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, new JsonSerializerOptions
			{
				WriteIndented = true
			})));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
	}
}
