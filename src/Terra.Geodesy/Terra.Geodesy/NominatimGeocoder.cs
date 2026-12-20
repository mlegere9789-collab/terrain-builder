using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class NominatimGeocoder : IGeocoder
{
	private readonly IHttpGet _http;

	private readonly GeocoderOptions _o;

	private readonly GeocoderState _state;

	private SemaphoreSlim _gate => _state.Gate;

	private Dictionary<string, IReadOnlyList<GeoPlace>> _cache => _state.Cache;

	private DateTime _last
	{
		get { return _state.Last; }
		set { _state.Last = value; }
	}

	public int RequestCount { get; private set; }

	public NominatimGeocoder(IHttpGet http, GeocoderOptions options)
	{
		_http = http;
		_o = options;
		_state = options.State ?? new GeocoderState();
	}

	public async Task<IReadOnlyList<GeoPlace>> SearchAsync(string query, CancellationToken ct = default(CancellationToken))
	{
		if (!_o.OnlineLookupEnabled)
		{
			throw new GeocoderException("Online place search is switched off. Coordinates always work offline; enable the online search explicitly to look up a place name (it sends the text to the geocoding service).");
		}
		query = (query ?? "").Trim();
		if (query.Length < 2)
		{
			throw new GeocoderException("Type at least two characters to search for a place.");
		}
		if (query.Length > 300)
		{
			throw new GeocoderException("The place name is too long.");
		}
		await _gate.WaitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (_cache.TryGetValue(CacheKey(query), out IReadOnlyList<GeoPlace> value))
			{
				return value;
			}
			TimeSpan timeSpan = _o.MinInterval - (_o.Clock() - _last);
			if (_last != DateTime.MinValue && timeSpan > TimeSpan.Zero)
			{
				await _o.Delay(timeSpan, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			StringBuilder stringBuilder = new StringBuilder(_o.BaseUrl.TrimEnd('/')).Append("/search?format=jsonv2&addressdetails=0&limit=").Append(_o.MaxResults.ToString(CultureInfo.InvariantCulture)).Append("&q=")
				.Append(Uri.EscapeDataString(query));
			if (_o.CountryCodes.Length > 0)
			{
				stringBuilder.Append("&countrycodes=").Append(Uri.EscapeDataString(_o.CountryCodes));
			}
			Dictionary<string, string> headers = new Dictionary<string, string>
			{
				["User-Agent"] = _o.UserAgent,
				["Accept"] = "application/json",
				["Accept-Language"] = _o.AcceptLanguage
			};
			_last = _o.Clock();
			RequestCount++;
			HttpResult httpResult;
			try
			{
				httpResult = await _http.GetAsync(new Uri(stringBuilder.ToString()), headers, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is TaskCanceledException || ex2 is IOException) ? 1 : 0) != 0)
			{
				throw new GeocoderException("The place search service could not be reached: " + ex2.Message);
			}
			if (httpResult.Status == 429)
			{
				throw new GeocoderException("The place search service asked us to slow down (HTTP 429). Wait a moment and try again.", 429);
			}
			int status = httpResult.Status;
			if ((status < 200 || status >= 300) ? true : false)
			{
				throw new GeocoderException($"The place search service answered HTTP {httpResult.Status}.", httpResult.Status);
			}
			IReadOnlyList<GeoPlace> readOnlyList = ParseResponse(httpResult.Body);
			_cache[CacheKey(query)] = readOnlyList;
			return readOnlyList;
		}
		finally
		{
			_gate.Release();
		}
	}

	private string CacheKey(string query)
	{
		return query.ToLowerInvariant() + "|" + _o.BaseUrl + "|" + _o.AcceptLanguage + "|" + _o.CountryCodes;
	}

	public static IReadOnlyList<GeoPlace> ParseResponse(string json)
	{
		JsonDocument jsonDocument;
		try
		{
			jsonDocument = JsonDocument.Parse(json);
		}
		catch (JsonException ex)
		{
			throw new GeocoderException("The place search answer is not valid JSON: " + ex.Message);
		}
		using (jsonDocument)
		{
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Array)
			{
				throw new GeocoderException("The place search answer has an unexpected shape.");
			}
			List<GeoPlace> list = new List<GeoPlace>();
			foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
			{
				if (!item.TryGetProperty("lat", out var value) || !item.TryGetProperty("lon", out var value2) || !TryDouble(value, out var v) || !TryDouble(value2, out var v2) || Math.Abs(v) > 90.0 || Math.Abs(v2) > 180.0)
				{
					continue;
				}
				JsonElement value3;
				JsonElement value4;
				string name = (item.TryGetProperty("display_name", out value3) ? (value3.GetString() ?? "") : (item.TryGetProperty("name", out value4) ? (value4.GetString() ?? "") : ""));
				JsonElement value5;
				string kind = (item.TryGetProperty("type", out value5) ? (value5.GetString() ?? "") : "");
				JsonElement value6;
				double v3;
				double importance = ((item.TryGetProperty("importance", out value6) && TryDouble(value6, out v3)) ? v3 : 0.0);
				double[] boundingBoxSnwe = null;
				if (item.TryGetProperty("boundingbox", out var value7) && value7.ValueKind == JsonValueKind.Array && value7.GetArrayLength() == 4)
				{
					double v4;
					double[] array = (from x in value7.EnumerateArray()
						select (!TryDouble(x, out v4)) ? double.NaN : v4).ToArray();
					if (array.All(Compat.IsFinite))
					{
						boundingBoxSnwe = array;
					}
				}
				list.Add(new GeoPlace(name, v, v2, kind, importance, boundingBoxSnwe, "Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright)"));
			}
			return list;
		}
	}

	private static bool TryDouble(JsonElement e, out double v)
	{
		v = 0.0;
		if (e.ValueKind == JsonValueKind.Number)
		{
			return e.TryGetDouble(out v);
		}
		if (e.ValueKind == JsonValueKind.String)
		{
			return double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
		}
		return false;
	}
}

/// <summary>
/// The throttle clock and the answers of a place search. One instance per process (<see cref="ProcessWide"/>) keeps the one-request-per-second rule and the
/// saved answers across the separate searches of a session; a test or another caller can bring its own.
/// </summary>
public sealed class GeocoderState
{
	public SemaphoreSlim Gate { get; } = new SemaphoreSlim(1, 1);

	public DateTime Last { get; set; } = DateTime.MinValue;

	public Dictionary<string, IReadOnlyList<GeoPlace>> Cache { get; } = new Dictionary<string, IReadOnlyList<GeoPlace>>(StringComparer.Ordinal);

	public static GeocoderState ProcessWide { get; } = new GeocoderState();
}
