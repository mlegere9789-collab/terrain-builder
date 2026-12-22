using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Terra.Core;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 M1, M2 and m9: terra serve --root covers every path of the job (found by the types, not by a name), a body without optional members means the defaults, the whole HTTP surface never answers 500 to a request that merely leaves things out, /health states the product version.</summary>
public sealed class ServerSurfaceTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-srv-" + Guid.NewGuid().ToString("N"));
	private readonly string _root;
	private readonly string _outside;

	public ServerSurfaceTests()
	{
		_root = Path.Combine(_dir, "root");
		_outside = Path.Combine(_dir, "outside");
		Directory.CreateDirectory(_root);
		Directory.CreateDirectory(_outside);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	// ------------------------------------------------------------------ the type walk

	/// <summary>The text properties of the job that are not paths: names, codes, colours, formats, JSON written inline, provider ids, URLs, environment variable names.</summary>
	private static readonly HashSet<string> NotAPath = new HashSet<string>(StringComparer.Ordinal)
	{
		"Job.Plugin",
			"Job.Rhino",
			"JobSource.Sha256",
			"JobSource.Product",
			"JobSource.Crs",
			"JobSource.Vertical",
			"JobSource.VerticalUnit",
			"JobSource.VerticalUnitJson",
			"Aoi.Name",
			"PlaceOptions.Position",
			"PlaceOptions.Text",
			"PlaceOptions.Crs",
			"PlaceOptions.LidarSource",
			"PlaceOptions.ElevationSource",
			"PlaceOptions.BuildingsSource",
			"PlaceOptions.ImagerySource",
			"BaseLabelOptions.SiteName",
			"StyleOptions.Ramp",
			"StyleOptions.SlopeRampJson",
			"StyleOptions.ColorVision",
			"WaterStyleOptions.Color",
			"WaterStyleOptions.MaterialName",
			"StyleOptions.CustomRampJson",
			"MaskStyleOptions.FilledColor",
			"MaskStyleOptions.WaterColor",
			"MaskStyleOptions.WaterMaterial",
			"MaskStyleOptions.FilledMaterial",
			"MaskStyleOptions.FilledLayer",
			"MaskStyleOptions.WaterLayer",
			"StyleOptions.Materials",
			"StyleOptions.MaterialsJson",
			"StyleOptions.LayersJson",
			"SunOptions.TimeZone",
			"SunOptions.Date",
			"SunOptions.Time",
			"SunOptions.FirstDate",
			"SunOptions.LastDate",
			"SunOptions.SeriesTimes",
			"EnvOptions.PlaceName",
			"EnvOptions.TimeZone",
			"VerifyOptions.Attribution",
			"VerifyOptions.ReverifyExports",
			"VerifyOptions.ReportFormat",
			"Job.OverlapRule",
			"Job.Acknowledged",
			"JobAuditOptions.AcceptedProducts",
			"Job.ColorMode",
			"JobImage.Sha256",
			"JobImage.Role",
			"JobImage.Crs",
			"JobImage.GcpModel",
			"TextureOptions.ImageryLayer",
			"TextureOptions.ImageryService",
			"TextureOptions.TextureFormat",
			"TextureOptions.CameraBlend",
			"DocumentOptions.Title",
			"DocumentOptions.AoiCurveId",
			"SectionSpec.Name",
			"ContextLayerOptions.Product",
			"PrinterOptions.Profile",
			"PrinterOptions.CustomProfileJson",
			"InputFormatOptions.TextDelimiter",
			"InputFormatOptions.TextColumns",
			"InputFormatOptions.RegridCrs",
			"FillOptions.OtherSourceSha256",
			"SeamOptions.PerSeam",
			"AoiRequest.Tiles",
			"AoiRequest.FileCrs",
			"AreaSpec.Name",
			"NamedAoi.Name",
			"NamedAoi.Note",
			"DataOpsOptions.PartName",
			"Job.ExpectedHashes",
			"DetailZone.Name",
			"BreakLine.Name",
			"LodLevel.Name",
			"RedetailRegion.Name",
			"CityOptions.Provider",
			"CityOptions.ExportFormat",
			"FigureJobOptions.LayerName",
			"FigurePersonOptions.HairColour",
			"FigurePersonOptions.EyeColour",
			"FigurePersonOptions.TopColour",
			"FigurePersonOptions.BottomColour",
			"FigurePersonOptions.ShoeColour",
			"FigurePersonOptions.HatColour",
			"FigureAnimalOptions.CoatColour",
			"FigureAnimalOptions.SecondaryColour",
			"MaterialOptions.Material",
			"MaterialOptions.Tint",
			"MaterialOptions.Sky",
			"IntentOptions.LlmEndpoint",
			"IntentOptions.LlmModel",
			"IntentOptions.LlmKeyVariable",
			"IntentOptions.ExampleLanguage"
	};

	private static bool IsTextual(Type t, out string kind)
	{
		kind = "";
		if (t == typeof(string))
		{
			kind = "string";
			return true;
		}
		if (t.IsArray && t.GetElementType() == typeof(string))
		{
			kind = "string[]";
			return true;
		}
		if (t.IsGenericType && t.GetGenericArguments().Any(a => a == typeof(string)) && (typeof(IEnumerable).IsAssignableFrom(t)))
		{
			kind = t.Name;
			return true;
		}
		return false;
	}

	/// <summary>Every property of every type reachable from <see cref="Job"/>, with the chain of properties that leads to it.</summary>
	private static List<(List<PropertyInfo> chain, PropertyInfo prop)> JobProperties(out List<string> foreign)
	{
		var found = new List<(List<PropertyInfo>, PropertyInfo)>();
		var seen = new HashSet<Type>();
		var ext = new List<string>();
		void Visit(Type t, List<PropertyInfo> chain)
		{
			t = Nullable.GetUnderlyingType(t) ?? t;
			if (t == typeof(string) || t.IsPrimitive || t.IsEnum || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(object))
			{
				return;
			}
			if (t.IsArray)
			{
				Visit(t.GetElementType(), chain);
				return;
			}
			if (t.IsGenericType)
			{
				foreach (Type a in t.GetGenericArguments())
				{
					Visit(a, chain);
				}
				return;
			}
			if (t.Namespace == null || !t.Namespace.StartsWith("Terra", StringComparison.Ordinal))
			{
				ext.Add(t.FullName);
				return;
			}
			if (!seen.Add(t))
			{
				return;
			}
			foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				if (p.GetIndexParameters().Length != 0)
				{
					continue;
				}
				var next = new List<PropertyInfo>(chain) { p };
				if (p.PropertyType == typeof(object))
				{
					ext.Add(t.Name + "." + p.Name + " (object)");
				}
				found.Add((chain, p));
				Visit(p.PropertyType, next);
			}
		}
		Visit(typeof(Job), new List<PropertyInfo>());
		foreign = ext;
		return found;
	}

	[Fact]
	public void EveryTextPropertyOfTheJobIsMarkedAsAPathOrListedAsNotAPath()
	{
		var all = JobProperties(out List<string> foreign);
		Assert.True(all.Count > 300, "properties found: " + all.Count);
		Assert.True(foreign.Count == 0, "types of the job that the walk cannot see into: " + string.Join(", ", foreign));
		var problems = new List<string>();
		var marked = 0;
		foreach (var (chain, p) in all)
		{
			if (!IsTextual(p.PropertyType, out string kind))
			{
				continue;
			}
			string name = p.DeclaringType.Name + "." + p.Name;
			bool isMarked = p.GetCustomAttribute<JobPathAttribute>() != null;
			bool listed = NotAPath.Contains(name);
			if (isMarked && listed)
			{
				problems.Add(name + " is both marked [JobPath] and listed as not a path");
			}
			else if (!isMarked && !listed)
			{
				problems.Add(name + " (" + kind + ") is a text of the job: mark it [JobPath] if it names a file or folder, or add it to NotAPath");
			}
			if (isMarked)
			{
				marked++;
			}
		}
		// a stale entry would hide a renamed property
		var existing = new HashSet<string>(all.Select(a => a.prop.DeclaringType.Name + "." + a.prop.Name), StringComparer.Ordinal);
		foreach (string n in NotAPath)
		{
			if (!existing.Contains(n))
			{
				problems.Add("NotAPath names a property that does not exist: " + n);
			}
		}
		Assert.True(marked >= 14, "marked paths: " + marked);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	/// <summary>Plants <paramref name="value"/> in the property at the end of the chain, creating the objects on the way.</summary>
	private static Job JobWith(List<PropertyInfo> chain, PropertyInfo prop, string value)
	{
		Job job = new Job();
		object cur = job;
		foreach (PropertyInfo step in chain)
		{
			object next = step.GetValue(cur);
			if (next == null)
			{
				next = Activator.CreateInstance(step.PropertyType);
				step.SetValue(cur, next);
			}
			if (next is IList list && next.GetType().IsGenericType)
			{
				Type el = next.GetType().GetGenericArguments()[0];
				object item = Activator.CreateInstance(el);
				list.Add(item);
				next = item;
			}
			cur = next;
		}
		if (prop.PropertyType == typeof(string))
		{
			prop.SetValue(cur, value);
		}
		else if (prop.PropertyType == typeof(string[]))
		{
			prop.SetValue(cur, new[] { value });
		}
		else if (typeof(IList<string>).IsAssignableFrom(prop.PropertyType))
		{
			object lst = prop.GetValue(cur) ?? Activator.CreateInstance(prop.PropertyType);
			((IList<string>)lst).Add(value);
			prop.SetValue(cur, lst);
		}
		else
		{
			throw new InvalidOperationException("unsupported path property type " + prop.PropertyType);
		}
		return job;
	}

	[Fact]
	public void EveryMarkedPathOfTheJobIsRefusedOutsideTheRootAndAcceptedInside()
	{
		int n = 0;
		foreach (var (chain, p) in JobProperties(out _))
		{
			if (p.GetCustomAttribute<JobPathAttribute>() == null)
			{
				continue;
			}
			string name = p.DeclaringType.Name + "." + p.Name;
			string outside = Path.Combine(_outside, "x-" + p.Name + ".dat");
			string inside = Path.Combine(_root, "sub", "x-" + p.Name + ".dat");
			Assert.True(outside == ServerPaths.FirstOutside(_root, JobWith(chain, p, outside)), name + " outside the root is not found");
			Assert.Null(ServerPaths.FirstOutside(_root, JobWith(chain, p, inside)));
			// a relative path that climbs out of the root, and a link out of the root
			Assert.NotNull(ServerPaths.FirstOutside(_root, JobWith(chain, p, Path.Combine(_root, "..", "outside", "y.dat"))));
			n++;
		}
		Assert.True(n >= 14, "marked paths: " + n);
	}

	[Fact]
	public void TheContextLayerSourcesAndTheOtherPathsTheNameRuleMissedAreChecked()
	{
		string outside = Path.Combine(_outside, "secret_MNS_dem.asc");
		Job a = new Job();
		a.Extras.Context.Sources.Add(outside);
		Assert.Equal(outside, ServerPaths.FirstOutside(_root, a));
		Job b = new Job();
		b.Derived.Footprints.Add(outside);
		Assert.Equal(outside, ServerPaths.FirstOutside(_root, b));
		Job c = new Job();
		c.Height.Grid = outside;
		Assert.Equal(outside, ServerPaths.FirstOutside(_root, c));
		Job d = new Job();
		d.Sources.Add(new JobSource { Path = Path.Combine(_root, "a.asc"), Origin = Path.Combine(_outside, "a.zip") });
		Assert.Equal(Path.Combine(_outside, "a.zip"), ServerPaths.FirstOutside(_root, d));
		// the name of a bundled height grid is not a path
		Job e = new Job();
		e.Height.Grid = "ign-ra98";
		Assert.Null(ServerPaths.FirstOutside(_root, e));
		Job f = new Job();
		f.Height.Grid = "../../etc/shadow";
		Assert.NotNull(ServerPaths.FirstOutside(_root, f));
	}

	// ------------------------------------------------------------------ the HTTP surface

	private string WriteDem(string folder)
	{
		string path = Path.Combine(folder, "dem.asc");
		var sb = new StringBuilder();
		sb.Append("ncols 40\nnrows 40\nxllcorner 500000\nyllcorner 4500000\ncellsize 1\nNODATA_value -9999\n");
		for (int r = 0; r < 40; r++)
		{
			for (int c = 0; c < 40; c++)
			{
				double z = 100 + 5 * Math.Exp(-((c - 20) * (c - 20) + (r - 20) * (r - 20)) / 150.0);
				sb.Append(z.ToString("0.###", CultureInfo.InvariantCulture)).Append(c == 39 ? "\n" : " ");
			}
		}
		File.WriteAllText(path, sb.ToString());
		return path;
	}

	private Job SmallJob(string dem)
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = dem });
		job.Place.Crs = "EPSG:32631";
		job.Aoi = Aoi.Rect(500005, 4500005, 500035, 4500035);
		job.AcknowledgeAllWarnings = true;
		return job;
	}

	private sealed class Client : IDisposable
	{
		public TerraServer Server;
		public HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };

		public (int status, string body) Post(string path, string json)
		{
			using var req = new HttpRequestMessage(HttpMethod.Post, Server.BaseUrl.TrimEnd('/') + path);
			req.Headers.Add("X-Terra-Token", Server.Token);
			req.Content = new StringContent(json, Encoding.UTF8, "application/json");
			using HttpResponseMessage r = Http.SendAsync(req).GetAwaiter().GetResult();
			return ((int)r.StatusCode, r.Content.ReadAsStringAsync().GetAwaiter().GetResult());
		}

		public (int status, string body) Get(string path)
		{
			using var req = new HttpRequestMessage(HttpMethod.Get, Server.BaseUrl.TrimEnd('/') + path);
			req.Headers.Add("X-Terra-Token", Server.Token);
			using HttpResponseMessage r = Http.SendAsync(req).GetAwaiter().GetResult();
			return ((int)r.StatusCode, r.Content.ReadAsStringAsync().GetAwaiter().GetResult());
		}

		public void Dispose()
		{
			Http.Dispose();
			Server.Dispose();
		}
	}

	private Client Start()
	{
		return new Client { Server = new TerraServer(0, "127.0.0.1", "tok-fixf", false, Path.Combine(_root, "work"), _root).Start() };
	}

	[Fact]
	public void HealthStatesTheProductVersionNotALiteral()
	{
		using Client c = Start();
		(int status, string body) = c.Get("/health");
		Assert.Equal(200, status);
		using JsonDocument doc = JsonDocument.Parse(body);
		Assert.Equal(ProductVersion.Short, doc.RootElement.GetProperty("version").GetString());
		string src = File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "src/Terra.Pipeline/Terra.Pipeline/TerraServer.cs"));
		Assert.DoesNotContain("version = \"", src);
	}

	[Fact]
	public void AJobThatNamesAContextSourceOutsideTheRootIsRefusedBeforeAnyFileIsOpened()
	{
		string dem = WriteDem(_root);
		string secret = WriteDem(_outside);
		Job job = SmallJob(dem);
		job.Extras.Context.Enabled = true;
		job.Extras.Context.Sources.Add(secret);
		using Client c = Start();
		var body = new JsonObject { ["job"] = JsonNode.Parse(job.ToJson()), ["exports"] = new JsonArray() };
		foreach (string ep in new[] { "/audit", "/build", "/verify" })
		{
			(int status, string text) = c.Post(ep, body.ToJsonString());
			Assert.Equal(403, status);
			Assert.Contains("outside the allowed folder", text);
			Assert.DoesNotContain("E785", text);
		}
	}

	[Fact]
	public void BuildAndVerifyWithoutExportsUseTheDefaultsAndNeverAnswer500()
	{
		string dem = WriteDem(_root);
		Job job = SmallJob(dem);
		using Client c = Start();
		string minimal = new JsonObject { ["job"] = JsonNode.Parse(job.ToJson()) }.ToJsonString();
		(int s1, string t1) = c.Post("/build", minimal);
		Assert.True(s1 == 200, s1 + " " + t1);
		Assert.Contains("\"status\":\"VERIFIED\"", t1);
		(int s2, string t2) = c.Post("/verify", minimal);
		Assert.True(s2 == 200, s2 + " " + t2);
		(int s3, string t3) = c.Post("/audit", minimal);
		Assert.True(s3 == 200 || s3 == 422, s3 + " " + t3);
		// an explicit null and an empty list mean the same
		string withNull = "{\"job\":" + job.ToJson() + ",\"exports\":null}";
		Assert.Equal(200, c.Post("/build", withNull).status);
	}

	[Fact]
	public void EveryTopLevelMemberOfTheBodyOmittedInTurnGivesAnAnswerOtherThan500()
	{
		string dem = WriteDem(_root);
		Job job = SmallJob(dem);
		using Client c = Start();
		var full = new JsonObject
		{
			["job"] = JsonNode.Parse(job.ToJson()),
			["outDir"] = Path.Combine(_root, "out1"),
			["exports"] = new JsonArray("obj"),
			["expectedHash"] = "",
		};
		var bad = new List<string>();
		foreach (string ep in new[] { "/audit", "/build", "/verify" })
		{
			foreach (string omit in new[] { "(none)", "job", "outDir", "exports", "expectedHash" })
			{
				JsonObject body = JsonNode.Parse(full.ToJsonString()).AsObject();
				if (omit != "(none)")
				{
					body.Remove(omit);
				}
				(int status, string text) = c.Post(ep, body.ToJsonString());
				if (status >= 500 && status != 501)
				{
					bad.Add(ep + " without " + omit + ": " + status + " " + text);
				}
				if (omit != "job" && omit != "(none)" && status != 200)
				{
					bad.Add(ep + " without " + omit + " should be a success but is " + status + " " + text);
				}
				if (omit == "job")
				{
					Assert.Equal(400, status);
				}
			}
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
	}

	[Fact]
	public void EveryTopLevelMemberOfTheJobOmittedInTurnNeverGives500()
	{
		string dem = WriteDem(_root);
		Job job = SmallJob(dem);
		JsonObject jobJson = JsonNode.Parse(job.ToJson()).AsObject();
		var names = jobJson.Select(kv => kv.Key).ToList();
		Assert.True(names.Count > 25, "members: " + names.Count);
		using Client c = Start();
		var bad = new List<string>();
		foreach (string omit in names)
		{
			JsonObject copy = JsonNode.Parse(jobJson.ToJsonString()).AsObject();
			copy.Remove(omit);
			string body = new JsonObject { ["job"] = copy }.ToJsonString();
			(int status, string text) = c.Post("/audit", body);
			if (status >= 500)
			{
				bad.Add("/audit without job." + omit + ": " + status + " " + text);
			}
		}
		// and the build with each member of the heavier groups left out
		foreach (string omit in new[] { "Surface", "Solid", "Style", "Origin", "Verify", "Sources", "Aoi", "Place", "Height", "Texture", "Extras" })
		{
			JsonObject copy = JsonNode.Parse(jobJson.ToJsonString()).AsObject();
			copy.Remove(omit);
			(int status, string text) = c.Post("/build", new JsonObject { ["job"] = copy }.ToJsonString());
			if (status >= 500 && status != 501)
			{
				bad.Add("/build without job." + omit + ": " + status + " " + text);
			}
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
	}

	[Fact]
	public void MembersOfTheWrongTypeAndMalformedBodiesAreAClientErrorNeverA500()
	{
		string dem = WriteDem(_root);
		string jobJson = SmallJob(dem).ToJson();
		using Client c = Start();
		var bodies = new List<string>
		{
			"{}", "[]", "5", "null", "\"x\"", "{\"job\":5}", "{\"job\":null}", "{\"job\":[]}", "{\"jobPath\":5}", "{\"jobPath\":\"\"}", "{\"jobPath\":\"\\u0000\"}",
			"{\"job\":" + jobJson + ",\"outDir\":5}", "{\"job\":" + jobJson + ",\"outDir\":\"\\u0000\"}", "{\"job\":" + jobJson + ",\"exports\":5}", "{\"job\":" + jobJson + ",\"exports\":[5]}",
			"{\"job\":" + jobJson + ",\"exports\":[[\"a\"]]}", "{\"job\":" + jobJson + ",\"expectedHash\":7}", "{\"job\":{\"Surface\":5}}", "{\"job\":{\"Sources\":\"x\"}}",
			"{\"job\":{\"Sources\":[null]}}", "{\"job\":{\"Surface\":null}}", "{\"job\":{\"Style\":{\"Masks\":null}}}", "{\"job\":{\"Extras\":null}}", "{\"job\":{\"Acknowledged\":[null]}}", "{\"job\":{\"Verify\":{\"ReverifyExports\":null}}}", "{\"job\":{\"Origin\":null,\"Solid\":null,\"Height\":null,\"Place\":null}}", "{\"job\":{\"Aoi\":{\"Shape\":\"Nope\"}}}", "{\"job\":{\"Schema\":99}}", "{\"job\":{\"Schema\":\"x\"}}", "{", "",
		};
		var bad = new List<string>();
		foreach (string ep in new[] { "/audit", "/build", "/verify" })
		{
			foreach (string b in bodies)
			{
				(int status, string text) = c.Post(ep, b);
				if (status >= 500 && status != 501)
				{
					bad.Add(ep + " " + b + ": " + status + " " + text);
				}
			}
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
		// routes and verbs
		Assert.Equal(404, c.Post("/nope", "{}").status);
		Assert.Equal(405, c.Get("/build").status);
		Assert.Equal(404, c.Get("/").status);
	}
}
