using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Geodesy;

namespace Terra.Tests.AnyPlace;

internal static class Fx
{
	public static string Text(string name)
	{
		Assembly a = typeof(Fx).Assembly;
		using (Stream s = a.GetManifestResourceStream("fx/" + name))
		{
			if (s == null)
			{
				throw new InvalidOperationException("fixture not found: " + name + " in " + string.Join(", ", a.GetManifestResourceNames().Where(n => n.StartsWith("fx/"))));
			}
			using (StreamReader r = new StreamReader(s, Encoding.UTF8))
			{
				return r.ReadToEnd();
			}
		}
	}

	public static SelectionContext Online(FakeHttp http)
	{
		return new SelectionContext { OnlineAllowed = true, Http = http, MinIntervalSeconds = 0.0, Delay = (t, c) => Task.CompletedTask };
	}

	public static Provider P(string id)
	{
		return ProviderRegistry.ById(id) ?? throw new InvalidOperationException("no provider " + id);
	}
}

/// <summary>An IHttpGet that answers from a table, records every address and can fail on request.</summary>
internal sealed class FakeHttp : IHttpGet
{
	private readonly List<Func<string, string>> _rules = new List<Func<string, string>>();

	public List<string> Requested { get; } = new List<string>();

	public Dictionary<string, Dictionary<string, string>> Headers { get; } = new Dictionary<string, Dictionary<string, string>>();

	public FakeHttp When(Func<string, bool> match, string body)
	{
		_rules.Add(u => match(u) ? body : null);
		return this;
	}

	public FakeHttp When(Func<string, bool> match, Func<string, string> body)
	{
		_rules.Add(u => match(u) ? body(u) : null);
		return this;
	}

	public Task<HttpResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, CancellationToken ct)
	{
		string u = url.AbsoluteUri;
		Requested.Add(u);
		Headers[u] = headers.ToDictionary(k => k.Key, k => k.Value);
		foreach (Func<string, string> r in _rules)
		{
			string b = r(u);
			if (b != null)
			{
				return Task.FromResult(new HttpResult(200, b));
			}
		}
		return Task.FromResult(new HttpResult(404, "not found"));
	}
}
