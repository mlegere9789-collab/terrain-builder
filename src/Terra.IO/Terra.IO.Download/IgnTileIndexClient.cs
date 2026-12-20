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
using Terra.Geodesy;

namespace Terra.IO.Download;

public sealed class IgnTileIndexClient
{
	private readonly HttpClient _http;

	private readonly IgnServiceOptions _opt;

	private readonly RequestThrottle _throttle;

	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	private readonly int _maxAttempts;

	public string? CacheDir { get; set; }

	public bool Offline { get; set; }

	public IgnTileIndexClient(HttpClient http, IgnServiceOptions? options = null, RequestThrottle? throttle = null, Func<TimeSpan, CancellationToken, Task>? delay = null, int maxAttempts = 4)
	{
		_http = http;
		_opt = options ?? new IgnServiceOptions();
		_delay = delay ?? ((Func<TimeSpan, CancellationToken, Task>)((TimeSpan t, CancellationToken ct) => Task.Delay(t, ct)));
		_throttle = throttle ?? new RequestThrottle(0.8, _delay);
		_maxAttempts = Math.Max(1, maxAttempts);
	}

	public static (double xmin, double ymin, double xmax, double ymax) BoxFromWgs84(double latMin, double lonMin, double latMax, double lonMax)
	{
		(double, double)[] source = new(double, double)[4]
		{
			Lambert93.Forward(latMin, lonMin),
			Lambert93.Forward(latMin, lonMax),
			Lambert93.Forward(latMax, lonMin),
			Lambert93.Forward(latMax, lonMax)
		};
		return (xmin: source.Min(((double X, double Y) p) => p.X), ymin: source.Min(((double X, double Y) p) => p.Y), xmax: source.Max(((double X, double Y) p) => p.X), ymax: source.Max(((double X, double Y) p) => p.Y));
	}

	public string BuildUrl(IgnProduct product, double xmin, double ymin, double xmax, double ymax, int startIndex)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return $"{_opt.WfsUrl}?SERVICE=WFS&VERSION={_opt.WfsVersion}&REQUEST=GetFeature&TYPENAMES={Uri.EscapeDataString(_opt.Layers[product])}&OUTPUTFORMAT=application%2Fjson&SRSNAME=EPSG%3A2154&BBOX={xmin.ToString("0.###", invariantCulture)},{ymin.ToString("0.###", invariantCulture)},{xmax.ToString("0.###", invariantCulture)},{ymax.ToString("0.###", invariantCulture)},EPSG%3A2154&COUNT={_opt.PageSize}&STARTINDEX={startIndex}&SORTBY={Uri.EscapeDataString(_opt.SortField)}";
	}

	private void CheckUrl(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result) || (!(result.Scheme == Uri.UriSchemeHttps) && (!_opt.AllowInsecureHttp || !(result.Scheme == Uri.UriSchemeHttp))))
		{
			throw new IgnDownloadException(DownloadMessages.E604(url));
		}
	}

	public async Task<IReadOnlyList<IgnTile>> QueryAsync(IgnProduct product, double xmin, double ymin, double xmax, double ymax, CancellationToken ct = default(CancellationToken))
	{
		if (!(xmax > xmin) || !(ymax > ymin))
		{
			throw new TerraException(Messages.E130("empty search rectangle"));
		}
		List<IgnTile> tiles = new List<IgnTile>();
		int start = 0;
		while (true)
		{
			string url = BuildUrl(product, xmin, ymin, xmax, ymax, start);
			int rawFeatures;
			long? numberMatched;
			IReadOnlyList<IgnTile> collection = ParsePage(await FetchAsync(url, ct).ConfigureAwait(continueOnCapturedContext: false), product, _opt, out rawFeatures, out numberMatched);
			tiles.AddRange(collection);
			if (rawFeatures == 0)
			{
				break;
			}
			bool num;
			if (numberMatched.HasValue)
			{
				long valueOrDefault = numberMatched.GetValueOrDefault();
				num = start + rawFeatures >= valueOrDefault;
			}
			else
			{
				num = rawFeatures < _opt.PageSize;
			}
			if (num)
			{
				break;
			}
			start += rawFeatures;
			if (start > 1000000)
			{
				throw new IgnDownloadException(DownloadMessages.E603("more than a million tiles"));
			}
		}
		return (from t in tiles
			where (t.XMax - 0.05 > xmin && t.XMin + 0.05 < xmax && t.YMax - 0.05 > ymin && t.YMin + 0.05 < ymax) || t.XMax == t.XMin
			group t by t.Name into g
			select g.First()).OrderBy<IgnTile, string>((IgnTile t) => t.Name, StringComparer.Ordinal).ToList();
	}

	private string CachePath(string url)
	{
		return Path.Combine(CacheDir, Compat.ToHexString(Compat.Sha256(Encoding.UTF8.GetBytes(url))).Substring(0, 24).ToLowerInvariant() + ".json");
	}

	private async Task<string> FetchAsync(string url, CancellationToken ct)
	{
		CheckUrl(url);
		if (Offline)
		{
			if (CacheDir != null && File.Exists(CachePath(url)))
			{
				return await Compat.ReadAllTextAsync(CachePath(url), ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			throw new IgnDownloadException(DownloadMessages.E605("the tile index answer for this area is not in the local cache"));
		}
		int attempt = 1;
		while (true)
		{
			await _throttle.WaitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
			try
			{
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
				req.Headers.UserAgent.ParseAdd(_opt.UserAgent);
				req.Headers.Accept.ParseAdd("application/json, application/geo+json");
				using HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(continueOnCapturedContext: false);
				string text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
				int statusCode = (int)resp.StatusCode;
				if (resp.IsSuccessStatusCode)
				{
					if (CacheDir != null)
					{
						try
						{
							Directory.CreateDirectory(CacheDir);
							File.WriteAllText(CachePath(url), text);
						}
						catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
						{
						}
					}
					return text;
				}
				if ((statusCode != 429 && statusCode != 408 && statusCode < 500) || attempt >= _maxAttempts)
				{
					throw new IgnDownloadException(DownloadMessages.E601($"HTTP {statusCode}", Trim(text)));
				}
				RetryConditionHeaderValue retryAfter = resp.Headers.RetryAfter;
				TimeSpan? timeSpan = ((retryAfter == null) ? null : (retryAfter.Delta ?? (retryAfter.Date.HasValue ? new TimeSpan?(retryAfter.Date.Value - DateTimeOffset.UtcNow) : null)));
				if (timeSpan < TimeSpan.Zero)
				{
					timeSpan = TimeSpan.Zero;
				}
				await _delay(timeSpan ?? TimeSpan.FromSeconds(Math.Min(60.0, Math.Pow(2.0, attempt - 1))), ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (HttpRequestException ex2)
			{
				throw new IgnDownloadException(DownloadMessages.E601(ex2.Message, url), ex2);
			}
			catch (TaskCanceledException inner) when (!ct.IsCancellationRequested)
			{
				throw new IgnDownloadException(DownloadMessages.E601("timeout", url), inner);
			}
			attempt++;
		}
	}

	private static string Trim(string s)
	{
		if (s.Length <= 300)
		{
			return s;
		}
		return s.Substring(0, 300);
	}

	public static IReadOnlyList<IgnTile> Parse(string json, IgnProduct product, IgnServiceOptions? options = null)
	{
		int rawFeatures;
		long? numberMatched;
		return ParsePage(json, product, options, out rawFeatures, out numberMatched);
	}

	public static IReadOnlyList<IgnTile> ParsePage(string json, IgnProduct product, IgnServiceOptions? options, out int rawFeatures, out long? numberMatched)
	{
		if (options == null)
		{
			options = new IgnServiceOptions();
		}
		rawFeatures = 0;
		numberMatched = null;
		JsonDocument jsonDocument;
		try
		{
			jsonDocument = JsonDocument.Parse(json);
		}
		catch (JsonException)
		{
			throw new IgnDownloadException(DownloadMessages.E603(Trim(json)));
		}
		using (jsonDocument)
		{
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind != JsonValueKind.Object || !rootElement.TryGetProperty("features", out var value) || value.ValueKind != JsonValueKind.Array)
			{
				throw new IgnDownloadException(DownloadMessages.E603(Trim(json)));
			}
			List<IgnTile> list = new List<IgnTile>();
			rawFeatures = value.GetArrayLength();
			if (rootElement.TryGetProperty("numberMatched", out var value2) && value2.ValueKind == JsonValueKind.Number && value2.TryGetInt64(out var value3) && value3 >= 0)
			{
				numberMatched = value3;
			}
			foreach (JsonElement item5 in value.EnumerateArray())
			{
				Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				if (item5.TryGetProperty("properties", out var value4) && value4.ValueKind == JsonValueKind.Object)
				{
					foreach (JsonProperty item6 in value4.EnumerateObject())
					{
						dictionary[item6.Name] = ((item6.Value.ValueKind == JsonValueKind.String) ? (item6.Value.GetString() ?? "") : item6.Value.ToString());
					}
				}
				string value5;
				string text = (options.UrlFields.TryGetValue(product, out value5) ? dictionary.GetValueOrDefault(value5, "") : "");
				if (text.Length == 0 && !dictionary.ContainsKey("url_mnt") && !dictionary.ContainsKey("url_npl"))
				{
					text = dictionary.GetValueOrDefault(options.UrlField, "");
				}
				if (text.Length == 0 && !dictionary.ContainsKey("url_mnt") && !dictionary.ContainsKey("url_npl"))
				{
					text = dictionary.Values.FirstOrDefault((string v) => v.StartsWith("http", StringComparison.OrdinalIgnoreCase) && (v.EndsWith(".laz", ignoreCase: true, CultureInfo.InvariantCulture) || v.EndsWith(".tif", ignoreCase: true, CultureInfo.InvariantCulture) || v.EndsWith(".las", ignoreCase: true, CultureInfo.InvariantCulture))) ?? "";
				}
				if (text.Length > 0 && Uri.TryCreate(text, UriKind.Absolute, out Uri result) && result.Scheme == Uri.UriSchemeHttp && options.UpgradeHttpHosts.Contains<string>(result.Host, StringComparer.OrdinalIgnoreCase))
				{
					text = "https://" + text.Substring("http://".Length);
				}
				string text2 = dictionary.GetValueOrDefault(options.NameField, "");
				if (text2.Length == 0 && text.Length > 0)
				{
					text2 = FileNameOf(text);
				}
				if (text2.Length == 0 || text.Length == 0)
				{
					continue;
				}
				string sha = (from kv in dictionary
					where kv.Key.Contains("sha256", StringComparison.OrdinalIgnoreCase) || kv.Key.Equals("checksum", StringComparison.OrdinalIgnoreCase) || kv.Key.Equals("sha-256", StringComparison.OrdinalIgnoreCase)
					select kv.Value.Trim().ToLowerInvariant()).FirstOrDefault((string v) => v.Length == 64 && v.All(Uri.IsHexDigit));
				string md = (from kv in dictionary
					where kv.Key.Contains("md5", StringComparison.OrdinalIgnoreCase)
					select kv.Value.Trim().ToLowerInvariant()).FirstOrDefault((string v) => v.Length == 32 && v.All(Uri.IsHexDigit));
				long result2;
				long? size = (from kv in dictionary.Where(delegate(KeyValuePair<string, string> kv)
					{
						switch (kv.Key)
						{
						case "size":
						case "taille":
						case "bytes":
						case "content_length":
							return true;
						default:
							return false;
						}
					})
					select (!long.TryParse(kv.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result2)) ? null : new long?(result2)).FirstOrDefault((long? v) => v.HasValue);
				double num = double.NaN;
				double yMin = double.NaN;
				double xMax = double.NaN;
				double num2 = double.NaN;
				JsonElement value7;
				JsonElement value8;
				if (item5.TryGetProperty("bbox", out var value6) && value6.ValueKind == JsonValueKind.Array && value6.GetArrayLength() >= 4)
				{
					num = value6[0].GetDouble();
					yMin = value6[1].GetDouble();
					xMax = value6[2].GetDouble();
					num2 = value6[3].GetDouble();
				}
				else if (item5.TryGetProperty("geometry", out value7) && value7.ValueKind == JsonValueKind.Object && value7.TryGetProperty("coordinates", out value8))
				{
					(double, double, double, double) tuple = Extent(value8);
					double item = tuple.Item1;
					double item2 = tuple.Item2;
					double item3 = tuple.Item3;
					double item4 = tuple.Item4;
					num = item;
					yMin = item2;
					xMax = item3;
					num2 = item4;
				}
				if (double.IsNaN(num) && IgnNameParser.TryParse(text2, out IgnName name) && name != null)
				{
					num = (double)name.XKm * 1000.0;
					num2 = (double)name.YKm * 1000.0;
					xMax = num + 1000.0;
					yMin = num2 - 1000.0;
				}
				if (double.IsNaN(num))
				{
					num = (yMin = (xMax = (num2 = 0.0)));
				}
				list.Add(new IgnTile(text2, text, sha, md, size, num, yMin, xMax, num2, product, dictionary));
			}
			return list;
		}
	}

	public static string FileNameOf(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result))
		{
			return "";
		}
		string[] array = result.Query.TrimStart('?').Split('&');
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			if (num > 0 && string.Equals(text.Substring(0, num), "FILENAME", StringComparison.OrdinalIgnoreCase))
			{
				return Uri.UnescapeDataString(text.Substring(num + 1));
			}
		}
		return Path.GetFileName(result.AbsolutePath);
	}

	private static (double, double, double, double) Extent(JsonElement co)
	{
		double x0 = double.MaxValue;
		double y0 = double.MaxValue;
		double x1 = double.MinValue;
		double y1 = double.MinValue;
		Walk(co);
		if (!(x0 > x1))
		{
			return (x0, y0, x1, y1);
		}
		return (double.NaN, double.NaN, double.NaN, double.NaN);
		void Walk(JsonElement e)
		{
			if (e.ValueKind == JsonValueKind.Array)
			{
				if (e.GetArrayLength() < 2 || e[0].ValueKind != JsonValueKind.Number)
				{
					foreach (JsonElement item in e.EnumerateArray())
					{
						Walk(item);
					}
					return;
				}
				double @double = e[0].GetDouble();
				double double2 = e[1].GetDouble();
				x0 = Math.Min(x0, @double);
				x1 = Math.Max(x1, @double);
				y0 = Math.Min(y0, double2);
				y1 = Math.Max(y1, double2);
			}
		}
	}
}
