using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Pipeline;

public sealed class TerraServer : IDisposable
{
	public const int MaxBodyBytes = 16777216;

	private readonly HttpListener _listener = new HttpListener();

	private readonly string _token;

	private readonly string _workRoot;

	private readonly string? _allowedRoot;

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private Task? _loop;

	private static readonly string[] Loopback = new string[3] { "127.0.0.1", "localhost", "::1" };

	private static readonly JsonSerializerOptions Out = new JsonSerializerOptions
	{
		WriteIndented = false,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase
	};

	public int Port { get; }

	public string Host { get; }

	public string Token => _token;

	public bool TokenGenerated { get; }

	public string BaseUrl => $"http://{(Host.Contains(':') ? ("[" + Host + "]") : Host)}:{Port}/";

	internal static string NewToken()
	{
		byte[] array = new byte[16];
		using (RandomNumberGenerator randomNumberGenerator = RandomNumberGenerator.Create())
		{
			randomNumberGenerator.GetBytes(array);
		}
		return Compat.ToHexString(array).ToLowerInvariant();
	}

	public static string? HostOf(string header)
	{
		header = header.Trim();
		if (header.Length == 0)
		{
			return null;
		}
		string text;
		string text2;
		if (header[0] == '[')
		{
			int num = header.IndexOf(']');
			if (num < 0)
			{
				return null;
			}
			text = header.Substring(1, num - 1);
			text2 = header.Substring(num + 1);
		}
		else
		{
			int num2 = header.IndexOf(':');
			if (num2 >= 0 && header.IndexOf(':', num2 + 1) >= 0)
			{
				return null;
			}
			text = ((num2 < 0) ? header : header.Substring(0, num2));
			text2 = ((num2 < 0) ? "" : header.Substring(num2));
		}
		if (text2.Length > 0 && (text2[0] != ':' || text2.Length == 1 || text2.Length > 6 || !text2.Skip(1).All((char ch) => ch >= '0' && ch <= '9')))
		{
			return null;
		}
		if (text.Length != 0)
		{
			return text;
		}
		return null;
	}

	public static bool HostHeaderAllowed(string header, string boundHost)
	{
		string text = HostOf(header);
		if (text == null)
		{
			return false;
		}
		if (Loopback.Contains<string>(boundHost, StringComparer.OrdinalIgnoreCase))
		{
			return Loopback.Contains<string>(text, StringComparer.OrdinalIgnoreCase);
		}
		if (!string.Equals(text, boundHost, StringComparison.OrdinalIgnoreCase))
		{
			return Loopback.Contains<string>(text, StringComparer.OrdinalIgnoreCase);
		}
		return true;
	}

	public static bool IsJsonContentType(string? contentType)
	{
		if (contentType == null || contentType.Trim().Length == 0)
		{
			return false;
		}
		return contentType.Split(';')[0].Trim().Equals("application/json", StringComparison.OrdinalIgnoreCase);
	}

	public TerraServer(int port = 0, string host = "127.0.0.1", string? token = null, bool allowRemote = false, string? workRoot = null, string? allowedRoot = null)
	{
		if (!allowRemote && !Loopback.Contains<string>(host, StringComparer.OrdinalIgnoreCase))
		{
			throw new TerraException(new Msg("E195", Severity.Block, "The service only listens on the loopback address unless remote access is switched on.", host, "Use 127.0.0.1, or pass --allow-remote and a token."));
		}
		if (allowRemote && string.IsNullOrEmpty(token) && !Loopback.Contains<string>(host, StringComparer.OrdinalIgnoreCase))
		{
			throw new TerraException(new Msg("E196", Severity.Block, "Remote access needs a token.", host, "Pass --token."));
		}
		Host = host;
		TokenGenerated = string.IsNullOrEmpty(token);
		_token = (TokenGenerated ? NewToken() : token);
		_allowedRoot = ((allowedRoot == null) ? null : Path.GetFullPath(allowedRoot));
		// with --root the folder the server chooses itself for a build without outDir is a sub-folder of the root (a path the caller never gave must not be refused, and nothing is written outside the root);
		// a --work folder is the operator's own choice and is used as given
		_workRoot = workRoot ?? ((_allowedRoot != null) ? Path.Combine(_allowedRoot, ".terra-serve") : Path.Combine(Path.GetTempPath(), "terra-serve"));
		if (port == 0)
		{
			TcpListener tcpListener = new TcpListener((host == "localhost") ? IPAddress.Loopback : IPAddress.Parse((host == "*") ? "0.0.0.0" : host), 0);
			tcpListener.Start();
			port = ((IPEndPoint)tcpListener.LocalEndpoint).Port;
			tcpListener.Stop();
		}
		Port = port;
		_listener.Prefixes.Add(BaseUrl);
	}

	public TerraServer Start()
	{
		_listener.Start();
		_loop = Task.Run((Func<Task?>)Loop);
		return this;
	}

	public void Dispose()
	{
		_cts.Cancel();
		try
		{
			_listener.Stop();
			_listener.Close();
		}
		catch (ObjectDisposedException)
		{
		}
		catch (HttpListenerException)
		{
			// Stop() has freed the port; Close() may bind it again to drop its address, and fails when another server took the port in between. Nothing is left to clean up then.
		}
		try
		{
			_loop?.Wait(2000);
		}
		catch (AggregateException)
		{
		}
	}

	public void Wait(CancellationToken token)
	{
		try
		{
			Task.Delay(-1, token).Wait();
		}
		catch (AggregateException)
		{
		}
	}

	private async Task Loop()
	{
		while (!_cts.IsCancellationRequested)
		{
			HttpListenerContext ctx;
			try
			{
				ctx = await _listener.GetContextAsync();
			}
			catch (Exception ex) when (((ex is HttpListenerException || ex is ObjectDisposedException || ex is InvalidOperationException) ? 1 : 0) != 0)
			{
				break;
			}
			Task.Run(delegate
			{
				Handle(ctx);
			});
		}
	}

	private static void Send(HttpListenerContext c, int status, object body)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body, Out));
		if (status >= 400)
		{
			c.Response.KeepAlive = false;
		}
		c.Response.StatusCode = status;
		c.Response.ContentType = "application/json; charset=utf-8";
		c.Response.ContentLength64 = bytes.Length;
		c.Response.Headers["Cache-Control"] = "no-store";
		c.Response.OutputStream.Write(bytes, 0, bytes.Length);
		c.Response.OutputStream.Close();
	}

	private static object Err(string code, string text)
	{
		return new
		{
			error = new
			{
				code = code,
				message = text
			}
		};
	}

	private void Handle(HttpListenerContext c)
	{
		try
		{
			if (!HostHeaderAllowed(c.Request.Headers["Host"] ?? "", Host))
			{
				Send(c, 421, Err("HOST", "Unexpected Host header."));
				return;
			}
			if (!TokenMatches(c.Request.Headers["X-Terra-Token"]))
			{
				Send(c, 401, Err("TOKEN", "Missing or wrong X-Terra-Token header."));
				return;
			}
			string text = c.Request.Url.AbsolutePath.TrimEnd('/');
			if (text.Length == 0)
			{
				text = "/";
			}
			string text2 = "";
			if (c.Request.HttpMethod == "POST")
			{
				if (c.Request.ContentLength64 > 16777216)
				{
					Send(c, 413, Err("TOOBIG", "Request body too large."));
					return;
				}
				if (!IsJsonContentType(c.Request.ContentType))
				{
					Send(c, 415, Err("CONTENT_TYPE", "Send the body with Content-Type: application/json."));
					return;
				}
				using MemoryStream memoryStream = new MemoryStream();
				byte[] array = new byte[81920];
				long num = 0L;
				int num2;
				while ((num2 = c.Request.InputStream.Read(array, 0, array.Length)) > 0)
				{
					num += num2;
					if (num > 16777216)
					{
						Send(c, 413, Err("TOOBIG", "Request body too large."));
						return;
					}
					memoryStream.Write(array, 0, num2);
				}
				text2 = Encoding.UTF8.GetString(memoryStream.ToArray());
			}
			if (text == "/health" && c.Request.HttpMethod == "GET")
			{
				Send(c, 200, new
				{
					status = "ok",
					version = ProductVersion.Short,
					service = "terra"
				});
				return;
			}
			bool flag;
			switch (text)
			{
			case "/audit":
			case "/build":
			case "/verify":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				Send(c, 404, Err("NOTFOUND", "Unknown endpoint. Use GET /health, POST /audit, /build, /verify."));
				return;
			}
			if (c.Request.HttpMethod != "POST")
			{
				c.Response.Headers["Allow"] = "POST";
				Send(c, 405, Err("METHOD", "Use POST."));
				return;
			}
			JsonObject jsonObject;
			try
			{
				string json = text2;
				JsonDocumentOptions documentOptions = new JsonDocumentOptions
				{
					AllowTrailingCommas = true
				};
				jsonObject = (JsonNode.Parse(json, null, documentOptions) as JsonObject) ?? throw new JsonException("the body must be a JSON object");
			}
			catch (JsonException ex)
			{
				Send(c, 400, Err("JSON", "Invalid JSON: " + ex.Message));
				return;
			}
			try
			{
				// the members of the body that are not the job: wrong types are a 400, a missing member means its default
				TextMember(jsonObject, "jobPath");
				TextMember(jsonObject, "outDir");
				TextMember(jsonObject, "expectedHash");
				ExportsOf(jsonObject);
			}
			catch (JsonException ex)
			{
				Send(c, 400, Err("BODY", "The request is not valid: " + ex.Message));
				return;
			}
			Job job;
			string name;
			try
			{
				JsonNode jsonNode = jsonObject["job"];
				if (jsonNode != null && jsonNode is JsonObject)
				{
					job = TerraApi.JobFromJson(jsonNode.ToJsonString());
					name = "request";
				}
				else
				{
					string text3 = TextMember(jsonObject, "jobPath");
					if (text3 == null)
					{
						Send(c, 400, Err("JOB", "Give either \"job\" (the job object) or \"jobPath\" (a .terrajob file on the server)."));
						return;
					}
					text3 = Path.GetFullPath(text3);
					CheckPath(text3);
					if (!File.Exists(text3))
					{
						Send(c, 404, Err("E100", "Job file not found: " + text3));
						return;
					}
					job = TerraApi.LoadJob(text3);
					name = Path.GetFileNameWithoutExtension(text3);
				}
				CheckJobPaths(job); // every path inside the job too, not only the job file and the output folder
			}
			catch (JsonException ex2)
			{
				Send(c, 400, Err("JOB", "The job is not valid: " + ex2.Message));
				return;
			}
			catch (TerraException ex3)
			{
				Send(c, 422, Err(ex3.Msg.Code, ex3.Msg.ToString()));
				return;
			}
			catch (UnauthorizedAccessException ex4)
			{
				Send(c, 403, Err("PATH", ex4.Message));
				return;
			}
			catch (Exception ex7) when (ex7 is ArgumentException || ex7 is InvalidOperationException || ex7 is FormatException || ex7 is NotSupportedException || ex7 is IOException)
			{
				Send(c, 400, Err("JOB", "The job or its file name is not valid: " + ex7.Message));
				return;
			}
			if (!_gate.Wait(TimeSpan.FromMinutes(30.0)))
			{
				Send(c, 503, Err("BUSY", "The service is busy."));
				return;
			}
			try
			{
				JobRunSummary jobRunSummary;
				if (text == "/audit")
				{
					jobRunSummary = JobRunner.Audit(job, name);
				}
				else
				{
					string text4 = TextMember(jsonObject, "outDir") ?? "";
					string text5;
					try
					{
						text5 = ((text4.Length > 0) ? Path.GetFullPath(text4) : Path.Combine(_workRoot, Guid.NewGuid().ToString("N").Substring(0, 12)));
					}
					catch (Exception ex8) when (ex8 is ArgumentException || ex8 is NotSupportedException || ex8 is PathTooLongException)
					{
						Send(c, 400, Err("PATH", "The output folder is not a valid path: " + ex8.Message));
						return;
					}
					// only a folder the caller gave is checked: the server's own work folder is the operator's (and /verify writes nothing)
					if (text4.Length > 0)
					{
						CheckPath(text5);
					}
					List<string> exports = ExportsOf(jsonObject);
					string expectedHash = TextMember(jsonObject, "expectedHash");
					if (text == "/verify")
					{
						job.Verify.AfterBuild = true;
						jobRunSummary = JobRunner.Build(job, name, null, null, expectedHash, null, "verify");
					}
					else
					{
						jobRunSummary = JobRunner.Build(job, name, text5, exports, expectedHash);
					}
				}
				Send(c, jobRunSummary.ExitCode switch
				{
					0 => 200, 
					2 => 422, 
					4 => 200, 
					3 => 501, 
					_ => 500, 
				}, jobRunSummary);
			}
			finally
			{
				_gate.Release();
			}
		}
		catch (UnauthorizedAccessException ex5)
		{
			TrySend(c, 403, Err("PATH", ex5.Message));
		}
		catch (Exception ex6)
		{
			TrySend(c, 500, Err("INTERNAL", ex6.GetType().Name + ": " + ex6.Message));
		}
	}

	/// <summary>A text member of the request body: null when absent or null, a <see cref="JsonException"/> (answered 400) when it is something else than a text.</summary>
	internal static string? TextMember(JsonObject body, string name)
	{
		JsonNode? node = body[name];
		if (node == null)
		{
			return null;
		}
		if (node is JsonValue value && value.TryGetValue(out string? text))
		{
			return text;
		}
		throw new JsonException("\"" + name + "\" must be a text.");
	}

	/// <summary>The export formats of the request body; none when the member is absent, a <see cref="JsonException"/> (answered 400) when it is not a list of texts.</summary>
	internal static List<string> ExportsOf(JsonObject body)
	{
		List<string> list = new List<string>();
		JsonNode? node = body["exports"];
		if (node == null)
		{
			return list;
		}
		if (!(node is JsonArray array))
		{
			throw new JsonException("\"exports\" must be a list of texts.");
		}
		foreach (JsonNode? item in array)
		{
			if (item == null)
			{
				continue;
			}
			if (!(item is JsonValue v) || !v.TryGetValue(out string? t))
			{
				throw new JsonException("\"exports\" must be a list of texts.");
			}
			if (t.Length > 0)
			{
				list.Add(t);
			}
		}
		return list;
	}

	private bool TokenMatches(string? presented)
	{
		if (presented == null)
		{
			return false;
		}
		byte[] bytes = Encoding.UTF8.GetBytes(presented);
		byte[] bytes2 = Encoding.UTF8.GetBytes(_token);
		int num = bytes.Length ^ bytes2.Length;
		for (int i = 0; i < Math.Min(bytes.Length, bytes2.Length); i++)
		{
			num |= bytes[i] ^ bytes2[i];
		}
		return num == 0;
	}

	private void CheckPath(string full)
	{
		if (_allowedRoot != null && !ServerPaths.IsInside(_allowedRoot, full))
		{
			throw new UnauthorizedAccessException("The path '" + full + "' is outside the allowed folder.");
		}
	}

	private void CheckJobPaths(Job job)
	{
		if (_allowedRoot == null)
		{
			return;
		}
		string outside = ServerPaths.FirstOutside(_allowedRoot, job);
		if (outside != null)
		{
			throw new UnauthorizedAccessException("The path '" + outside + "' in the job is outside the allowed folder.");
		}
	}

	private static void TrySend(HttpListenerContext c, int status, object body)
	{
		try
		{
			Send(c, status, body);
		}
		catch (Exception)
		{
		}
	}
}
